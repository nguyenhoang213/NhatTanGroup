using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Approvals;

internal static class MappingHttpScenarios
{
    public static async Task RunAsync(BusinessFixture f, BusinessHost host, Action<string, bool> check)
    {
        async Task Send(string url, HttpContent? body = null, string user = "manager", int expected = 302)
        {
            using var response = await host.Send(user, url, body);
            if ((int)response.StatusCode != expected) Console.WriteLine("MAPPING_HTTP_ACTUAL=" + response.StatusCode + " " + await response.Content.ReadAsStringAsync());
            check("Mapping HTTP " + url + " " + user + " => " + expected, (int)response.StatusCode == expected);
        }
        using (var createPage = await host.Send("manager", "/Attendance/Device"))
        {
            var html = await createPage.Content.ReadAsStringAsync();
            check("Device create form visible before branch selection", (int)createPage.StatusCode == 200 &&
                html.Contains("name=\"Name\"") && html.Contains("name=\"BranchId\"") && html.Contains("name=\"IsupDeviceId\""));
        }
        await Send("/Attendance/Device", BusinessHost.Form(("Name", "Synthetic device"), ("BranchId", f.BranchA), ("SilenceMinutes", 60), ("IsActive", true)));
        AttendanceDevice device;
        await using (var db = f.Db()) device = await db.AttendanceDevices.AsNoTracking().SingleAsync();
        await Send($"/Attendance/Device/{device.Id}", expected: 200);
        await Send("/Attendance/Device", BusinessHost.Form(("Id", device.Id), ("Code", device.Code), ("Name", "Synthetic edited device"), ("BranchId", f.BranchB), ("SilenceMinutes", 60), ("IsActive", true), ("Version", device.Version)));
        await using (var db = f.Db()) device = await db.AttendanceDevices.AsNoTracking().SingleAsync();
        check("Device HTTP Create/Edit retains proposed branch", device.BranchId == f.BranchB && device.Name == "Synthetic edited device");
        await Send("/Attendance/DeleteDevice", BusinessHost.Form(("id", device.Id), ("version", device.Version)));
        await using (var db = f.Db()) check("Device HTTP Delete removes only fixture device", !await db.AttendanceDevices.AnyAsync());
        await Send("/Attendance/Mapping", BusinessHost.Form(("EmployeeId", f.People["owner"]), ("DeviceEmployeeCode", "12345"), ("EffectiveFrom", "2026-01-01"), ("IsActive", true)));
        AttendanceEmployeeMapping mapping;
        await using (var db = f.Db()) mapping = await db.AttendanceEmployeeMappings.AsNoTracking().SingleAsync();
        await Send("/Attendance/Mapping", BusinessHost.Form(("Id", mapping.Id), ("EmployeeId", mapping.EmployeeId), ("DeviceEmployeeCode", "12346"), ("EffectiveFrom", "2026-01-01"), ("IsActive", true), ("Version", Convert.ToBase64String(mapping.Version))));
        await Send("/Attendance/Mapping", user: "first", expected: 403);
        await Send("/CompanyHolidays/Edit", BusinessHost.Form(("Name", "Synthetic holiday"), ("StartsOn", "2027-01-01"), ("EndsOn", "2027-01-01"), ("IsActive", true)));
        CompanyHoliday holiday;
        await using (var db = f.Db()) holiday = await db.CompanyHolidays.AsNoTracking().SingleAsync();
        await Send("/CompanyHolidays/Edit", BusinessHost.Form(("Id", holiday.Id), ("Name", "Synthetic holiday edited"), ("StartsOn", "2027-01-01"), ("EndsOn", "2027-01-02"), ("Version", Convert.ToBase64String(holiday.Version)), ("IsActive", true)));
        await Send("/LeaveManagement/Type", BusinessHost.Form(("Name", "Synthetic HTTP leave type"), ("Unit", "Day"), ("IsActive", true)));
        LeaveType leave;
        await using (var db = f.Db()) leave = await db.LeaveTypes.AsNoTracking().SingleAsync(l => l.Name == "Synthetic HTTP leave type");
        await Send("/LeaveManagement/Type", BusinessHost.Form(("Id", leave.Id), ("Name", "Synthetic HTTP leave type edited"), ("Unit", "Day"), ("Version", Convert.ToBase64String(leave.Version)), ("IsActive", true)));
        const string patternJson = "[{\"day\":0,\"shiftId\":null,\"dayOff\":true,\"configuration\":null}]";
        await Send("/WorkSchedulePattern/Edit", BusinessHost.Form(("name", "Synthetic pattern"), ("cycleDays", 7), ("configuration", patternJson)));
        int pattern;
        await using (var db = f.Db()) pattern = await db.WorkSchedulePatterns.Select(p => p.Id).SingleAsync();
        await Send("/WorkSchedulePattern/Edit", BusinessHost.Form(("id", pattern), ("name", "Synthetic edited pattern"), ("cycleDays", 7), ("configuration", patternJson)));
        var configuration = JsonSerializer.Serialize(new ShiftConfiguration("Synthetic shift", null, "#334155", 1m, 0, 0, 15, 15, 15, 15,
            [new ShiftPeriod("08:00", "09:00", 0, 0, true, true, [])]), ShiftRules.Json);
        await Send("/WorkShift/Edit", BusinessHost.Form(("Configuration", configuration), ("IsActive", true)));
        WorkShift shift;
        await using (var db = f.Db()) shift = await db.WorkShifts.AsNoTracking().SingleAsync();
        await Send("/WorkShift/Edit", BusinessHost.Form(("Id", shift.Id), ("Code", shift.Code), ("Configuration", configuration), ("IsActive", true)));
        var document = new EmployeeDocument { EmployeeID = f.People["owner"], DocumentName = "Synthetic", DocumentType = "Test", FileName = "none.txt", FilePath = "" };
        var task = new WorkTask { Code = "P4-DELETE", Title = "Synthetic managed deletion", CreatedByEmployeeId = f.People["owner"], AssignedToEmployeeId = f.People["first"], BranchId = f.BranchA };
        await using (var db = f.Db()) { db.AddRange(document, task); await db.SaveChangesAsync(); }
        await Send("/Employee/DeleteDocument", BusinessHost.Form(("employeeId", f.People["outsider"]), ("documentId", document.DocumentID)),
            expected: 403);
        await using (var db = f.Db()) check("Forged document parent does not delete metadata", await db.EmployeeDocuments.AnyAsync(d => d.DocumentID == document.DocumentID));
        await Send("/Employee/DeleteDocument", BusinessHost.Form(("employeeId", f.People["owner"]), ("documentId", document.DocumentID)));
        await using (var db = f.Db()) check("DeleteDocument actual Delete gate permits matched owner", !await db.EmployeeDocuments.AnyAsync(d => d.DocumentID == document.DocumentID));
        await Send($"/WorkManagement/Details/{task.Id}", expected: 200);
        await Send("/WorkManagement/DeleteTask", BusinessHost.Form(("id", task.Id)));
        await using (var db = f.Db()) check("WorkManagement Delete archives scoped task", await db.WorkTasks.AnyAsync(t => t.Id == task.Id && t.IsArchived));
        await Send("/Admin/Index", user: "manager", expected: 403);
        await Send("/Admin/Index", user: "super", expected: 200);
        await Send("/WorkReports/Index?tab=project", expected: 200);
        // Sort the grouped SQL expression before constructing report records; the default tab now renders.
        await Send("/WorkReports/Index", expected: 200);
        await Send("/WorkReports/Export", expected: 404);
        await Send("/MyProfile/Index", user: "owner", expected: 200);
        await Send("/MyProfile/MyRequests", user: "owner", expected: 200);
    }
}
