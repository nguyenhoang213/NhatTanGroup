namespace NhatTanCard.ViewModels;

public record SidebarItem(string Group, string Text, string Icon, string Controller, string Action, string? Permission = null,
    string? Kind = null, string? Type = null, string? Section = null, string? Focus = null);
