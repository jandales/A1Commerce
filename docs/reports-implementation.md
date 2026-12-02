# Sales Reports: Design and Process

Status: **implemented** (branch `feature/reports`, migration `AddReportIndexes`, tests in `A1Commerce.Tests/Reports`; admin page in A1Commerce-admin). Modeled on the Reports feature in CodaStore (`docs/SALES_REPORTS_PLAN.md`, `SalesReport.php`, `ReportRange.php`) after reading its code and running its tests, adapted to A1Commerce's `Order`, `OrderItem`, `OrderPayment`, `ProductStock` and `StockMovement` (see `manual-orders-implementation.md`).

A **Reports** area in the admin that answers everyday questions: how much did we sell last month, what sold best, how much margin did we make, who buys, which payment methods and channels bring the money, and how stock moved. Every figure is filtered by a date range and can be exported to CSV.

## 1. What CodaStore does, and what changes here

CodaStore loads one row per order for the whole range into memory and groups in PHP. It is correct (its 11 tests pass), but it has weak spots this design avoids:

| CodaStore weak spot | Here |
|---|---|
| Whole range loaded into memory, grouped in PHP | Every figure is a SQL `GROUP BY`. No order or line is loaded as an entity. Memory use does not grow with the number of orders |
| Products and Categories tabs show item sales, so they do not add up to the Overview "net sales" | The Overview shows a reconciliation (item sales, discounts, shipping, net sales) that always adds up, and every breakdown says which of those figures it uses (section 5) |
| Two meanings of "COD due" on two tabs | One definition, used everywhere (section 5) |
| Only one return per order is read | Returns are out of scope until a returns feature exists (section 1.1) |
| `codAwaiting` reads the stored order total while everything else recomputes it | All money comes from the same stored columns, written once by the order builder |

A1Commerce also has things CodaStore lacks: a per-line **cost snapshot** (`OrderItem.UnitCost`, so a margin report is possible) and a **stock ledger** (`StockMovement`, so an inventory tab is possible).

### 1.1 Scope

In:

- Overview with summary cards, comparison with the previous period, a sales-over-time chart and a reconciliation.
- Breakdowns: products (and their variants), categories, payment methods, sales channels, customers, discounts, inventory.
- Margin from the cost snapshot, with an honest "cost known for X% of sales" note.
- CSV export of every tab. Admin only.

Out (named so nobody builds them by accident):

- **Returns and refunds.** There is no returns feature yet. When it exists, net sales gets a "returns" line and a Returns tab, exactly as CodaStore does.
- **Coupons.** Only the manual order discount exists. The Discounts tab is built to take coupons later.
- **Taxes.** Orders carry no tax in this version.
- **Per-staff permissions.** Roles are `Admin` and `User`; reports are admin only. A separate "Reports" permission needs a permission system first.
- **Scheduled or emailed reports, saved report definitions, forecasts.**
- **Materialized report tables.** Live queries with the right indexes are enough (section 7). A summary table is a later step only if a measured query is too slow.

## 2. Process

```text
Admin opens Reports  -->  picks a range (preset or custom) and a tab
        |
        v
GET /api/Report/{tab}?range=30d            (or ?from=2026-11-01&to=2026-11-30)
        |
        |  1. Range is resolved in the STORE time zone and turned into UTC bounds [from, to)
        |  2. One or a few SQL GROUP BY queries run against Orders / OrderItems / OrderPayments
        |  3. The previous period (same length, just before) runs the same queries, when compare=true
        |  4. The server computes shares and % change; the screen only draws
        v
JSON  -->  tables and chart          |  GET .../export  -->  CSV
```

Reports only read. Nothing in this feature writes to orders, stock or customers.

## 3. Definitions (shown on the page too)

