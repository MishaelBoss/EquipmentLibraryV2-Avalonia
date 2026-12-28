namespace EquipmentLibraryV2_Avalonia.Models;

public sealed record SettingsSearchResult(string Title, SettingsPageItem Page, string? Target)
{
    public string Section => Target is null ? "Раздел" : Page.Title;
}
