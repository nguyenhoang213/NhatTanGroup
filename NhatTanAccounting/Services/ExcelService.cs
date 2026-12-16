using ClosedXML.Excel;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Services;
public static class ExcelService
{
    public static byte[] Workbook(string sheet,IEnumerable<string> headers,IEnumerable<object?[]> rows)
    {
        using var wb=new XLWorkbook();var ws=wb.Worksheets.Add(sheet);
        int col=1;foreach(var h in headers)ws.Cell(1,col++).Value=h;
        int row=2;foreach(var values in rows){col=1;foreach(var v in values){var c=ws.Cell(row,col++);if(v is decimal d)c.Value=d;else if(v is int i)c.Value=i;else if(v is long n)c.Value=n;else c.Value=v?.ToString()??"";}row++;}
        ws.Row(1).Style.Font.Bold=true;ws.Row(1).Style.Fill.BackgroundColor=XLColor.FromHtml("#fee2e2");ws.SheetView.FreezeRows(1);ws.Columns().AdjustToContents(8,55);
        using var ms=new MemoryStream();wb.SaveAs(ms);return ms.ToArray();
    }
    public static async Task<XLWorkbook> Open(IFormFile file)
    {
        if(Path.GetExtension(file.FileName).ToLowerInvariant()!=".xlsx"||file.Length<=0||file.Length>5*1024*1024)throw new InvalidOperationException("Chỉ nhận XLSX tối đa 5 MB.");
        var ms=new MemoryStream();await file.CopyToAsync(ms);ms.Position=0;
        using(var zip=new System.IO.Compression.ZipArchive(ms,System.IO.Compression.ZipArchiveMode.Read,true))if(zip.Entries.Sum(x=>x.Length)>30*1024*1024)throw new InvalidOperationException("Workbook vượt giới hạn giải nén 30 MB.");
        ms.Position=0;try{return new XLWorkbook(ms);}finally{ms.Dispose();}
    }
}
