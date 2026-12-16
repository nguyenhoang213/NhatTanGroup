using Microsoft.Extensions.Configuration;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Tests.Payroll;

internal static class PayrollPdfChecks
{
    public static void Run()
    {
        var batch=new PayrollBatch{Id=1,BranchId=1,Month=new(2026,11,1),OfficialVersion=1,Branch=new Branch{BranchName="HN Nhật Tân — Văn phòng"}};
        var version=new PayrollBatchVersion{Id=1,BatchId=1,Batch=batch,Number=1,Status=PayrollBatchStatus.Closed};
        var result=new PayrollEmployeeResult{Id=1,BatchVersion=version,EmployeeId=1,EmployeeCode="TEST-A",EmployeeName="Nhân viên A - Kiểm thử tiếng Việt",DepartmentName="Hành chính nhân sự",PositionName="Chuyên viên",TotalIncome=11_115_385,TotalDeductions=630_000,Net=10_485_385,
            Values=[new(){Code="LUONG_THANG",Value=10_000_000},new(){Code="CONG_YEU_CAU",Value=26},new(){Code="CONG_HUONG_LUONG",Value=25},new(){Code="CONG_THIEU",Value=1},new(){Code="CONG_VUOT",Value=0},
                new(){Code="LUONG_THEO_CONG",Name="Lương theo công",Value=9_615_385,Group=PayrollValueGroup.Income,ShowOnPayslip=true},new(){Code="PHU_CAP",Name="Phụ cấp trách nhiệm",Value=500_000,Group=PayrollValueGroup.Income,ShowOnPayslip=true},new(){Code="THUONG",Name="Thưởng",Value=1_000_000,Group=PayrollValueGroup.Income,ShowOnPayslip=true},new(){Code="KHAU_TRU",Name="Khấu trừ đã xác nhận",Value=630_000,Group=PayrollValueGroup.Deduction}]};
        var detail=new PayrollPayslipDetail(new(){Id=1,Result=result,ReleasedAt=DateTimeOffset.UtcNow,ReleasedBy="test"},0,[]);
        var configuration=new ConfigurationBuilder();
        if(OperatingSystem.IsLinux())configuration.AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Payroll:PdfFontPath"]="/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            ["Payroll:PdfBoldFontPath"]="/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
        });
        var renderer=new PayrollPayslipPdf(configuration.Build());
        var bytes=renderer.Create(detail);if(!bytes.AsSpan().StartsWith("%PDF-"u8))throw new Exception("Payslip PDF header invalid");
        Directory.CreateDirectory("artifacts/payroll-pdf");File.WriteAllBytes("artifacts/payroll-pdf/payslip-sample.pdf",bytes);
        using(var document=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(bytes),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
            if(document.PageCount!=1)throw new Exception("Standard payslip should fit on one page");
        for(var i=0;i<75;i++)result.Values.Add(new(){Code="EXTRA_"+i,Name="Khoản thu nhập bổ sung có tên dài để kiểm tra xuống dòng và giữ nguyên tiếng Việt - mục "+i,Value=0,Group=PayrollValueGroup.Income,ShowOnPayslip=true});
        var longPdf=renderer.Create(detail);File.WriteAllBytes("artifacts/payroll-pdf/payslip-multipage.pdf",longPdf);
        using(var document=PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(longPdf),PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import))
            if(document.PageCount<3)throw new Exception("Long payslip did not paginate");
        Console.WriteLine("PDF generation checks passed: Vietnamese standard and multi-page payslips created using RAM fixtures only.");
    }
}
