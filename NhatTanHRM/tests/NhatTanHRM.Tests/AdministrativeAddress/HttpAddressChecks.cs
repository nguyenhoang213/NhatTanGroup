using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AdministrativeAddress;

internal static class HttpAddressChecks
{
    public static async Task Run(string root, bool serve)
    {
        var connection = File.ReadAllText(Path.Combine(root, "artifacts", "work-acceptance", "connection.local.txt")).Trim();
        IntegrationDatabase.RequireExistingIsolatedDatabase(new SqlConnectionStringBuilder(connection).InitialCatalog);
        await using var fixture = new BusinessFixture(connection);
        await using (var db = fixture.Db())
        {
            if (!await db.Database.CanConnectAsync()) throw new Exception("Existing test DB required; never create/restore");
            var assembly = db.GetService<IMigrationsAssembly>();
            async Task Apply(string suffix)
            {
                var key = assembly.Migrations.Keys.Single(x => x.EndsWith(suffix, StringComparison.Ordinal));
                var migration = assembly.CreateMigration(assembly.Migrations[key], db.Database.ProviderName!);
                await using var transaction = await db.Database.BeginTransactionAsync();
                foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations, db.GetService<IDesignTimeModel>().Model))
                    await db.Database.ExecuteSqlRawAsync(command.CommandText);
                await transaction.CommitAsync();
            }
            if (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name=N'AttendanceClosingPeriods'").SingleAsync() == 0)
            {
                await Apply("_AddAttendanceClosing");
                await Apply("_ProtectAttendanceClosingSnapshotInserts");
            }
            if (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.columns WHERE object_id=OBJECT_ID(N'Branches') AND name=N'SortOrder'").SingleAsync() == 0)
                await Apply("_AddBranchSortOrder");
            if (!await db.Users.AnyAsync())
            {
                // Test fixture permissions only; no runtime seeding or production grants.
                var present = await db.AuthV2Permissions.Select(x => x.Id).ToArrayAsync();
                foreach (var p in PermissionCatalogV2.All.Where(x => !present.Contains(x.Id)))
                    db.AuthV2Permissions.Add(new() { Id = p.Id, Code = p.Code, CodeNormalized = p.Code.ToUpperInvariant(), Category = p.Category,
                        ModuleCode = p.Code.Split('.')[0], ActionCode = p.Code.Split('.')[1], ActionType = p.ActionType, Description = p.Code, SortOrder = p.Id });
                await db.SaveChangesAsync();
            }
        }
        BusinessFixture configured;
        await using (var db = fixture.Db())
            configured = !await db.Users.AnyAsync() ? await BusinessFixture.CreateAsync(connection) : fixture;
        await using (var db = fixture.Db())
        {
            foreach (var person in await db.Employees.Where(x => x.EmployeeCode.StartsWith("P4-")).ToArrayAsync()) fixture.People[person.EmployeeCode[3..]] = person.EmployeeID;
            fixture.BranchA = await db.Branches.Where(x => x.BranchCode == "P4-A").Select(x => x.BranchId).SingleAsync();
            fixture.BranchB = await db.Branches.Where(x => x.BranchCode == "P4-B").Select(x => x.BranchId).SingleAsync();
            if (fixture.People.Count != 5) throw new Exception("Expected isolated fixture identities");
            if (!await db.EmployeeProfiles.AnyAsync(x => x.EmployeeID == fixture.People["owner"]))
            {
                var profile = new EmployeeProfile { EmployeeID = fixture.People["owner"], PermanentProvinceCode = "01", PermanentWardCode = "00004", PermanentAddressDetail = "Owner initial" };
                var catalog = new AdministrativeAddressService(Path.Combine(root, "src", "NhatTanHRM.Web", "Data", "AdministrativeAddress"), Microsoft.Extensions.Logging.Abstractions.NullLogger<AdministrativeAddressService>.Instance);
                new AdministrativeAddressPersistence(catalog).ValidateProfile(profile, null, new());
                db.EmployeeProfiles.Add(profile); await db.SaveChangesAsync();
            }
        }
        await using var host = await BusinessHost.StartAsync(fixture);
        int checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
        async Task<string> Send(string user, string path, int status, Dictionary<string, string>? values = null, bool csrf = true)
        {
            using var response = await host.Send(user, path, values is null ? null : new FormUrlEncodedContent(values), csrf);
            var content = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode != status) File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "unexpected-http.html"), content);
            Check((int)response.StatusCode == status, $"HTTP {user} {path} => {(int)response.StatusCode}, expected {status}");
            return content;
        }
        var html = await Send("manager", "/Employee/Create", 200);
        Check(html.Split("data-address-editor").Length == 3 && html.Contains("administrative-address.js") && !html.Contains("employee-address.js"), "Employee uses shared editors");
        await Send("owner", "/AdministrativeAddress/Units?level=wards&parent=01", 200);
        var villageResponse = await Send("owner", "/AdministrativeAddress/Units?level=villages&parent=00004", 200);
        Check(JsonDocument.Parse(villageResponse).RootElement.GetProperty("units").GetArrayLength() == 0, "No unlicensed production village catalogs exposed");
        await Send("owner", "/AdministrativeAddress/Units?level=old-villages&parent=00016", 200);
        await Send("owner", "/AdministrativeAddress/Convert?province=01&district=001&ward=00004", 200);
        await Send("", "/AdministrativeAddress/Units?level=provinces", 401);
        var id = "AA_HTTP_" + Guid.NewGuid().ToString("N")[..8];
        var form = new Dictionary<string, string> { ["Employee.EmployeeCode"] = id, ["Employee.LastName"] = "Address", ["Employee.FirstName"] = id,
            ["Employee.BranchID"] = fixture.BranchA.ToString(), ["Profile.PermanentProvinceCode"] = "04", ["Profile.PermanentWardCode"] = "00004", ["Profile.PermanentAddressDetail"] = "  Keep detail  " };
        html = await Send("manager", "/Employee/Create", 200, form);
        Check(html.Contains("field-validation-error"), "Invalid province/ward rejected");
        await Send("manager", "/Employee/Create", 400, form, false);
        form["Profile.PermanentProvinceCode"] = "01";
        form["Profile.PermanentAddressInput.Mode"] = "old"; form["Profile.PermanentAddressInput.OldProvinceCode"] = "01";
        form["Profile.PermanentAddressInput.OldDistrictCode"] = "001"; form["Profile.PermanentAddressInput.OldWardCode"] = "00004";
        await Send("manager", "/Employee/Create", 200, form); // No explicit confirmation.
        form["Profile.PermanentAddressInput.Confirmed"] = "true";
        form["Profile.PermanentAddressInput.OldVillageName"] = "TEST original village";
        form["Profile.PermanentAddressInput.VillageName"] = "TEST new village";
        form["Profile.PermanentAddressInput.VillageCode"] = "TEST-UNKNOWN";
        html = await Send("manager", "/Employee/Create", 200, form);
        Check(html.Contains("field-validation-error"), "Reject forged village code through HTTP");
        form.Remove("Profile.PermanentAddressInput.VillageCode");
        await Send("manager", "/Employee/Create", 302, form);
        int employeeId; string employeeCode;
        await using (var db = fixture.Db())
        {
            var created = await db.Employees.Include(x => x.Profile).SingleAsync(x => x.FirstName == id); employeeId = created.EmployeeID; employeeCode = created.EmployeeCode;
            var stored = AdministrativeAddressSnapshot.Read(created.Profile!.PermanentAddressSnapshot)!;
            Check(stored.OriginalAddress?.WardName == "Phường Trúc Bạch" && stored.WardName == "Phường Ba Đình" && stored.AddressDetail == "  Keep detail  ", "Actual SQL stores verified original/new snapshot and exact detail");
            Check(stored.Village is { IsManual: true, Name: "TEST new village" } && stored.OriginalAddress?.Village?.Name == "TEST original village", "Both village inputs stored in existing snapshot SQL fields");
            Check(await db.AuditLogs.AnyAsync(x => x.EmployeeID == employeeId && x.EntityName == "EmployeeProfile"), "Profile audit recorded");
        }
        html = await Send("manager", $"/Employee/Edit/{employeeId}", 200);
        Check(html.Contains("Địa chỉ gốc đã lưu:"), "Edit displays historical original snapshot");
        form["Employee.EmployeeID"] = employeeId.ToString(); form["Employee.EmployeeCode"] = employeeCode;
        form["Profile.PermanentAddressInput.Mode"] = "new"; form["Profile.PermanentAddressDetail"] = "  Edited detail  ";
        form["Profile.PermanentAddressSnapshot"] = "Client cannot choose administrative names";
        await Send("manager", $"/Employee/Edit/{employeeId}", 302, form);
        await using (var db = fixture.Db())
        {
            var profile = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == employeeId);
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot) is { WardName: "Phường Ba Đình", AddressDetail: "  Edited detail  " }, "Edit ignores client snapshot/names and verifies address at backend");
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.Village?.Name == "TEST new village", "Village survives employee edit");
        }
        await Send("owner", "/EmployeeAddress", 403);
        await Send("first", $"/Employee/Edit/{employeeId}", 403);
        await Send("manager", "/EmployeeAddress?status=all", 200);
        await Send("owner", "/MyProfile/RequestChange", 200);
        await Send("manager", "/CandidateApplicants/Create", 200);
        await Send("manager", "/Employee/ExportToExcel", 200);
        await Send("manager", "/CandidateApplicants/ExportToExcel", 200);
        var candidateName = "Address Candidate " + Guid.NewGuid().ToString("N")[..6];
        var candidateForm = new Dictionary<string, string> { ["FullName"] = candidateName, ["AppliedPosition"] = "Fixture",
            ["AppliedOn"] = DateTime.Today.ToString("yyyy-MM-dd"), ["BranchIds[0]"] = fixture.BranchA.ToString(),
            ["ProvinceCode"] = "04", ["WardCode"] = "00004", ["Address"] = "  Candidate detail  " };
        await Send("manager", "/CandidateApplicants/Create", 200, candidateForm);
        candidateForm["ProvinceCode"] = "01";
        candidateForm["AddressInput.VillageName"] = "TEST candidate village";
        await Send("manager", "/CandidateApplicants/Create", 302, candidateForm);
        await using (var db = fixture.Db())
        {
            var candidate = await db.CandidateApplicants.SingleAsync(x => x.FullName == candidateName);
            Check(AdministrativeAddressSnapshot.Read(candidate.AddressSnapshot) is { WardName: "Phường Ba Đình", AddressDetail: "  Candidate detail  " }, "Candidate stores verified snapshot and unmodified detail");
            Check(AdministrativeAddressSnapshot.Read(candidate.AddressSnapshot)?.Village is { Name: "TEST candidate village", IsManual: true }, "Candidate village uses shared persistence");
            Check(await db.AuditLogs.AnyAsync(x => x.EntityName == "CandidateApplicant" && x.EntityID == candidate.Id.ToString()), "Candidate address audit recorded");
            await Send("manager", $"/CandidateApplicants/Edit/{candidate.Id}", 200);
            candidateForm["Id"] = candidate.Id.ToString(); candidateForm["Address"] = "  Edited candidate detail  ";
            await Send("manager", $"/CandidateApplicants/Edit/{candidate.Id}", 302, candidateForm);
            var updated = await db.CandidateApplicants.AsNoTracking().SingleAsync(x => x.Id == candidate.Id);
            Check(AdministrativeAddressSnapshot.Read(updated.AddressSnapshot)?.AddressDetail == "  Edited candidate detail  ", "Candidate edit uses shared backend snapshot logic");
            Check(AdministrativeAddressSnapshot.Read(updated.AddressSnapshot)?.Village?.Name == "TEST candidate village", "Candidate village preserved on edit");
        }
        int normalizeId; string token;
        await using (var db = fixture.Db())
        {
            normalizeId = await db.Employees.Where(x => x.EmployeeCode == "AA_MIG_1").Select(x => x.EmployeeID).SingleAsync();
            var batchProfile = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == normalizeId);
            var batchState = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
            batchProfile.PermanentAddressSnapshot = new AdministrativeAddressPersistence(host.App.Services.GetRequiredService<AdministrativeAddressService>()).Build(
                batchProfile.PermanentProvinceCode, batchProfile.PermanentWardCode, batchProfile.PermanentAddressDetail,
                new() { VillageName = "TEST batch village" }, batchState, "Address", batchProfile.PermanentAddressSnapshot);
            Check(batchState.IsValid, "Isolated batch fixture village valid");
            await db.SaveChangesAsync();
            token = Convert.ToBase64String((await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == normalizeId)).AddressRowVersion);
        }
        var normalize = new Dictionary<string, string> { ["rows[0].EmployeeId"] = normalizeId.ToString(), ["rows[0].Selected"] = "true", ["rows[0].RowVersion"] = token, ["confirmed"] = "true",
            ["dataVersion"] = host.App.Services.GetRequiredService<AdministrativeAddressService>().Version };
        await Send("first", "/EmployeeAddress/Confirm", 403, normalize);
        await Send("manager", "/EmployeeAddress/Confirm", 400, normalize, false);
        normalize["rows[0].RowVersion"] = "AAAAAAAAAAA=";
        await Send("manager", "/EmployeeAddress/Confirm", 409, normalize);
        normalize["rows[0].RowVersion"] = token;
        var version = normalize["dataVersion"]; normalize["dataVersion"] = "stale-version";
        await Send("manager", "/EmployeeAddress/Confirm", 409, normalize);
        normalize["dataVersion"] = version;
        await Send("manager", "/EmployeeAddress/Confirm", 302, normalize);
        await using (var db = fixture.Db())
        {
            var textOnlyId = await db.Employees.Where(x => x.EmployeeCode == "AA_MIG_2").Select(x => x.EmployeeID).SingleAsync();
            var textOnly = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == textOnlyId);
            var before = textOnly.TemporaryAddressSnapshot;
            var invalidBatch = new Dictionary<string,string>(normalize) { ["rows[0].EmployeeId"] = textOnlyId.ToString(), ["rows[0].RowVersion"] = Convert.ToBase64String(textOnly.AddressRowVersion) };
            await Send("manager", "/EmployeeAddress/Confirm", 409, invalidBatch);
            var unchanged = await db.EmployeeProfiles.AsNoTracking().SingleAsync(x => x.EmployeeID == textOnlyId);
            Check(unchanged.TemporaryAddressSnapshot == before, "Free-text-only address cannot be marked normalized or guessed in a batch");
        }
        await using (var db = fixture.Db())
        {
            var profile = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == normalizeId);
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.AddressDataVersion.StartsWith("vn-2025") == true &&
                profile.PermanentAddressDetail == "  12/3, giữ nguyên  ", "Normalization changes version/names only after confirmation, preserves detail");
            Check(await db.AuditLogs.AnyAsync(x => x.EmployeeID == normalizeId && x.EntityName == "EmployeeProfile"), "Normalization audit recorded");
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.Village?.Name == "TEST batch village", "Batch normalization never erases village text");
        }
        // Proposals remain separate until final approval; use the existing two-level workflow service.
        await using (var scope = host.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NhatTanHRM.Data.ApplicationDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await scope.ServiceProvider.GetRequiredService<ApprovalWorkflowService>().SaveAsync(fixture.BranchA, null, ApprovalRequestTypes.ProfileChange,
                new([], [fixture.People["manager"]]), "super", CancellationToken.None);
            await transaction.CommitAsync();
        }
        var proposed = "  Proposed " + Guid.NewGuid().ToString("N")[..6] + "  ";
        await Send("owner", "/MyProfile/RequestChange", 302, new() { ["Employee.LastName"] = "Synthetic", ["Employee.FirstName"] = "owner",
            ["Profile.PermanentProvinceCode"] = "01", ["Profile.PermanentWardCode"] = "00004", ["Profile.PermanentAddressDetail"] = proposed,
            ["Profile.PermanentAddressInput.VillageName"] = "TEST proposed village " + proposed });
        int requestId;
        await using (var db = fixture.Db())
        {
            var request = await db.EmployeeChangeRequests.Include(x => x.Details).Where(x => x.EmployeeID == fixture.People["owner"]).OrderByDescending(x => x.RequestID).FirstAsync();
            requestId = request.RequestID;
            var profile = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == fixture.People["owner"]);
            Check(profile.PermanentAddressDetail != proposed && request.Details.Any(x => x.FieldKey == "Profile.PermanentAddressSnapshot"), "Proposal snapshots saved without changing official profile");
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.Village?.Name != "TEST proposed village " + proposed, "Village proposal does not alter official profile before approval");
        }
        await Send("manager", $"/EmployeeChangeRequests/Approve/{requestId}", 302, new() { ["reviewNote"] = "Address fixture approved" });
        await using (var db = fixture.Db())
        {
            var profile = await db.EmployeeProfiles.SingleAsync(x => x.EmployeeID == fixture.People["owner"]);
            Check(profile.PermanentAddressDetail == proposed && AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.AddressDetail == proposed, "Address applied only after actual final approval");
            Check(AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)?.Village?.Name == "TEST proposed village " + proposed, "Final approval applies proposed village");
        }
        File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "http-tests.json"), JsonSerializer.Serialize(new { Checks = checks, ProductionModified = false, ExistingDatabase = fixture.Database }));
        Console.WriteLine("HTTP address checks passed: " + checks);
        if (serve)
        {
            var url = host.Client.BaseAddress!.ToString(); File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "ui-url.txt"), url);
            Console.WriteLine("TEST UI " + url);
            await Task.Delay(Timeout.InfiniteTimeSpan);
        }
        _ = configured;
    }
}
