# Manual Orders: Database Design and Process

Status: **implemented** (branch `feature/manual-orders`, migration `AddManualOrders`, tests in `A1Commerce.Tests/Orders`; admin screens in A1Commerce-admin). Modeled on the manual orders feature in CodaStore (`docs/MANUAL_ORDERS_PLAN.md`, `ManualOrders.php`, `OrderBuilder.php`), adapted to this repo's entities, per-variant stock and standalone `Customer`.

Staff create an order in the admin for a sale that did not happen on the website: Facebook or Instagram messages, phone calls, walk-in customers. Saving the order takes the units out of stock in one transaction and writes one ledger row per line. The order is then a normal order: it can be paid, cancelled and reported on.

## 1. Scope

In:

- Orders, order lines, one shipping address per order, one payment per order, shipping methods.
- A customer that is an existing `Customer`, or a guest (name, phone and address kept on the order, no `Customer` row).
- Where the order came from (channel), who created it, an order discount, an optional past order date.
- Payment: cash on delivery, paid (cash, bank transfer, GCash, Maya, other) and awaiting payment with a later "Mark as paid".
- Cancelling an order that has not shipped, which puts the units back in stock.
- Stock effect: a `Sold` movement per line and a `Restocked` movement on cancel.

Out (named so nobody builds them by accident):

- **Website checkout**, cart, online payment gateways and customer-facing "My orders". The order tables are built so checkout can reuse them later (`Channel = Website`).
- **Coupons.** The order discount covers deals.
- **Editing prices per line.** Lines always use the catalogue price at that moment.
- **Editing an order after it is created.** Fix mistakes by cancelling and creating a new order.
- **Partial shipments, returns, refunds through a gateway, taxes, invoices (PDF) and emails.** Refunds for manual payments are recorded by hand, outside the system.
- **Several payments per order.** One payment row per order in this version.

## 2. Process

```text
Create order (staff)  ------------------>  Confirmed
   one transaction:                          |
   - check and take stock per variant        |-- Mark as paid (if awaiting) -> payment Paid
   - insert Order, lines, address, payment   |-- Ship ------> Shipped -- Deliver --> Delivered
   - insert one StockMovement per line       '-- Cancel (before Shipped) -> Cancelled
                                                  put units back, one StockMovement per line
```

1. **Create.** Staff pick the customer (existing or guest), the shipping address, the items (product and variant, quantity), the shipping method and fee, an optional discount, the payment, the channel, the order date and a note. `POST /api/Order/manual` does the rest in one DB transaction:
   1. Validate the request and load every product and variant. A product that has variants needs one; the variant must belong to the product.
   2. Price each line from the catalogue: `SalePrice ?? RegularPrice`. The request never carries prices or totals.
   3. Take the stock (section 4). If any line cannot be covered, nothing is saved and the answer is 409 naming the line and the units left.
   4. Insert the `Order` (status `Confirmed`), its `OrderItem` rows, the `OrderAddress` and the `OrderPayment`.
   5. Insert one `StockMovement` (reason `Sold`, with the order id) per line.
   6. Recompute the totals on the server and save them on the order.
   Any failure rolls everything back, nothing is half-applied.
2. **Mark as paid.** Only for an order whose payment is `Awaiting`. Sets the method, the reference and `PaidAt`.
3. **Ship and deliver.** `Confirmed` to `Shipped` to `Delivered`. Stock does not change.
4. **Cancel.** Allowed while the status is `Confirmed`. Claims the order with a conditional `UPDATE`, puts each line's units back, writes `Restocked` movements, and sets `CancelledAt` / `CancelledByUserId`. A `Paid` order stays `Paid` on the payment row; the refund is handled by hand and noted on the order.

Why the cancel claim is an `UPDATE ... WHERE Status = Confirmed` and not a read-then-write: two requests (double click, second tab) both read "Confirmed" and both restock. The conditional update lets exactly one win; the other gets 409.

## 3. Entities

All inherit `BaseEntity`. No data annotations: lengths are in the `*Map` classes, input rules in the `*Validator` classes, back-references are `[JsonIgnore]` and nullable, same conventions as the catalog and receiving. One class per file.

### 3.1 ShippingMethod

| Field | Type | Notes |
|---|---|---|
| `Name` | string | Required, max 100, **unique** (for example "Pickup", "LBC", "Same-day") |
| `Fee` | decimal | Default fee, `decimal(12,2)`, 0 or more. Staff can change it per order |
| `IsActive` | bool | Default `true`. Inactive methods cannot be picked on new orders |

