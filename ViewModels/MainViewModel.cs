using Avalonia;
using Avalonia.Styling;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly DatabaseService _db = new();

    [ObservableProperty]
    private string _openingCashierName = string.Empty;

    private readonly CheckoutViewModel _checkoutViewModel = new();
    private readonly InventoryViewModel _inventoryViewModel = new();
    private readonly SalesHistoryViewModel _salesHistoryViewModel = new();
    private readonly StatisticsViewModel _statisticsViewModel = new();
    private readonly DebtListViewModel _debtListViewModel = new();
    private readonly ShiftLogViewModel _shiftLogViewModel = new();

    [ObservableProperty]
    private bool _isDarkMode = Application.Current?.ActualThemeVariant == ThemeVariant.Dark;

    public string ThemeToggleText => IsDarkMode ? "Light Mode" : "Dark Mode";

    [RelayCommand]
    private void ToggleTheme()
    {
        if (Application.Current is null)
            return;

        IsDarkMode = !IsDarkMode;
        Application.Current.RequestedThemeVariant = IsDarkMode
            ? ThemeVariant.Dark
            : ThemeVariant.Light;

        OnPropertyChanged(nameof(ThemeToggleText));
    }

    [ObservableProperty]
    private bool _isSidebarOpen = true;

    [ObservableProperty]
    private string _activeRoute = "Checkout";

    [ObservableProperty]
    private string _currentPageTitle = "Checkout";

    [ObservableProperty]
    private ViewModelBase _currentPageContent;

    [ObservableProperty]
    private ShiftRecord? _activeShift;

    [ObservableProperty]
    private bool _isShiftDialogOpen;

    [ObservableProperty]
    private decimal _openingCashInput;

    [ObservableProperty]
    private decimal _actualCashInput;

    [ObservableProperty]
    private string _shiftStatusText = "Open Shift";

    [ObservableProperty]
    private string _shiftSummaryMessage = string.Empty;

    public bool HasActiveShift => ActiveShift is not null;
    public decimal LiveCashSales => ActiveShift?.CashSales ?? 0m;
    public decimal LiveExpectedCash => ActiveShift?.ExpectedCash ?? 0m;
    public decimal LiveDifference => ActualCashInput - LiveExpectedCash;

    public MainWindowViewModel()
    {
        _currentPageContent = _checkoutViewModel;
        RefreshShiftState();
    }

    [RelayCommand]
    private void ToggleSidebar() => IsSidebarOpen = !IsSidebarOpen;

    [RelayCommand]
    private void Navigate(string route)
    {
        ActiveRoute = route;
        CurrentPageTitle = route switch
        {
            "Checkout" => "Checkout",
            "Inventory" => "Inventory",
            "SalesHistory" => "Sales History",
            "Statistics" => "Statistics",
            "DebtList" => "Debt List",
            "ShiftLog" => "Shift Log",
            _ => "Checkout"
        };

        if (route == "Checkout")
            _checkoutViewModel.LoadItems();
        else if (route == "Inventory")
            _inventoryViewModel.LoadFromDatabase();
        else if (route == "SalesHistory")
            _salesHistoryViewModel.LoadFromDatabase();
        else if (route == "DebtList")
            _debtListViewModel.LoadFromDatabase();
        else if (route == "Statistics")
            _statisticsViewModel.LoadFromDatabase();
        else if (route == "ShiftLog")
            _shiftLogViewModel.LoadFromDatabase();

        CurrentPageContent = route switch
        {
            "Checkout" => _checkoutViewModel,
            "Inventory" => _inventoryViewModel,
            "SalesHistory" => _salesHistoryViewModel,
            "Statistics" => _statisticsViewModel,
            "DebtList" => _debtListViewModel,
            "ShiftLog" => _shiftLogViewModel,
            _ => _checkoutViewModel
        };
    }

    partial void OnActualCashInputChanged(decimal value)
    {
        OnPropertyChanged(nameof(LiveDifference));
    }

    public void RefreshShiftState()
    {
        ActiveShift = _db.GetActiveShift();
        OnPropertyChanged(nameof(HasActiveShift));
        OnPropertyChanged(nameof(LiveCashSales));
        OnPropertyChanged(nameof(LiveExpectedCash));
        OnPropertyChanged(nameof(LiveDifference));

        ShiftStatusText = ActiveShift is null
            ? "Open Shift"
            : $"Close Shift (₱{ActiveShift.ExpectedCash:N2})";
    }

    [RelayCommand]
    private void OpenShiftDialog()
    {
        RefreshShiftState();
        ShiftSummaryMessage = string.Empty;

        if (ActiveShift is null)
        {
            OpeningCashierName = string.Empty;
            OpeningCashInput = _db.GetLastClosingCash();
        }
        else
        {
            ActualCashInput = ActiveShift.ExpectedCash;
        }

        IsShiftDialogOpen = true;
    }

    [RelayCommand]
    private void CloseShiftDialog()
    {
        IsShiftDialogOpen = false;
        ShiftSummaryMessage = string.Empty;
    }

    [RelayCommand]
    private void ConfirmOpenShift()
    {
        if (string.IsNullOrWhiteSpace(OpeningCashierName))
        {
            ShiftSummaryMessage = "Please enter the cashier's name on duty.";
            return;
        }

        ActiveShift = _db.OpenShift(OpeningCashInput, OpeningCashierName.Trim());
        OpeningCashierName = string.Empty;
        ShiftSummaryMessage = string.Empty;
        RefreshShiftState();
        _checkoutViewModel.LoadItems();
        _shiftLogViewModel.LoadFromDatabase();
        IsShiftDialogOpen = false;
    }

    [RelayCommand]
    private void ConfirmCloseShift()
    {
        if (ActiveShift is null)
            return;

        var closed = _db.CloseShift(ActiveShift, ActualCashInput);
        var diffLabel = closed.Difference switch
        {
            > 0 => $"Over by ₱{closed.Difference:N2}",
            < 0 => $"Short by ₱{Math.Abs(closed.Difference.Value):N2}",
            _ => "Balanced (₱0.00)"
        };

        ShiftSummaryMessage = $"Shift closed. Expected: ₱{closed.ExpectedCash:N2} | Actual: ₱{closed.ActualCash:N2} ({diffLabel})";
        RefreshShiftState();
        _checkoutViewModel.LoadItems();
        _shiftLogViewModel.LoadFromDatabase();
    }
}