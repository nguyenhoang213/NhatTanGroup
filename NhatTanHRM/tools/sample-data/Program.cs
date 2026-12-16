using System.ComponentModel.DataAnnotations;
using System.Data;
using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

// One explicit, user-requested data operation. Never referenced by application startup.
const string Migration = "20261213003148_AddCompanyDocuments";
const string Batch = "TEST-20261213";
if (!OperatingSystem.IsWindows()) throw new InvalidOperationException("This tool targets the existing Windows HRM_DB, not the WSL fixture.");
if (args.Length != 1 || args[0] is not ("--inspect" or "--apply" or "--verify")) throw new ArgumentException("Use --inspect, --apply or --verify.");
var connection = new SqlConnectionStringBuilder { DataSource="localhost", InitialCatalog="HRM_DB", IntegratedSecurity=true,
    Encrypt=true, TrustServerCertificate=true, ApplicationName="NhatTanHRM UserRequested SampleData", ConnectTimeout=15 };
var http = new HttpContextAccessor { HttpContext=new DefaultHttpContext() };
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options,http);
await db.Database.OpenConnectionAsync();
await using (var platform = db.Database.GetDbConnection().CreateCommand())
{
    platform.CommandText="SELECT host_platform FROM sys.dm_os_host_info";
    if((string?)await platform.ExecuteScalarAsync()!="Windows")throw new InvalidOperationException("Refusing a non-Windows SQL endpoint.");
}
var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
var actorId = await db.AuthV2SuperAdmin.AsNoTracking().Where(s=>s.Slot==1).Select(s=>s.UserId).SingleAsync();
var actor = await db.Users.AsNoTracking().Where(u=>u.Id==actorId&&u.isActive).Select(u=>new{u.Id,u.EmployeeID}).SingleAsync();
var owner = await db.Users.AsNoTracking().Where(u=>u.isActive&&u.EmployeeID!=null&&u.Employee!.isActive&&
        (u.LockoutEnd==null||u.LockoutEnd<=DateTimeOffset.UtcNow))
    .OrderByDescending(u=>u.Id==actorId).ThenBy(u=>u.EmployeeID)
    .Select(u=>new{UserId=u.Id,EmployeeId=u.EmployeeID!.Value,u.Employee!.BranchID,u.Employee.DepartmentID}).FirstOrDefaultAsync();
