using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace IstelPOS.Views;

public partial class CheckoutView : UserControl
{
    public CheckoutView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}