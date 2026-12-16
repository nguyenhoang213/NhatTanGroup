using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed partial class PayrollBatchService
{
    private sealed record ManualChange(int EmployeeId,string Code,decimal Value,string? Note);
    private sealed record ManualImport(string User,PayrollBatchCommand Command,ManualChange[] Changes);
    private ITimeLimitedDataProtector ManualImportProtector=>(protection??throw new InvalidOperationException("Thiếu DataProtection.")).CreateProtector("QuanLyNhanSu.Payroll.ManualImport.v1").ToTimeLimitedDataProtector();
    public async Task<byte[]> ExportBatch(string user,int branch,DateOnly month,CancellationToken ct)
    {
        await Require(user,"Export",branch,ct);
        var group=(await Page(user,month,branch,ct)).Branches.Single();if(group.Batch is null||group.Version is null)throw new PayrollFormulaException("Chưa khởi tạo bảng lương.");
        var ids=group.Results.Where(r=>r.TemplateVersionId!=null).Select(r=>r.TemplateVersionId!.Value).Distinct().ToArray();
        var columns=await db.PayrollTemplateComponents.AsNoTracking().Where(c=>ids.Contains(c.TemplateVersionId)&&c.Source==PayrollValueSource.Manual).ToArrayAsync(ct);
        var manualCodes=columns.Select(c=>c.Code).Distinct().Order().ToArray();
        var inputs=await db.PayrollManualInputs.AsNoTracking().Where(m=>m.BatchVersionId==group.Version.Id).ToArrayAsync(ct);
        using var workbook=new XLWorkbook();var sheet=workbook.AddWorksheet("NhapThuCong");sheet.Cell(1,1).Value="EmployeeCode";sheet.Cell(1,2).Value="EmployeeName";
        for(var c=0;c<manualCodes.Length;c++){sheet.Cell(1,c*2+3).Value="VALUE:"+manualCodes[c];sheet.Cell(1,c*2+4).Value="NOTE:"+manualCodes[c];}
        var rowNumber=2;
        foreach(var row in group.Results)
        {
            sheet.Cell(rowNumber,1).Value=row.EmployeeCode;sheet.Cell(rowNumber,2).Value=row.EmployeeName;
            for(var c=0;c<manualCodes.Length;c++)
            {
                var value=inputs.SingleOrDefault(m=>m.EmployeeId==row.EmployeeId&&m.Code==manualCodes[c]);if(value is not null){sheet.Cell(rowNumber,c*2+3).Value=value.Value.ToString(CultureInfo.InvariantCulture);sheet.Cell(rowNumber,c*2+4).Value=value.Note??"";}
            }
            rowNumber++;
        }
        sheet.Row(1).Style.Font.Bold=true;sheet.Columns().Width=22;sheet.SheetView.FreezeRows(1);
        var summary=workbook.AddWorksheet("BangLuong");string[] headers=["Mã NV","Họ tên","Thu nhập","Khấu trừ","Thực lĩnh","Lỗi"];
        for(var c=0;c<headers.Length;c++)summary.Cell(1,c+1).Value=headers[c];rowNumber=2;
        foreach(var row in group.Results){summary.Cell(rowNumber,1).Value=row.EmployeeCode;summary.Cell(rowNumber,2).Value=row.EmployeeName;if(row.Error is null){summary.Cell(rowNumber,3).Value=row.TotalIncome.ToString(CultureInfo.InvariantCulture);summary.Cell(rowNumber,4).Value=row.TotalDeductions.ToString(CultureInfo.InvariantCulture);summary.Cell(rowNumber,5).Value=row.Net.ToString(CultureInfo.InvariantCulture);}summary.Cell(rowNumber,6).Value=row.Error??"";rowNumber++;}
        summary.Columns().Width=24;summary.Row(1).Style.Font.Bold=true;
        var metadata=workbook.AddWorksheet("KyLuong");metadata.Cell(1,1).Value=branch.ToString();metadata.Cell(1,2).Value=month.ToString("yyyy-MM-dd");metadata.Cell(1,3).Value=Convert.ToBase64String(group.Batch.RowVersion);metadata.Cell(1,4).Value=group.Version.Id.ToString(CultureInfo.InvariantCulture);
        var guide=workbook.AddWorksheet("HuongDan");guide.Cell(1,1).Value="Chỉ nhập sheet NhapThuCong. Đối chiếu mã nhân viên, không dùng tên. VALUE:CODE là giá trị thủ công, NOTE:CODE là ghi chú. Các ô trống không đổi dữ liệu cũ và không tự thành 0.";guide.Cell(2,1).Value="Không nhập vào thành phần tự tính/không áp dụng. Khấu trừ dương cần ghi căn cứ. Sheet BangLuong chỉ để đối chiếu, không dùng làm dữ liệu ghi ngược.";guide.Cell(3,1).Value="File gắn phiên bản/RowVersion khi xuất. Nếu bảng lương thay đổi, xuất lại file và đối chiếu trước khi nhập. Xem trước rồi xác nhận trong ứng dụng mới lưu.";guide.Column(1).Width=140;
        using var stream=new MemoryStream();workbook.SaveAs(stream);Audit(user,group.Batch,"Export",null,new{group.Version.Number,Rows=group.Results.Count});await db.SaveChangesAsync(ct);return stream.ToArray();
    }
    public async Task<object> PreviewBatchImport(string user,IFormFile file,int expectedBranch,CancellationToken ct)
    {
        if(await Scope(user,"Import",ct) is null)throw new UnauthorizedAccessException();
        if(file is null||file.Length is <1 or >5*1024*1024||!Path.GetExtension(file.FileName).Equals(".xlsx",StringComparison.OrdinalIgnoreCase))throw new PayrollFormulaException("Chọn file .xlsx không quá 5 MB.");
        using var stream=new MemoryStream();await file.CopyToAsync(stream,ct);var bytes=stream.ToArray();
        try
        {
            using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read))if(zip.Entries.Count>2000||zip.Entries.Sum(e=>e.Length)>40*1024*1024)throw new PayrollFormulaException("File vượt giới hạn giải nén.");
            using var workbook=new XLWorkbook(new MemoryStream(bytes));
            if(!workbook.TryGetWorksheet("NhapThuCong",out var sheet)||!workbook.TryGetWorksheet("KyLuong",out var metadata))throw new PayrollFormulaException("File thiếu sheet NhapThuCong/KyLuong; dùng file xuất từ bảng lương.");
            if(metadata.Row(1).CellsUsed().Any(c=>c.HasFormula)||sheet.Row(1).CellsUsed().Any(c=>c.HasFormula))throw new PayrollFormulaException("Tiêu đề và thông tin kỳ không được chứa công thức Excel.");
            if(!int.TryParse(metadata.Cell(1,1).GetString(),out var branch)||!DateOnly.TryParseExact(metadata.Cell(1,2).GetString(),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var month)||!long.TryParse(metadata.Cell(1,4).GetString(),out var expectedVersion))throw new PayrollFormulaException("Thông tin kỳ lương không hợp lệ.");
            if(month.Day!=1||branch!=expectedBranch)throw new PayrollFormulaException("Kỳ hoặc chi nhánh trong file không khớp bảng lương đang nhập.");await Require(user,"Import",branch,ct);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var command=new PayrollBatchCommand{BranchId=branch,Year=month.Year,Month=month.Month,RowVersion=metadata.Cell(1,3).GetString()};
            var(batch,version)=await Current(command,ct);Editable(version);if(version.Id!=expectedVersion)throw new PayrollFormulaException("File thuộc phiên bản lương khác.");
            var lastRow=sheet.LastRowUsed()?.RowNumber()??0;var lastCol=sheet.LastColumnUsed()?.ColumnNumber()??0;if(lastRow<2||lastRow>2001||lastCol>514)throw new PayrollFormulaException("File cần từ 1 đến 2.000 nhân viên và tối đa 256 thành phần.");
            var headers=Enumerable.Range(1,lastCol).Select(c=>sheet.Cell(1,c).GetString().Trim()).ToArray();
            if(headers.Length<2||headers[0]!="EmployeeCode"||headers[1]!="EmployeeName"||headers.Distinct().Count()!=headers.Length||headers.Skip(2).Any(h=>!h.StartsWith("VALUE:",StringComparison.Ordinal)&&!h.StartsWith("NOTE:",StringComparison.Ordinal)))throw new PayrollFormulaException("Cấu trúc cột không đúng file mẫu.");
            var results=await db.PayrollEmployeeResults.AsNoTracking().Where(r=>r.BatchVersionId==version.Id).ToArrayAsync(ct);var templateIds=results.Where(r=>r.TemplateVersionId!=null).Select(r=>r.TemplateVersionId!.Value).ToArray();
            var components=await db.PayrollTemplateComponents.AsNoTracking().Where(c=>templateIds.Contains(c.TemplateVersionId)).ToArrayAsync(ct);
            var changes=new List<ManualChange>();var preview=new List<object>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var anyError=false;
            for(var r=2;r<=lastRow;r++)
            {
                var errors=new List<string>();var codeCell=sheet.Cell(r,1);var code=codeCell.HasFormula?"":codeCell.GetString().Trim();if(codeCell.HasFormula)errors.Add("Mã nhân viên không được dùng công thức.");var employees=results.Where(e=>e.EmployeeCode.Equals(code,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(!seen.Add(code))errors.Add("Mã nhân viên trùng dòng.");if(employees.Length!=1)errors.Add("Mã nhân viên không thuộc duy nhất một dòng trong phiên bản lương.");
                var employee=employees.Length==1?employees[0]:null;var rowChanges=new List<ManualChange>();
                for(var c=2;c<headers.Length;c++)
                {
                    if(!headers[c].StartsWith("VALUE:",StringComparison.Ordinal))continue;var cell=sheet.Cell(r,c+1);if(cell.HasFormula){errors.Add(headers[c]+": không dùng công thức Excel.");continue;}var text=cell.GetString().Trim();if(text.Length==0)continue;
                    var variable=headers[c][6..];var component=components.SingleOrDefault(p=>p.TemplateVersionId==employee?.TemplateVersionId&&p.Code==variable);
                    if(component is null||component.Source!=PayrollValueSource.Manual){errors.Add(variable+": không phải thành phần thủ công áp dụng.");continue;}
                    if(cell.HasFormula||!decimal.TryParse(text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount)||amount<0||amount>PayrollFormulaEngine.MaxValue||decimal.Round(amount,10)!=amount){errors.Add(variable+": số không âm, tối đa 10 chữ số thập phân, không dùng công thức Excel.");continue;}
                    var noteColumn=Array.IndexOf(headers,"NOTE:"+variable);if(noteColumn>=0&&sheet.Cell(r,noteColumn+1).HasFormula){errors.Add(variable+": ghi chú không dùng công thức Excel.");continue;}var note=noteColumn>=0?sheet.Cell(r,noteColumn+1).GetString().Trim():null;
                    if(note?.Length>500||component.Group==PayrollValueGroup.Deduction&&amount>0&&string.IsNullOrWhiteSpace(note)){errors.Add(variable+": cần ghi chú/căn cứ khấu trừ, tối đa 500 ký tự.");continue;}
                    await Require(user,component.Group==PayrollValueGroup.Deduction?"ManualDeduction":"ManualIncome",branch,ct);
                    rowChanges.Add(new(employee!.EmployeeId,variable,amount,string.IsNullOrEmpty(note)?null:note));
                }
                anyError|=errors.Count>0;if(errors.Count==0)changes.AddRange(rowChanges);preview.Add(new{row=r,employeeCode=code,changes=rowChanges.Select(p=>new{p.Code,value=p.Value.ToString(CultureInfo.InvariantCulture),p.Note}),errors});
            }
            if(changes.Count is 0 or >5000)anyError=true;
            var token=anyError?null:ManualImportProtector.Protect(JsonSerializer.Serialize(new ManualImport(user,command,changes.ToArray())),TimeSpan.FromMinutes(15));
            await tx.CommitAsync(ct);return new{rows=preview,valid=!anyError,token,count=changes.Count,message=changes.Count==0?"Không có ô thủ công để nhập.":changes.Count>5000?"Mỗi lần nhập tối đa 5.000 ô; chia nhỏ file.":null};
        }
        catch(PayrollFormulaException){throw;}
        catch(Exception e)when(e is InvalidDataException or ArgumentException or FormatException or JsonException||e.GetType().Namespace?.StartsWith("ClosedXML",StringComparison.Ordinal)==true||e.GetType().Namespace?.StartsWith("DocumentFormat.OpenXml",StringComparison.Ordinal)==true){throw new PayrollFormulaException("Không đọc được file Excel hợp lệ.");}
    }
    public async Task ConfirmBatchImport(string user,string token,CancellationToken ct)
    {
        ManualImport payload;
        try{payload=JsonSerializer.Deserialize<ManualImport>(ManualImportProtector.Unprotect(token,out _))??throw new System.Security.Cryptography.CryptographicException();}
        catch(Exception e)when(e is System.Security.Cryptography.CryptographicException or JsonException){throw new PayrollFormulaException("Kết quả xem trước hết hạn hoặc không hợp lệ. Tải file lên lại.");}
        if(payload.User!=user)throw new UnauthorizedAccessException();await Require(user,"Import",payload.Command.BranchId,ct);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var(batch,version)=await Current(payload.Command,ct);Editable(version);
        var ids=payload.Changes.Select(c=>c.EmployeeId).Distinct().ToArray();var rows=await db.PayrollEmployeeResults.Where(r=>r.BatchVersionId==version.Id&&ids.Contains(r.EmployeeId)).ToArrayAsync(ct);
        if(rows.Length!=ids.Length)throw new PayrollFormulaException("Danh sách nhân viên đã thay đổi.");var templateIds=rows.Select(r=>r.TemplateVersionId).ToArray();var components=await db.PayrollTemplateComponents.AsNoTracking().Where(c=>templateIds.Contains(c.TemplateVersionId)).ToArrayAsync(ct);
        var inputs=await db.PayrollManualInputs.Where(m=>m.BatchVersionId==version.Id&&ids.Contains(m.EmployeeId)).ToListAsync(ct);
        foreach(var change in payload.Changes)
        {
            var row=rows.Single(r=>r.EmployeeId==change.EmployeeId);var component=components.SingleOrDefault(c=>c.TemplateVersionId==row.TemplateVersionId&&c.Code==change.Code&&c.Source==PayrollValueSource.Manual)??throw new PayrollFormulaException("Thành phần áp dụng đã thay đổi.");
            await Require(user,component.Group==PayrollValueGroup.Deduction?"ManualDeduction":"ManualIncome",batch.BranchId,ct);
            var input=inputs.SingleOrDefault(m=>m.EmployeeId==change.EmployeeId&&m.Code==change.Code);var before=input is null?null:new{input.Value,input.Note};
            if(input is null){input=new(){BatchVersionId=version.Id,EmployeeId=change.EmployeeId,Code=change.Code};db.PayrollManualInputs.Add(input);inputs.Add(input);}input.Value=change.Value;input.Note=change.Note;input.UpdatedBy=user;input.UpdatedAt=Now;
            Audit(user,batch,"ImportManual",before,new{employeeId=change.EmployeeId,change.Code,change.Value,change.Note});
        }
        await db.SaveChangesAsync(ct);
        try{await CalculateCore(user,batch,version,ids,ct);}catch(PayrollFormulaException e){version.CalculatedAt=null;foreach(var row in rows)row.Error=e.Message;batch.UpdatedAt=Now;}
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