1. **A sale** is an `Order` whose `Status` is not `Cancelled` and whose `OrderDate` is inside the range. It belongs to its order date, not the shipping or payment date. A backdated manual order lands on the date staff chose.
2. **Item sales** = the sum of `OrderItem.LineTotal` of the sales. This is before any order discount.
3. **Discounts** = the sum of `Order.DiscountAmount`.
4. **Shipping** = the sum of `Order.ShippingCharge`.
5. **Net sales** = `Order.GrossTotal` summed = item sales − discounts + shipping. This identity holds by construction and the Overview shows it as a reconciliation.
6. **Orders** = the count of sales. **Average order value** = net sales ÷ orders (0 when there are no orders).
7. **Items sold** = the sum of `OrderItem.Quantity`.
8. **Cost of goods** = the sum of `Quantity × UnitCost` over the lines where `UnitCost` is known. **Margin** = item sales of those lines − their cost of goods. **Cost coverage** = the share of item sales whose cost is known. A margin is shown only with its coverage.
9. **COD cash due** = payments with method `CashOnDelivery` and status `Pending`, on orders that are not cancelled. It is split into "shipped" (a courier holds the cash) and "not yet shipped". As of now, not limited to the range, plus the same figure for the orders of the range.
10. **New customer** = a customer whose first non-cancelled order ever is inside the range. **Returning** = a customer with an order in the range whose first order is earlier. **Guest** = an order with no `CustomerId`.

Why the discount is not spread over the lines: spreading it would make product totals add up to net sales, but the numbers would no longer match the order lines staff see on the order page. The Overview reconciliation shows the discount and shipping instead, and every breakdown names the figure it uses.

## 4. Date range and time zone

- Request: `range` is one of `today`, `yesterday`, `7d`, `30d`, `this_month`, `last_month`, `this_year`, or `custom` with `from` and `to` as `yyyy-MM-dd`. Missing or bad input falls back to `30d`.
- Presets are worked out from "today" in the **store time zone**, setting `Reports:TimeZone` (an IANA id, default `Asia/Manila`). `TimeZoneInfo.FindSystemTimeZoneById` accepts it on Windows and Linux (.NET 8 with ICU).
- A custom range is checked: `from` after `to` is swapped, `to` is capped at today, and the span is capped at 5 years.
- The range becomes UTC bounds, **half-open**: `OrderDate >= startOfFromDayUtc AND OrderDate < startOfDayAfterToUtc`. Half-open avoids the "23:59:59.9999999" trap. `OrderDate` is stored in UTC.
- **Previous period:** the same number of days, ending the day before `from`.
- **Buckets for the chart:** per day up to 31 days, per week (Monday start) up to 186 days, otherwise per month. The server builds the list of bucket boundaries in the store time zone, converts each to UTC, and groups the orders into them in one query (section 7), so a time zone with daylight saving is handled by .NET, not by SQL.

## 5. Tabs and figures

All tabs take the range and `compare`. "Net sales" always means definition 5, "Item sales" definition 2.

### 5.1 Overview

Cards, each with the previous period's value and the % change: **Net sales, Orders, Average order value, Items sold, Margin** (with coverage), **COD cash due**.

Reconciliation: Item sales, minus Discounts, plus Shipping, equals Net sales. A test checks that the three add up to the fourth to the cent.

Chart: net sales and order count per bucket, every bucket present even with zero.

### 5.2 Products (and variants)

One row per product: units, item sales, margin, current stock (`ProductStock.QtyAvailable` summed over the variants), sorted by item sales. The product rows add up to the Overview **item sales**. A product's detail lists its variants ("Color: Black / Size: M"): units, item sales, stock now. Sold products that were later deleted show the name copied onto the line (`OrderItem.ProductName`), so history never shows "deleted".

### 5.3 Categories

Units, item sales, margin and share, summed from the products. A product with no category falls under "No category".

### 5.4 Payment methods

One row per `PaymentMethod` (cash on delivery, cash, bank transfer, GCash, Maya, other): orders, net sales, average order value, share. Under it, a **cash on delivery** block: collected (status `Paid`), due (status `Pending`, split into shipped and not yet shipped), and "awaiting payment" for the other methods (status `Awaiting`). These use the same definition as the Overview card.

### 5.5 Sales channels

One row per `OrderChannel` (Website, Facebook, Instagram, TikTok, Phone, Walk-in, Other): orders, net sales, average order value, share.

### 5.6 Customers

New vs returning customers, repeat purchase rate (customers with more than one order in the range), guest orders and guest net sales, and the top customers by net sales (name from `Customer`, with email). The top list is 10 on screen and complete in the CSV.

### 5.7 Discounts

Order discounts given: number of orders, total discounted, and the net sales on those orders. One row today ("Order discount, manual orders"); the table takes a row per coupon when coupons exist.

### 5.8 Inventory

Not from orders but from the ledger and balances, so it explains where stock went:

- **Movements in the range** by reason: Received, Sold, Restocked, Unposted (units and number of movements), from `StockMovement`.
- **Stock value now**: `Σ QtyAvailable × Cost` over the balances with a known cost, and the number of variants with no cost.
- **Low or out of stock now**: variants with `QtyAvailable` at or below a threshold (default 5, `Reports:LowStock`), with the units sold in the range, so staff see what to reorder.

