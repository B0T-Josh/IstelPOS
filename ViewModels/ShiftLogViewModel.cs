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
    private bool _suppressCalendarSync;

    public ObservableCollection<ShiftRecord> FilteredShifts { get; } = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedDateDisplay))]
    private bool _isCustomMonthFilter;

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

            if (IsCustomMonthFilter)
                return CalendarDisplayDate.ToString("MMM yyyy");

            return string.Empty;
        }
    }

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

    partial void OnCalendarDisplayDateChanged(DateTime value)
    {
        if (_suppressCalendarSync)
            return;

        _suppressCalendarSync = true;
        SelectedDate = null;
        IsCustomMonthFilter = true;
        _suppressCalendarSync = false;

        ApplyFilter();
    }

    partial void OnSelectedDateChanged(DateTime? value)
    {
        if (_suppressCalendarSync)
            return;

        if (!value.HasValue)
        {
            // When unselecting a day, fall back to the displayed month
            IsCustomMonthFilter = true;
        }

        ApplyFilter();
    }

    [RelayCommand]
    private void ClearDateFilter()
    {
        _suppressCalendarSync = true;
        SelectedDate = null;
        IsCustomMonthFilter = false;
        CalendarDisplayDate = DateTime.Today;
        _suppressCalendarSync = false;

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = _allShifts.AsEnumerable();

        if (SelectedDate.HasValue)
        {
            var targetDate = SelectedDate.Value.Date;
            query = query.Where(s => s.OpenedAt.Date == targetDate);
        }
        else if (IsCustomMonthFilter)
        {
            query = query.Where(s =>
                s.OpenedAt.Year == CalendarDisplayDate.Year &&
                s.OpenedAt.Month == CalendarDisplayDate.Month);
        }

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