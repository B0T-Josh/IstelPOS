using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class DebtListViewModel : ViewModelBase
{
    private readonly DatabaseService _db = new();
    private List<DebtRecord> _allDebts = new();

    public ObservableCollection<DebtRecord> FilteredDebts { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private decimal _totalOutstanding;

    public DebtListViewModel()
    {
        LoadFromDatabase();
    }

    public void LoadFromDatabase()
    {
        _allDebts = _db.GetAllDebts();
        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private void MarkAsPaid(DebtRecord? debt)
    {
        if (debt is null)
            return;

        _db.MarkDebtAsPaid(debt);
        LoadFromDatabase();
    }

    private void ApplyFilter()
    {
        var query = _allDebts.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(d =>
                d.CustomerName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.Items.Any(i => i.ItemName.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var results = query.ToList();

        FilteredDebts.Clear();
        foreach (var debt in results)
            FilteredDebts.Add(debt);

        TotalOutstanding = results.Sum(d => d.TotalDebt);
    }
}