## 6. API

All endpoints are admin only (`[Authorize(Roles = Roles.Admin)]`); a customer token or no token gets 401 and a non-admin 403. `ReportController` is a plain `ControllerBase` (reports are read-only, so there is no entity CRUD to inherit).

| Method and URL | Answer |
|---|---|
| `GET /api/Report/overview` | `summary`, `previous`, `changes`, `series`, `reconciliation`, `codDue` |
| `GET /api/Report/products` | rows per product. `GET /api/Report/products/{id}/variants` rows per variant |
| `GET /api/Report/categories` | rows per category |
| `GET /api/Report/payments` | rows per payment method and the COD block |
| `GET /api/Report/channels` | rows per channel |
| `GET /api/Report/customers` | the summary and the top customers |
| `GET /api/Report/discounts` | rows per discount type |
| `GET /api/Report/inventory` | movements by reason, stock value, low stock |
| `GET /api/Report/{tab}/export` | the same figures as CSV |

Query string for all of them: `range`, `from`, `to`, `compare` (default `true`). The comparison with the previous period is returned by the overview only. The answer is the usual `ApiResponse<T>` envelope with the resolved range (`from`, `to`, `label`, `bucket`, `timeZone`) so the screen shows exactly what the server used. Money is `decimal(12,2)`, percentages have one decimal, and `changePercent` is `null` when the previous value was 0 and the current is not (the screen shows "new").

**CSV:** `text/csv; charset=utf-8` with a BOM so Excel reads accents. File name `a1-sales-{tab}-{from}-to-{to}.csv`. A cell that starts with `=`, `+`, `-`, `@` or a tab is prefixed with `'` so a spreadsheet cannot run it (customer names and product names come from outside). Each export has the same rows as the table on screen.

## 7. Implementation

### 7.1 No new tables

Reports read `Orders`, `OrderItems`, `OrderPayments`, `Customers`, `Products`, `Categories`, `ProductStocks` and `StockMovements`. The only schema change is indexes, in migration `AddReportIndexes`:

| Index | Serves |
|---|---|
| `Orders (OrderDate, Status)` | every range filter and the overview sums |
| `OrderItems (ProductId)` | the product, category and margin breakdowns (EF already creates this foreign key index, so it adds nothing new) |
| `StockMovements (Reason, CreateAt)` | the inventory movements |

`Orders (OrderId first)` on `OrderItems` and `OrderPayments (OrderId)` already exist from manual orders.

### 7.2 Queries

- One class per tab in `A1Commerce.BusinessLayer/Implementation/Report/`, each a small set of EF Core queries that use `GroupBy` and `Sum` and project to a DTO. No `ToList()` of entities, no `Include`.
- A shared base query `Sales(range)` = `Orders.AsNoTracking().Where(OrderDate in bounds && Status != Cancelled)`, so the definition of a sale exists in exactly one place.
- Line sums join `OrderItems` to the `Sales(range)` query, never to all orders.
- **Time series:** the bucket list (at most about 62 buckets) is sent as one JSON parameter and joined with `OPENJSON`, so one query returns one row per bucket. EF Core `FromSqlRaw` on an unkeyed type, or `SqlQueryRaw<T>` as receiving does for its sequence.
- **New vs returning:** one query for the customers in the range joined to `MIN(OrderDate)` per customer from a grouped subquery over non-cancelled orders.
- The previous period runs the same queries with the previous bounds, in parallel (two scoped contexts), only when `compare` is true.

### 7.3 Files

- `A1Commerce.Core/DTO/Report/`: `ReportRangeDto`, one row type per tab, `ReportSummaryDto`, `ReportOverviewDto`, `SeriesPointDto`, `ReconciliationDto`, `CodDueDto`, and so on, one class per file.
- `A1Commerce.BusinessLayer/Implementation/Report/`: `ReportRange` (parsing, time zone, previous period, buckets), `SalesQuery` (the base query), and the per-tab services behind `IReportService` in the `Interface` folder.
- `A1Commerce.BusinessLayer/Implementation/Report/ReportCsv.cs`: row to CSV with the formula guard.
- `A1Commerce.Web/Controllers/Report/ReportController.cs`: reads the range from the query string, calls the service, returns `ApiResponse` or the CSV.
- Options `Reports:TimeZone` and `Reports:LowStock` in `appsettings.json`, bound to a `ReportOptions` class. Messages as translation keys in `lang/en` and `lang/es`.

