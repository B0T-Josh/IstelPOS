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
    private DateTime? _selectedDate;

    public string SelectedDateDisplay => SelectedDate.HasValue
        ? SelectedDate.Value.ToString("MMM dd, yyyy")
        : string.Empty;

    [ObservableProperty]
    private StatisticsSnapshot _stats = new();

    public StatisticsViewModel()
    {
        LoadFromDatabase();
    }

    partial void OnSelectedPeriodChanged(string value)
    {
        if (SelectedDate.HasValue)
            SelectedDate = null;

        LoadFromDatabase();
    }

    partial void OnSelectedDateChanged(DateTime? value) => LoadFromDatabase();

    [RelayCommand]
    private void ClearDateFilter()
    {
        SelectedDate = null;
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