using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class CompanyDocumentChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        var root=Path.Combine(Path.GetTempPath(),"hrm-documents-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var environment=new Environment {ContentRootPath=root,WebRootPath=Path.Combine(root,"wwwroot")};
            var storage=new CompanyDocumentStorage(environment,new ConfigurationBuilder().Build(),NullLogger<CompanyDocumentStorage>.Instance);
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("documents-"+Guid.NewGuid()).Options,new HttpContextAccessor());
            db.Branches.AddRange(new Branch{BranchId=1,BranchCode="RAM1",BranchName="Chi nhánh 1",WorkScope=BranchWorkScope.Department},new Branch{BranchId=2,BranchCode="RAM2",BranchName="Chi nhánh 2"});
            db.Departments.AddRange(new Department{DepartmentId=10,DepartmentCode="RAM10",DepartmentName="Phòng 10"},new Department{DepartmentId=20,DepartmentCode="RAM20",DepartmentName="Phòng 20"});
            db.Employees.AddRange(new Employee{EmployeeID=42,EmployeeCode="RAM42",LastName="RAM",FirstName="Alice",BranchID=1,DepartmentID=10,isActive=true},
                new Employee{EmployeeID=43,EmployeeCode="RAM43",LastName="RAM",FirstName="Bob",BranchID=2,DepartmentID=20,isActive=true});
            var other=new CompanyDocumentFolder{Name="Other branch",BranchId=2,DepartmentId=20,OwnerEmployeeId=43,CreatedByUserId="bob",RowVersion=[1]};
            db.CompanyDocumentFolders.Add(other);await db.SaveChangesAsync();
            var store=new MemoryStore();store.States["alice"]=State("alice",42,1,10,DataScopeV2.OwnBranch);
            store.States["bob"]=State("bob",43,2,20,DataScopeV2.OwnBranch);
            var engine=new AuthorizationEngineV2(store);var service=new CompanyDocumentService(db,engine,storage);
            async Task Reject<T>(Func<Task> action,string name) where T:Exception
            {var rejected=false;try{await action();}catch(T){rejected=true;}check("Documents: "+name,rejected);}
            var folderId=await service.SaveFolder("alice",new(){Name="Quy định",BranchId=1,DepartmentId=10},default);
            var folder=await db.CompanyDocumentFolders.SingleAsync(f=>f.Id==folderId);folder.RowVersion=[1];await db.SaveChangesAsync();
            check("Documents: folder is created with server-side employee owner",folder.OwnerEmployeeId==42&&folder.CreatedByUserId=="alice");
            check("Documents: branch scope filters folder listing",(await service.FolderList("alice",default)).Folders.Select(f=>f.Id).SequenceEqual(new[]{folderId}));
            await Reject<UnauthorizedAccessException>(async()=>{await service.SaveFolder("alice",new(){Name="Forbidden",BranchId=2},default);},"cannot create a folder outside branch scope");
            var id=await service.Save("alice",new(){FolderId=folderId,Title="Quy định nội bộ",DocumentCode="QD-01",File=Upload("quydinh.pdf","%PDF-1.4\nversion one")},default);
            var document=await db.CompanyDocuments.SingleAsync(d=>d.Id==id);document.RowVersion=[1];await db.SaveChangesAsync();
            var first=await db.CompanyDocumentVersions.SingleAsync(v=>v.DocumentId==id);
            check("Documents: uploaded PDF is stored privately with opaque generated name",File.Exists(storage.Resolve(first.StoredName))&&!first.StoredName.Contains("quydinh")&&!storage.Resolve(first.StoredName).StartsWith(environment.WebRootPath));
            check("Documents: first upload produces version one and metadata audit",first.Number==1&&await db.AuditLogs.AnyAsync(a=>a.EntityName==nameof(CompanyDocument)&&a.Action=="Create"));
            check("Documents: search includes code and is paginated",(await service.List("alice","QD-01",null,false,999,100,default)).Paging.Page==1&&(await service.List("alice","QD-01",null,false,1,25,default)).Rows.Single().Id==id);
            check("Documents: another branch does not see the document",(await service.List("bob",null,null,false,1,25,default)).Rows.Count==0);
            await Reject<KeyNotFoundException>(async()=>{await service.Details("bob",id,default);},"direct document ID cannot bypass folder scope");
            await Reject<KeyNotFoundException>(async()=>{await service.Download("bob",first.Id,default);},"direct version ID cannot bypass folder scope");
            await Reject<KeyNotFoundException>(async()=>{await service.List("bob",null,folderId,false,1,25,default);},"foreign folder filter is rejected");
            await Reject<DbUpdateConcurrencyException>(async()=>{await service.Save("alice",new(){Id=id,FolderId=folderId,Title="Stale",RowVersion="Ag==",File=Upload("bad.pdf","%PDF-1.4\nstale")},default);},"stale RowVersion blocks changes before file creation");
            check("Documents: stale update leaves no extra files",Directory.GetFiles(Path.GetDirectoryName(storage.Resolve(first.StoredName))!).Length==1);
            await service.Save("alice",new(){Id=id,FolderId=folderId,Title="Quy định cập nhật",DocumentCode="QD-01",RowVersion="AQ==",File=Upload("quydinh-v2.pdf","%PDF-1.4\nversion two"),VersionNote="Cập nhật"},default);
            document.RowVersion=[2];await db.SaveChangesAsync();
            check("Documents: replacing the file appends a second version",await db.CompanyDocumentVersions.CountAsync(v=>v.DocumentId==id)==2);
            var download=await service.Download("alice",first.Id,default);using(var reader=new StreamReader(download.Stream))
                check("Documents: old version remains downloadable unchanged",await reader.ReadToEndAsync()=="%PDF-1.4\nversion one");
            var count=Directory.GetFiles(Path.GetDirectoryName(storage.Resolve(first.StoredName))!).Length;
            await Reject<RequestRuleException>(async()=>{await storage.Save(Upload("spoof.pdf","MZ-not-a-pdf"),default);},"file extension spoof is rejected");
            await Reject<RequestRuleException>(async()=>{await storage.Save(Upload("script.html","<script>fixture</script>"),default);},"active web file types are rejected");
            await Reject<RequestRuleException>(async()=>{await storage.Save(Upload("fake.docx","PK-broken-zip"),default);},"broken Office container is rejected");
            await Reject<RequestRuleException>(async()=>{await storage.Save(new FormFile(new MemoryStream([1]),0,CompanyDocumentStorage.MaximumFileSize+1,"File","large.pdf"),default);},"oversized uploads are rejected before reading");
            await Reject<RequestRuleException>(()=>{storage.Resolve("../../secrets");return Task.CompletedTask;},"path traversal cannot reach other private files");
            check("Documents: invalid uploads are removed without affecting existing versions",Directory.GetFiles(Path.GetDirectoryName(storage.Resolve(first.StoredName))!).Length==count);
            await Reject<RequestRuleException>(async()=>{await service.ArchiveFolder("alice",folderId,"AQ==",true,default);},"folder with active documents cannot be archived");
            await service.Archive("alice",id,"Ag==",true,default);document.RowVersion=[3];await db.SaveChangesAsync();
            check("Documents: archive removes the document from active results",(await service.List("alice",null,null,false,1,25,default)).Rows.Count==0);
            check("Documents: archived listing keeps document metadata",(await service.List("alice",null,null,true,1,25,default)).Rows.Count==1);
            check("Documents: archive preserves every file and version",await db.CompanyDocumentVersions.CountAsync(v=>v.DocumentId==id)==2&&Directory.GetFiles(Path.GetDirectoryName(storage.Resolve(first.StoredName))!).Length==count);
            await service.ArchiveFolder("alice",folderId,"AQ==",true,default);folder.RowVersion=[2];await db.SaveChangesAsync();
            await Reject<RequestRuleException>(async()=>{await service.Archive("alice",id,"Aw==",false,default);},"document cannot be restored into an archived folder");
            await service.ArchiveFolder("alice",folderId,"Ag==",false,default);
            await service.Archive("alice",id,"Aw==",false,default);
            check("Documents: folder/document restore returns the original document and versions",(await service.List("alice",null,null,false,1,25,default)).Rows.Single().Version==2);
            store.States["alice"]=store.States["alice"] with {RoleGrants=new HashSet<string>{"Documents.View"}};
            await Reject<UnauthorizedAccessException>(async()=>{await service.Download("alice",first.Id,default);},"revoking Download immediately blocks a known version ID");
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.Self);
            check("Documents: self scope restricts folders to their employee owner",(await service.FolderList("alice",default)).Folders.All(f=>f.OwnerEmployeeId==42));
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.OwnDepartment);
            var hidden=new CompanyDocumentFolder{Name="Other department",BranchId=1,DepartmentId=20,OwnerEmployeeId=43};db.CompanyDocumentFolders.Add(hidden);await db.SaveChangesAsync();
            check("Documents: department scope includes the branch boundary",(await service.FolderList("alice",default)).Folders.All(f=>f.BranchId==1&&f.DepartmentId==10));
            check("Documents: mutation audits include before/after metadata without file contents",await db.AuditLogs.AnyAsync(a=>a.EntityName==nameof(CompanyDocument)&&a.Action=="NewVersion"&&a.OldValues!=null&&a.NewValues!=null)&&!await db.AuditLogs.AnyAsync(a=>a.NewValues!=null&&a.NewValues.Contains("%PDF")));
            foreach(var action in new[]{"Index","Details","Create","Edit","Download","Archive","Folder","Folders","ArchiveFolder"})
                check("Documents: explicit endpoint policy for "+action,EndpointRegistryV2.All.Any(e=>e.Controller=="Documents"&&e.Action==action));
            check("Documents: every non-view permission depends on View",PermissionCatalogV2.All.Where(p=>p.Code.StartsWith("Documents.")&&p.Code!="Documents.View").All(p=>p.Dependencies.Contains("Documents.View")));
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.All);
            db.Branches.Add(new Branch{BranchId=3,BranchCode="RAM3",BranchName="Empty branch",isActive=true});await db.SaveChangesAsync();
            var commonFolder=await service.SaveFolder("alice",new(){Name="Company common"},default);
            var branchFolder=await service.SaveFolder("alice",new(){Name="Branch common",BranchId=1},default);
            async Task<int> NavDocument(string user,int target,string name)=>await service.Save(user,new(){FolderId=target,Title="NAV "+name,File=Upload("nav.pdf","%PDF-1.4\nNAV fixture")},default);
            await NavDocument("alice",commonFolder,"Company");await NavDocument("alice",branchFolder,"Branch common");
            await NavDocument("alice",folderId,"Department 10");await NavDocument("alice",hidden.Id,"Department 20");
            var branchTwoDocument=await NavDocument("bob",other.Id,"Branch two");
            var navigation=await service.List("alice","NAV",null,false,1,25,null,null,default);
            check("Documents tree: all node includes company, branch and department documents",navigation.Rows.Count==5&&navigation.NavigationTotal==5);
            check("Documents tree: branch counts include shared branch documents and all its departments",navigation.Branches.Single(b=>b.Id==1).Count==3&&navigation.Branches.Single(b=>b.Id==2).Count==1);
            check("Documents tree: only office branch contains department nodes",navigation.Branches.Single(b=>b.Id==1).Departments.Single(d=>d.Id==20).Count==1&&navigation.Branches.Where(b=>b.Id!=1).All(b=>b.Departments.Count==0));
            check("Documents tree: empty active branches remain available with zero counts",navigation.Branches.Single(b=>b.Id==3).Count==0&&navigation.Branches.Single(b=>b.Id==3).Departments.Count==0);
            await Reject<KeyNotFoundException>(async()=>{await service.List("alice",null,null,false,1,25,2,20,default);},"non-office department filter is rejected");
            await Reject<RequestRuleException>(async()=>{await service.SaveFolder("alice",new(){Name="Invalid department",BranchId=2,DepartmentId=20},default);},"non-office folder cannot receive department even through forged POST");
            await Reject<RequestRuleException>(async()=>{await service.FolderEditor("alice",null,2,20,default);},"non-office department form context is rejected");
            var nonOffice=await service.FolderEditor("alice",null,2,null,default);
            check("Documents tree: folder form follows configured branch work scope",nonOffice.BranchId==2&&nonOffice.DepartmentBranchIds.SequenceEqual(new[]{1}));
            var branchPage=await service.List("alice","NAV",null,false,1,25,1,null,default);
            check("Documents tree: branch filter includes its departments and shared branch files",branchPage.Rows.Count==3&&branchPage.NavigationTotal==5&&branchPage.BranchId==1);
            var departmentPage=await service.List("alice","NAV",null,false,1,50,1,10,default);
            check("Documents tree: department filter intersects exact branch",departmentPage.Rows.Count==1&&departmentPage.Rows.Single().Title=="NAV Department 10"&&departmentPage.DepartmentId==10);
            check("Documents tree: folder choices follow selected branch and department",departmentPage.Folders.Count==1&&departmentPage.Folders.Single().Value==folderId.ToString());
            check("Documents tree: selection heading reflects both organization levels",departmentPage.SelectionName.Contains("Chi nhánh 1")&&departmentPage.SelectionName.Contains("Phòng 10"));
            await Reject<RequestRuleException>(async()=>{await service.List("alice",null,null,false,1,25,null,10,default);},"department filter requires a branch");
            await Reject<KeyNotFoundException>(async()=>{await service.List("alice",null,null,false,1,25,999,null,default);},"unknown branch filter is rejected");
            await Reject<KeyNotFoundException>(async()=>{await service.List("alice",null,other.Id,false,1,25,1,10,default);},"folder cannot contradict selected branch/department");
            var context=await service.FolderEditor("alice",null,1,20,default);
            check("Documents tree: new folder defaults to selected branch and department",context.BranchId==1&&context.DepartmentId==20);
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.OwnBranch);
            navigation=await service.List("alice","NAV",null,false,1,25,null,null,default);
            check("Documents tree: own-branch scope hides other branch labels and counts",navigation.Branches.Count==1&&navigation.Branches.Single().Id==1&&navigation.NavigationTotal==3);
            await Reject<KeyNotFoundException>(async()=>{await service.List("alice",null,null,false,1,25,2,null,default);},"branch query cannot bypass account scope");
            await Reject<UnauthorizedAccessException>(async()=>{await service.FolderEditor("alice",null,2,20,default);},"folder context cannot bypass account branch scope");
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.OwnDepartment);
            navigation=await service.List("alice","NAV",null,false,1,25,null,null,default);
            check("Documents tree: own-department scope hides other department metadata",navigation.Branches.Single().Departments.Count==1&&navigation.Branches.Single().Departments.Single().Id==10&&navigation.NavigationTotal==1);
            await Reject<KeyNotFoundException>(async()=>{await service.List("alice",null,null,false,1,25,1,20,default);},"department query cannot bypass account scope");
            store.States["alice"]=State("alice",42,1,10,DataScopeV2.All);
            var navRow=await db.CompanyDocuments.SingleAsync(d=>d.Id==branchTwoDocument);navRow.RowVersion=[9];await db.SaveChangesAsync();
            await service.Archive("alice",branchTwoDocument,"CQ==",true,default);
            var archivePage=await service.List("alice","NAV",null,true,1,100,2,null,default);
            check("Documents tree: archive, search and department filters use consistent counts",archivePage.Rows.Count==1&&archivePage.NavigationTotal==1&&archivePage.Branches.Single(b=>b.Id==2).Count==1);
        }
        finally {Directory.Delete(root,true);}
    }
    private static IFormFile Upload(string name,string contents)
    {var bytes=Encoding.UTF8.GetBytes(contents);return new FormFile(new MemoryStream(bytes),0,bytes.Length,"File",name){Headers=new HeaderDictionary()};}
    private static AuthorizationStateV2 State(string user,int employee,int branch,int department,DataScopeV2 scope) => new(
        new(user,true,null,1,true,false,employee,true,branch,department),new(scope,employee,branch,department,new HashSet<int>()),
        PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,true,p.Dependencies)),
        PermissionCatalogV2.All.Where(p=>p.Code.StartsWith("Documents.")).Select(p=>p.Code).ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1);
    private sealed class MemoryStore:IAuthorizationStoreV2
    {
        public Dictionary<string,AuthorizationStateV2> States {get;}=[];
        public Task<AuthorizationStateV2?> LoadAsync(string userId,CancellationToken ct=default)=>Task.FromResult(States.GetValueOrDefault(userId));
    }
    private sealed class Environment:IWebHostEnvironment
    {
        public string ApplicationName {get;set;}="DocumentsRamTests";
        public string EnvironmentName {get;set;}="Development";
        public string WebRootPath {get;set;}="";public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();
        public string ContentRootPath {get;set;}="";public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }
}
