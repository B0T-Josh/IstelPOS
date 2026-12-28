using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace IstelPOS.Views;

public partial class ShiftLogView : UserControl
{
    public ShiftLogView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}