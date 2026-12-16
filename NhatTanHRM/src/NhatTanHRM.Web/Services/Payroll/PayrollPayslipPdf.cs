using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed class PayrollPayslipPdf(IConfiguration configuration)
{
    private static readonly object FontLock=new();
    public byte[] Create(PayrollPayslipDetail detail)
    {
        lock(FontLock)
        {
            if(GlobalFontSettings.FontResolver is null)
                GlobalFontSettings.FontResolver=new PayrollFontResolver(configuration["Payroll:PdfFontPath"],configuration["Payroll:PdfBoldFontPath"]);
        }
        using var document=new PdfDocument();document.Info.Title="Phiếu lương cá nhân";document.Info.Author="Nhật Tân Group";
        var regular=new XFont("PayrollSans",10,XFontStyleEx.Regular);var bold=new XFont("PayrollSans",10,XFontStyleEx.Bold);var title=new XFont("PayrollSans",18,XFontStyleEx.Bold);
        var vi=CultureInfo.GetCultureInfo("vi-VN");var slip=detail.Payslip;var result=slip.Result;var batch=result.BatchVersion.Batch;
        PdfPage page=null!;XGraphics graphics=null!;double y=0;
        void NewPage()
        {
            graphics?.Dispose();page=document.AddPage();page.Size=PdfSharp.PageSize.A4;graphics=XGraphics.FromPdfPage(page);y=42;
            graphics.DrawString("NHẬT TÂN GROUP",bold,XBrushes.DarkRed,new XRect(42,y,510,18),XStringFormats.TopLeft);y+=30;
            graphics.DrawString("PHIẾU LƯƠNG CÁ NHÂN",title,XBrushes.DarkRed,new XRect(42,y,510,28),XStringFormats.TopLeft);y+=40;
            graphics.DrawString($"Tháng {batch.Month:MM/yyyy}  |  Phiên bản {result.BatchVersion.Number}",regular,XBrushes.Gray,new XRect(42,y,510,18),XStringFormats.TopLeft);y+=26;
        }
        void Ensure(double height){if(y+height>page.Height.Point-52)NewPage();}
        IEnumerable<string> Wrap(string text,double width,XFont font)
        {
            var line="";foreach(var word in text.Replace('\r',' ').Replace('\n',' ').Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                var next=line.Length==0?word:line+" "+word;
                if(graphics.MeasureString(next,font).Width>width && line.Length>0){yield return line;line=word;}else line=next;
            }
            if(line.Length>0)yield return line;
        }
        void Text(string text,bool strong=false)
        {
            foreach(var line in Wrap(text,510,strong?bold:regular)){Ensure(19);graphics.DrawString(line,strong?bold:regular,XBrushes.Black,new XRect(42,y,510,18),XStringFormats.TopLeft);y+=19;}
        }
        void Amount(string label,decimal value,bool strong=false)
        {
            var lines=Wrap(label,345,strong?bold:regular).ToArray();var height=Math.Max(23,lines.Length*16+6);Ensure(height);
            if(strong)graphics.DrawRectangle(new XSolidBrush(XColor.FromArgb(254,242,242)),42,y,510,height);
            for(var i=0;i<lines.Length;i++)graphics.DrawString(lines[i],strong?bold:regular,XBrushes.Black,new XRect(48,y+4+i*16,340,17),XStringFormats.TopLeft);
            graphics.DrawString(value.ToString("#,##0.############",vi),strong?bold:regular,XBrushes.Black,new XRect(390,y+4,156,18),XStringFormats.TopRight);y+=height;
        }
        try
        {
            NewPage();Text(result.EmployeeCode+" - "+result.EmployeeName,true);Text("Chi nhánh: "+batch.Branch.BranchName);
            Text("Phòng ban: "+(result.DepartmentName??"Chưa có thông tin")+" | Chức vụ: "+(result.PositionName??"Chưa có thông tin"));
            Text("Phát hành: "+slip.ReleasedAt.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm"));
            if(slip.IsSuperseded)Text("Phiên bản lịch sử - đã có phiếu lương thay thế.",true);y+=8;
            foreach(var code in new[]{"LUONG_THANG","CONG_YEU_CAU","CONG_HUONG_LUONG","CONG_THIEU","CONG_VUOT"})
            {
                var value=result.Values.SingleOrDefault(v=>v.Code==code);if(value is null)continue;
                var name=code switch{"LUONG_THANG"=>"Tiền lương tháng","CONG_YEU_CAU"=>"Công yêu cầu","CONG_HUONG_LUONG"=>"Công hưởng lương","CONG_THIEU"=>"Công thiếu",_=>"Công vượt"};
                if(code=="LUONG_THANG")Amount(name,value.Value);else Text(name+": "+value.Value.ToString("0.##########",vi));
            }
            y+=8;Text("THU NHẬP",true);
            foreach(var value in result.Values.Where(v=>v.Group==PayrollValueGroup.Income && (v.ShowOnPayslip||v.Code=="LUONG_THEO_CONG")).OrderBy(v=>v.SortOrder).ThenBy(v=>v.Code))Amount(value.Name,value.Value);
            Amount("Tổng thu nhập",result.TotalIncome,true);y+=8;Text("KHẤU TRỪ",true);
            foreach(var value in result.Values.Where(v=>v.Group==PayrollValueGroup.Deduction).OrderBy(v=>v.SortOrder).ThenBy(v=>v.Code))Amount(value.Name,value.Value);
            Amount("Tổng khấu trừ",result.TotalDeductions,true);Amount("THỰC LĨNH",result.Net,true);y+=8;
            Amount("Đã ghi nhận thanh toán trong kỳ",detail.Paid);Text("Đơn vị tiền: đồng. Chi tiết thanh toán có thể cập nhật sau ngày phát hành.");
            graphics.Dispose();graphics=null!;
            for(var i=0;i<document.Pages.Count;i++)
            {using var footer=XGraphics.FromPdfPage(document.Pages[i]);footer.DrawString($"Thông tin lương cá nhân - Trang {i+1}/{document.Pages.Count}",regular,XBrushes.Gray,new XRect(42,document.Pages[i].Height.Point-34,510,16),XStringFormats.TopCenter);}
            using var stream=new MemoryStream();document.Save(stream,false);return stream.ToArray();
        }
        finally{graphics?.Dispose();}
    }
    private sealed class PayrollFontResolver(string? regularPath,string? boldPath):IFontResolver
    {
        public FontResolverInfo? ResolveTypeface(string familyName,bool bold,bool italic)=>familyName=="PayrollSans"?new FontResolverInfo(bold?"payroll-bold":"payroll-regular",false,italic):null;
        public byte[]? GetFont(string faceName)
        {
            var windows=Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            var path=faceName=="payroll-bold"?boldPath??Path.Combine(windows,"arialbd.ttf"):regularPath??Path.Combine(windows,"arial.ttf");
            if(!File.Exists(path))throw new PayrollFormulaException("Chưa có font PDF tiếng Việt. Cấu hình Payroll:PdfFontPath và Payroll:PdfBoldFontPath bằng font TrueType được phép sử dụng.");
            return File.ReadAllBytes(path);
        }
    }
}
