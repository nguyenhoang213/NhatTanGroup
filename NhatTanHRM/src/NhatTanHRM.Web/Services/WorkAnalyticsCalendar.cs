namespace NhatTanHRM.Services;

public sealed record WorkAnalyticsBucket(DateOnly From,DateOnly To,string Label);
public static class WorkAnalyticsCalendar
{
    public static IReadOnlyList<WorkAnalyticsBucket> Buckets(DateOnly start,DateOnly end,string resolution)
    {
        var days=end.DayNumber-start.DayNumber+1;
        if(resolution=="auto")resolution=days<=31?"day":days<=180?"week":days<=730?"month":days<=1825?"quarter":"year";
        if(resolution=="day" && days>1500 || resolution=="week" && days>10000)throw new RequestRuleException("Khoảng thời gian có quá nhiều điểm. Chọn nhóm theo tháng, quý hoặc năm.");
        var buckets=new List<WorkAnalyticsBucket>();
        for(var cursor=start;cursor<=end;){
            var next=resolution switch {"day"=>cursor.AddDays(1),"week"=>cursor.AddDays(7-((int)cursor.DayOfWeek+6)%7),"month"=>new DateOnly(cursor.Year,cursor.Month,1).AddMonths(1),"quarter"=>new DateOnly(cursor.Year,((cursor.Month-1)/3)*3+1,1).AddMonths(3),_=>new DateOnly(cursor.Year+1,1,1)};
            var last=next.AddDays(-1)>end?end:next.AddDays(-1);
            buckets.Add(new(cursor,last,resolution=="year"?cursor.Year.ToString():resolution=="quarter"?$"Q{(cursor.Month-1)/3+1}/{cursor.Year}":resolution=="month"?cursor.ToString("MM/yyyy"):cursor.ToString("dd/MM")+(resolution=="week"?"–"+last.ToString("dd/MM"):"")));
            cursor=next;
        }
        return buckets;
    }
}