A method used by orders cannot be deleted (FK Restrict, 409); deactivate it instead.

### 3.2 Order

| Field | Type | Notes |
|---|---|---|
| `Number` | string | `ORD-000123`, max 20, **unique**, generated from a SQL Server sequence (`NEXT VALUE FOR OrderNumbers`), not `MAX()+1` and not a timestamp, so two creates never collide |
| `CustomerId` | int? | FK to `Customers`, Restrict. Null for a guest order |
| `Channel` | `OrderChannel` | `Website = 0`, `Facebook = 1`, `Instagram = 2`, `TikTok = 3`, `Phone = 4`, `WalkIn = 5`, `Other = 6`. Stored as int. Manual orders cannot use `Website` |
| `Status` | `OrderStatus` | `Confirmed = 0`, `Shipped = 1`, `Delivered = 2`, `Cancelled = 3`. Stored as int, default `Confirmed` |
| `OrderDate` | DateTime | Defaults to now. A past date is allowed up to 30 days back and keeps the time of day it was entered |
| `ShippingMethodId` | int | FK to `ShippingMethods`, Restrict |
| `Subtotal` | decimal | Sum of the line totals, `decimal(12,2)` |
| `ShippingCharge` | decimal | `decimal(12,2)`, 0 or more |
| `DiscountType` | `DiscountType`? | `Amount = 0`, `Percent = 1`. Null when there is no discount |
| `DiscountValue` | decimal | What staff typed (10 or 10%), `decimal(12,2)`, default 0 |
| `DiscountAmount` | decimal | The money taken off, worked out on the server, default 0 |
| `GrossTotal` | decimal | `Subtotal + ShippingCharge - DiscountAmount` |
| `Note` | string? | Internal note, max 2000 |
| `CreatedByUserId` | int | FK to `Users` (the admin), Restrict |
| `CancelledAt` | DateTime? | Set on cancel |
| `CancelledByUserId` | int? | FK to `Users`, Restrict |
| `Lines` | list | `OrderItem`, cascade |
| `Address` | `OrderAddress` | One per order, cascade |
| `Payment` | `OrderPayment` | One per order, cascade |

### 3.3 OrderItem

One row per product and variant sold. The product and variant names, the price and the cost are **copied** onto the line, so changing the catalogue later never changes an old order.

| Field | Type | Notes |
|---|---|---|
| `OrderId` | int | FK to `Orders`, Cascade |
| `ProductId` | int | FK to `Products`, Restrict |
| `ProductAttributeId` | int? | First option value of the variant (Color: Red). Null for a product without options. Same meaning as on `ProductStock` and `StockMovement` |
| `ProductAttributeValueId` | int? | Second option value (Size: SM). Null when the product has at most one option |
| `ProductName` | string | Snapshot, max 200 |
| `VariantName` | string? | Snapshot, "Color: Red / Size: SM", max 200 |
| `Quantity` | int | 1 or more |
| `UnitPrice` | decimal | Catalogue price at the moment of the sale, `decimal(12,2)` |
| `LineTotal` | decimal | `Quantity * UnitPrice` |
| `UnitCost` | decimal? | The variant's weighted-average cost from `ProductStock.Cost` at that moment. For margin reports. Null when unknown |

Unique index on `(OrderId, ProductId, ProductAttributeId, ProductAttributeValueId)`: the same variant appears once per order. The create request adds the quantities of repeated lines together.

### 3.4 OrderAddress

One shipping address per order. For an existing customer it is filled from their saved address and can be edited for this order. For a guest it is the only place the contact details live.

| Field | Type | Notes |
|---|---|---|
| `OrderId` | int | FK to `Orders`, Cascade, **unique** (one per order) |
| `FirstName`, `LastName` | string | Required, max 100 |
| `Email` | string? | Max 256. Optional for guests |
| `Phone` | string | Required, max 50 |
| `Line1` | string | Required, max 200 |
| `Line2` | string? | Max 200 |
| `City` | string | Required, max 100 |
| `State` | string? | Max 100 |
| `PostalCode` | string? | Max 20 |
| `Country` | string | Required, max 100 |

### 3.5 OrderPayment