var branches = await db.Branches.AsNoTracking().Where(b=>b.isActive).InDisplayOrder().Select(b=>b.BranchId).ToArrayAsync();
var departments = await db.Departments.AsNoTracking().Select(d=>new{d.DepartmentId,d.DepartmentCode,d.DepartmentName}).ToArrayAsync();
var beforeEmployees=await db.Employees.CountAsync();var beforeBranches=await db.Branches.CountAsync();
var storageRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NhatTanHRM","DevelopmentData","Documents");
if(args[0]=="--inspect")
{
    Console.WriteLine(JsonSerializer.Serialize(new{Database="HRM_DB",Platform="Windows",PendingMigrations=pending,
        Employees=beforeEmployees,Branches=beforeBranches,ActiveBranchIds=branches,Departments=departments,
        SampleTaskOwnerEmployeeId=owner?.EmployeeId,SuperAdminHasEmployee=actor.EmployeeID.HasValue,DocumentsStorage=storageRoot},new JsonSerializerOptions{WriteIndented=true}));
    return;
}
if(args[0]=="--verify")
{
    if(pending.Length!=0)throw new InvalidOperationException("Pending migrations remain.");
    var fileStorage=new CompanyDocumentStorage(new StorageEnvironment{ContentRootPath=Directory.GetCurrentDirectory(),WebRootPath=Path.Combine(Directory.GetCurrentDirectory(),"src", "NhatTanHRM.Web","wwwroot")},
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Documents:StoragePath"]=storageRoot}).Build(),NullLogger<CompanyDocumentStorage>.Instance);
    var service=new CompanyDocumentService(db,new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db)),fileStorage);
    var active=await service.List(actorId,Batch,null,false,1,100,default);
    var archived=await service.List(actorId,Batch,null,true,1,100,default);
    var files=await db.CompanyDocumentVersions.AsNoTracking().Where(v=>v.Document.DocumentCode!=null&&v.Document.DocumentCode.StartsWith(Batch))
        .Select(v=>new{v.Id,v.DocumentId,v.Number,v.FileName,v.Length}).ToArrayAsync();
    foreach(var file in files)
    {
        var download=await service.Download(actorId,file.Id,default);
        using var stream=download.Stream;if(stream.Length!=file.Length)throw new InvalidOperationException("Document length mismatch.");
    }
    var sampleTasks=await db.WorkTasks.AsNoTracking().Where(t=>t.Code.StartsWith(Batch)).ToArrayAsync();
    var sampleContracts=await db.EmployeeContracts.AsNoTracking().Where(c=>c.ContractCode.StartsWith(Batch)).ToArrayAsync();
    var sampleNews=await db.NewsArticles.AsNoTracking().Where(n=>n.Title.StartsWith("[TEST 20261213]")).ToArrayAsync();
    if(beforeEmployees!=135||beforeBranches!=16||active.Rows.Count!=5||archived.Rows.Count!=1||files.Length!=8||sampleTasks.Length!=4||
        sampleTasks.Any(t=>t.Status!=WorkTaskStatus.OnHold||t.StartAt!=null||t.DueAt!=null||t.AssignmentNoticeDueAtUtc!=null)||
        sampleContracts.Length!=3||sampleContracts.Any(c=>c.Status!=ContractStatus.Draft)||sampleNews.Length!=3||sampleNews.Any(n=>n.Status!=NewsArticleStatus.Draft))
        throw new InvalidOperationException("Sample data verification failed.");
    var result=new{Batch,Employees=beforeEmployees,Branches=beforeBranches,PendingMigrations=pending,ActiveDocuments=active.Rows.Count,ArchivedDocuments=archived.Rows.Count,
        Files=files,TasksOnHold=sampleTasks.Length,DraftContracts=sampleContracts.Length,DraftNews=sampleNews.Length,DocumentSqlAndStorageVerified=true};
    var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Directory.CreateDirectory("artifacts/sample-data");
    await File.WriteAllTextAsync("artifacts/sample-data/verified-20261213.json",json);Console.WriteLine(json);return;
}
if(branches.Length==0)throw new InvalidOperationException("No existing active branch is available.");
if(pending.Any(m=>m!=Migration))throw new InvalidOperationException("Unexpected pending migration; no data written.");
if(pending.Contains(Migration))
{
    // Required for samples of the newly requested document feature; not a VPS deployment.
    await db.GetService<IMigrator>().MigrateAsync(Migration);
    Console.WriteLine("Applied document-feature migration to existing HRM_DB; no database created.");
}
http.HttpContext!.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,actorId),new Claim(ClaimTypes.Name,"User-requested sample data")],"ExplicitSampleData"));
var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Documents:StoragePath"]=storageRoot}).Build();
var storage=new CompanyDocumentStorage(new StorageEnvironment{ContentRootPath=Directory.GetCurrentDirectory(),WebRootPath=Path.Combine(Directory.GetCurrentDirectory(),"src", "NhatTanHRM.Web","wwwroot")},configuration,NullLogger<CompanyDocumentStorage>.Instance);
var created=new List<(object Entity,string Label)>();var written=new List<string>();var committing=false;
var now=DateTimeOffset.UtcNow;var today=DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);
await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
try
{
    await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'NhatTanHRM.UserRequested.TestData.20261213',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @r<0 THROW 51030,'Sample data run is already active',1;");
    void Add<T>(T entity,string label) where T:class {Validator.ValidateObject(entity,new ValidationContext(entity),true);db.Add(entity);created.Add((entity,label));}
    var departmentIds=new List<int>();
    foreach(var (code,name) in new[]{("HCNS","HCNS"),("TCKT","Tài chính kế toán"),("KD","Kinh doanh")})
    {
        var existing=await db.Departments.SingleOrDefaultAsync(d=>d.DepartmentName==name);
        if(existing!=null){departmentIds.Add(existing.DepartmentId);continue;}
        var chosen=await db.Departments.AnyAsync(d=>d.DepartmentCode==code)?"T13-"+code:code;
        var row=new Department{DepartmentCode=chosen,DepartmentName=name,Description="Phòng ban được tạo theo yêu cầu người dùng ngày 13/12/2026.",isActive=true};
        Add(row,name);await db.SaveChangesAsync();departmentIds.Add(row.DepartmentId);
    }
    var contractTypes=new List<ContractType>();
    for(var i=0;i<3;i++)
    {
        var code=$"TEST261213-CT{i+1}";
        var type=await db.ContractTypes.SingleOrDefaultAsync(t=>t.ContractTypeCode==code);
        if(type==null)
        {
            type=new(){ContractTypeCode=code,ContractTypeName="[TEST] "+new[]{"Hợp đồng mẫu 12 tháng","Hợp đồng mẫu 24 tháng","Thỏa thuận thử việc mẫu"}[i],Description=Batch+" · Danh mục giả để kiểm tra biểu mẫu, không áp dụng thực tế.",isActive=true};
            Add(type,type.ContractTypeName);await db.SaveChangesAsync();
        }
        contractTypes.Add(type);
    }
    for(var i=0;i<4;i++)
    {
        var code=$"TEST261213-UV{i+1:00}";
        if(await db.CandidateApplicants.AnyAsync(c=>c.CandidateCode==code))continue;
        var position=new[]{"Chuyên viên HCNS","Nhân viên kế toán","Nhân viên kinh doanh","Trợ lý hành chính"}[i];
        var candidate=new CandidateApplicant{CandidateCode=code,FullName=$"[TEST] Ứng viên mô phỏng {i+1:00}",
            Email=$"sample-{i+1}@example.invalid",AppliedPosition=position,Source="Dữ liệu test theo yêu cầu",AppliedOn=today.AddDays(-i),
            Status=new[]{CandidateStatus.New,CandidateStatus.Screening,CandidateStatus.Interview,CandidateStatus.Offered}[i],
            Notes=Batch+" · Hồ sơ giả, không phải ứng viên thật. Không tạo nhân viên hoặc tài khoản.",CreatedAt=now,UpdatedAt=now,
            Branches=[new(){BranchId=branches[i%branches.Length]}],Educations=[new(){SchoolName="[TEST] Trường mô phỏng",EducationLevel="Đại học",Major=position,Degree="[TEST] Bằng mô phỏng",StartDate=new(2018,9,1),EndDate=new(2022,6,30)}]};
        Add(candidate,candidate.FullName);
    }
    if(owner!=null)
    {
        for(var i=0;i<3;i++)
        {
            var code=$"{Batch}-HD-{i+1:00}";
            if(await db.EmployeeContracts.AnyAsync(c=>c.ContractCode==code))continue;
            Add(new EmployeeContract{ContractCode=code,EmployeeID=owner.EmployeeId,ContractTypeID=contractTypes[i].ContractTypeID,
                StartDate=today.AddYears(1).ToDateTime(TimeOnly.MinValue),EndDate=today.AddYears(2).AddDays(-1).ToDateTime(TimeOnly.MinValue),
                BasicSalary=8_000_000+i*1_000_000,Status=ContractStatus.Draft,Note=Batch+" · Hợp đồng NHÁP giả để test. Không có hiệu lực, không dùng tính lương.",CreatedAt=now.UtcDateTime},code);
        }
        for(var i=0;i<4;i++)
        {
            var code=$"{Batch}-CV-{i+1:00}";
            if(await db.WorkTasks.AnyAsync(t=>t.Code==code))continue;
            var task=new WorkTask{Code=code,Title="[TEST] "+new[]{"Rà soát biểu mẫu HCNS","Đối chiếu bảng dự toán mô phỏng","Chuẩn bị tài liệu kinh doanh","Kiểm tra tìm kiếm và bộ lọc công việc"}[i],
                Description=Batch+" · Công việc cá nhân giả để thử giao diện. Đang tạm dừng, không có lịch tự chạy hoặc thông báo.",
                CreatedByEmployeeId=owner.EmployeeId,AssignedToEmployeeId=owner.EmployeeId,BranchId=owner.BranchID,DepartmentId=owner.DepartmentID,
                Status=WorkTaskStatus.OnHold,Priority=(WorkTaskPriority)i,Visibility=WorkTaskVisibility.Private,Progress=0,
                AcceptanceState=WorkAcceptanceState.NotRequired,CreatedAtUtc=now.UtcDateTime,UpdatedAtUtc=now.UtcDateTime,
                Checklists=[new(){Content="[TEST] Kiểm tra phần thông tin",SortOrder=0},new(){Content="[TEST] Thử cập nhật trạng thái sau khi đối chiếu",SortOrder=1}]};
            Add(task,task.Title);
        }
    }
    for(var i=0;i<3;i++)
    {
        var title="[TEST 20261213] "+new[]{"Thông báo HCNS mô phỏng","Hướng dẫn lưu trữ biểu mẫu kế toán","Tài liệu giới thiệu kinh doanh"}[i];
        if(await db.NewsArticles.AnyAsync(n=>n.Title==title))continue;
        Add(new NewsArticle{Title=title,Summary="Bản nháp giả để kiểm tra chức năng soạn và tìm bản tin.",
            Body=Batch+"\nDỮ LIỆU MÔ PHỎNG – KHÔNG DÙNG THỰC TẾ.\nBản tin chưa công khai và không gửi thông báo. Có thể sửa nội dung để kiểm tra luồng soạn thảo.",
            Status=NewsArticleStatus.Draft,AllEmployees=true,CreatedBy=actorId,CreatedAt=now,UpdatedAt=now},title);
    }
    await db.SaveChangesAsync();
    for(var i=0;i<3;i++)
    {
        var folderName="[TEST 20261213] "+new[]{"HCNS – Văn bản mẫu","Tài chính kế toán – Biểu mẫu","Kinh doanh – Tài liệu"}[i];
        var folder=await db.CompanyDocumentFolders.SingleOrDefaultAsync(f=>f.Name==folderName);
        if(folder==null)
        {
            folder=new(){Name=folderName,Description=Batch+" · Thư mục tài liệu giả; có thể tìm theo TEST.",BranchId=branches[0],DepartmentId=departmentIds[i],
                OwnerEmployeeId=owner?.EmployeeId,CreatedByUserId=actorId,CreatedAt=now,UpdatedAt=now};
            Add(folder,folderName);await db.SaveChangesAsync();
        }
        for(var j=0;j<2;j++)
        {
            var number=i*2+j;var code=$"{Batch}-TL-{number+1:00}";
            if(await db.CompanyDocuments.AnyAsync(d=>d.DocumentCode==code))continue;
            var title="[TEST] "+new[]{"Quy trình lưu hồ sơ nhân sự","Biểu mẫu tiếp nhận hồ sơ","Dự toán chi phí mô phỏng","Bảng theo dõi thu chi mẫu","Đề xuất kinh doanh mẫu","Báo cáo doanh số giả"}[number];
            var extension=new[]{".txt",".docx",".xlsx",".csv",".docx",".xlsx"}[number];
            var document=new CompanyDocument{FolderId=folder.Id,Title=title,DocumentCode=code,IssuedOn=today,
                Description=Batch+" · Nội dung và số liệu hoàn toàn giả để thử lưu/tải tệp, tìm kiếm, phiên bản và lưu trữ.",
                CreatedByUserId=actorId,CreatedAt=now,UpdatedAt=now,IsArchived=number==5};
            var versions=number is 0 or 2?2:1;
            for(var version=1;version<=versions;version++)
            {
                var content=SampleFile(extension,title,version);
                using var input=new MemoryStream(content);
                var file=new FormFile(input,0,content.Length,"File",$"TEST-tai-lieu-{number+1:00}-v{version}{extension}");
                var saved=await storage.Save(file,default);written.Add(saved.StoredName);
                document.Versions.Add(new(){Number=version,FileName=saved.FileName,StoredName=saved.StoredName,ContentType=saved.ContentType,Length=saved.Length,
                    Note=$"{Batch} · Phiên bản mẫu {version}",UploadedByUserId=actorId,UploadedAt=now.AddMinutes(version-versions)});
            }
            Add(document,title);
        }
    }
    await db.SaveChangesAsync();
    foreach(var task in created.Select(x=>x.Entity).OfType<WorkTask>())
        db.WorkTaskHistories.Add(new(){WorkTaskId=task.Id,ActorEmployeeId=task.CreatedByEmployeeId,Action="CreatedSample",Note=Batch+" · Dữ liệu giả được tạo theo yêu cầu; người thực hiện ghi trong AuditLogs.",CreatedAtUtc=now.UtcDateTime});
    foreach(var (entity,label) in created)
    {
        var entry=db.Entry(entity);var key=entry.Metadata.FindPrimaryKey()!.Properties.Single();
        db.AuditLogs.Add(new AuditLog{EntityName=entry.Metadata.ClrType.Name,EntityID=entry.Property(key.Name).CurrentValue!.ToString()!,UserID=actorId,
            Action="CreateTestData",Description=Batch+" · Tạo dữ liệu giả theo yêu cầu người dùng.",CreatedAt=now.UtcDateTime,
            NewValues=JsonSerializer.Serialize(new{Batch,Label=label,IsSample=true})});
    }
    if(db.ChangeTracker.Entries().Any(e=>(e.Entity is Employee or Branch)&&e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        throw new InvalidOperationException("Employee/branch modifications are forbidden.");
    await db.SaveChangesAsync();
    if(await db.Employees.CountAsync()!=beforeEmployees||await db.Branches.CountAsync()!=beforeBranches)throw new InvalidOperationException("Employee/branch count changed.");
    var report=new{Batch,Database="HRM_DB",Created=created.GroupBy(x=>x.Entity.GetType().Name).ToDictionary(g=>g.Key,g=>g.Count()),
        Departments=await db.Departments.Where(d=>departmentIds.Contains(d.DepartmentId)).Select(d=>new{d.DepartmentId,d.DepartmentCode,d.DepartmentName}).ToArrayAsync(),
        TaskOwnerEmployeeId=owner?.EmployeeId,EmployeesBefore=beforeEmployees,EmployeesAfter=await db.Employees.CountAsync(),BranchesBefore=beforeBranches,BranchesAfter=await db.Branches.CountAsync(),
        AddedDocumentFiles=written.Count,DocumentsStorage=storageRoot,Records=created.Select(x=>new{Type=x.Entity.GetType().Name,Id=db.Entry(x.Entity).Property(db.Entry(x.Entity).Metadata.FindPrimaryKey()!.Properties.Single().Name).CurrentValue,Name=x.Label}).ToArray()};
    committing=true;await transaction.CommitAsync();
    var reportJson=JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true});
    Directory.CreateDirectory("artifacts/sample-data");await File.WriteAllTextAsync("artifacts/sample-data/created-20261213.json",reportJson);
    Console.WriteLine(reportJson);
}
catch
{
    if(!committing)foreach(var name in written)storage.DeleteUncommitted(name);
    throw;
}

