using System.IO.Compression;

namespace NhatTanHRM.Services;

public sealed record StoredCompanyDocument(string StoredName, string FileName, string ContentType, long Length);

public sealed class CompanyDocumentStorage
{
    public const long MaximumFileSize = 20 * 1024 * 1024;
    private readonly string root;
    private readonly ILogger<CompanyDocumentStorage> logger;
    private static readonly IReadOnlyDictionary<string,string> Types = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"]="application/pdf", [".docx"]="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"]="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [".pptx"]="application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".doc"]="application/msword", [".xls"]="application/vnd.ms-excel", [".ppt"]="application/vnd.ms-powerpoint",
        [".txt"]="text/plain", [".csv"]="text/csv", [".png"]="image/png", [".jpg"]="image/jpeg", [".jpeg"]="image/jpeg", [".zip"]="application/zip"
    };
    public CompanyDocumentStorage(IWebHostEnvironment environment, IConfiguration configuration, ILogger<CompanyDocumentStorage> logger)
    {
        this.logger=logger;
        var configured=configuration["Documents:StoragePath"];
        root=Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ? Path.Combine(environment.ContentRootPath,"PrivateUploads","Documents") :
            Path.IsPathRooted(configured) ? configured : Path.Combine(environment.ContentRootPath,configured));
        var web=Path.TrimEndingDirectorySeparator(Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath,"wwwroot")));
        var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(root.Equals(web,comparison)||root.StartsWith(web+Path.DirectorySeparatorChar,comparison))
            throw new InvalidOperationException("Kho tài liệu phải nằm ngoài wwwroot.");
    }
    public string Resolve(string storedName)
    {
        if(storedName.Length!=36 || !storedName.EndsWith(".bin",StringComparison.Ordinal) || !Guid.TryParseExact(storedName[..32],"N",out _))
            throw new RequestRuleException("Đường dẫn tài liệu không hợp lệ.");
        return Path.Combine(root,storedName);
    }
    public async Task<StoredCompanyDocument> Save(IFormFile file,CancellationToken ct)
    {
        var name=Path.GetFileName(file.FileName.Replace('\\','/')).Trim();
        if(name.Length is 0 or >255 || name.Any(char.IsControl) || file.Length is <=0 or >MaximumFileSize || !Types.TryGetValue(Path.GetExtension(name),out var mime))
            throw new RequestRuleException("Chọn tệp tối đa 20 MB: PDF, Word, Excel, PowerPoint, TXT, CSV, PNG, JPG hoặc ZIP.");
        var stored=Guid.NewGuid().ToString("N")+".bin";
        var path=Resolve(stored); Directory.CreateDirectory(root);
        try
        {
            await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            {
                await using var input=file.OpenReadStream();
                var bytes=new byte[81920]; long size=0; int read;
                while((read=await input.ReadAsync(bytes,ct))>0)
                {
                    size+=read;
                    if(size>MaximumFileSize || size>file.Length)throw new RequestRuleException("Dung lượng tệp vượt giới hạn.");
                    await output.WriteAsync(bytes.AsMemory(0,read),ct);
                }
                if(size!=file.Length)throw new RequestRuleException("Dung lượng tệp không khớp.");
            }
            ValidateContent(path,Path.GetExtension(name).ToLowerInvariant());
            return new(stored,name,mime,file.Length);
        }
        catch { DeleteUncommitted(stored); throw; }
    }
    internal static void ValidateContent(string path,string extension)
    {
        using var file=File.OpenRead(path); Span<byte> header=stackalloc byte[12];var count=file.Read(header);var bytes=header[..count];
        var valid=extension switch
        {
            ".pdf"=>bytes.StartsWith("%PDF-"u8), ".png"=>bytes.StartsWith(new byte[]{137,80,78,71,13,10,26,10}),
            ".jpg" or ".jpeg"=>bytes.StartsWith(new byte[]{255,216,255}),
            ".doc" or ".xls" or ".ppt"=>bytes.StartsWith(new byte[]{208,207,17,224,161,177,26,225}),
            ".zip" or ".docx" or ".xlsx" or ".pptx"=>bytes.StartsWith("PK"u8),
            ".txt" or ".csv"=>!bytes.Contains((byte)0), _=>false
        };
        if(!valid)throw new RequestRuleException("Nội dung tệp không khớp định dạng đã chọn.");
        if(extension is ".docx" or ".xlsx" or ".pptx" or ".zip")
        {
            file.Position=0;
            try
            {
                using var archive=new ZipArchive(file,ZipArchiveMode.Read,true);
                if(archive.Entries.Count>5000)throw new RequestRuleException("Tệp nén có quá nhiều mục.");
                if(extension!=".zip")
                {
                    var main=extension switch {".docx"=>"word/document.xml",".xlsx"=>"xl/workbook.xml",_=>"ppt/presentation.xml"};
                    if(archive.GetEntry("[Content_Types].xml")==null || archive.GetEntry(main)==null || archive.Entries.Any(e=>e.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase)))
                        throw new RequestRuleException("Tệp Office không hợp lệ hoặc chứa macro không được hỗ trợ.");
                }
            }
            catch(InvalidDataException){throw new RequestRuleException("Tệp Office/ZIP bị hỏng.");}
        }
    }
    public Stream? Open(string storedName)
    {
        try{return new FileStream(Resolve(storedName),FileMode.Open,FileAccess.Read,FileShare.Read,81920,true);}
        catch(FileNotFoundException){return null;} catch(DirectoryNotFoundException){return null;}
    }
    public void DeleteUncommitted(string storedName)
    {
        try{File.Delete(Resolve(storedName));}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){logger.LogError(error,"Chưa thể dọn tệp tài liệu chưa lưu {StoredName}",storedName);}
    }
}
