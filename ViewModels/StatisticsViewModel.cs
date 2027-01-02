using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IstelPOS.Data;
using IstelPOS.Models;

namespace IstelPOS.ViewModels;

public partial class StatisticsViewModel : ViewModelBase
{
    private readonly DatabaseService _db = new();
    private bool _suppressCalendarSync;

    public ObservableCollection<string> PeriodOptions { get; } = new()
    {
        "Today",
        "Last 7 Days",
        "This Month",
        "All Time"
    };

    [ObservableProperty]
    private string _selectedPeriod = "Today";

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
    private StatisticsSnapshot _stats = new();

    public StatisticsViewModel()
    {
        LoadFromDatabase();
    }

    partial void OnSelectedPeriodChanged(string value)
    {
        if (_suppressCalendarSync)
            return;

        _suppressCalendarSync = true;
        SelectedDate = null;
        IsCustomMonthFilter = false;
        _suppressCalendarSync = false;

        LoadFromDatabase();
    }

    partial void OnCalendarDisplayDateChanged(DateTime value)
    {
        if (_suppressCalendarSync)
            return;

        _suppressCalendarSync = true;
        SelectedDate = null;
        IsCustomMonthFilter = true;
        _suppressCalendarSync = false;

        LoadFromDatabase();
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

        LoadFromDatabase();
    }

    [RelayCommand]
    private void ClearDateFilter()
    {
        _suppressCalendarSync = true;
        SelectedDate = null;
        IsCustomMonthFilter = false;
        CalendarDisplayDate = DateTime.Today;
        _suppressCalendarSync = false;

        LoadFromDatabase();
    }

    [RelayCommand]
    public void LoadFromDatabase()
    {
        if (SelectedDate.HasValue)
        {
            var start = SelectedDate.Value.Date;
            var end = start.AddDays(1);
            Stats = _db.GetStatistics(start, end);
            return;
        }

        if (IsCustomMonthFilter)
        {
            var monthStart = new DateTime(CalendarDisplayDate.Year, CalendarDisplayDate.Month, 1);
            var monthEnd = monthStart.AddMonths(1);
            Stats = _db.GetStatistics(monthStart, monthEnd);
            return;
        }

        var today = DateTime.Today;
        DateTime? startDate = SelectedPeriod switch
        {
            "Today" => today,
            "Last 7 Days" => today.AddDays(-6),
            "This Month" => new DateTime(today.Year, today.Month, 1),
            _ => null
        };

        Stats = _db.GetStatistics(startDate);
    }
}