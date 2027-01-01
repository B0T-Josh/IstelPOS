using System;
using System.Collections.Generic;
using System.IO;
using IstelPOS.Models;
using Microsoft.Data.Sqlite;

namespace IstelPOS.Data;

public class DatabaseService
{
    private readonly string _connectionString;

    public DatabaseService(string dbPath = "istelpos.db")
    {
        var fullPath = Path.IsPathRooted(dbPath)
            ? dbPath
            : Path.Combine(AppContext.BaseDirectory, dbPath);

        _connectionString = $"Data Source={fullPath}";
        Initialize();
    }

    private SqliteConnection GetConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        return conn;
    }

    public void Initialize()
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS Inventory (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ItemName TEXT NOT NULL,
                Category TEXT NOT NULL DEFAULT '',
                Size TEXT NOT NULL DEFAULT '',
                Units TEXT NOT NULL DEFAULT '',
                Brand TEXT NOT NULL DEFAULT '',
                ExpirationDate TEXT,
                Quantity INTEGER NOT NULL DEFAULT 0,
                RawPrice REAL NOT NULL DEFAULT 0,
                Margin REAL NOT NULL DEFAULT 0,
                Price REAL NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Sales (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                InventoryItemId INTEGER,
                ItemName TEXT NOT NULL,
                Category TEXT NOT NULL DEFAULT '',
                Quantity INTEGER NOT NULL,
                RawPrice REAL NOT NULL,
                Price REAL NOT NULL,
                Margin REAL NOT NULL,
                TotalPrice REAL NOT NULL,
                TotalProfit REAL NOT NULL,
                PaymentMethod TEXT NOT NULL DEFAULT 'Cash',
                CashierName TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Debts (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CustomerName TEXT NOT NULL,
                InventoryItemId INTEGER,
                ItemName TEXT NOT NULL,
                Category TEXT NOT NULL DEFAULT '',
                Quantity INTEGER NOT NULL,
                RawPrice REAL NOT NULL,
                Price REAL NOT NULL,
                Margin REAL NOT NULL,
                TotalPrice REAL NOT NULL,
                CreatedAt TEXT NOT NULL,
                Status TEXT NOT NULL DEFAULT 'Unpaid',
                PaidAt TEXT
            );

            CREATE TABLE IF NOT EXISTS Shifts (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OpenedAt TEXT NOT NULL,
                ClosedAt TEXT,
                CashierName TEXT NOT NULL DEFAULT '',
                OpeningCash REAL NOT NULL,
                CashSales REAL NOT NULL DEFAULT 0,
                ExpectedCash REAL NOT NULL DEFAULT 0,
                ActualCash REAL,
                Difference REAL,
                Status TEXT NOT NULL DEFAULT 'Open'
            );
            """;

        cmd.ExecuteNonQuery();

        string[] migrations =
        {
            "ALTER TABLE Inventory ADD COLUMN Brand TEXT NOT NULL DEFAULT '';",
            "ALTER TABLE Sales ADD COLUMN CashierName TEXT NOT NULL DEFAULT '';",
            "ALTER TABLE Shifts ADD COLUMN CashierName TEXT NOT NULL DEFAULT '';"
        };

        foreach (var sql in migrations)
        {
            try
            {
                using var alterCmd = conn.CreateCommand();
                alterCmd.CommandText = sql;
                alterCmd.ExecuteNonQuery();
            }
            catch (SqliteException)
            {
                // Column already exists — safe to ignore
            }
        }
    }

    // =========================================================================
    // INVENTORY
    // =========================================================================

    public List<InventoryItem> GetAllInventory()
    {
        var items = new List<InventoryItem>();
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, ItemName, Brand, Category, Size, Units, ExpirationDate, Quantity, RawPrice, Margin, Price
            FROM Inventory
            ORDER BY ItemName ASC;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new InventoryItem
            {
                Id = reader.GetInt32(0),
                ItemName = reader.GetString(1),
                Brand = reader.GetString(2),
                Category = reader.GetString(3),
                Size = reader.GetString(4),
                Units = reader.GetString(5),
                ExpirationDate = reader.IsDBNull(6) ? null : DateTimeOffset.Parse(reader.GetString(6)),
                Quantity = reader.GetInt32(7),
                RawPrice = Convert.ToDecimal(reader.GetDouble(8)),
                Margin = Convert.ToDecimal(reader.GetDouble(9))
            });
        }

        return items;
    }

    public int AddInventoryItem(InventoryItem item)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Inventory (ItemName, Brand, Category, Size, Units, ExpirationDate, Quantity, RawPrice, Margin, Price)
            VALUES ($name, $brand, $cat, $size, $units, $exp, $qty, $raw, $margin, $price);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name", item.ItemName);
        cmd.Parameters.AddWithValue("$brand", item.Brand ?? string.Empty);
        cmd.Parameters.AddWithValue("$cat", item.Category ?? string.Empty);
        cmd.Parameters.AddWithValue("$size", item.Size ?? string.Empty);
        cmd.Parameters.AddWithValue("$units", item.Units ?? string.Empty);
        cmd.Parameters.AddWithValue("$exp", item.ExpirationDate.HasValue ? item.ExpirationDate.Value.ToString("o") : DBNull.Value);
        cmd.Parameters.AddWithValue("$qty", item.Quantity);
        cmd.Parameters.AddWithValue("$raw", Convert.ToDouble(item.RawPrice));
        cmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));
        cmd.Parameters.AddWithValue("$price", Convert.ToDouble(item.RawPrice + item.Margin));

        var id = Convert.ToInt32(cmd.ExecuteScalar());
        item.Id = id;
        return id;
    }

    public int InsertInventoryItem(InventoryItem item) => AddInventoryItem(item);

    public void UpdateInventoryItem(InventoryItem item)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Inventory
            SET ItemName = $name,
                Brand = $brand,
                Category = $cat,
                Size = $size,
                Units = $units,
                ExpirationDate = $exp,
                Quantity = $qty,
                RawPrice = $raw,
                Margin = $margin,
                Price = $price
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", item.Id);
        cmd.Parameters.AddWithValue("$name", item.ItemName);
        cmd.Parameters.AddWithValue("$brand", item.Brand ?? string.Empty);
        cmd.Parameters.AddWithValue("$cat", item.Category ?? string.Empty);
        cmd.Parameters.AddWithValue("$size", item.Size ?? string.Empty);
        cmd.Parameters.AddWithValue("$units", item.Units ?? string.Empty);
        cmd.Parameters.AddWithValue("$exp", item.ExpirationDate.HasValue ? item.ExpirationDate.Value.ToString("o") : DBNull.Value);
        cmd.Parameters.AddWithValue("$qty", item.Quantity);
        cmd.Parameters.AddWithValue("$raw", Convert.ToDouble(item.RawPrice));
        cmd.Parameters.AddWithValue("$margin", Convert.ToDouble(item.Margin));
        cmd.Parameters.AddWithValue("$price", Convert.ToDouble(item.RawPrice + item.Margin));
        cmd.ExecuteNonQuery();
    }

    public void DeleteInventoryItem(int id)
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Inventory WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // =========================================================================
    // SALES
    // =========================================================================

    public void RecordSale(
        int? inventoryItemId,
        string itemName,
        string category,
        int quantity,
        decimal rawPrice,
        decimal price,
        decimal margin,
        string paymentMethod = "Cash",
        string cashierName = "")
    {
        var now = DateTime.Now;
        var totalPrice = price * quantity;
        var totalProfit = margin * quantity;
        var resolvedCashier = string.IsNullOrWhiteSpace(cashierName)
            ? GetActiveShift()?.CashierName ?? string.Empty
            : cashierName.Trim();

        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        using (var insertCmd = conn.CreateCommand())
        {
            insertCmd.Transaction = tx;
            insertCmd.CommandText = """
                INSERT INTO Sales (InventoryItemId, ItemName, Category, Quantity, RawPrice, Price, Margin, TotalPrice, TotalProfit, PaymentMethod, CashierName, CreatedAt)
                VALUES ($invId, $name, $cat, $qty, $raw, $price, $margin, $totalPrice, $totalProfit, $payment, $cashier, $createdAt);
                """;
            insertCmd.Parameters.AddWithValue("$invId", inventoryItemId.HasValue ? inventoryItemId.Value : DBNull.Value);
            insertCmd.Parameters.AddWithValue("$name", itemName);
            insertCmd.Parameters.AddWithValue("$cat", category ?? string.Empty);
            insertCmd.Parameters.AddWithValue("$qty", quantity);
            insertCmd.Parameters.AddWithValue("$raw", Convert.ToDouble(rawPrice));
            insertCmd.Parameters.AddWithValue("$price", Convert.ToDouble(price));
            insertCmd.Parameters.AddWithValue("$margin", Convert.ToDouble(margin));
            insertCmd.Parameters.AddWithValue("$totalPrice", Convert.ToDouble(totalPrice));
            insertCmd.Parameters.AddWithValue("$totalProfit", Convert.ToDouble(totalProfit));
            insertCmd.Parameters.AddWithValue("$payment", paymentMethod);
            insertCmd.Parameters.AddWithValue("$cashier", resolvedCashier);
            insertCmd.Parameters.AddWithValue("$createdAt", now.ToString("o"));
            insertCmd.ExecuteNonQuery();
        }

        if (inventoryItemId.HasValue)
        {
            using var stockCmd = conn.CreateCommand();
            stockCmd.Transaction = tx;
            stockCmd.CommandText = """
                UPDATE Inventory
                SET Quantity = MAX(0, Quantity - $qty)
                WHERE Id = $invId;
                """;
            stockCmd.Parameters.AddWithValue("$qty", quantity);
            stockCmd.Parameters.AddWithValue("$invId", inventoryItemId.Value);
            stockCmd.ExecuteNonQuery();
        }

        tx.Commit();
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
        return result is null or DBNull ? 0m : Convert.ToDecimal(result);
    }

    // =========================================================================
    // DEBTS (UTANG)
    // =========================================================================

    public void RecordDebt(string customerName, int? inventoryItemId, string itemName, string category, int quantity, decimal rawPrice, decimal price, decimal margin)
    {
        var now = DateTime.Now;
        var totalPrice = price * quantity;

        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        using (var insertCmd = conn.CreateCommand())
        {
            insertCmd.Transaction = tx;
            insertCmd.CommandText = """
                INSERT INTO Debts (CustomerName, InventoryItemId, ItemName, Category, Quantity, RawPrice, Price, Margin, TotalPrice, CreatedAt, Status)
                VALUES ($customer, $invId, $name, $cat, $qty, $raw, $price, $margin, $totalPrice, $createdAt, 'Unpaid');
                """;
            insertCmd.Parameters.AddWithValue("$customer", customerName.Trim());
            insertCmd.Parameters.AddWithValue("$invId", inventoryItemId.HasValue ? inventoryItemId.Value : DBNull.Value);
            insertCmd.Parameters.AddWithValue("$name", itemName);
            insertCmd.Parameters.AddWithValue("$cat", category ?? string.Empty);
            insertCmd.Parameters.AddWithValue("$qty", quantity);
            insertCmd.Parameters.AddWithValue("$raw", Convert.ToDouble(rawPrice));
            insertCmd.Parameters.AddWithValue("$price", Convert.ToDouble(price));
            insertCmd.Parameters.AddWithValue("$margin", Convert.ToDouble(margin));
            insertCmd.Parameters.AddWithValue("$totalPrice", Convert.ToDouble(totalPrice));
            insertCmd.Parameters.AddWithValue("$createdAt", now.ToString("o"));
            insertCmd.ExecuteNonQuery();
        }

        if (inventoryItemId.HasValue)
        {
            using var stockCmd = conn.CreateCommand();
            stockCmd.Transaction = tx;
            stockCmd.CommandText = """
                UPDATE Inventory
                SET Quantity = MAX(0, Quantity - $qty)
                WHERE Id = $invId;
                """;
            stockCmd.Parameters.AddWithValue("$qty", quantity);
            stockCmd.Parameters.AddWithValue("$invId", inventoryItemId.Value);
            stockCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void MarkDebtAsPaid(int debtId)
    {
        var now = DateTime.Now;
        var cashierName = GetActiveShift()?.CashierName ?? string.Empty;

        using var conn = GetConnection();
        using var tx = conn.BeginTransaction();

        int? invId = null;
        string itemName;
        string category;
        int qty;
        decimal rawPrice;
        decimal price;
        decimal margin;
        decimal totalPrice;

        using (var selectCmd = conn.CreateCommand())
        {
            selectCmd.Transaction = tx;
            selectCmd.CommandText = """
                SELECT InventoryItemId, ItemName, Category, Quantity, RawPrice, Price, Margin, TotalPrice
                FROM Debts
                WHERE Id = $id AND Status = 'Unpaid';
                """;
            selectCmd.Parameters.AddWithValue("$id", debtId);

            using var reader = selectCmd.ExecuteReader();
            if (!reader.Read())
                return;

            invId = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            itemName = reader.GetString(1);
            category = reader.GetString(2);
            qty = reader.GetInt32(3);
            rawPrice = Convert.ToDecimal(reader.GetDouble(4));
            price = Convert.ToDecimal(reader.GetDouble(5));
            margin = Convert.ToDecimal(reader.GetDouble(6));
            totalPrice = Convert.ToDecimal(reader.GetDouble(7));
        }

        // Convert debt into an official Sale record (stock was already deducted when utang was logged)
        using (var saleCmd = conn.CreateCommand())
        {
            saleCmd.Transaction = tx;
            saleCmd.CommandText = """
                INSERT INTO Sales (InventoryItemId, ItemName, Category, Quantity, RawPrice, Price, Margin, TotalPrice, TotalProfit, PaymentMethod, CashierName, CreatedAt)
                VALUES ($invId, $name, $cat, $qty, $raw, $price, $margin, $totalPrice, $totalProfit, 'Debt Payment', $cashier, $createdAt);
                """;
            saleCmd.Parameters.AddWithValue("$invId", invId.HasValue ? invId.Value : DBNull.Value);
            saleCmd.Parameters.AddWithValue("$name", itemName);
            saleCmd.Parameters.AddWithValue("$cat", category);
            saleCmd.Parameters.AddWithValue("$qty", qty);
            saleCmd.Parameters.AddWithValue("$raw", Convert.ToDouble(rawPrice));
            saleCmd.Parameters.AddWithValue("$price", Convert.ToDouble(price));
            saleCmd.Parameters.AddWithValue("$margin", Convert.ToDouble(margin));
            saleCmd.Parameters.AddWithValue("$totalPrice", Convert.ToDouble(totalPrice));
            saleCmd.Parameters.AddWithValue("$totalProfit", Convert.ToDouble(margin * qty));
            saleCmd.Parameters.AddWithValue("$cashier", cashierName);
            saleCmd.Parameters.AddWithValue("$createdAt", now.ToString("o"));
            saleCmd.ExecuteNonQuery();
        }

        using (var updateCmd = conn.CreateCommand())
        {
            updateCmd.Transaction = tx;
            updateCmd.CommandText = """
                UPDATE Debts
                SET Status = 'Paid', PaidAt = $paidAt
                WHERE Id = $id;
                """;
            updateCmd.Parameters.AddWithValue("$paidAt", now.ToString("o"));
            updateCmd.Parameters.AddWithValue("$id", debtId);
            updateCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    // =========================================================================
    // SHIFTS & CASH ON HAND
    // =========================================================================

    public ShiftRecord? GetActiveShift()
    {
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, OpenedAt, ClosedAt, CashierName, OpeningCash, CashSales, ExpectedCash, ActualCash, Difference, Status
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
            CashierName = reader.GetString(3),
            OpeningCash = Convert.ToDecimal(reader.GetDouble(4)),
            ActualCash = reader.IsDBNull(7) ? null : Convert.ToDecimal(reader.GetDouble(7)),
            Difference = reader.IsDBNull(8) ? null : Convert.ToDecimal(reader.GetDouble(8)),
            Status = reader.GetString(9)
        };

        shift.CashSales = GetSalesTotalSince(shift.OpenedAt);
        shift.ExpectedCash = shift.OpeningCash + shift.CashSales;

        return shift;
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

    public ShiftRecord OpenShift(decimal openingCash, string cashierName = "")
    {
        var now = DateTime.Now;
        var cleanCashier = string.IsNullOrWhiteSpace(cashierName) ? "Unknown" : cashierName.Trim();

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Shifts (OpenedAt, CashierName, OpeningCash, CashSales, ExpectedCash, Status)
            VALUES ($openedAt, $cashier, $openingCash, 0, $openingCash, 'Open');
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$openedAt", now.ToString("o"));
        cmd.Parameters.AddWithValue("$cashier", cleanCashier);
        cmd.Parameters.AddWithValue("$openingCash", Convert.ToDouble(openingCash));

        var id = Convert.ToInt32(cmd.ExecuteScalar());

        return new ShiftRecord
        {
            Id = id,
            OpenedAt = now,
            CashierName = cleanCashier,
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
            SELECT Id, OpenedAt, ClosedAt, CashierName, OpeningCash, CashSales, ExpectedCash, ActualCash, Difference, Status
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
                CashierName = reader.GetString(3),
                OpeningCash = Convert.ToDecimal(reader.GetDouble(4)),
                CashSales = Convert.ToDecimal(reader.GetDouble(5)),
                ExpectedCash = Convert.ToDecimal(reader.GetDouble(6)),
                ActualCash = reader.IsDBNull(7) ? null : Convert.ToDecimal(reader.GetDouble(7)),
                Difference = reader.IsDBNull(8) ? null : Convert.ToDecimal(reader.GetDouble(8)),
                Status = reader.GetString(9)
            };

            if (shift.Status == "Open")
            {
                shift.CashSales = GetSalesTotalSince(shift.OpenedAt);
                shift.ExpectedCash = shift.OpeningCash + shift.CashSales;
            }

            shifts.Add(shift);
        }

        return shifts;
    }

    // Alias to match CheckoutViewModel.LoadItems()
    public List<InventoryItem> GetAllInventoryItems() => GetAllInventory();

    // Matches CheckoutViewModel.ConfirmAddDebt()
    public void AddOrAppendDebt(string customerName, List<DebtItemEntry> items)
    {
        foreach (var item in items)
        {
            RecordDebt(
                customerName: customerName,
                inventoryItemId: item.ItemId,
                itemName: item.ItemName,
                category: string.Empty,
                quantity: item.Quantity,
                rawPrice: item.RawPrice,
                price: item.Price,
                margin: item.UnitMargin
            );
        }
    }

    // Matches CheckoutViewModel.CompleteSale()
    public void RecordSale(SaleRecord receipt)
    {
        foreach (var item in receipt.Items)
        {
            var rawPrice = item.UnitPrice - item.UnitMargin;
            RecordSale(
                inventoryItemId: item.ItemId,
                itemName: item.ItemName,
                category: string.Empty,
                quantity: item.Quantity,
                rawPrice: rawPrice,
                price: item.UnitPrice,
                margin: item.UnitMargin,
                paymentMethod: "Cash",
                cashierName: receipt.CashierName
            );
        }
    }

    public List<SaleItemRecord> GetAllSaleItems()
    {
        var items = new List<SaleItemRecord>();
        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, InventoryItemId, ItemName, Quantity, Price, Margin, CashierName, CreatedAt
            FROM Sales
            ORDER BY CreatedAt DESC;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new SaleItemRecord
            {
                TransactionId = $"SALE-{reader.GetInt32(0)}",
                ItemId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1),
                ItemName = reader.GetString(2),
                Quantity = reader.GetInt32(3),
                UnitPrice = Convert.ToDecimal(reader.GetDouble(4)),
                UnitMargin = Convert.ToDecimal(reader.GetDouble(5)),
                CashierName = reader.GetString(6),
                CreatedAt = DateTime.Parse(reader.GetString(7))
            });
        }

        return items;
    }

    public List<DebtRecord> GetAllDebts()
    {
        var grouped = new Dictionary<string, DebtRecord>(StringComparer.OrdinalIgnoreCase);

        using var conn = GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, CustomerName, InventoryItemId, ItemName, Quantity, RawPrice, Price, Margin, CreatedAt
            FROM Debts
            WHERE Status = 'Unpaid'
            ORDER BY CreatedAt ASC;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var customerName = reader.GetString(1);
            if (!grouped.TryGetValue(customerName, out var debt))
            {
                debt = new DebtRecord
                {
                    Id = reader.GetInt32(0),
                    CustomerName = customerName
                };
                grouped[customerName] = debt;
            }

            debt.Items.Add(new DebtItemEntry
            {
                ItemId = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                ItemName = reader.GetString(3),
                Quantity = reader.GetInt32(4),
                RawPrice = Convert.ToDecimal(reader.GetDouble(5)),
                Price = Convert.ToDecimal(reader.GetDouble(6)),
                UnitMargin = Convert.ToDecimal(reader.GetDouble(7)),
                BoughtAt = DateTime.Parse(reader.GetString(8))
            });
        }

        return new List<DebtRecord>(grouped.Values);
    }

    public void MarkDebtAsPaid(DebtRecord debt)
    {
        if (debt is null)
            return;

        var unpaidIds = new List<int>();
        using (var conn = GetConnection())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT Id
                FROM Debts
                WHERE CustomerName = $customer AND Status = 'Unpaid';
                """;
            cmd.Parameters.AddWithValue("$customer", debt.CustomerName);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                unpaidIds.Add(reader.GetInt32(0));
        }

        foreach (var id in unpaidIds)
            MarkDebtAsPaid(id);
    }

    public StatisticsSnapshot GetStatistics(DateTime? since = null, DateTime? until = null)
    {
        var stats = new StatisticsSnapshot();

        using var conn = GetConnection();

        // 1. Sales, Profit, Transactions, Units Sold
        using (var salesCmd = conn.CreateCommand())
        {
            if (since.HasValue && until.HasValue)
            {
                salesCmd.CommandText = """
                    SELECT COALESCE(SUM(TotalPrice), 0),
                           COALESCE(SUM(TotalProfit), 0),
                           COUNT(*),
                           COALESCE(SUM(Quantity), 0)
                    FROM Sales
                    WHERE CreatedAt >= $since AND CreatedAt < $until;
                    """;
                salesCmd.Parameters.AddWithValue("$since", since.Value.ToString("o"));
                salesCmd.Parameters.AddWithValue("$until", until.Value.ToString("o"));
            }
            else if (since.HasValue)
            {
                salesCmd.CommandText = """
                    SELECT COALESCE(SUM(TotalPrice), 0),
                           COALESCE(SUM(TotalProfit), 0),
                           COUNT(*),
                           COALESCE(SUM(Quantity), 0)
                    FROM Sales
                    WHERE CreatedAt >= $since;
                    """;
                salesCmd.Parameters.AddWithValue("$since", since.Value.ToString("o"));
            }
            else
            {
                salesCmd.CommandText = """
                    SELECT COALESCE(SUM(TotalPrice), 0),
                           COALESCE(SUM(TotalProfit), 0),
                           COUNT(*),
                           COALESCE(SUM(Quantity), 0)
                    FROM Sales;
                    """;
            }

            using var reader = salesCmd.ExecuteReader();
            if (reader.Read())
            {
                stats.TotalSales = Convert.ToDecimal(reader.GetDouble(0));
                stats.TotalProfit = Convert.ToDecimal(reader.GetDouble(1));
                stats.TotalTransactions = reader.GetInt32(2);
                stats.TotalUnitsSold = Convert.ToDecimal(reader.GetDouble(3));
            }
        }

        // 2. Inventory Capital & Health Counters
        using (var invCmd = conn.CreateCommand())
        {
            invCmd.CommandText = """
                SELECT Quantity, RawPrice, ExpirationDate
                FROM Inventory;
                """;

            using var reader = invCmd.ExecuteReader();
            var today = DateTime.Today;
            var soonThreshold = today.AddDays(30);

            while (reader.Read())
            {
                var qty = reader.GetInt32(0);
                var rawPrice = Convert.ToDecimal(reader.GetDouble(1));
                DateTimeOffset? exp = reader.IsDBNull(2) ? null : DateTimeOffset.Parse(reader.GetString(2));

                stats.TotalItemsCount++;
                stats.TotalInventoryCapital += rawPrice * qty;

                if (qty > 0)
                    stats.InStockCount++;
                else
                    stats.OutOfStockCount++;

                if (exp.HasValue)
                {
                    if (exp.Value.Date < today)
                        stats.ExpiredCount++;
                    else if (exp.Value.Date <= soonThreshold)
                        stats.ExpiringSoonCount++;
                }
            }
        }

        // 3. Collectible Debt (Unpaid Utang)
        using (var debtCmd = conn.CreateCommand())
        {
            debtCmd.CommandText = """
                SELECT COALESCE(SUM(TotalPrice), 0)
                FROM Debts
                WHERE Status = 'Unpaid';
                """;

            var result = debtCmd.ExecuteScalar();
            stats.CollectibleDebt = result is null or DBNull ? 0m : Convert.ToDecimal(result);
        }

        return stats;
    }
}