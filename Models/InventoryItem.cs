using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace IstelPOS.Models;

public partial class InventoryItem : ObservableObject
{
    public int Id { get; set; }

    public string Brand { get; set; } = string.Empty;

    [ObservableProperty]
    private string _itemName = string.Empty;

    [ObservableProperty]
    private string _category = string.Empty;

    [ObservableProperty]
    private string _size = string.Empty;

    [ObservableProperty]
    private string _units = string.Empty;

    // Add this inside InventoryItem (and update Quantity's attribute):

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Capital))]
    [NotifyPropertyChangedFor(nameof(StockBackground))]
    private int _quantity;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpirationDisplay))]
    [NotifyPropertyChangedFor(nameof(IsExpired))]
    [NotifyPropertyChangedFor(nameof(StockBackground))]
    [NotifyPropertyChangedFor(nameof(InventoryRowBackground))]
    private DateTimeOffset? _expirationDate;
    public bool IsOutOfStock => Quantity <= 0;

    public bool IsExpired =>
        ExpirationDate.HasValue && ExpirationDate.Value.Date < DateTime.Today;

    // Checkout card color: Gray if expired, otherwise stock-level colors
    public string StockBackground
    {
        get
        {
            if (IsExpired)
                return "#64748B"; // Gray (expired)

            return Quantity switch
            {
                <= 1 => "#DC2626", // Red (critical / out of stock)
                <= 5 => "#D97706", // Amber/Yellow (low stock)
                _ => "#16A34A"     // Green (in stock)
            };
        }
    }

    // Inventory table row color: Soft red tint if expired, transparent otherwise
    public string InventoryRowBackground =>
        IsExpired ? "#33DC2626" : "Transparent";

    // Raw unit price (no margin added)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Capital))]
    [NotifyPropertyChangedFor(nameof(Price))]
    private decimal _rawPrice;

    // Margin added per unit
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Price))]
    private decimal _margin;

    // Automatically computed values
    public decimal Capital => RawPrice * Quantity;
    public decimal Price => RawPrice + Margin;

    public string ExpirationDisplay => ExpirationDate?.ToString("yyyy-MM-dd") ?? "N/A";


}