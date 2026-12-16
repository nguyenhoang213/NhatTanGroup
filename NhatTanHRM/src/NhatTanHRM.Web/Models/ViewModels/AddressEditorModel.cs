namespace NhatTanHRM.Models.ViewModels;

public sealed record AddressEditorModel(string ProvinceField, string WardField, string DetailField, string InputField,
    string? ProvinceCode, string? WardCode, string? Detail, string? Snapshot = null, int MaxLength = 255, AddressInput? Input = null);