| Field | Type | Notes |
|---|---|---|
| `OrderId` | int | FK to `Orders`, Cascade, **unique** (one per order in this version) |
| `Method` | `PaymentMethod` | `CashOnDelivery = 0`, `Cash = 1`, `BankTransfer = 2`, `GCash = 3`, `Maya = 4`, `Other = 5`. Stored as int |
| `Status` | `PaymentStatus` | `Pending = 0` (COD, cash due on delivery), `Awaiting = 1` (staff wait for a transfer), `Paid = 2`. Stored as int |
| `Amount` | decimal | The order's `GrossTotal` at creation, `decimal(12,2)` |
| `Reference` | string? | For example the GCash reference number, max 100 |
| `PaidAt` | DateTime? | Set when the status becomes `Paid` |
| `RecordedByUserId` | int? | FK to `Users`, who marked it paid |

### 3.6 StockMovement (existing, changed)

- New nullable `OrderId` (FK to `Orders`, Restrict), next to the existing `StockReceiptId`.
- `StockMovementReason` gets `Sold = 2` and `Restocked = 3`. The enum comment already lists `Sold` as a later feature.
- A movement never has both `StockReceiptId` and `OrderId`, enforced by a check constraint.

`ProductStock` is **not** changed: it already holds one row per variant with `QtyAvailable`, and it keeps its `intConcurrencyId`.

### 3.7 Enums

New in `A1Commerce.Core/Enums`: `OrderChannel`, `OrderStatus`, `DiscountType`, `PaymentMethod`, `PaymentStatus`. Stored as `int`, same as `ReceiptStatus`.

## 4. Stock arithmetic

For each line, after adding together repeated variants:

```text
SELECT * FROM ProductStocks WITH (UPDLOCK, HOLDLOCK) WHERE ProductId IN (...)   -- the same locked read receiving uses
if no row for the variant, or QtyAvailable < qty  ->  409 with the product, the variant and the units left
QtyAvailable = QtyAvailable - qty
```

- The balances are read under lock inside the transaction, in `ProductId` order, so two staff selling the last unit at once wait for each other and only one succeeds. A deadlock or unique-key clash rolls everything back and the post is retried up to 3 times.
- After the update, read the new `QtyAvailable` and write the movement: `Reason = Sold`, `AvailableChange = -qty`, `AvailableAfter = new balance`, `DamagedChange = 0`, `OrderId`, `UserId = the admin`.
- Damaged units are never sold: only `QtyAvailable` is touched.
- `UnitCost` on the line is read from the same `ProductStock` row.

**Cancel** is the same in reverse: `QtyAvailable = QtyAvailable + @qty`, one `Restocked` movement per line with `AvailableChange = +qty`. If a variant's stock row was deleted in the meantime, recreate it with the returned units.

## 5. Totals and pricing

Worked out on the server, never trusted from the request:

```text
UnitPrice      = SalePrice ?? RegularPrice   (at the moment of the sale)
LineTotal      = Quantity * UnitPrice
Subtotal       = sum(LineTotal)
DiscountAmount = Amount:  min(DiscountValue, Subtotal)
                 Percent: round(Subtotal * min(DiscountValue, 100) / 100, 2)
GrossTotal     = Subtotal + ShippingCharge - DiscountAmount
```

- All money is `decimal(12,2)`, rounded to 2 places with `MidpointRounding.AwayFromZero`.
- The discount never goes below zero total: it is capped at the subtotal.
- `ShippingCharge` defaults to the method's `Fee`. Staff may change it (for example 0 for pickup); the server accepts any value from 0 to 100000.

## 6. Relationships

```text
Customer 1 ---- 0..n Order        (CustomerId nullable: guest orders)
ShippingMethod 1 -- n Order       (Restrict)
User 1 ---------- n Order         (CreatedByUserId, CancelledByUserId; Restrict)
Order 1 ---------- n OrderItem    (Cascade)
Order 1 ---------- 1 OrderAddress (Cascade, unique)
Order 1 ---------- 1 OrderPayment (Cascade, unique)
Product 1 -------- n OrderItem    (Restrict: a sold product cannot be deleted; deactivate it)
Order 1 ---------- n StockMovement (OrderId nullable, Restrict)
```

Deleting a `Customer` is refused while they have orders (Restrict): deactivate the customer instead. Orders are never deleted through the API; cancel them.

## 7. EF Core configuration and constraints

