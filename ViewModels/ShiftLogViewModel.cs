using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class ShiftLogViewModel : ViewModelBase
{
    private readonly DatabaseService _db = new();

    private List<ShiftRecord> _allShifts = new();

    public ObservableCollection<ShiftRecord> FilteredShifts { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private int _totalShifts;

    public ShiftLogViewModel()
    {
        LoadFromDatabase();
    }

    [RelayCommand]
    public void LoadFromDatabase()
    {
        _allShifts = _db.GetAllShifts();
        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var query = _allShifts.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(s =>
                s.DateDisplay.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.StatusDisplay.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (s.CashierName?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }

        var results = query.ToList();
        FilteredShifts.Clear();
        foreach (var shift in results)
            FilteredShifts.Add(shift);

        TotalShifts = results.Count;
    }
}