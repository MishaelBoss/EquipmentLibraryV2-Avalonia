using Avalonia;
using Avalonia.Controls;

namespace EquipmentLibraryV2_Avalonia.Views.Components;

public partial class AppTitleControlUserControlView : UserControl
{
    [GeneratedStyledProperty] public partial string Title { get; set; }

    public AppTitleControlUserControlView()
    {
        InitializeComponent();
    }
}