- `OrderMap`, `OrderItemMap`, `OrderAddressMap`, `OrderPaymentMap`, `ShippingMethodMap`, one file each in `A1Commerce.Core/Configuration`, registered in `I25DbContext.OnModelCreating`. `StockMovementMap` gets the `OrderId` FK.
- Sequence `OrderNumbers` (start 1). `Number = "ORD-" + next.ToString("D6")`, read with a raw `SELECT NEXT VALUE FOR OrderNumbers`, exactly like `ReceiptNumbers`.
- Indexes: unique `Orders.Number`; `Orders.CustomerId`; `Orders.Status`; `Orders.Channel`; `Orders.OrderDate`; unique `OrderAddresses.OrderId`; unique `OrderPayments.OrderId`; unique `(OrderId, ProductId, ProductAttributeId, ProductAttributeValueId)` on `OrderItems`.
- Check constraints: `Quantity > 0`, `UnitPrice >= 0`, `ShippingCharge >= 0`, `DiscountAmount >= 0`, `GrossTotal >= 0`, `Fee >= 0`; `StockMovements`: not both `StockReceiptId` and `OrderId` (a later adjustment has neither).
- `Order` and `OrderItem` snapshot fields keep their value after the catalogue changes. `Order` is excluded from model events only if its volume needs it; audit rows apply as for the other entities.
- Migration name: `AddManualOrders`. It adds the new tables, the sequence, `StockMovements.OrderId` and the new constraint. Existing movements all have a receipt, so the new check passes.

## 8. Validation

`ManualOrderRequestValidator` (FluentValidation, in `Web/Validator`), mirrored by the admin form:

| Field | Rule |
|---|---|
| `CustomerId` | Optional. When set, the customer must exist and be active. When null the order is a guest order |
| `Address` | `FirstName`, `LastName`, `Phone`, `Line1`, `City`, `Country` required, lengths as in 3.4. `Email` optional, valid format |
| `Lines` | 1 to 50 lines. Each: `ProductId` exists and `IsActive`, `Quantity` 1 to 1000. `ProductAttributeId` / `ProductAttributeValueId` required when the product has variants, and must belong to it |
| `ShippingMethodId` | Exists and `IsActive` |
| `ShippingCharge` | 0 to 100000 |
| `DiscountType`, `DiscountValue` | `DiscountValue` 0 to 1,000,000; type required when the value is above 0; percent at most 100 |
| `Payment.Method` | A valid `PaymentMethod` |
| `Payment.Status` | `Pending` only with `CashOnDelivery`; `Paid` or `Awaiting` only with the other methods |
| `Payment.Reference` | Max 100 |
| `Channel` | Valid and not `Website` |
| `OrderDate` | Not in the future, and not more than 30 days ago. Empty means now |
| `Note` | Max 2000 |

Stock is checked inside the transaction (section 4), not in the validator: the validator cannot know what another request is selling at the same moment.

## 9. API

All endpoints are admin only (`[Authorize(Roles = Roles.Admin)]`). `OrderController` is not a plain `BaseController` for writes: orders change only through the actions below.

| Method and URL | Purpose |
|---|---|
| `POST /api/Order/manual` | Create a manual order (section 2). Answer: the order with its lines, address and payment. 409 for out of stock |
| `GET /api/Order/get` | List with filters, sort and paging (the standard `GetRequest`): number, status, channel, payment status, customer name, date range |
| `GET /api/Order/{id}` | One order with lines, address, payment and the admin who created it |
| `POST /api/Order/{id}/mark-paid` | Body: `method`, `reference`. Only when the payment is `Awaiting`; otherwise 409 |
| `POST /api/Order/{id}/ship` | `Confirmed` to `Shipped` |
| `POST /api/Order/{id}/deliver` | `Shipped` to `Delivered` |
| `POST /api/Order/{id}/cancel` | Body: optional `note`. Only from `Confirmed`; otherwise 409 |
| `GET /api/ShippingMethod/get` | Shipping methods (standard `BaseController`, admin only) |

The admin screen reuses lookups that already exist: `GET /api/Customer/get` (search by name, email or phone) and `GET /api/Product/get` plus `GET /api/ProductStock/{productId}/variants` for the item picker (shows the units available per variant, so a variant with none cannot be added).

Messages are translation keys added to both `lang/en` and `lang/es` (`orders.created`, `orders.out_of_stock`, `orders.not_cancellable`, `orders.not_awaiting_payment`, and so on).

## 10. Admin UI (A1Commerce-admin)

- **Orders list** (`/orders`): number, date, customer (or the name on the address for a guest), channel badge, status badge, payment badge, total. Filters by status, channel and "Awaiting payment". Button "Create order".
- **Create order** (`/orders/new`), one form with a live summary:
  - Customer: search an existing customer (their saved address fills the address fields) or "Guest / new" and type name, phone, optional email.
  - Items: search a product, pick the variant, set the quantity. Each line shows the unit price, the units available and the line total. A variant with no stock cannot be added.
  - Delivery and payment: shipping method (fee filled in, editable), discount (amount or %), payment (COD, Paid with a method and reference, or Awaiting), channel, order date, note.
  - Summary: subtotal, shipping, discount and total. The server recalculates them; the form number is only a preview.
  - "Create order" saves and opens the order page.
