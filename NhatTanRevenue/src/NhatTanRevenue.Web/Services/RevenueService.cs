using NhatTanRevenue.Web.Models;
namespace NhatTanRevenue.Web.Services;

public sealed class RevenueService(IRevenueDataSource source)
{
    public DataQuery Validate(DateOnly start, DateOnly end, DateOnly previousStart, DateOnly previousEnd, string[] hotels)
    {
        if(start > end || previousStart > previousEnd) throw new ArgumentException("Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        if(end.DayNumber - start.DayNumber > 1095 || previousEnd.DayNumber - previousStart.DayNumber > 1095) throw new ArgumentException("Khoảng thời gian tối đa 3 năm.");
        if(hotels.Except(source.Hotels.Select(h=>h.Id)).Any()) throw new ArgumentException("Mã cơ sở không hợp lệ.");
        return new(start, end, previousStart, previousEnd, hotels);
    }
    public TransactionDto[] Transactions(DataQuery q) => source.Transactions.Where(t => t.Date >= q.Start && t.Date <= q.End && (q.Hotels.Length == 0 || q.Hotels.Contains(t.HotelId))).ToArray();
    public MetricsDto Metrics(DateOnly start, DateOnly end, string[] ids)
    {
        var days = source.Days.Where(d=>d.Date >= start && d.Date <= end && (ids.Length == 0 || ids.Contains(d.HotelId))).ToArray();
        var ts = source.Transactions.Where(t=>t.Date >= start && t.Date <= end && (ids.Length == 0 || ids.Contains(t.HotelId))).ToArray();
        var targets = source.Targets.Where(t=>t.Date >= start && t.Date <= end && (ids.Length == 0 || ids.Contains(t.HotelId))).ToArray();
        decimal total = ts.Sum(t=>t.Amount), room = ts.Where(t=>t.Category == "Phòng").Sum(t=>t.Amount), target = targets.Sum(t=>t.Amount);
        int sold = days.Sum(d=>d.Sold), available = days.Sum(d=>d.Available);
        return new(ts.Length == 0 ? null : total, ts.Length == 0 ? null : room, ts.Length == 0 ? null : total-room, Ratio(sold*100m,available), Ratio(room,sold), Ratio(room,available), ts.Length == 0 ? null : Ratio(total*100,target), targets.Length == 0 ? null : target, days.Length == 0 ? null : sold,available,days.Length == 0 ? null : days.Sum(d=>d.Rentals),Ratio(total,ts.Length));
    }
    private static decimal? Ratio(decimal a, decimal b) => b == 0 ? null : a/b;
    public DailySalesReportDto DailySales(DateOnly date, string[] ids)
    {
        Validate(date,date,date,date,ids);
        var revenues = source.Transactions.Where(t=>t.Date==date).GroupBy(t=>t.HotelId).ToDictionary(g=>g.Key,g=>g.Sum(t=>t.Amount));
        var rentals = source.RentalDays.Where(d=>d.Date==date).ToDictionary(d=>d.HotelId);
        return new(date,source.Hotels.Where(h=>ids.Length==0||ids.Contains(h.Id)).Select(h=>{
            rentals.TryGetValue(h.Id,out var counts);
            return new DailyHotelSalesDto(h.Id,h.Name,revenues.TryGetValue(h.Id,out var revenue)?revenue:null,counts?.Hourly,counts?.Overnight,counts?.FullDay,counts==null?null:counts.Hourly+counts.Overnight+counts.FullDay);
        }).ToArray());
    }
    public DashboardDto Dashboard(DataQuery q, string unit)
    {
        var ts = Transactions(q);
        var hotels = source.Hotels.Where(h=>q.Hotels.Length == 0 || q.Hotels.Contains(h.Id)).Select(h=> {
            var rooms = source.Rooms.Where(r=>r.HotelId==h.Id).ToArray();
            int occupied = rooms.Count(r=>r.Status is "Đang có khách" or "Khách ra ngoài");
            return new HotelSummaryDto(h, Metrics(q.Start,q.End,[h.Id]), Metrics(q.PreviousStart,q.PreviousEnd,[h.Id]),Metrics(source.Today,source.Today,[h.Id]).Total,rooms.Length == 0 ? null : occupied, rooms.Length == 0 ? null : rooms.Length-occupied);
        }).ToArray();
        DateOnly Bucket(DateOnly date) => unit switch { "year" => new(date.Year,1,1), "quarter" => new(date.Year, (date.Month-1)/3*3+1,1), "month" => new(date.Year,date.Month,1), "week" => date.AddDays(-((int)date.DayOfWeek+6)%7), _ => date };
        var series = Enumerable.Range(0,q.End.DayNumber-q.Start.DayNumber+1).Select(n=>q.Start.AddDays(n)).GroupBy(Bucket).Select(g=> {
            var a = g.Min(); var b = g.Max(); var p = q.PreviousStart.AddDays(a.DayNumber-q.Start.DayNumber); var pe = p.AddDays(b.DayNumber-a.DayNumber);
            return new SeriesDto(g.Key.ToString("yyyy-MM-dd"), Metrics(a,b,q.Hotels),p > q.PreviousEnd ? null : Metrics(p, pe > q.PreviousEnd ? q.PreviousEnd : pe,q.Hotels));
        }).ToArray();
        BreakdownDto[] Breakdown(Func<TransactionDto,string> key) => ts.GroupBy(key).Select(g=>new BreakdownDto(g.Key,g.Sum(t=>t.Amount))).ToArray();
        var typePerformance=source.RoomTypeDays.Where(d=>d.Date>=q.Start&&d.Date<=q.End&&(q.Hotels.Length==0||q.Hotels.Contains(d.HotelId))).GroupBy(d=>d.RoomType).Select(g=>{
            var revenue=ts.Where(t=>t.RoomType==g.Key&&t.Category=="Phòng").Sum(t=>t.Amount);
            int available=g.Sum(d=>d.Available),sold=g.Sum(d=>d.Sold);
            return new RoomTypePerformanceDto(g.Key,revenue,sold,available,g.Sum(d=>d.Rentals),Ratio(sold*100m,available),Ratio(revenue,sold),Ratio(revenue,available));
        }).ToArray();
        return new(q,Metrics(q.Start,q.End,q.Hotels), Metrics(q.PreviousStart,q.PreviousEnd,q.Hotels), hotels,series,Breakdown(t=>t.RentalType),Breakdown(t=>t.Channel),Breakdown(t=>t.RoomType),typePerformance,Breakdown(t=>$"{((int)t.Date.DayOfWeek+6)%7}|{t.Date.DayOfWeek}"),ts.Length,source.HistoryStart,source.Today);
    }
}
