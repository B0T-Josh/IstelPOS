using CommunityToolkit.Mvvm.ComponentModel;

namespace IstelPOS.Models;

public partial class CartItem : ObservableObject
{
    public int ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public decimal UnitPrice { get; init; }
    public int AvailableStock { get; init; }
    public decimal UnitMargin { get; set; }
    public decimal RawPrice { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LineTotal))]
    private int _quantity = 1;

    public decimal LineTotal => UnitPrice * Quantity;
}