## 8. Admin UI (A1Commerce-admin)

- **Reports page** (`/reports`, sidebar group Sales): the range presets as a segmented control, a custom From and To, a "Compare to the previous period" switch, and the tabs of section 5 with the tab in the URL (`?tab=products`).
- **Overview:** summary cards with the % change (green up, red down, "new" when there was none), the chart (reuse the existing dashboard chart components), and the reconciliation as a small table.
- **Breakdown tabs:** one `ListCard`-style table each, sortable, with a share bar for the percentage column, and a **Download CSV** button that passes the same range.
- **Products tab:** a row opens that product's variants in the same page.
- Loading skeletons, an empty state ("No sales in this range"), and the definitions in a collapsible "How these figures are worked out" box that mirrors section 3.
- Dates are shown in the store time zone the server returned; the browser never converts them.

## 9. Order of work

| Order | Step | Depends on |
|---|---|---|
| 1 | `ReportRange`, `SalesQuery`, the overview (cards, reconciliation, series) and its tests | manual orders |
| 2 | Products, variants, categories, payments, channels | 1 |
| 3 | Customers, discounts, inventory | 1 |
| 4 | CSV export and `AddReportIndexes` | 2 and 3 |
| 5 | Admin UI: overview, then the tabs, then the export buttons | 1 to 4 |

## 10. Acceptance criteria

- **Figures:** on a known set of orders (cancelled, backdated, guest, discounted, several channels and payment methods, variants with different prices) every card and table matches hand-worked values.
- **Reconciliation:** item sales − discounts + shipping equals net sales to the cent, for every range in the tests.
- **Breakdowns add up:** product, variant and category item sales add up to the Overview item sales; payment method and channel net sales add up to the Overview net sales.
- **Cancelled orders** never count anywhere, and an order cancelled after the fact disappears from the report.
- **Time zone:** an order at 00:30 Manila time counts on that day, not the day before; the first and last second of a month and of a year; a range that crosses a daylight saving change in a zone that has it.
- **Comparison:** the previous period has the same length, the % change is right, and it is `null` (not infinity) when the previous period had no sales.
- **Margin:** lines without `UnitCost` are excluded from margin and from cost coverage, and the coverage is reported.
- **Customers:** new vs returning follows the first-order rule; guest orders are counted apart.
- **Backdated manual orders** appear on their chosen date.
- **Memory and speed:** with 50,000 generated orders and 150,000 lines, the overview and each tab answer in an acceptable time, and the number of SQL commands per request is constant (it does not grow with the number of orders). A test counts the commands.
- **CSV:** each export has the same rows as the table, the right file name, a BOM, and formula-looking cells are neutralised.
- **Permissions:** no token or a customer token gets 401, a non-admin gets 403, on every `/api/Report` endpoint.
- **Bad input:** a malformed date, a reversed range, a future `to` and a 10-year span each give a clamped range, not an error.

## 11. Risks

| Risk | How the plan handles it |
|---|---|
| Numbers that do not match what staff expect | Definitions on the page, a reconciliation that always adds up, and every breakdown naming its figure |
| Wrong day because of the time zone | The range and buckets are built in the store time zone with .NET, bounds are half-open UTC, and tests cover the day edges |
| Slow page as orders grow | SQL `GROUP BY` with covering indexes, no entities loaded, a constant number of queries, and a test with generated volume |
| A misleading margin | Shown only with its cost coverage; lines without cost are excluded, not counted as zero cost |
| Revenue seen by the wrong people | Admin only, and every endpoint is covered by the authorization test |
| CSV injection from product or customer names | Formula-guard on every cell |
| Report numbers drift from the orders | Reports read the stored order columns only; they never recompute prices from the catalogue |

## 12. Decisions to confirm

1. **Net sales includes shipping** (item sales − discounts + shipping). If you prefer net sales without shipping, the Overview shows it as a separate line and net sales becomes item sales − discounts.
2. **A sale belongs to its order date.** Delivery or payment date is not used.
3. **Store time zone** default `Asia/Manila`, taken from `Reports:TimeZone`. Say if the shop uses another.
4. **Reports are admin only**, with no separate permission, until a permission system exists.
5. **Low stock threshold** of 5 units, set in `Reports:LowStock`.
6. **Returns and coupons are left out** until those features exist.
