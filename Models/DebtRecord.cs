using System;
using System.Collections.Generic;
using System.Linq;

namespace IstelPOS.Models;

public class DebtRecord
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime LastPurchaseDate { get; set; } = DateTime.Now;
    public List<DebtItemEntry> Items { get; set; } = new();

    public decimal TotalDebt => Items.Sum(i => i.Total);
    public string LastPurchaseDisplay => LastPurchaseDate.ToString("yyyy-MM-dd hh:mm tt");
}

public class DebtItemEntry
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public DateTime BoughtAt { get; set; } = DateTime.Now;
    public int Quantity { get; set; }
    public decimal RawPrice { get; set; }
    public decimal Price { get; set; }
    public decimal UnitMargin { get; set; }

    // Computed per-entry values
    public decimal Margin => UnitMargin * Quantity;
    public decimal Total => Price * Quantity;

    public string BoughtAtDisplay => BoughtAt.ToString("yyyy-MM-dd hh:mm tt");
}