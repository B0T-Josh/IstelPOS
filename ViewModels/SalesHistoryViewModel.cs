using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class SalesHistoryViewModel : ViewModelBase
{
    private readonly DatabaseService _db = new();
    private List<SaleItemRecord> _allItems = new();
    private bool _suppressCalendarSync;

    public ObservableCollection<SaleItemRecord> FilteredItems { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDateDisplay))]
    private string _dateFilter = "All";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDateDisplay))]
    private DateTime _calendarDisplayDate = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDateDisplay))]
    private DateTime? _selectedDate;

    public string SelectedDateDisplay
    {
        get
        {
            if (SelectedDate.HasValue)
                return SelectedDate.Value.ToString("MMM dd, yyyy");

            if (DateFilter == "Month")
                return CalendarDisplayDate.ToString("MMM yyyy");

            return string.Empty;
        }
    }

    [ObservableProperty]
    private decimal _totalRevenue;

    [ObservableProperty]
    private decimal _totalMargin;

    public SalesHistoryViewModel()
    {
        LoadFromDatabase();
    }

    public void LoadFromDatabase()
    {
        _allItems = _db.GetAllSaleItems();
        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnDateFilterChanged(string value) => ApplyFilter();

    partial void OnCalendarDisplayDateChanged(DateTime value)
    {
        if (_suppressCalendarSync)
            return;

        _suppressCalendarSync = true;
        SelectedDate = null;
        DateFilter = "Month";
        _suppressCalendarSync = false;

        ApplyFilter();
    }

    partial void OnSelectedDateChanged(DateTime? value)
    {
        if (_suppressCalendarSync)
            return;

        if (value.HasValue)
        {
            DateFilter = "Custom";
        }
        else if (DateFilter == "Custom")
        {
            DateFilter = "Month";
        }

        ApplyFilter();
    }

    [RelayCommand]
    private void SetDateFilter(string filter)
    {
        _suppressCalendarSync = true;
        SelectedDate = null;
        if (filter == "Month")
            CalendarDisplayDate = DateTime.Today;
        DateFilter = filter;
        _suppressCalendarSync = false;

        ApplyFilter();
    }

    [RelayCommand]
    private void ClearDateFilter()
    {
        _suppressCalendarSync = true;
        SelectedDate = null;
        CalendarDisplayDate = DateTime.Today;
        DateFilter = "All";
        _suppressCalendarSync = false;

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = _allItems.AsEnumerable();
        var today = DateTime.Today;

        if (SelectedDate.HasValue)
        {
            var targetDate = SelectedDate.Value.Date;
            query = query.Where(i => i.CreatedAt.Date == targetDate);
        }
        else
        {
            query = DateFilter switch
            {
                "Today" => query.Where(i => i.CreatedAt.Date == today),
                "Week" => query.Where(i => i.CreatedAt.Date >= today.AddDays(-6)),
                "Month" => query.Where(i =>
                    i.CreatedAt.Year == CalendarDisplayDate.Year &&
                    i.CreatedAt.Month == CalendarDisplayDate.Month),
                _ => query
            };
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(i =>
                i.TransactionId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                i.ItemName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (i.CashierName?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }

        var results = query.ToList();

        FilteredItems.Clear();
        foreach (var item in results)
            FilteredItems.Add(item);

        TotalRevenue = results.Sum(i => i.LineTotal);
        TotalMargin = results.Sum(i => i.Margin);
    }
}