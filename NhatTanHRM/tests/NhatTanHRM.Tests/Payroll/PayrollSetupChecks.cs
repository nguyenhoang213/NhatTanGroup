using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Tests.Payroll;

internal static class PayrollSetupChecks
{
    public static async Task<int> Run()
    {
        var checks = 0;
        void Check(bool condition, string name) { if (!condition) throw new Exception(name); checks++; }
        // No connection is opened. This address is intentionally unusable and is not user configuration.
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=127.0.0.1,1;Database=HRM_DB;Integrated Security=True;Connect Timeout=1;TrustServerCertificate=True").Options, new HttpContextAccessor());
        Check(!db.Database.HasPendingModelChanges(), "Payroll migration snapshot matches runtime model");
        var entity = db.Model.FindEntityType(typeof(EmployeeSalaryVersion))!;
        Check(entity.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EmployeeId", "EffectiveFrom" })), "Unique effective start");
        Check(entity.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "EmployeeId", "RequestId" })), "Unique employee operation");
        Check(entity.FindProperty("RowVersion")!.IsConcurrencyToken, "Salary concurrency token");
        Check(entity.FindProperty("RequiredDays")!.GetScale() == 10, "Required days decimal precision");
        var filterSql = PayrollSetupQueries.Departments(db.Employees).ToQueryString();
        Check(filterSql.Contains("DISTINCT") && filterSql.Contains("ORDER BY"), "Salary filter projections translate to SQL");
        Check(PayrollSetupQueries.Positions(db.Employees).ToQueryString().Contains("DISTINCT"), "Salary position filter translates to SQL");
        var script = db.GetService<IMigrator>().GenerateScript("20261206121915_MoveAdministrativeAddressesToJson", "20261206160445_AddPayrollSetup");
        Check(script.Contains("CREATE TABLE [EmployeeSalaryVersions]") && script.Contains("CREATE TABLE [PayrollTemplateVersions]"), "Payroll migration creates normalized tables");
        Check(!script.Contains("DROP TABLE") && !script.Contains("INSERT INTO [AuthV2RoleGrants]") && !script.Contains("INSERT INTO [DefaultPermissions]"), "Migration does not remove tables or grant salary access");
        var controllers = new[] { "PayrollComponents", "PayrollTemplates", "SalarySettings", "Payroll", "MyPayslips", "PayrollPayments", "PayrollReports", "PayrollOverview" };
        Check(EndpointRegistryV2.DiscoverMvcDeclarations().Where(k => controllers.Any(c => k.StartsWith(c + "/"))).Order().SequenceEqual(
            EndpointRegistryV2.All.Where(e => controllers.Contains(e.Controller)).Select(e => e.Key).Order()), "Every payroll MVC action has an exact registry entry");
        Check(EndpointRegistryV2.Template(EndpointRegistryV2.Find("PayrollTemplates", "Save", "POST")!).CompanyBoundary, "Shared template requires company scope");
        foreach (var code in new[] { "SalarySettings.View", "SalarySettings.Edit", "SalarySettings.Bulk", "SalarySettings.History", "PayrollComponents.Manage", "PayrollTemplates.Formula" }) Check(PermissionCatalogV2.Find(code) is not null, "Payroll permission " + code);
        var store = new TestStore(); var engine = new AuthorizationEngineV2(store);
        Check(!(await engine.CheckAsync("user", "SalarySettings.View")).Allowed, "Employee profile permission does not grant salary view");
        store.Grants = new HashSet<string> { "SalarySettings.View", "SalarySettings.Edit" };
        Check((await engine.AuthorizeAsync("user", "SalarySettings.View", new(7, 2, 3))).Allowed, "Salary view in assigned department");
        Check(!(await engine.AuthorizeAsync("user", "SalarySettings.View", new(8, 2, 4))).Allowed, "Salary outside department denied");
        Check(!(await engine.AuthorizeAsync("user", "SalarySettings.View", new(8, 4, 3))).Allowed, "Salary outside branch denied");
        var exactForm = System.Text.Json.JsonSerializer.Deserialize<NhatTanHRM.Models.ViewModels.SalaryVersionForm>("""
            {"MonthlySalary":"123456789012345678.123456","RequiredDays":"26.1234567890","Parameters":{"PARAM":"0.1234567890"}}
            """);
        Check(exactForm!.MonthlySalary == 123456789012345678.123456m && exactForm.Parameters["PARAM"] == 0.1234567890m, "JSON decimal strings preserve every digit");
        var excelRow = new NhatTanHRM.Models.ViewModels.PayrollSalaryExcelRow(2, "NV001", exactForm.MonthlySalary, 26, "VAN_PHONG", 1,
            new(2027, 1, 1), null, "Tăng lương", null, new() { ["PHU_CAP"] = 0m }, []);
        var bytes = PayrollSalaryExcel.Write([excelRow], ["PHU_CAP"]);
        var read = PayrollSalaryExcel.Read(bytes).Single();
        Check(read.Errors.Count == 0 && read.EmployeeCode == "NV001" && read.MonthlySalary == excelRow.MonthlySalary, "Excel exact salary roundtrip");
        Check(read.Parameters["PHU_CAP"] == 0m, "Excel explicit zero preserved");
        var blankRow = excelRow with { MonthlySalary = null, RequiredDays = null, Parameters = [] };
        var blank = PayrollSalaryExcel.Read(PayrollSalaryExcel.Write([blankRow], ["PHU_CAP"])).Single();
        Check(blank.MonthlySalary is null && blank.RequiredDays is null && !blank.Parameters.ContainsKey("PHU_CAP") && blank.Errors.Count >= 2, "Excel blank is never silently zero");
        var duplicate = PayrollSalaryExcel.Read(PayrollSalaryExcel.Write([excelRow, excelRow], []));
        Check(duplicate[1].Errors.Any(e => e.Contains("trùng")), "Excel duplicate employee rejected");
        using (var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(bytes)))
        {
            workbook.Worksheet(1).Cell("B2").FormulaA1 = "1+1";
            using var content = new MemoryStream(); workbook.SaveAs(content);
            Check(PayrollSalaryExcel.Read(content.ToArray()).Single().Errors.Any(e => e.Contains("công thức Excel")), "Excel formulas cannot overwrite salary inputs");
        }
        try { PayrollSalaryExcel.Read([1, 2, 3]); throw new Exception("Invalid workbook accepted"); }
        catch (PayrollFormulaException) { checks++; }
        var service = new PayrollSetupService(db, new PermissionService(db, new HttpContextAccessor(), null!, engine), new(), new(new()));
        try { await service.Components("user", default); throw new Exception("Unauthorized component collection allowed"); }
        catch (UnauthorizedAccessException) { checks++; }
        var version = new PayrollTemplateVersion { Id = 100 };
        db.Attach(version); version.Number = 2;
        try { db.SaveChanges(); throw new Exception("Template history changed"); }
        catch (InvalidOperationException e) when (e.Message.Contains("phiên bản")) { checks++; }
        db.ChangeTracker.Clear();
        var salary = new EmployeeSalaryVersion { Id = 100, EmployeeId = 7, TemplateVersionId = 100, MonthlySalary = 10, RequiredDays = 1, EffectiveFrom = new(2026, 1, 1) };
        db.Attach(salary); salary.MonthlySalary = 11;
        try { await db.SaveChangesAsync(); throw new Exception("Salary overwritten"); }
        catch (InvalidOperationException e) when (e.Message.Contains("phiên bản")) { checks++; }
        Console.WriteLine($"{checks} payroll schema/authorization/history checks passed without SQL connections.");
        var batchScript=db.GetService<IMigrator>().GenerateScript("20261206160445_AddPayrollSetup","20261206164444_AddPayrollBatches");
        Check(batchScript.Contains("CREATE TABLE [PayrollBatches]") && batchScript.Contains("PayrollBatchVersionId"),"Payroll batches use existing workflow foreign key");
        Check(db.Model.FindEntityType(typeof(PayrollBatch))!.GetIndexes().Any(i=>i.IsUnique && i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"BranchId","Month"})),"One logical branch/month payroll");
        var gridSql=PayrollBatchQueries.Grid(db.PayrollEmployeeResults.Where(r=>r.BatchVersionId==1)).ToQueryString();
        Check(gridSql.Contains("PayrollEmployeeResults") && !gridSql.Contains("TraceJson"),"Payroll grid query translates and omits heavy calculation traces");
        db.ChangeTracker.Clear();
        var frozen=new PayrollBatchVersion{Id=200,BatchId=100,FrozenAt=DateTimeOffset.UtcNow,Status=PayrollBatchStatus.PendingLevel1}; db.Attach(frozen);
        db.PayrollEmployeeResults.Add(new(){BatchVersionId=200,EmployeeId=7});
        try{db.SaveChanges();throw new Exception("Frozen payroll result insert accepted");}catch(InvalidOperationException e) when(e.Message.Contains("snapshot lương")){checks++;}
        db.ChangeTracker.Clear();
        var builder=typeof(ApprovalWorkflowService).GetMethod("BuildSnapshot",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        ApprovalInstance Build(string type,int[] first)
        {
            var selection=new ApprovalWorkflow{Id=1,BranchId=2,RequestTypeCode=type,Steps=[new(){StepOrder=1,Approvers=first.Select(id=>new ApprovalWorkflowApprover{EmployeeId=id}).ToList()},new(){StepOrder=2,Approvers=[new(){EmployeeId=3}]}]};
            try{return (ApprovalInstance)builder.Invoke(null,[selection,1,"sender",new Dictionary<int,string>{{1,"sender"},{2,"first"},{3,"second"}},DateTimeOffset.UtcNow])!;}
            catch(System.Reflection.TargetInvocationException e) when(e.InnerException is RequestRuleException r){throw r;}
        }
        foreach(var first in new[]{Array.Empty<int>(),new[]{1}})
        {try{Build(ApprovalRequestTypes.Payroll,first);throw new Exception("Payroll skipped first level");}catch(RequestRuleException){checks++;}}
        var payrollSnapshot=Build(ApprovalRequestTypes.Payroll,[1,2]);
        Check(payrollSnapshot.CurrentStep==1 && payrollSnapshot.Steps[0].Status==ApprovalStepStatus.Pending && payrollSnapshot.Steps[1].Status==ApprovalStepStatus.Waiting && payrollSnapshot.ActionLogs.Count==0,"Payroll waits for explicit two-level approval");
        Check(payrollSnapshot.Steps[0].Approvers.All(a=>a.EmployeeId!=1),"Payroll sender cannot approve own submission");
        Check(Build(ApprovalRequestTypes.AttendanceClosing,[1,2]).CurrentStep==2,"Existing attendance skip policy preserved");
        db.ChangeTracker.Clear();var payment=new PayrollPayment{Id=301,ResultId=1,Amount=100,RequestId=Guid.NewGuid()};db.Attach(payment);payment.Amount=200;
        try{db.SaveChanges();throw new Exception("Payment ledger amount overwritten");}catch(InvalidOperationException e) when(e.Message.Contains("giao dịch lương")){checks++;}
        db.ChangeTracker.Clear();var paymentResult=new PayrollEmployeeResult{Net=1000};
        var partial=new NhatTanHRM.Models.ViewModels.PayrollPaymentRow(paymentResult,200,[new(){Id=1,Amount=200,Status=PayrollPaymentStatus.Recorded}]);
        Check(partial.Remaining==800 && partial.Status=="Thanh toán một phần","Partial payments retain remaining liability");
        var reopened=new NhatTanHRM.Models.ViewModels.PayrollPaymentRow(new(){Net=800},1000,[new(){Id=1,Amount=1000,Status=PayrollPaymentStatus.Recorded}]);
        Check(reopened.Remaining==-200 && reopened.Status=="Cần đối soát","Reopened lower salary retains payments and flags difference");
        var reconciled=new NhatTanHRM.Models.ViewModels.PayrollPaymentRow(paymentResult,200,[new(){Id=1,Amount=200,Status=PayrollPaymentStatus.NeedsReconciliation},new(){Id=2,Amount=200,Status=PayrollPaymentStatus.Recorded,ReconcilesPaymentId=1}]);
        Check(reconciled.Status=="Thanh toán một phần" && reconciled.Paid==200,"Manual reconciliation appends a payment without counting failed amount twice");
        store.Grants=new HashSet<string>{"PersonalPayroll.View","PersonalPayroll.Download"};
        Check((await engine.AuthorizeAsync("user","PersonalPayroll.View",new(7,2,3))).Allowed,"Own payslip permission allows own employee");
        Check(!(await engine.AuthorizeAsync("user","PersonalPayroll.View",new(8,2,3))).Allowed,"Personal payslip permission cannot authorize another employee");
        var annual=PayrollReportingService.Range(new(){Year=2026,Month=12,Period="year"});
        Check(annual.From==new DateOnly(2026,1,1) && annual.Until==new DateOnly(2027,1,1),"Annual report uses calendar months");
        var quarterly=PayrollReportingService.Range(new(){Year=2026,Month=12,Quarter=2,Period="quarter"});
        Check(quarterly.From==new DateOnly(2026,4,1) && quarterly.Until==new DateOnly(2026,7,1),"Quarter report boundaries are exact");
        var month=new DateOnly(2026,12,1);
        PayrollEmployeeResult PaymentResult(int branch,int number=2,PayrollBatchStatus status=PayrollBatchStatus.Closed)=>new(){
            EmployeeId=branch,BatchVersion=new(){Number=number,Status=status,Batch=new(){BranchId=branch,Month=month,OfficialVersion=2}}};
        var paymentRows=new[]{PaymentResult(1),PaymentResult(2),PaymentResult(3),PaymentResult(1,1),PaymentResult(1,2,PayrollBatchStatus.Draft)}.AsQueryable();
        Check(PayrollBatchQueries.PaymentResults(paymentRows,month,[1,2],1).Single().EmployeeId==1,"Payment branch selection restricts an account with several authorized branches");
        Check(PayrollBatchQueries.PaymentResults(paymentRows,month,[1,2],null).Count()==2,"All payment branches still intersect permission and official closed version");
        Check(!PayrollBatchQueries.PaymentResults(paymentRows,month,[1,2],3).Any(),"Requested payment branch never expands allowed branches");
        Check(!PayrollBatchQueries.PaymentResults(paymentRows,month.AddMonths(-1),[1,2],null).Any(),"Payment month excludes other periods");
        var paymentSql=PayrollBatchQueries.PaymentResults(db.PayrollEmployeeResults,month,[1,2],1).ToQueryString();
        Check(paymentSql.Contains("OfficialVersion") && paymentSql.Contains("BranchId") && paymentSql.Contains("Status"),"Payment branch/month/official version query translates to SQL");
        Console.WriteLine($"{checks} total payroll schema/workflow/authorization/history/Excel checks passed without SQL connections.");
        return checks;
    }
    private sealed class TestStore : IAuthorizationStoreV2
    {
        public IReadOnlySet<string> Grants { get; set; } = new HashSet<string> { "Employees.View" };
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
            new(userId, true, null, 1, true, false, 7, true, 2, 3), new(DataScopeV2.OwnDepartment, 7, 2, 3, new HashSet<int>()),
            PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, false, p.Dependencies)), Grants,
            new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
    }
}
