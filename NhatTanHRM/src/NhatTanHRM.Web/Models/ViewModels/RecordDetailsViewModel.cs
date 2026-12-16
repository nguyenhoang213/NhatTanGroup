namespace NhatTanHRM.Models.ViewModels;

public sealed record RecordDetailField(string Label, string? Value);
public sealed record RecordDetailsViewModel(string Title, string Controller, object Id,
    IReadOnlyList<RecordDetailField> Fields, string EditAction = "Edit", bool CanEdit = true, string BackAction = "Index");
