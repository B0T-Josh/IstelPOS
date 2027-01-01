using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class InventoryViewModel : ViewModelBase
{
    private readonly DatabaseService _db;
    private readonly ObservableCollection<InventoryItem> _allItems = new();

    public ObservableCollection<InventoryItem> FilteredItems { get; } = new();

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _itemName = string.Empty;

    [ObservableProperty]
    private string _category = string.Empty;

    [ObservableProperty]
    private string _size = string.Empty;

    [ObservableProperty]
    private string _units = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? _expirationDate;

    [ObservableProperty]
    private string _brand = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewCapital))]
    private int _quantity = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewCapital))]
    [NotifyPropertyChangedFor(nameof(PreviewPrice))]
    private decimal _rawPrice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewPrice))]
    private decimal _margin;

    public decimal PreviewCapital => RawPrice * Quantity;
    public decimal PreviewPrice => RawPrice + Margin;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewMargin))]
    private decimal _capital;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewMargin))]
    private decimal _price;

    public decimal PreviewMargin => Price - Capital;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    [NotifyPropertyChangedFor(nameof(FormTitle))]
    [NotifyPropertyChangedFor(nameof(SaveButtonText))]
    private InventoryItem? _selectedItem;
    public bool IsEditing => SelectedItem is not null;
    public string FormTitle => IsEditing ? "Edit Item" : "Add New Item";
    public string SaveButtonText => IsEditing ? "Save Changes" : "Add Item";

    [ObservableProperty]
    private bool _isDeleteDialogVisible;

    [ObservableProperty]
    private string _deleteConfirmMessage = string.Empty;

    [RelayCommand]
    private void RequestDeleteSelectedItem()
    {
        if (SelectedItem is null)
            return;

        DeleteConfirmMessage = $"Are you sure you want to delete \"{SelectedItem.ItemName}\"? This cannot be undone.";
        IsDeleteDialogVisible = true;
    }

    [RelayCommand]
    private void ConfirmDeleteItem()
    {
        if (SelectedItem is not null)
        {
            _db.DeleteInventoryItem(SelectedItem.Id);
            _allItems.Remove(SelectedItem);
            ApplyFilter();
            ClearForm();
        }

        IsDeleteDialogVisible = false;
    }

    [RelayCommand]
    private void CancelDeleteItem()
    {
        IsDeleteDialogVisible = false;
    }

    public InventoryViewModel()
    {
        _db = new DatabaseService();
        LoadFromDatabase();
    }

    public void LoadFromDatabase()
    {
        _allItems.Clear();
        var rows = _db.GetAllInventoryItems();

        foreach (var item in rows)
            _allItems.Add(item);

        ApplyFilter();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    partial void OnSelectedItemChanged(InventoryItem? value)
    {
        if (value is null)
            return;

        ItemName = value.ItemName;
        Category = value.Category;
        Brand = value.Brand;
        Size = value.Size;
        Units = value.Units;
        ExpirationDate = value.ExpirationDate;
        Quantity = value.Quantity;
        RawPrice = value.RawPrice;
        Margin = value.Margin;
    }

    private void ApplyFilter()
    {
        FilteredItems.Clear();
        var query = SearchQuery.Trim();

        var matches = string.IsNullOrWhiteSpace(query)
            ? _allItems
            : _allItems.Where(i =>
                i.ItemName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.Brand.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.Category.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (var item in matches.OrderBy(i => i.Quantity).ThenBy(i => i.ItemName))
            FilteredItems.Add(item);
    }

    [RelayCommand]
    private void SaveItem()
    {
        if (string.IsNullOrWhiteSpace(ItemName))
            return;

        if (SelectedItem is not null)
        {
            SelectedItem.ItemName = ItemName.Trim();
            SelectedItem.Category = string.IsNullOrWhiteSpace(Category) ? "General" : Category.Trim();
            SelectedItem.Brand = Brand.Trim();
            SelectedItem.Size = Size.Trim();
            SelectedItem.Units = Units.Trim();
            SelectedItem.ExpirationDate = ExpirationDate;
            SelectedItem.Quantity = Quantity;
            SelectedItem.RawPrice = RawPrice;
            SelectedItem.Margin = Margin;

            _db.UpdateInventoryItem(SelectedItem);
        }
        else
        {
            var newItem = new InventoryItem
            {
                ItemName = ItemName.Trim(),
                Category = string.IsNullOrWhiteSpace(Category) ? "General" : Category.Trim(),
                Size = Size.Trim(),
                Units = Units.Trim(),
                Brand = Brand.Trim(),
                ExpirationDate = ExpirationDate,
                Quantity = Quantity,
                RawPrice = RawPrice,
                Margin = Margin
            };

            newItem.Id = _db.InsertInventoryItem(newItem);
            _allItems.Add(newItem);
        }

        ApplyFilter();
    }

    [RelayCommand]
    private void DeleteSelectedItem()
    {
        if (SelectedItem is null)
            return;

        _db.DeleteInventoryItem(SelectedItem.Id);
        _allItems.Remove(SelectedItem);
        ApplyFilter();
        ClearForm();
    }

    [RelayCommand]
    private void ClearForm()
    {
        SelectedItem = null;
        ItemName = string.Empty;
        Category = string.Empty;
        Size = string.Empty;
        Brand = string.Empty;
        Units = string.Empty;
        ExpirationDate = null;
        Quantity = 1;
        RawPrice = 0;
        Margin = 0;
    }
}