- **Order page** (`/orders/:id`): channel, "Created by", status, payment method and reference, the lines and totals, and the buttons that apply: Mark as paid, Ship, Deliver, Cancel (with a confirm dialog that says the units go back to stock).

## 11. Implementation

1. **Enums and entities** in `A1Commerce.Core`: the five enums, `ShippingMethod`, `Order`, `OrderItem`, `OrderAddress`, `OrderPayment`, the `StockMovement.OrderId` change and the two new reasons.
2. **Maps** and `I25DbContext` registration, then the migration `AddManualOrders` (sequence, tables, indexes, check constraints).
3. **Business layer** (`A1Commerce.BusinessLayer`): `OrderBusinessLayer` with `CreateManualAsync`, `MarkPaidAsync`, `ShipAsync`, `DeliverAsync`, `CancelAsync`, and a `StockMath` helper extended with the sale and restock steps. Concrete class registered with `AddScoped`, like `StockReceiptBusinessLayer`.
4. **Web**: `OrderController`, `ShippingMethodController` (a `BaseController`), `ManualOrderRequestValidator` and the small validators, language files in `en` and `es`.
5. **Tests** (`A1Commerce.Tests/Orders`, real SQL Server like the receiving tests).
6. **Admin UI**: orders list, create page and order page, in the order of section 10.

## 12. Implementation order

| Order | Step | Depends on |
|---|---|---|
| 1 | Enums, entities, maps, migration | none |
| 2 | Create manual order and the stock arithmetic, with tests | 1 |
| 3 | Mark as paid, ship, deliver, cancel, with tests | 2 |
| 4 | Shipping methods, list and detail endpoints | 1 |
| 5 | Admin UI | 2 to 4 |

## 13. Acceptance criteria

- Creating an order for an existing customer, a guest, and a customer with a saved address works, and each saves the address on the order.
- The right variant's `QtyAvailable` drops by the quantity, and one `Sold` movement per line has the order id and the right `AvailableAfter`.
- A variant cannot be oversold: asking for more than is available returns 409 and changes nothing.
- Two staff selling the last unit at the same time: exactly one succeeds.
- Repeated lines for the same variant are added together before the stock check.
- Totals are recalculated on the server: a request with a different total or price is ignored.
- Percent discounts round correctly, and a discount larger than the subtotal is capped.
- Payments: COD stays `Pending`; `Paid` stores the method, reference and `PaidAt`; `Awaiting` then "Mark as paid" works once and a second call returns 409.
- An order dated more than 30 days back, or in the future, is refused.
- Cancel puts the units back with `Restocked` movements; cancelling twice (or at the same time) restocks once; a `Shipped` order cannot be cancelled.
- Damaged units are never touched by a sale or a cancel.
- Changing a product's price or name later does not change an existing order.
- A customer token (or no token) gets 401 on every `/api/Order` and `/api/ShippingMethod` endpoint.
- A customer or product that has orders cannot be deleted.

## 14. Risks

| Risk | How the plan handles it |
|---|---|
| Overselling between two staff | Stock is taken with a conditional `UPDATE ... WHERE QtyAvailable >= @qty` inside the transaction |
| Order numbers collide | A SQL Server sequence, not a timestamp or `MAX()+1` |
| Wrong totals typed in by staff | Prices come from the catalogue and totals are recalculated on the server |
| Old orders change when the catalogue changes | Names, price and cost are copied onto the order lines |
| Double cancel restocks twice | The status change is a conditional `UPDATE`; only one request wins |
| Guest orders break screens that expect a customer | `CustomerId` is nullable and the screens read the name and phone from `OrderAddress` |
| Fake or test orders | The creator is stored on the order and shown on the order page |
| A variant has no stock row yet | Selling it returns the same 409 as zero stock; receiving creates the row |

## 15. Decisions to confirm

1. **Guest orders** (no customer record): allowed in this plan. If you prefer every order to have a customer, `CustomerId` becomes required and the admin form always creates one first.
2. **Backdating limit:** 30 days, as in CodaStore.
3. **Statuses:** `Confirmed`, `Shipped`, `Delivered`, `Cancelled`. Returns and refunds are not part of this version.
4. **Order discount** instead of coupons or per-line price changes.
5. **Cancelling a `Paid` order:** the payment row stays `Paid` and the refund is handled by hand. Say if you want a `Refunded` payment status now.
