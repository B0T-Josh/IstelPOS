using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace IstelPOS.Views;

public partial class DebtListView : UserControl
{
    public DebtListView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}