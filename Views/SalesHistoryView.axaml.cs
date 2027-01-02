using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using IstelPOS.ViewModels;
using System;

namespace IstelPOS.Views;

public partial class SalesHistoryView : UserControl
{
    public SalesHistoryView()
    {
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnCalendarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Calendar calendar || DataContext is not SalesHistoryViewModel vm)
            return;

        if (e.Source is Control source)
        {
            var dayButton = source.FindAncestorOfType<CalendarDayButton>(includeSelf: true);
            if (dayButton?.DataContext is DateTime clickedDate &&
                vm.SelectedDate.HasValue &&
                clickedDate.Date == vm.SelectedDate.Value.Date)
            {
                vm.SelectedDate = null;
                e.Handled = true;
            }
        }
    }
}