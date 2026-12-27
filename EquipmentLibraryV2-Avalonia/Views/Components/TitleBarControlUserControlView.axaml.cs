using Avalonia;
using Avalonia.Controls;

namespace EquipmentLibraryV2_Avalonia.Views.Components;

public partial class TitleBarControlUserControlView : UserControl
{
    [GeneratedStyledProperty] public partial string Title { get; set; }
    [GeneratedStyledProperty(DefaultValue = true)] public partial bool IsMinimizeButton { get; set; }
    [GeneratedStyledProperty(DefaultValue = true)] public partial bool IsMaximizeRestoreButton { get; set; }
    [GeneratedStyledProperty(DefaultValue = true)] public partial bool IsCloseButton { get; set; }

    public TitleBarControlUserControlView()
    {
        InitializeComponent();
        WireCaptionButtons(
            this.FindControl<Button>("MinimizeButton"),
            this.FindControl<Button>("MaximizeRestoreButton"),
            this.FindControl<Button>("CloseButton"));
    }
    
    private void WireCaptionButtons(
        Button? minimize,
        Button? maximize,
        Button? close)
    {
        if (minimize is not null)
            minimize.Click += (_, _) =>
            {
                if (TopLevel.GetTopLevel(this) is Window window)
                    window.WindowState = WindowState.Minimized;
            };

        if (maximize is not null)
            maximize.Click += (_, _) =>
            {
                if (TopLevel.GetTopLevel(this) is not Window window)
                    return;

                window.WindowState = window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
            };

        if (close is not null)
            close.Click += (_, _) =>
                (TopLevel.GetTopLevel(this) as Window)?.Close();
    }
}