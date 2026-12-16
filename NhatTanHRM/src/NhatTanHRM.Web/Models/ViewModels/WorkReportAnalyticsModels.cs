namespace NhatTanHRM.Models.ViewModels;

public sealed record WorkReportSeries(string Label, IReadOnlyList<double?> Values, string Color, string Metric="all");
public sealed class WorkReportChart
{
    public string Type { get; set; } = "bar";
    public string[] Labels { get; set; } = [];
    public List<WorkReportSeries> Series { get; set; } = [];
    public string[] Links { get; set; } = [];
    public string[][] SeriesLinks { get; set; } = [];
    public string Note { get; set; } = "";
    public bool Percent { get; set; }
    public double? Maximum { get; set; }
    public int[] Samples { get; set; } = [];
    public double? PercentBase { get; set; }
}
public sealed record WorkReportComparison(string Code,string Name,double? Current,double? Previous,bool Rate=false)
{
    public double? Difference=>Current.HasValue && Previous.HasValue?Current-Previous:null;
    public double? Change=>Previous is not null and not 0 && Difference.HasValue?100*Difference/Math.Abs(Previous.Value):null;
}
public sealed record WorkReportTimelineRow(DateOnly From,DateOnly To,string Label,int Created,int Completed,int OnTime,int Late,int Rated,double? Rating);