static byte[] SampleFile(string extension,string title,int version)
{
    var text=$"{title}\nDỮ LIỆU MÔ PHỎNG – KHÔNG DÙNG THỰC TẾ\nPhiên bản {version}\nNội dung giả để kiểm tra chức năng lưu và tải tài liệu.\n";
    if(extension==".txt")return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray();
    if(extension==".csv")return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("DỮ LIỆU TEST;Diễn giải;Số tiền mô phỏng\n1;Chi phí giả định;100000\n2;Thu giả định;200000\n")).ToArray();
    using var output=new MemoryStream();
    if(extension==".xlsx")
    {
        using var workbook=new XLWorkbook();var sheet=workbook.AddWorksheet("Dữ liệu TEST");
        sheet.Cell(1,1).Value="DỮ LIỆU MÔ PHỎNG – KHÔNG DÙNG THỰC TẾ";sheet.Range(1,1,1,3).Merge();sheet.Cell(2,1).Value=title;sheet.Cell(3,1).Value="Phiên bản";sheet.Cell(3,2).Value=version;
        sheet.Cell(5,1).Value="Hạng mục giả";sheet.Cell(5,2).Value="Số lượng";sheet.Cell(5,3).Value="Giá trị giả";
        for(var row=6;row<10;row++){sheet.Cell(row,1).Value="Hạng mục TEST "+(row-5);sheet.Cell(row,2).Value=row-5;sheet.Cell(row,3).Value=(row-5)*100000*version;}
        sheet.Columns(1,3).Width=30;workbook.SaveAs(output);return output.ToArray();
    }
    using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true))
    {
        void Entry(string name,string value){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(value);}
        Entry("[Content_Types].xml","<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
        Entry("_rels/.rels","<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        Entry("word/document.xml",new XDocument(new XElement(w+"document",new XAttribute(XNamespace.Xmlns+"w",w),new XElement(w+"body",text.Split('\n').Select(line=>new XElement(w+"p",new XElement(w+"r",new XElement(w+"t",line))))))).ToString());
    }
    return output.ToArray();
}

internal sealed class StorageEnvironment:IWebHostEnvironment
{
    public string ApplicationName{get;set;}="SourceSampleData";public string EnvironmentName{get;set;}="Development";
    public string WebRootPath{get;set;}="";public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();
    public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
}
