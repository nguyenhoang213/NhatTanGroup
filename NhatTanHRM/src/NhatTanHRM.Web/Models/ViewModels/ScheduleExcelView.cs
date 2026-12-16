namespace NhatTanHRM.Models.ViewModels;

public sealed record ScheduleExcelView(DateOnly Start, DateOnly End, bool GroupByBranch,
    ScheduleExcelSection[] Sections);
public sealed record ScheduleExcelSection(string Name, ScheduleExcelRow[] Rows);
public sealed record ScheduleExcelRow(string Name, string Code, string Branch, string[] Days);
