using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using IstelPOS.Models;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace IstelPOS.Data;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var folder = Path.Combine(appData, "IstelPOS");
        Directory.CreateDirectory(folder);

        var dbPath = Path.Combine(folder, "istelpos.db");
        _connectionString = $"Data Source={dbPath}";
        Initialize();
    }

    public SqliteConnection GetConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    private void Initialize()
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS InventoryItems (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            ItemName TEXT NOT NULL,
            Category TEXT,
            Size TEXT,
            Units TEXT,
            ExpirationDate TEXT,
            Quantity INTEGER NOT NULL,
            RawPrice REAL NOT NULL,
            Margin REAL NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Sales (
            TransactionId TEXT PRIMARY KEY,
            CreatedAt TEXT NOT NULL,
            TotalPrice REAL NOT NULL,
            AmountGiven REAL NOT NULL,
            Change REAL NOT NULL
        );

        CREATE TABLE IF NOT EXISTS SaleItems (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            TransactionId TEXT NOT NULL,
            CreatedAt TEXT NOT NULL,
            ItemId INTEGER NOT NULL,
            ItemName TEXT NOT NULL,
            Quantity INTEGER NOT NULL,
            UnitPrice REAL NOT NULL,
            Margin REAL NOT NULL,
            LineTotal REAL NOT NULL,
            FOREIGN KEY (TransactionId) REFERENCES Sales(TransactionId)
        );

        CREATE TABLE IF NOT EXISTS Debts (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            CustomerName TEXT NOT NULL UNIQUE COLLATE NOCASE,
            LastPurchaseDate TEXT NOT NULL,
            ItemsJson TEXT NOT NULL,
            TotalDebt REAL NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Shifts (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            OpenedAt TEXT NOT NULL,
            ClosedAt TEXT,
            OpeningCash REAL NOT NULL,
            CashSales REAL NOT NULL DEFAULT 0,
            ExpectedCash REAL NOT NULL DEFAULT 0,
            ActualCash REAL,
            Difference REAL,
            Status TEXT NOT NULL DEFAULT 'Open'
        );
        """;
        cmd.ExecuteNonQuery();
    }

    public List<InventoryItem> GetAllInventoryItems()
    {
        var items = new List<InventoryItem>();
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT Id, ItemName, Category, Size, Units, ExpirationDate, Quantity, RawPrice, Margin
        FROM InventoryItems
        ORDER BY ItemName ASC;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var expText = reader.IsDBNull(5) ? null : reader.GetString(5);
            DateTimeOffset? expDate = DateTimeOffset.TryParse(expText, out var parsed) ? parsed : null;

            items.Add(new InventoryItem
            {
                Id = reader.GetInt32(0),
                ItemName = reader.GetString(1),
                Category = reader.GetString(2),
                Size = reader.GetString(3),
                Units = reader.GetString(4),
                ExpirationDate = expDate,
                Quantity = reader.GetInt32(6),
                RawPrice = Convert.ToDecimal(reader.GetDouble(7)),
                Margin = Convert.ToDecimal(reader.GetDouble(8))
            });
        }

        return items;
    }

    public int InsertInventoryItem(InventoryItem item)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        INSERT INTO InventoryItems (ItemName, Category, Size, Units, ExpirationDate, Quantity, RawPrice, Margin)
        VALUES ($name, $category, $size, $units, $exp, $qty, $rawPrice, $margin);
        SELECT last_insert_rowid();
        """;

        cmd.Parameters.AddWithValue("$name", item.ItemName);
        cmd.Parameters.AddWithValue("$category", item.Category);
        cmd.Parameters.AddWithValue("$size", item.Size);
        cmd.Parameters.AddWithValue("$units", item.Units);
        cmd.Parameters.AddWithValue("$exp", item.ExpirationDate?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$qty", item.Quantity);
        cmd.Parameters.AddWithValue("$rawPrice", Convert.ToDouble(item.RawPrice));
        cmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));

        var result = cmd.ExecuteScalar();
        return Convert.ToInt32(result);
    }

    public void UpdateInventoryItem(InventoryItem item)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        UPDATE InventoryItems
        SET ItemName = $name,
            Category = $category,
            Size = $size,
            Units = $units,
            ExpirationDate = $exp,
            Quantity = $qty,
            RawPrice = $rawPrice,
            Margin = $margin
        WHERE Id = $id;
        """;

        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.Parameters.AddWithValue("$name", item.ItemName);
        cmd.Parameters.AddWithValue("$category", item.Category);
        cmd.Parameters.AddWithValue("$size", item.Size);
        cmd.Parameters.AddWithValue("$units", item.Units);
        cmd.Parameters.AddWithValue("$exp", item.ExpirationDate?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$qty", item.Quantity);
        cmd.Parameters.AddWithValue("$rawPrice", Convert.ToDouble(item.RawPrice));
        cmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));

        cmd.ExecuteNonQuery();
    }

    public void DeleteInventoryItem(int id)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM InventoryItems WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void DecrementStock(int itemId, int quantitySold)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        UPDATE InventoryItems
        SET Quantity = MAX(0, Quantity - $qty)
        WHERE Id = $id;
        """;
        cmd.Parameters.AddWithValue("$qty", quantitySold);
        cmd.Parameters.AddWithValue("$id", itemId);
        cmd.ExecuteNonQuery();
    }

    public List<SaleItemRecord> GetAllSaleItems()
    {
        var items = new List<SaleItemRecord>();

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT Id, TransactionId, CreatedAt, ItemId, ItemName, Quantity, UnitPrice, Margin
        FROM SaleItems
        ORDER BY CreatedAt DESC, Id DESC;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var qty = reader.GetInt32(5);
            var totalMargin = Convert.ToDecimal(reader.GetDouble(7));

            items.Add(new SaleItemRecord
            {
                Id = reader.GetInt32(0),
                TransactionId = reader.GetString(1),
                CreatedAt = DateTime.Parse(reader.GetString(2)),
                ItemId = reader.GetInt32(3),
                ItemName = reader.GetString(4),
                Quantity = qty,
                UnitPrice = Convert.ToDecimal(reader.GetDouble(6)),
                UnitMargin = qty > 0 ? totalMargin / qty : 0m
            });
        }

        return items;
    }

    public List<SaleRecord> GetAllSales()
    {
        var sales = new List<SaleRecord>();

        using var conn = GetConnection();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
            SELECT TransactionId, CreatedAt, TotalPrice, AmountGiven, Change
            FROM Sales
            ORDER BY CreatedAt DESC;
            """;

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                sales.Add(new SaleRecord
                {
                    TransactionId = reader.GetString(0),
                    CreatedAt = DateTime.Parse(reader.GetString(1)),
                    TotalPrice = Convert.ToDecimal(reader.GetDouble(2)),
                    AmountGiven = Convert.ToDecimal(reader.GetDouble(3)),
                    Change = Convert.ToDecimal(reader.GetDouble(4)),
                    Items = new List<SaleItemRecord>()
                });
            }
        }

        // Load items for each sale
        using (var itemCmd = conn.CreateCommand())
        {
            itemCmd.CommandText = """
            SELECT Id, TransactionId, CreatedAt, ItemId, ItemName, Quantity, UnitPrice, Margin
            FROM SaleItems;
            """;

            var lookup = sales.ToDictionary(s => s.TransactionId);
            using var reader = itemCmd.ExecuteReader();
            while (reader.Read())
            {
                var txnId = reader.GetString(1);
                if (lookup.TryGetValue(txnId, out var sale))
                {
                    var qty = reader.GetInt32(5);
                    var totalMargin = Convert.ToDecimal(reader.GetDouble(7));

                    sale.Items.Add(new SaleItemRecord
                    {
                        Id = reader.GetInt32(0),
                        TransactionId = txnId,
                        CreatedAt = DateTime.Parse(reader.GetString(2)),
                        ItemId = reader.GetInt32(3),
                        ItemName = reader.GetString(4),
                        Quantity = qty,
                        UnitPrice = Convert.ToDecimal(reader.GetDouble(6)),
                        UnitMargin = qty > 0 ? totalMargin / qty : 0m
                    });
                }
            }
        }

        return sales;
    }

    public void RecordSale(SaleRecord sale)
    {
        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        try
        {
            using (var saleCmd = conn.CreateCommand())
            {
                saleCmd.Transaction = tx;
                saleCmd.CommandText = """
                INSERT INTO Sales (TransactionId, CreatedAt, TotalPrice, AmountGiven, Change)
                VALUES ($txnId, $createdAt, $total, $given, $change);
                """;
                saleCmd.Parameters.AddWithValue("$txnId", sale.TransactionId);
                saleCmd.Parameters.AddWithValue("$createdAt", sale.CreatedAt.ToString("o"));
                saleCmd.Parameters.AddWithValue("$total", Convert.ToDouble(sale.TotalPrice));
                saleCmd.Parameters.AddWithValue("$given", Convert.ToDouble(sale.AmountGiven));
                saleCmd.Parameters.AddWithValue("$change", Convert.ToDouble(sale.Change));
                saleCmd.ExecuteNonQuery();
            }

            foreach (var item in sale.Items)
            {
                using (var itemCmd = conn.CreateCommand())
                {
                    itemCmd.Transaction = tx;
                    itemCmd.CommandText = """
                    INSERT INTO SaleItems (TransactionId, CreatedAt, ItemId, ItemName, Quantity, UnitPrice, Margin, LineTotal)
                    VALUES ($txnId, $createdAt, $itemId, $name, $qty, $unitPrice, $margin, $lineTotal);
                    """;
                    itemCmd.Parameters.AddWithValue("$txnId", sale.TransactionId);
                    itemCmd.Parameters.AddWithValue("$createdAt", sale.CreatedAt.ToString("o"));
                    itemCmd.Parameters.AddWithValue("$itemId", item.ItemId);
                    itemCmd.Parameters.AddWithValue("$name", item.ItemName);
                    itemCmd.Parameters.AddWithValue("$qty", item.Quantity);
                    itemCmd.Parameters.AddWithValue("$unitPrice", Convert.ToDouble(item.UnitPrice));
                    itemCmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));
                    itemCmd.Parameters.AddWithValue("$lineTotal", Convert.ToDouble(item.LineTotal));
                    itemCmd.ExecuteNonQuery();
                }

                using (var stockCmd = conn.CreateCommand())
                {
                    stockCmd.Transaction = tx;
                    stockCmd.CommandText = """
                    UPDATE InventoryItems
                    SET Quantity = MAX(0, Quantity - $qty)
                    WHERE Id = $id;
                    """;
                    stockCmd.Parameters.AddWithValue("$qty", item.Quantity);
                    stockCmd.Parameters.AddWithValue("$id", item.ItemId);
                    stockCmd.ExecuteNonQuery();
                }
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public List<DebtRecord> GetAllDebts()
    {
        var debts = new List<DebtRecord>();

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT Id, CustomerName, LastPurchaseDate, ItemsJson
        FROM Debts
        ORDER BY LastPurchaseDate DESC;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var json = reader.GetString(3);
            var items = JsonSerializer.Deserialize<List<DebtItemEntry>>(json) ?? new List<DebtItemEntry>();

            debts.Add(new DebtRecord
            {
                Id = reader.GetInt32(0),
                CustomerName = reader.GetString(1),
                LastPurchaseDate = DateTime.Parse(reader.GetString(2)),
                Items = items
            });
        }

        return debts;
    }

    public void AddOrAppendDebt(string customerName, List<DebtItemEntry> newItems)
    {
        var trimmedName = customerName.Trim();
        var now = DateTime.Now;

        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        try
        {
            int? existingId = null;
            var allItems = new List<DebtItemEntry>();

            using (var selectCmd = conn.CreateCommand())
            {
                selectCmd.Transaction = tx;
                selectCmd.CommandText = """
                SELECT Id, ItemsJson
                FROM Debts
                WHERE CustomerName = $name COLLATE NOCASE;
                """;
                selectCmd.Parameters.AddWithValue("$name", trimmedName);

                using var reader = selectCmd.ExecuteReader();
                if (reader.Read())
                {
                    existingId = reader.GetInt32(0);
                    var existingJson = reader.GetString(1);
                    allItems = JsonSerializer.Deserialize<List<DebtItemEntry>>(existingJson) ?? new List<DebtItemEntry>();
                }
            }

            allItems.AddRange(newItems);
            var updatedJson = JsonSerializer.Serialize(allItems);
            var updatedTotal = allItems.Sum(i => i.Total);

            if (existingId.HasValue)
            {
                using var updateCmd = conn.CreateCommand();
                updateCmd.Transaction = tx;
                updateCmd.CommandText = """
                UPDATE Debts
                SET LastPurchaseDate = $date,
                    ItemsJson = $json,
                    TotalDebt = $total
                WHERE Id = $id;
                """;
                updateCmd.Parameters.AddWithValue("$date", now.ToString("o"));
                updateCmd.Parameters.AddWithValue("$json", updatedJson);
                updateCmd.Parameters.AddWithValue("$total", Convert.ToDouble(updatedTotal));
                updateCmd.Parameters.AddWithValue("$id", existingId.Value);
                updateCmd.ExecuteNonQuery();
            }
            else
            {
                using var insertCmd = conn.CreateCommand();
                insertCmd.Transaction = tx;
                insertCmd.CommandText = """
                INSERT INTO Debts (CustomerName, LastPurchaseDate, ItemsJson, TotalDebt)
                VALUES ($name, $date, $json, $total);
                """;
                insertCmd.Parameters.AddWithValue("$name", trimmedName);
                insertCmd.Parameters.AddWithValue("$date", now.ToString("o"));
                insertCmd.Parameters.AddWithValue("$json", updatedJson);
                insertCmd.Parameters.AddWithValue("$total", Convert.ToDouble(updatedTotal));
                insertCmd.ExecuteNonQuery();
            }

            // Deduct stock from Inventory (does NOT add to Sales History yet)
            foreach (var item in newItems)
            {
                using var stockCmd = conn.CreateCommand();
                stockCmd.Transaction = tx;
                stockCmd.CommandText = """
                UPDATE InventoryItems
                SET Quantity = MAX(0, Quantity - $qty)
                WHERE Id = $id;
                """;
                stockCmd.Parameters.AddWithValue("$qty", item.Quantity);
                stockCmd.Parameters.AddWithValue("$id", item.ItemId);
                stockCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public void MarkDebtAsPaid(DebtRecord debt)
    {
        var now = DateTime.Now;
        var txnId = $"TXN-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        try
        {
            using (var saleCmd = conn.CreateCommand())
            {
                saleCmd.Transaction = tx;
                saleCmd.CommandText = """
                INSERT INTO Sales (TransactionId, CreatedAt, TotalPrice, AmountGiven, Change)
                VALUES ($txnId, $createdAt, $total, $given, $change);
                """;
                saleCmd.Parameters.AddWithValue("$txnId", txnId);
                saleCmd.Parameters.AddWithValue("$createdAt", now.ToString("o"));
                saleCmd.Parameters.AddWithValue("$total", Convert.ToDouble(debt.TotalDebt));
                saleCmd.Parameters.AddWithValue("$given", Convert.ToDouble(debt.TotalDebt));
                saleCmd.Parameters.AddWithValue("$change", 0.0);
                saleCmd.ExecuteNonQuery();
            }

            foreach (var item in debt.Items)
            {
                using var itemCmd = conn.CreateCommand();
                itemCmd.Transaction = tx;
                itemCmd.CommandText = """
                INSERT INTO SaleItems (TransactionId, CreatedAt, ItemId, ItemName, Quantity, UnitPrice, Margin, LineTotal)
                VALUES ($txnId, $createdAt, $itemId, $name, $qty, $unitPrice, $margin, $lineTotal);
                """;
                itemCmd.Parameters.AddWithValue("$txnId", txnId);
                itemCmd.Parameters.AddWithValue("$createdAt", now.ToString("o"));
                itemCmd.Parameters.AddWithValue("$itemId", item.ItemId);
                itemCmd.Parameters.AddWithValue("$name", item.ItemName);
                itemCmd.Parameters.AddWithValue("$qty", item.Quantity);
                itemCmd.Parameters.AddWithValue("$unitPrice", Convert.ToDouble(item.Price));
                itemCmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));
                itemCmd.Parameters.AddWithValue("$lineTotal", Convert.ToDouble(item.Total));
                itemCmd.ExecuteNonQuery();
            }

            using (var deleteCmd = conn.CreateCommand())
            {
                deleteCmd.Transaction = tx;
                deleteCmd.CommandText = "DELETE FROM Debts WHERE Id = $id;";
                deleteCmd.Parameters.AddWithValue("$id", debt.Id);
                deleteCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public StatisticsSnapshot GetStatistics(DateTime? startDate = null)
    {
        var stats = new StatisticsSnapshot();

        using var conn = GetConnection();

        // 1. Sales & Transactions for selected period
        using (var salesCmd = conn.CreateCommand())
        {
            if (startDate.HasValue)
            {
                salesCmd.CommandText = """
                SELECT COALESCE(SUM(TotalPrice), 0), COUNT(*)
                FROM Sales
                WHERE CreatedAt >= $start;
                """;
                salesCmd.Parameters.AddWithValue("$start", startDate.Value.ToString("o"));
            }
            else
            {
                salesCmd.CommandText = """
                SELECT COALESCE(SUM(TotalPrice), 0), COUNT(*)
                FROM Sales;
                """;
            }

            using var reader = salesCmd.ExecuteReader();
            if (reader.Read())
            {
                stats.TotalSales = Convert.ToDecimal(reader.GetDouble(0));
                stats.TotalTransactions = reader.GetInt32(1);
            }
        }

        // 2. Profit (Margin) & Units Sold from SaleItems
        using (var itemsCmd = conn.CreateCommand())
        {
            if (startDate.HasValue)
            {
                itemsCmd.CommandText = """
                SELECT COALESCE(SUM(Margin), 0), COALESCE(SUM(Quantity), 0)
                FROM SaleItems
                WHERE CreatedAt >= $start;
                """;
                itemsCmd.Parameters.AddWithValue("$start", startDate.Value.ToString("o"));
            }
            else
            {
                itemsCmd.CommandText = """
                SELECT COALESCE(SUM(Margin), 0), COALESCE(SUM(Quantity), 0)
                FROM SaleItems;
                """;
            }

            using var reader = itemsCmd.ExecuteReader();
            if (reader.Read())
            {
                stats.TotalProfit = Convert.ToDecimal(reader.GetDouble(0));
                stats.TotalUnitsSold = Convert.ToDecimal(reader.GetDouble(1));
            }
        }

        // 3. Collectible Debt (active unpaid utang)
        using (var debtCmd = conn.CreateCommand())
        {
            debtCmd.CommandText = "SELECT COALESCE(SUM(TotalDebt), 0) FROM Debts;";
            var result = debtCmd.ExecuteScalar();
            stats.CollectibleDebt = Convert.ToDecimal(result);
        }

        // 4. Inventory Capital & Health Counters
        var today = DateTime.Today;
        var soonLimit = today.AddDays(30);

        using (var invCmd = conn.CreateCommand())
        {
            invCmd.CommandText = "SELECT RawPrice, Quantity, ExpirationDate FROM InventoryItems;";
            using var reader = invCmd.ExecuteReader();
            while (reader.Read())
            {
                var rawPrice = Convert.ToDecimal(reader.GetDouble(0));
                var qty = reader.GetInt32(1);
                stats.TotalItemsCount++;

                if (qty > 0)
                {
                    stats.InStockCount++;
                    stats.TotalInventoryCapital += rawPrice * qty;
                }
                else
                {
                    stats.OutOfStockCount++;
                }

                if (!reader.IsDBNull(2))
                {
                    var expStr = reader.GetString(2);
                    if (DateTime.TryParse(expStr, out var expDate))
                    {
                        if (expDate.Date < today)
                            stats.ExpiredCount++;
                        else if (expDate.Date <= soonLimit)
                            stats.ExpiringSoonCount++;
                    }
                }
            }
        }

        return stats;
    }

    public ShiftRecord? GetActiveShift()
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT Id, OpenedAt, ClosedAt, OpeningCash, CashSales, ExpectedCash, ActualCash, Difference, Status
        FROM Shifts
        WHERE Status = 'Open'
        ORDER BY Id DESC
        LIMIT 1;
        """;

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        var shift = new ShiftRecord
        {
            Id = reader.GetInt32(0),
            OpenedAt = DateTime.Parse(reader.GetString(1)),
            ClosedAt = reader.IsDBNull(2) ? null : DateTime.Parse(reader.GetString(2)),
            OpeningCash = Convert.ToDecimal(reader.GetDouble(3)),
            ActualCash = reader.IsDBNull(6) ? null : Convert.ToDecimal(reader.GetDouble(6)),
            Difference = reader.IsDBNull(7) ? null : Convert.ToDecimal(reader.GetDouble(7)),
            Status = reader.GetString(8)
        };

        // Always compute live cash sales since the shift opened
        shift.CashSales = GetSalesTotalSince(shift.OpenedAt);
        shift.ExpectedCash = shift.OpeningCash + shift.CashSales;

        return shift;
    }

    public decimal GetSalesTotalSince(DateTime since)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT COALESCE(SUM(TotalPrice), 0)
        FROM Sales
        WHERE CreatedAt >= $since;
        """;
        cmd.Parameters.AddWithValue("$since", since.ToString("o"));

        var result = cmd.ExecuteScalar();
        return Convert.ToDecimal(result);
    }

    public ShiftRecord OpenShift(decimal openingCash)
    {
        var now = DateTime.Now;

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        INSERT INTO Shifts (OpenedAt, OpeningCash, CashSales, ExpectedCash, Status)
        VALUES ($openedAt, $openingCash, 0, $openingCash, 'Open');
        SELECT last_insert_rowid();
        """;
        cmd.Parameters.AddWithValue("$openedAt", now.ToString("o"));
        cmd.Parameters.AddWithValue("$openingCash", Convert.ToDouble(openingCash));

        var id = Convert.ToInt32(cmd.ExecuteScalar());

        return new ShiftRecord
        {
            Id = id,
            OpenedAt = now,
            OpeningCash = openingCash,
            CashSales = 0,
            ExpectedCash = openingCash,
            Status = "Open"
        };
    }

    public ShiftRecord CloseShift(ShiftRecord shift, decimal actualCash)
    {
        var now = DateTime.Now;
        var cashSales = GetSalesTotalSince(shift.OpenedAt);
        var expectedCash = shift.OpeningCash + cashSales;
        var difference = actualCash - expectedCash;

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        UPDATE Shifts
        SET ClosedAt = $closedAt,
            CashSales = $cashSales,
            ExpectedCash = $expectedCash,
            ActualCash = $actualCash,
            Difference = $difference,
            Status = 'Closed'
        WHERE Id = $id;
        """;
        cmd.Parameters.AddWithValue("$closedAt", now.ToString("o"));
        cmd.Parameters.AddWithValue("$cashSales", Convert.ToDouble(cashSales));
        cmd.Parameters.AddWithValue("$expectedCash", Convert.ToDouble(expectedCash));
        cmd.Parameters.AddWithValue("$actualCash", Convert.ToDouble(actualCash));
        cmd.Parameters.AddWithValue("$difference", Convert.ToDouble(difference));
        cmd.Parameters.AddWithValue("$id", shift.Id);
        cmd.ExecuteNonQuery();

        shift.ClosedAt = now;
        shift.CashSales = cashSales;
        shift.ExpectedCash = expectedCash;
        shift.ActualCash = actualCash;
        shift.Difference = difference;
        shift.Status = "Closed";
        return shift;
    }

    public List<ShiftRecord> GetAllShifts()
    {
        var shifts = new List<ShiftRecord>();

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT Id, OpenedAt, ClosedAt, OpeningCash, CashSales, ExpectedCash, ActualCash, Difference, Status
        FROM Shifts
        ORDER BY Id DESC;
        """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var shift = new ShiftRecord
            {
                Id = reader.GetInt32(0),
                OpenedAt = DateTime.Parse(reader.GetString(1)),
                ClosedAt = reader.IsDBNull(2) ? null : DateTime.Parse(reader.GetString(2)),
                OpeningCash = Convert.ToDecimal(reader.GetDouble(3)),
                CashSales = Convert.ToDecimal(reader.GetDouble(4)),
                ExpectedCash = Convert.ToDecimal(reader.GetDouble(5)),
                ActualCash = reader.IsDBNull(6) ? null : Convert.ToDecimal(reader.GetDouble(6)),
                Difference = reader.IsDBNull(7) ? null : Convert.ToDecimal(reader.GetDouble(7)),
                Status = reader.GetString(8)
            };

            // Keep live totals fresh for an active open shift
            if (shift.Status == "Open")
            {
                shift.CashSales = GetSalesTotalSince(shift.OpenedAt);
                shift.ExpectedCash = shift.OpeningCash + shift.CashSales;
            }

            shifts.Add(shift);
        }

        return shifts;
    }
    public decimal GetLastClosingCash()
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
        SELECT ActualCash
        FROM Shifts
        WHERE Status = 'Closed' AND ActualCash IS NOT NULL
        ORDER BY Id DESC
        LIMIT 1;
        """;

        var result = cmd.ExecuteScalar();
        return result is null or DBNull ? 0m : Convert.ToDecimal(result);
    }
}