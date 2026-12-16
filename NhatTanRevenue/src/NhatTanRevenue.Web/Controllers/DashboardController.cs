using Microsoft.AspNetCore.Mvc;
using NhatTanRevenue.Web.Models;
using NhatTanRevenue.Web.Services;
namespace NhatTanRevenue.Web.Controllers;

public sealed class DashboardController(IRevenueDataSource source, RevenueService service) : Controller
{
    private static readonly string[] Pages = ["overview","rooms","revenue","comparison","performance","plans","reports","hotels","sync","settings"];
    [HttpGet("/")]
    [HttpGet("/{page}")]
    public IActionResult Index(string page = "overview")
    {
        if(!Pages.Contains(page)) return NotFound();
        ViewData["Page"] = page;
        return View(new ReportViewModel(source.Today,source.HistoryStart,source.Today,source.Hotels));
    }
    private DataQuery Query(DateOnly? start, DateOnly? end, DateOnly? previousStart, DateOnly? previousEnd, string? hotels)
    {
        var s = start ?? new DateOnly(source.Today.Year,source.Today.Month,1); var e = end ?? source.Today;
        var ps = previousStart ?? s.AddMonths(-1);
        return service.Validate(s,e,ps,previousEnd ?? ps.AddDays(e.DayNumber-s.DayNumber),hotels?.Split(',',StringSplitOptions.RemoveEmptyEntries) ?? []);
    }
    [HttpGet("/api/dashboard")]
    public IActionResult Data(DateOnly? start, DateOnly? end, DateOnly? previousStart, DateOnly? previousEnd, string? hotels, string unit = "day")
    {
        try { return Ok(service.Dashboard(Query(start,end,previousStart,previousEnd,hotels),unit)); }
        catch(ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }
    // Daily bars intentionally use rental counts, not the number of aggregated transaction rows.
    [HttpGet("/api/daily-sales")]
    public IActionResult DailySales(DateOnly? date, string? hotels)
    {
        if(!ModelState.IsValid) return BadRequest(new {message="Ngày không hợp lệ."});
        try { return Ok(service.DailySales(date??source.Today,hotels?.Split(',',StringSplitOptions.RemoveEmptyEntries)??[])); }
        catch(ArgumentException ex) { return BadRequest(new {message=ex.Message}); }
    }
    [HttpGet("/api/transactions")]
    public IActionResult Transactions(DateOnly? start, DateOnly? end, DateOnly? previousStart, DateOnly? previousEnd, string? hotels, string? search, string? category, string sort = "date", bool descending = true, int page = 1, int size = 20)
    {
        try {
            var ts = service.Transactions(Query(start,end,previousStart,previousEnd,hotels)).Where(t=>(string.IsNullOrWhiteSpace(category)||t.Category == category)&&(string.IsNullOrWhiteSpace(search)||$"{t.Id} {t.HotelId} {t.Channel} {t.Category} {t.RentalType}".Contains(search,StringComparison.OrdinalIgnoreCase)));
            var ordered = sort == "amount" ? ts.OrderBy(t=>t.Amount).ToArray() : ts.OrderBy(t=>t.Date).ThenBy(t=>t.Id).ToArray();
            if(descending) Array.Reverse(ordered);
            size = Math.Clamp(size,1,100); page = Math.Max(1,page);
            return Ok(new { total=ordered.Length,page,size,items=ordered.Skip((page-1)*size).Take(size) });
        } catch(ArgumentException ex) { return BadRequest(new { message=ex.Message }); }
    }
    [HttpGet("/api/rooms")]
    public IActionResult Rooms() => Ok(source.Rooms);
    [HttpGet("/api/hotels")]
    public IActionResult Hotels() => Ok(source.Hotels);
    [HttpGet("/api/sync")]
    public IActionResult Logs() => Ok(source.Logs);
    [HttpPost("/api/sync")]
    public IActionResult Sync([FromBody] string[] hotels) => Ok(source.SimulateSync(hotels));
    private bool LocalRequest() => Request.Headers["X-Revenue-Mock"] == "1" && (Request.Headers.Origin.Count == 0 || Request.Headers.Origin == $"{Request.Scheme}://{Request.Host}");
    [HttpPost("/api/hotels")]
    public IActionResult SaveHotel([FromBody] HotelDto hotel)
    {
        if(!LocalRequest()) return BadRequest(new { message="Yêu cầu không hợp lệ." });
        if(string.IsNullOrWhiteSpace(hotel.Id)||!System.Text.RegularExpressions.Regex.IsMatch(hotel.Id,@"^[A-Z0-9-]{2,16}$")||string.IsNullOrWhiteSpace(hotel.Name)||hotel.Name.Length>100||hotel.Address.Length>250||hotel.Rooms<1||hotel.Rooms>500) return BadRequest(new { message="Kiểm tra mã, tên, địa chỉ và số phòng (1–500)." });
        try { return Ok(source.SaveHotel(hotel)); } catch(ArgumentException ex) { return BadRequest(new { message=ex.Message }); }
    }
    public record TargetRequest(string HotelId, int Year, int Month, decimal Amount, string Scope = "month");
    [HttpPost("/api/targets")]
    public IActionResult Target([FromBody] TargetRequest input)
    {
        if(!LocalRequest()) return BadRequest(new {message="Yêu cầu không hợp lệ."});
        if(input.Amount<0||input.Amount>1000000000000m||input.Month<1||input.Month>12||input.Year<source.HistoryStart.Year||input.Year>source.Today.Year||!new[]{"month","quarter","year"}.Contains(input.Scope)||!source.Targets.Any(d=>d.HotelId==input.HotelId&&d.Date.Year==input.Year&&d.Date.Month==input.Month)) return BadRequest(new{message="Chọn cơ sở và kỳ có kế hoạch mô phỏng; mục tiêu từ 0 đến 1.000 tỷ VND."});
        int count=input.Scope=="year"?12:input.Scope=="quarter"?3:1;
        int first=input.Scope=="year"?1:input.Scope=="quarter"?(input.Month-1)/3*3+1:input.Month;
        for(int m=first;m<first+count;m++) source.SetTarget(input.HotelId,input.Year,m,input.Amount/count);
        return Ok(new { message="Đã lưu mục tiêu mô phỏng trong bộ nhớ." });
    }
    [HttpGet("/api/export")]
    public IActionResult Export(DateOnly? start, DateOnly? end, DateOnly? previousStart, DateOnly? previousEnd, string? hotels, string kind = "summary", string? search=null, string? category=null)
    {
        try {
            var q = Query(start,end,previousStart,previousEnd,hotels);
            var rows = new List<object[]>();
            if(kind == "transactions") {
                rows.Add(["Mã giao dịch","Cơ sở","Ngày","Nhóm","Loại thuê","Kênh bán","Doanh thu (VND)"]);
                rows.AddRange(service.Transactions(q).Where(t=>(string.IsNullOrWhiteSpace(category)||t.Category==category)&&(string.IsNullOrWhiteSpace(search)||$"{t.Id} {t.HotelId} {t.Channel} {t.Category} {t.RentalType}".Contains(search,StringComparison.OrdinalIgnoreCase))).Select(t=>new object[]{t.Id,t.HotelId,t.Date.ToString("yyyy-MM-dd"),t.Category,t.RentalType,t.Channel,t.Amount}));
            } else {
                var d=service.Dashboard(q,"month");
                rows.Add(["DỮ LIỆU MÔ PHỎNG",q.Start.ToString(),q.End.ToString()]);
                rows.Add(["Cơ sở","Số phòng","Doanh thu","Kỳ trước","Công suất (%)","ADR","RevPAR","Kế hoạch","Hoàn thành (%)"]);
                rows.AddRange(d.Hotels.Select(h=>new object[]{h.Hotel.Name,h.Hotel.Rooms,h.Current.Total ?? (object)"N/A",h.Previous.Total ?? (object)"N/A",h.Current.Occupancy ?? (object)"N/A",h.Current.Adr ?? (object)"N/A",h.Current.Revpar ?? (object)"N/A",h.Current.Target ?? (object)"N/A",h.Current.Completion ?? (object)"N/A"}));
            }
            return File(ExcelExport.Write(rows),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"NhatTan-MO-PHONG-{kind}-{source.Today:yyyyMMdd}.xlsx");
        } catch(ArgumentException ex) { return BadRequest(new { message=ex.Message }); }
    }
    [HttpGet("/error")]
    public IActionResult Error() => Problem("Không thể xử lý yêu cầu. Vui lòng thử lại.");
}
