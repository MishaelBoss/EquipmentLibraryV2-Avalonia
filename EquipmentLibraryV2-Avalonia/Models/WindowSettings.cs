namespace EquipmentLibraryV2_Avalonia.Models;

public class WindowSettings
{
    public double Width { get; set; } = 800;
    public double Height { get; set; } = 600;
    public int X { get; set; } = 100;
    public int Y { get; set; } = 100;
    public string WindowState { get; init; } = "Normal";
}
