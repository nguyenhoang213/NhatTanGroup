using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ProbationChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};
        http.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"hr"),new(ClaimTypes.Name,"RAM HR")],"RAM"));
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("probation-"+Guid.NewGuid())
            .ConfigureWarnings(w=>w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options,http);
        var store=new Store();var engine=new AuthorizationEngineV2(store);var permissions=new PermissionService(db,http,null!,engine);
        var root=Path.GetFullPath(Path.Combine("artifacts/candidate-probation/ram",Guid.NewGuid().ToString("N")));
        var environment=new EnvironmentStub{ContentRootPath=root};
        var service=new CandidateProbationService(db,permissions,engine,environment,http);
        db.Branches.AddRange(new Branch{BranchId=1,BranchCode="RAM1",BranchName="One"},new Branch{BranchId=2,BranchCode="RAM2",BranchName="Two"});
        db.Departments.Add(new Department{DepartmentId=1,DepartmentCode="PB1",DepartmentName="HR"});
        db.Positions.Add(new Position{PositionId=1,PositionCode="CV1",PositionName="Staff"});
        var source=new CandidateApplicant{Id=1,CandidateCode="UVRAM1",FullName="Nguyễn Văn Thử",Status=CandidateStatus.Hired,
            AppliedPosition="RAM role",PhoneNumber="0912345678",Email="probation@example.test",DateOfBirth=new(1995,1,2),
            IdentityNumber="012345678901",IdentityIssueDate=new(2015,1,1),Address="Số 1",ProvinceCode="01",WardCode="00001",
            AddressSnapshot=new AdministrativeAddressSnapshot("01","Hà Nội","00001","Phường RAM","Số 1","Số 1, Phường RAM","RAM").ToJson(),
            RowVersion=[1],ResumeFileName="source.pdf",AvatarFileName="source.png",Branches=[new(){BranchId=1}],
            Educations=[new(){SchoolName="Trường RAM",Degree="Đại học",Major="Quản trị",StartDate=new(2013,9,1),EndDate=new(2017,6,1)}]};
        db.CandidateApplicants.Add(source);await db.SaveChangesAsync();
        var originals=Path.Combine(root,"PrivateUploads","Candidates");Directory.CreateDirectory(originals);
        var resume=Encoding.UTF8.GetBytes("%PDF-1.7 synthetic resume");
        await File.WriteAllBytesAsync(Path.Combine(originals,"source.pdf"),resume);
        await File.WriteAllBytesAsync(Path.Combine(originals,"source.png"),[137,80,78,71,13,10,26,10]);
        CandidateProbationForm Form(int id=1)=>new(){Id=id,RowVersion="AQ==",LastName="Nguyễn Văn",FirstName="Thử",Gender=true,
            BranchId=1,DepartmentId=1,PositionId=1,StartsOn=CandidateProbationService.Today.AddDays(-10),ExpectedEnd=CandidateProbationService.Today.AddDays(10)};
        async Task<bool> Reject(Func<Task> action,Type type){try{await action();return false;}catch(Exception error){return type.IsInstanceOfType(error);}}
        var old=Form();old.RowVersion="Ag==";
        check("Probation rejects a stale candidate version before writing",await Reject(async()=>{await service.Convert("hr",old,default);},typeof(DbUpdateConcurrencyException)) && !await db.Employees.AnyAsync());
        var missing=Form();missing.PositionId=999;
        check("Probation validates active organization references",await Reject(async()=>{await service.Convert("hr",missing,default);},typeof(RequestRuleException)) && !await db.Employees.AnyAsync());
        store.Deny="Employees.Create";
        check("Candidate editor alone cannot create a probation employee",await Reject(async()=>{await service.Convert("hr",Form(),default);},typeof(UnauthorizedAccessException)));
        store.Deny=null;store.BranchOnly=true;var outside=Form();outside.BranchId=2;
        check("Probation cannot write outside employee creation scope",await Reject(async()=>{await service.Convert("hr",outside,default);},typeof(UnauthorizedAccessException)));
        store.BranchOnly=false;
        db.CandidateApplicants.Add(new CandidateApplicant{Id=3,CandidateCode="UVRAM3",FullName="Unassigned",AppliedPosition="RAM",Status=CandidateStatus.Hired,RowVersion=[1]});await db.SaveChangesAsync();
        store.BranchOnly=true;
        check("Branch-scoped HR cannot read an unassigned candidate for conversion",await Reject(async()=>{await service.Source("hr",3,default);},typeof(UnauthorizedAccessException)));
        var unassignedRule=await new EndpointResourceResolverV2(db).ResolveAsync(EndpointRegistryV2.Find("CandidateApplicants","ConvertToProbation","GET")!,new Dictionary<string,object?>{{"id",3}},store.Account(),default);
        check("Conversion endpoint denies branch-scoped access to unassigned candidates",(await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync("hr",unassignedRule,1)).Allowed==false);
        store.BranchOnly=false;
        var employeeId=await service.Convert("hr",Form(),default);
        var employee=await db.Employees.Include(e=>e.Profile).Include(e=>e.Documents).Include(e=>e.Educations).SingleAsync(e=>e.EmployeeID==employeeId);
        check("Conversion creates one active probation employee",employee.isActive && employee.EmploymentStage==EmploymentStage.Probation && await db.Employees.CountAsync()==1);
        check("Probation copies personal details and preserves the address snapshot",employee.Email==source.Email && employee.PhoneNumber==source.PhoneNumber && employee.DateOfBirth==source.DateOfBirth!.Value.ToDateTime(TimeOnly.MinValue) && employee.Profile!.IdentityNumber==source.IdentityNumber && employee.Profile.PermanentAddressSnapshot==source.AddressSnapshot);
        check("Probation copies education without losing its dates",employee.Educations.Single().SchoolName=="Trường RAM" && employee.Educations.Single().StartDate==new DateTime(2013,9,1));
        check("Probation dates and employment start are explicit",employee.ProbationStartDate==Form().StartsOn && employee.ProbationEndDate==Form().ExpectedEnd && employee.StartDate==Form().StartsOn!.Value.ToDateTime(TimeOnly.MinValue));
        check("Candidate keeps the exact employee link and conversion actor",source.ConvertedEmployeeId==employeeId && source.ConvertedBy=="hr" && source.ConvertedAt!=null);
        check("Conversion never creates an account, contract or salary",!await db.Users.AnyAsync() && !await db.EmployeeContracts.AnyAsync() && !await db.EmployeeSalaryVersions.AnyAsync());
        var doc=employee.Documents.Single();
        check("Copied resume stays private and keeps exact bytes",doc.FilePath.StartsWith("/Employee/RecruitmentFile/") && File.ReadAllBytes(Path.Combine(root,"PrivateUploads","Recruitment",doc.FileName)).SequenceEqual(resume));
        check("Original candidate files survive conversion",File.Exists(Path.Combine(originals,"source.pdf")) && File.Exists(Path.Combine(originals,"source.png")));
        check("Candidate conversion is idempotent",await service.Convert("hr",Form(),default)==employeeId && await db.Employees.CountAsync()==1 && await db.EmployeeDocuments.CountAsync()==1);
        check("Conversion writes its own business audit",await db.AuditLogs.AnyAsync(a=>a.Action=="ConvertToProbation" && a.UserID=="hr"));
        var duplicate=new CandidateApplicant{Id=2,CandidateCode="UVRAM2",FullName="Duplicate",AppliedPosition="RAM",Status=CandidateStatus.Hired,PhoneNumber=source.PhoneNumber,RowVersion=[1],Branches=[new(){BranchId=1}]};
        db.CandidateApplicants.Add(duplicate);await db.SaveChangesAsync();
        check("Probation blocks duplicate employee identifiers",await Reject(async()=>{await service.Convert("hr",Form(2),default);},typeof(RequestRuleException)) && await db.Employees.CountAsync()==1);
        duplicate.PhoneNumber=null;duplicate.Status=CandidateStatus.Interview;await db.SaveChangesAsync();
        check("Only hired candidates may enter probation",await Reject(async()=>{await service.Convert("hr",Form(2),default);},typeof(RequestRuleException)));
        employee.EmploymentStageVersion=[2];
        db.WorkSchedules.Add(new(){Id=100,EmployeeId=employeeId,BranchId=1,WorkDate=CandidateProbationService.Today,IsDayOff=true,Status=WorkScheduleStatus.Published});await db.SaveChangesAsync();
        var code=employee.EmployeeCode;
        ConfirmOfficialForm Promotion()=>new(){Id=employeeId,RowVersion="Ag==",OfficialFrom=CandidateProbationService.Today,Reason="Đạt thử việc"};
        var future=Promotion();future.OfficialFrom=CandidateProbationService.Today.AddDays(1);
        check("Official confirmation cannot use a future effective date",await Reject(()=>service.ConfirmOfficial("hr",future,default),typeof(RequestRuleException)));
        var stale=Promotion();stale.RowVersion="Aw==";
        check("Official confirmation checks employee version",await Reject(()=>service.ConfirmOfficial("hr",stale,default),typeof(DbUpdateConcurrencyException)));
        var early=Promotion();early.OfficialFrom=employee.ProbationStartDate!.Value.AddDays(-1);
        check("Official date cannot precede probation start",await Reject(()=>service.ConfirmOfficial("hr",early,default),typeof(RequestRuleException)));
        var noReason=Promotion();noReason.Reason=" ";
        check("Official confirmation requires an assessment note",await Reject(()=>service.ConfirmOfficial("hr",noReason,default),typeof(RequestRuleException)));
        store.Deny="Employees.Edit";
        check("Official confirmation requires employee edit permission",await Reject(()=>service.ConfirmOfficial("hr",Promotion(),default),typeof(UnauthorizedAccessException)));store.Deny=null;
        var protectedPosition=await db.Positions.SingleAsync();protectedPosition.CanApproveAllDepartments=true;await db.SaveChangesAsync();
        check("Ordinary HR cannot confirm an employee holding a protected position",await Reject(()=>service.ConfirmOfficial("hr",Promotion(),default),typeof(UnauthorizedAccessException)));
        var protectedRule=await new EndpointResourceResolverV2(db).ResolveAsync(EndpointRegistryV2.Find("Employee","ConfirmOfficial","GET")!,new Dictionary<string,object?>{{"id",employeeId}},store.Account(),default);
        check("Confirmation endpoint hides protected employees from ordinary HR",protectedRule.Guard==false);
        protectedPosition.CanApproveAllDepartments=false;await db.SaveChangesAsync();
        await service.ConfirmOfficial("hr",Promotion(),default);
        check("Confirmation changes stage and records effective date",employee.EmploymentStage==EmploymentStage.Official && employee.OfficialFromDate==CandidateProbationService.Today);
        check("Confirmation preserves employee identity, original probation and attachments",employee.EmployeeID==employeeId && employee.EmployeeCode==code && employee.ProbationStartDate==Form().StartsOn && employee.ProbationEndDate==Form().ExpectedEnd && await db.EmployeeDocuments.CountAsync()==1);
        check("Confirmation preserves existing schedules",await db.WorkSchedules.CountAsync()==1 && (await db.WorkSchedules.SingleAsync()).EmployeeId==employeeId);
        await service.ConfirmOfficial("hr",Promotion(),default);
        check("Repeated confirmation does not add a second transition audit",await db.AuditLogs.CountAsync(a=>a.Action=="ConfirmOfficial")==1);
        check("Official employees leave the probation roster",!await db.Employees.AnyAsync(e=>e.EmploymentStage==EmploymentStage.Probation) && await db.Employees.CountAsync(e=>e.EmploymentStage!=EmploymentStage.Probation)==1);
        var fileEntry=EndpointRegistryV2.Find("Employee","RecruitmentFile","GET")!;
        var rule=await new EndpointResourceResolverV2(db).ResolveAsync(fileEntry,new Dictionary<string,object?>{{"id",doc.FileName},{"kind","document"}},store.Account(employeeId),default);
        store.Personal=true;store.PersonId=employeeId;
        check("Private recruitment files allow their exact profile owner",(await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync("hr",rule,1)).Allowed==true);
        store.PersonId=employeeId+1;
        check("Private recruitment files reject another employee",(await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync("hr",rule,1)).Allowed==false);
        store.Personal=false;
        check("Probation sidebar reuses employee view permission",SidebarServiceV2.Entries.Any(e=>e.Key=="probation-employees" && e.Route.Controller=="Employee" && e.Route.Action=="Probation"));
    }
    private sealed class Store:IAuthorizationStoreV2
    {
        public string? Deny;public bool BranchOnly,Personal;public int PersonId=42;
        public AccountStateV2 Account(int? person=null)=>new("hr",true,null,1,true,false,person??PersonId,true,1,1);
        public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default){
            var catalog=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,true,p.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(Account(),new(BranchOnly?DataScopeV2.OwnBranch:Personal?DataScopeV2.Self:DataScopeV2.All,PersonId,1,1,new HashSet<int>()),catalog,
                (Personal?new[]{"PersonalProfile.View"}:catalog.Keys.ToArray()).ToHashSet(),new HashSet<string>(),Deny==null?new Dictionary<string,OverrideEffectV2>():new Dictionary<string,OverrideEffectV2>{{Deny,OverrideEffectV2.Deny}},1));
        }
    }
    private sealed class EnvironmentStub:IWebHostEnvironment
    {
        public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="RAM";public string WebRootPath{get;set;}="";
        public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
    }
}
