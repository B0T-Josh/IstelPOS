using System;

namespace IstelPOS.Models;

public class StatisticsSnapshot
{
    public decimal TotalSales { get; set; }
    public decimal TotalProfit { get; set; }
    public int TotalTransactions { get; set; }
    public decimal TotalUnitsSold { get; set; }

    // Inventory & Debt (live snapshot)
    public decimal TotalInventoryCapital { get; set; }
    public decimal CollectibleDebt { get; set; }
    public int TotalItemsCount { get; set; }
    public int InStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public int ExpiredCount { get; set; }
    public int ExpiringSoonCount { get; set; }

    // Computed from your spreadsheet rules
    public decimal MarginPercent => TotalSales > 0 ? (TotalProfit / TotalSales) * 100m : 0m;
    public decimal CapitalToReturn => Math.Max(0m, TotalSales - TotalProfit);
    public decimal AdditionalCapital => Math.Max(0m, TotalProfit * 0.25m);      // 25% reinvestment
    public decimal AllowableToSpend => Math.Max(0m, TotalProfit - AdditionalCapital); // 75% spendable
    public decimal CapitalBackTotal => CapitalToReturn + AdditionalCapital;
    public decimal StoreValuation => TotalInventoryCapital + CapitalToReturn;
}