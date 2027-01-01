using System;
using System.Collections.Generic;

namespace IstelPOS.Models;

public class SaleRecord
{
    public string TransactionId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public decimal TotalPrice { get; set; }
    public decimal AmountGiven { get; set; }
    public decimal Change { get; set; }
    public List<SaleItemRecord> Items { get; set; } = new();
    public string CashierName { get; set; } = string.Empty;

    public string CreatedAtDisplay => CreatedAt.ToString("yyyy-MM-dd hh:mm tt");
}

public class SaleItemRecord
{
    public int Id { get; set; }
    public string TransactionId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitMargin { get; set; }

    // Computed per-row values
    public decimal Margin => UnitMargin * Quantity;
    public decimal LineTotal => UnitPrice * Quantity;
    public string CashierName { get; set; } = string.Empty;

    public string CreatedAtDisplay => CreatedAt.ToString("yyyy-MM-dd hh:mm tt");
}