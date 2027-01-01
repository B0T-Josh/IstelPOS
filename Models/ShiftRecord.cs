using System;

namespace IstelPOS.Models;

public class ShiftRecord
{
    public int Id { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.Now;
    public DateTime? ClosedAt { get; set; }
    public decimal OpeningCash { get; set; }
    public decimal CashSales { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal? ActualCash { get; set; }
    public decimal? Difference { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public string Status { get; set; } = "Open"; // "Open" or "Closed"

    public string DateDisplay => OpenedAt.ToString("yyyy-MM-dd");
    public string OpenCloseTimeDisplay => ClosedAt.HasValue
        ? $"{OpenedAt:hh:mm tt} – {ClosedAt.Value:hh:mm tt}"
        : $"{OpenedAt:hh:mm tt} – Open";

    public string ActualCashDisplay => ActualCash.HasValue ? $"₱{ActualCash.Value:N2}" : "—";
    public string DifferenceDisplay => Difference.HasValue ? $"₱{Difference.Value:N2}" : "—";
    public string StatusDisplay => Status == "Open" ? "Open" : "Closed";
}