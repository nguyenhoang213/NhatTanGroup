using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ShiftCopyChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("shift-copy-" + Guid.NewGuid()).Options, http);
        var configuration = new ShiftConfiguration("Ca sáng", null, "#112233", 1, 0, 0, 30, 30, 30, 30,
            [new("08:00", "17:00", 0, 0, true, true, [new("12:00", "13:00", 0, 0, false)])]);
        var sourceJson = JsonSerializer.Serialize(configuration, ShiftRules.Json);
        var source = new WorkShift { Id = 1, Code = "CA0001", Configuration = sourceJson, WorkMinutes = 480,
            Branches = [new() { BranchId = 7 }] };
        db.Branches.Add(new Branch { BranchId = 7, BranchCode = "RAM7", BranchName = "RAM branch", isActive = true });
        db.WorkShifts.Add(source);
        await db.SaveChangesAsync();
        var controller = new WorkShiftController(db);
        var view = (ViewResult)await controller.Edit(1, copy: true);
        var form = (WorkShiftController.ShiftForm)view.Model!;
        var copied = ShiftRules.Read(form.Configuration!);
        check("Shift copy is a new record with a new code and unique default name", form.Id is null && form.Code != source.Code && copied.Name == "Ca sáng (bản sao)");
        check("Shift copy preserves time, breaks, work credit and branch selection", JsonSerializer.Serialize(copied with { Name = configuration.Name }, ShiftRules.Json) == sourceJson && form.BranchIds.SequenceEqual([7]));
        check("Preparing a copy leaves the source and stored row count unchanged", source.Configuration == sourceJson && await db.WorkShifts.CountAsync() == 1);
        db.WorkShifts.Add(new WorkShift { Id = 2, Code = "CA0002", Configuration = form.Configuration!, WorkMinutes = 480 });
        await db.SaveChangesAsync();
        var second = (WorkShiftController.ShiftForm)((ViewResult)await controller.Edit(1, copy: true)).Model!;
        check("Repeated copies receive the next unused name", ShiftRules.Read(second.Configuration!).Name == "Ca sáng (bản sao 2)");
        var longName = ShiftRules.CopyName(new string('a', 100), []);
        check("Copied names remain within the server's 100-character limit", longName.Length == 100 && longName.EndsWith(" (bản sao)"));
        check("Copy name uniqueness matches case-insensitive trimmed save validation", ShiftRules.CopyName("Ca sáng", [" ca SÁNG (BẢN SAO) "]) == "Ca sáng (bản sao 2)");
        var actor = new AccountStateV2("actor", true, null, 1, true, false, 1, true, 7, 9);
        var entry = EndpointRegistryV2.Find("WorkShift", "Edit", "GET")!;
        var resolver = new EndpointResourceResolverV2(db);
        var copyRule = await resolver.ResolveAsync(entry, new Dictionary<string, object?> { ["id"] = 1, ["copy"] = true }, actor);
        check("Opening a shift copy requires View and Create rather than Edit", copyRule.CompanyBoundary && copyRule.Permissions.Order().SequenceEqual(new[] { "Shifts.Create", "Shifts.View" }));
        var editRule = await resolver.ResolveAsync(entry, new Dictionary<string, object?> { ["id"] = 1, ["copy"] = false }, actor);
        check("Ordinary shift editing keeps its Edit permission", editRule.Permissions.SequenceEqual(["Shifts.Edit"]));
        var post = EndpointRegistryV2.Find("WorkShift", "Edit", "POST")!;
        var postRule = await resolver.ResolveAsync(post, new Dictionary<string, object?> { ["form"] = new WorkShiftController.ShiftForm() }, actor);
        check("Saving a copied shift still requires Create", postRule.Permissions.SequenceEqual(["Shifts.Create"]));
    }
}
