using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class CheckoutViewModel : ViewModelBase
{
    private readonly DatabaseService _db;
    private List<InventoryItem> _allItems = new();

    public ObservableCollection<InventoryItem> AvailableItems { get; } = new();
    public ObservableCollection<string> CategoryOptions { get; } = new() { "All Categories" };
    public ObservableCollection<CartItem> CartItems { get; } = new();

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _selectedCategory = "All Categories";

    [ObservableProperty]
    private bool _isReceiptOpen;

    [ObservableProperty]
    private SaleRecord? _latestReceipt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Change))]
    private string _amountGivenText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _isDebtDialogOpen;

    [ObservableProperty]
    private string _debtCustomerName = string.Empty;

    [ObservableProperty]
    private decimal _totalRevenue;

    [ObservableProperty]
    private decimal _totalMargin;

    public bool IsShiftOpen => _db.GetActiveShift() is not null;

    public decimal TotalPrice => CartItems.Sum(c => c.LineTotal);

    public decimal AmountGiven =>
        decimal.TryParse(AmountGivenText, out var parsed) ? parsed : 0m;

    public decimal Change => AmountGiven - TotalPrice;

    public CheckoutViewModel()
    {
        _db = new DatabaseService();
        LoadItems();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void ClearFilters()
    {
        SearchQuery = string.Empty;
        SelectedCategory = "All Categories";
    }

    private void ApplyFilter()
    {
        var query = _allItems.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SelectedCategory) && SelectedCategory != "All Categories")
        {
            query = query.Where(i =>
                string.Equals(i.Category, SelectedCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var term = SearchQuery.Trim();
            query = query.Where(i =>
                i.ItemName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (i.Brand?.Contains(term, StringComparison.OrdinalIgnoreCase) == true) ||
                (i.Category?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }

        AvailableItems.Clear();
        foreach (var item in query)
            AvailableItems.Add(item);
    }

    private void RefreshSalesSummary()
    {
        var today = DateTime.Today;
        var todaySales = _db.GetAllSaleItems()
            .Where(i => i.CreatedAt.Date == today)
            .ToList();

        TotalRevenue = todaySales.Sum(i => i.LineTotal);
        TotalMargin = todaySales.Sum(i => i.Margin);
    }

    private bool EnsureShiftOpen()
    {
        OnPropertyChanged(nameof(IsShiftOpen));
        if (_db.GetActiveShift() is not null)
            return true;

        StatusMessage = "No active shift. Please click 'Open Shift' in the top bar before recording transactions.";
        return false;
    }

    [RelayCommand]
    private void OpenDebtDialog()
    {
        if (!EnsureShiftOpen())
            return;

        if (CartItems.Count == 0)
        {
            StatusMessage = "Cart is empty.";
            return;
        }

        DebtCustomerName = string.Empty;
        StatusMessage = string.Empty;
        IsDebtDialogOpen = true;
    }

    [RelayCommand]
    private void CancelDebtDialog()
    {
        IsDebtDialogOpen = false;
        DebtCustomerName = string.Empty;
    }

    [RelayCommand]
    private void ConfirmAddDebt()
    {
        if (!EnsureShiftOpen())
            return;

        if (string.IsNullOrWhiteSpace(DebtCustomerName))
        {
            StatusMessage = "Please enter the customer's name.";
            return;
        }

        var now = DateTime.Now;
        var borrowedItems = CartItems.Select(c => new DebtItemEntry
        {
            ItemId = c.ItemId,
            ItemName = c.ItemName,
            BoughtAt = now,
            Quantity = c.Quantity,
            RawPrice = c.RawPrice,
            Price = c.UnitPrice,
            UnitMargin = c.UnitMargin
        }).ToList();

        _db.AddOrAppendDebt(DebtCustomerName, borrowedItems);

        IsDebtDialogOpen = false;
        DebtCustomerName = string.Empty;
        ClearCart();
        LoadItems();
        StatusMessage = "Items added to debt list.";
    }

    public void LoadItems()
    {
        _allItems = _db.GetAllInventoryItems();

        var previousCategory = SelectedCategory;
        var distinctCategories = _allItems
            .Select(i => i.Category?.Trim())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        CategoryOptions.Clear();
        CategoryOptions.Add("All Categories");
        foreach (var category in distinctCategories)
            CategoryOptions.Add(category!);

        SelectedCategory = CategoryOptions.Contains(previousCategory)
            ? previousCategory
            : "All Categories";

        ApplyFilter();
        RefreshSalesSummary();
        OnPropertyChanged(nameof(IsShiftOpen));
    }

    [RelayCommand]
    private void CloseReceipt()
    {
        IsReceiptOpen = false;
    }

    [RelayCommand]
    private void AddToCart(InventoryItem? item)
    {
        if (item is null || item.IsExpired)
        {
            StatusMessage = item?.IsExpired == true ? "Item is expired." : "Item is out of stock.";
            return;
        }

        if (item.Quantity <= 0)
        {
            StatusMessage = "Item is out of stock.";
            return;
        }

        var existing = CartItems.FirstOrDefault(c => c.ItemId == item.Id);
        if (existing is not null)
        {
            if (existing.Quantity >= item.Quantity)
            {
                StatusMessage = $"Only {item.Quantity} in stock for {item.ItemName}.";
                return;
            }
            existing.Quantity++;
        }
        else
        {
            CartItems.Add(new CartItem
            {
                ItemId = item.Id,
                ItemName = item.ItemName,
                RawPrice = item.RawPrice,
                UnitPrice = item.Price,
                UnitMargin = item.Margin,
                AvailableStock = item.Quantity,
                Quantity = 1
            });
        }

        StatusMessage = string.Empty;
        NotifyTotals();
    }

    [RelayCommand]
    private void IncreaseCartItem(CartItem? cartItem)
    {
        if (cartItem is null || cartItem.Quantity >= cartItem.AvailableStock)
            return;

        cartItem.Quantity++;
        NotifyTotals();
    }

    [RelayCommand]
    private void DecreaseCartItem(CartItem? cartItem)
    {
        if (cartItem is null)
            return;

        if (cartItem.Quantity > 1)
            cartItem.Quantity--;
        else
            CartItems.Remove(cartItem);

        NotifyTotals();
    }

    [RelayCommand]
    private void ClearCart()
    {
        CartItems.Clear();
        AmountGivenText = string.Empty;
        StatusMessage = string.Empty;
        NotifyTotals();
    }

    [RelayCommand]
    private void NumpadPress(string key)
    {
        if (key == "C")
        {
            AmountGivenText = string.Empty;
        }
        else if (key == "⌫")
        {
            if (AmountGivenText.Length > 0)
                AmountGivenText = AmountGivenText[..^1];
        }
        else if (key == ".")
        {
            if (!AmountGivenText.Contains('.'))
                AmountGivenText = string.IsNullOrEmpty(AmountGivenText) ? "0." : AmountGivenText + ".";
        }
        else
        {
            AmountGivenText += key;
        }
    }

    [RelayCommand]
    private void CompleteSale()
    {
        if (!EnsureShiftOpen())
            return;

        if (CartItems.Count == 0)
        {
            StatusMessage = "Cart is empty.";
            return;
        }

        if (AmountGiven < TotalPrice)
        {
            StatusMessage = "Insufficient amount given.";
            return;
        }

        var activeShift = _db.GetActiveShift();
        var cashierName = string.IsNullOrWhiteSpace(activeShift?.CashierName)
            ? "Unknown"
            : activeShift.CashierName;

        var txnId = $"TXN-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var now = DateTime.Now;

        var receipt = new SaleRecord
        {
            TransactionId = txnId,
            CreatedAt = now,
            CashierName = cashierName,
            TotalPrice = TotalPrice,
            AmountGiven = AmountGiven,
            Change = Change,
            Items = CartItems.Select(c => new SaleItemRecord
            {
                TransactionId = txnId,
                CreatedAt = now,
                CashierName = cashierName,
                ItemId = c.ItemId,
                ItemName = c.ItemName,
                Quantity = c.Quantity,
                UnitPrice = c.UnitPrice,
                UnitMargin = c.UnitMargin
            }).ToList()
        };

        _db.RecordSale(receipt);

        LatestReceipt = receipt;
        IsReceiptOpen = true;

        ClearCart();
        LoadItems();
    }

    partial void OnAmountGivenTextChanged(string value)
    {
        OnPropertyChanged(nameof(AmountGiven));
        OnPropertyChanged(nameof(Change));
    }

    private void NotifyTotals()
    {
        OnPropertyChanged(nameof(TotalPrice));
        OnPropertyChanged(nameof(Change));
    }
}