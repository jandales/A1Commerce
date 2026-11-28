# Receiving Products: Database Design and Process

Status: **implemented** (branch `feature/receiving`, migration `AddReceiving`, tests in `A1Commerce.Tests/Receiving`).

Record a delivery from a vendor as one document (a **receipt**) with many lines. Posting it adds the units to stock in one transaction, sends units that arrived damaged straight to a *Damaged* bucket, and writes one ledger row per line.

This repo has no variants or inventory yet (see `product-catalog-implementation.md` section 11), so stock here is designed per product.

## 1. Scope

In:

- Vendors, receipts (Draft then Posted), receipt lines, stock balance per product, stock movement ledger.
- Optional unit cost per line, kept as a weighted-average cost on the product's stock row.

Out (named so nobody builds them by accident):

- **Variants.** Stock is per `Product` for now. When `ProductVariant` exists, add a nullable `ProductVariantId` to the balance, line and movement tables (the unique indexes below change to include it).
- **Purchase Orders** (ordered vs received, partial deliveries). A receipt is always a direct delivery. A nullable `PurchaseOrderId` is added with the PO feature, not before.
- **Void / edit of a posted receipt.** Fix mistakes with a stock adjustment (`StockMovement` reason `Adjustment`, endpoint out of scope here). Void is a later phase.
- Warehouses/locations, storefront stock checks, order reservation, margin reports.

## 2. Process

```text
Create receipt (Draft)  --edit lines, count boxes-->  Post  -->  Posted (locked)
   no stock change                                     |
                                                       v
                          per line, in ONE transaction:
                            available += qty - damaged
                            damaged   += damaged
                            cost       = weighted average (if unit cost given)
                            insert StockMovement (reason Received, receipt id)
```

1. **Create draft.** Vendor (optional), reference (invoice / delivery no.), received date, note, lines. Number `RCV-000123` is assigned on create. Saving a draft never touches stock. `PUT` replaces the lines (same "request is the full new state" rule as `Product`).
2. **Post.** Refused unless the receipt is a Draft with at least one line. Steps inside one DB transaction:
   1. Claim the receipt: `UPDATE StockReceipts SET Status = Posted ... WHERE id = @id AND Status = Draft`. If 0 rows changed, return 409 (double click or second tab). This is the double-post guard.
   2. For each line, load or create the product's `ProductStock` row, then apply the arithmetic in section 4.
   3. Insert one `StockMovement` per line.
   4. Set `PostedAt` / `PostedByUserId`.
   Any failure rolls everything back, nothing is half-applied.
3. **Posted is read-only.** `PUT` and `DELETE` return 409. Drafts can be deleted (lines cascade).

Why the status claim is an `UPDATE ... WHERE` and not a read-then-write: two concurrent requests both read "Draft" and both post. The conditional update lets exactly one win without needing explicit row locks.

## 3. Entities

All inherit `BaseEntity`; no data annotations, lengths in the `*Map` classes, input rules in `*Validator` classes, back-references `[JsonIgnore]` and nullable (same conventions as the catalog).

### 3.1 Vendor

| Field | Type | Notes |
|---|---|---|
| `Name` | string | Required, max 200, **unique** |
| `ContactPerson` | string? | Max 200 |
| `Email` | string? | Max 200, valid email |
| `Phone` | string? | Max 50 |
| `Address` | string? | Max 500 |
| `Note` | string? | Max 2000 |
| `IsActive` | bool | Default `true`. Inactive vendors cannot be picked on new receipts |

A vendor with receipts cannot be deleted (FK Restrict, 409); deactivate it instead.

### 3.2 StockReceipt

| Field | Type | Notes |
|---|---|---|
| `Number` | string | `RCV-000123`, max 20, **unique**, generated from a SQL Server sequence (`NEXT VALUE FOR ReceiptNumbers`), not `MAX()+1`, so two creates never collide |
| `VendorId` | int? | FK to `Vendors`, Restrict |
| `Reference` | string? | Vendor invoice / delivery number, max 100 |
| `Status` | `ReceiptStatus` | `Draft = 0`, `Posted = 1`; stored as int, default `Draft` |
| `ReceivedAt` | DateOnly | Defaults to today |
| `Note` | string? | Max 2000 |
| `CreatedByUserId` | int | FK to `Users`, Restrict |
| `PostedByUserId` | int? | FK to `Users`, Restrict; set on post |
| `PostedAt` | DateTime? | Set on post |
| `Lines` | list | `StockReceiptItem`, cascade |

### 3.3 StockReceiptItem

| Field | Type | Notes |
|---|---|---|
| `StockReceiptId` | int | Required, FK Cascade |
| `ProductId` | int | Required, FK to `Products`, **Restrict** (a product with receipt history cannot be deleted) |
| `QtyReceived` | int | 1 or more. Total units that arrived, damaged included |
| `QtyDamaged` | int | 0 to `QtyReceived`. Of those, arrived damaged |
| `UnitCost` | decimal? | `decimal(18,2)`, not negative, null = unknown |

Unique index on `(StockReceiptId, ProductId)`: the same product twice on one receipt is a validation error (merge the quantities).

### 3.4 ProductStock (balance)

| Field | Type | Notes |
|---|---|---|
| `ProductId` | int | FK to `Products`, Restrict, **unique** (one balance row per product), created on first receipt |
| `QtyAvailable` | int | Sellable units. Check constraint `>= 0` |
| `QtyDamaged` | int | Not sellable. Check constraint `>= 0` |
| `Cost` | decimal? | `decimal(18,2)`, weighted-average unit cost, null = unknown |

`intConcurrencyId` (already on `BaseEntity`) protects this row if a posting races with another stock writer: the loser gets a concurrency exception and the whole post rolls back.

### 3.5 StockMovement (append-only ledger)

| Field | Type | Notes |
|---|---|---|
| `ProductId` | int | FK Restrict, index on `(ProductId, CreateAt)` |
| `Reason` | `StockMovementReason` | `Received = 0` now; `Adjustment`, `Sold`, `Voided` later |
| `AvailableChange` | int | Signed |
| `DamagedChange` | int | Signed |
| `AvailableAfter` | int | Balance snapshot after this move |
| `DamagedAfter` | int | Balance snapshot after this move |
| `StockReceiptId` | int? | FK to `StockReceipts`, Restrict, index |
| `Note` | string? | Max 500 (vendor name + reference for receipts) |
| `UserId` | int | Who caused it |

Never updated or deleted. Mark the class `[NoModelEvents]` (high volume, it is itself the history); the generic audit rows still apply.

## 4. Posting arithmetic

Per line, with `S` = the product's stock row **before** the line:

```text
good = QtyReceived - QtyDamaged

S.QtyAvailable += good
S.QtyDamaged   += QtyDamaged

if UnitCost is not null:
    onHand = max(S.QtyAvailable_before + S.QtyDamaged_before, 0)
    S.Cost = (S.Cost * onHand + UnitCost * QtyReceived) / (onHand + QtyReceived)   // S.Cost null -> UnitCost
// UnitCost null: Cost unchanged
```

Damaged units count in the average because they were paid for. Round `Cost` to 2 decimals (`MidpointRounding.AwayFromZero`) after dividing in `decimal`. Worked example: 10 on hand at 100, receive 10 at 200, cost becomes 150.

Example receipt: vendor *Manila Textiles*, reference INV-0458.

| Product | Received | Damaged | Added to Available | Added to Damaged |
|---|---:|---:|---:|---:|
| Classic T-Shirt | 50 | 2 | 48 | 2 |
| Denim Jacket | 24 | 0 | 24 | 0 |

## 5. Relationships

```text
Vendor ──0..1── StockReceipt ──1..*── StockReceiptItem ──*..1── Product ──1..1── ProductStock
                    │                                              │
                    └──────────────0..*── StockMovement ──*..1─────┘
User ── CreatedBy / PostedBy ── StockReceipt
```

## 6. EF Core configuration and constraints

New maps in `Core/Configuration`: `VendorMap`, `StockReceiptMap`, `StockReceiptItemMap`, `ProductStockMap`, `StockMovementMap`; register them and the five `DbSet`s in `I25DbContext`. One migration, `AddReceiving`: new tables only, no change to existing ones, safe on a live database.

| Table | Constraint |
|---|---|
| `Vendors` | Unique index on `Name` |
| `StockReceipts` | Unique index on `Number`; FK `VendorId` Restrict; FKs to `Users` Restrict; index on `(Status, ReceivedAt)` for the list page |
| `StockReceiptItems` | FK `StockReceiptId` Cascade; FK `ProductId` Restrict; unique `(StockReceiptId, ProductId)`; check `QtyReceived >= 1`, `QtyDamaged BETWEEN 0 AND QtyReceived`, `UnitCost >= 0` |
| `ProductStocks` | Unique index on `ProductId`; checks `QtyAvailable >= 0`, `QtyDamaged >= 0` |
| `StockMovements` | FK `ProductId` and `StockReceiptId` Restrict; index `(ProductId, CreateAt)` |

- Money is `decimal(18,2)`, never floating point.
- Database collation ignores case, so vendor names `Acme` and `acme` collide (409).
- Check constraints are the last line of defence; validators and the business layer give the friendly errors first.

## 7. Validation

FluentValidation in `Web/Validator/`: `VendorValidator`, `StockReceiptValidator` (applies `StockReceiptItemValidator` per line).

- Vendor: name required max 200; email valid; lengths as in 3.1.
- Receipt: at least one line to **post** (a draft may be empty); `ReceivedAt` not in the future; reference max 100; note max 2000.
- Line: product required and must exist (business layer, 422); `QtyReceived >= 1`; `0 <= QtyDamaged <= QtyReceived`; `UnitCost >= 0` with at most 2 decimals; no duplicate product in one receipt.
- Vendor picked on a receipt must exist and be active (422).

## 8. API

`VendorController : BaseController<Vendor>` and `StockReceiptController : BaseController<StockReceipt>`, both `[Authorize(Roles = Roles.Admin)]`, routed at `/api/...` and `/api/v1/...`.

| Method | Endpoint | Purpose |
|---|---|---|
| `GET/POST/PUT/DELETE` | `/api/Vendor`, `/api/Vendor/get`, `/api/Vendor/{id}` | Standard CRUD; delete 409 when receipts exist |
| `GET` | `/api/StockReceipt/get` | List with filter by status, vendor, date; sort; page |
| `GET` | `/api/StockReceipt/{id}` | Receipt with lines (product name included) and vendor |
| `POST` | `/api/StockReceipt` | Create a Draft with nested `lines[]` |
| `PUT` | `/api/StockReceipt` | Replace a Draft's header and lines; 409 if Posted |
| `DELETE` | `/api/StockReceipt` | Delete a Draft; 409 if Posted |
| `POST` | `/api/StockReceipt/{id}/post` | Post it (section 2) |
| `GET` | `/api/ProductStock/{productId}` | Balance (available, damaged, cost) |
| `GET` | `/api/StockMovement/get?productId=` | Ledger, filter/sort/page |

`StockReceiptController` overrides the generic POST/PUT/DELETE so that `Status`, `Number`, `PostedAt` and `PostedBy*` are ignored if sent by the client. Error mapping: validation 400, unknown product/vendor 422, receipt not a Draft or double post 409, unknown receipt 404.

## 9. Implementation

| Layer | Files |
|---|---|
| Core | `Entities/{Vendor,StockReceipt,StockReceiptItem,ProductStock,StockMovement}.cs`, `Entities/{ReceiptStatus,StockMovementReason}.cs`, the five maps |
| Infrastructure | `I25DbContext` changes, migration `AddReceiving` (includes the `ReceiptNumbers` sequence) |
| BusinessLayer | `IStockReceiptBusinessLayer` + `StockReceiptBusinessLayer` (`AddAsync`, `UpdateSync`, `PostAsync`), `IVendorBusinessLayer` + `VendorBusinessLayer` |
| Web | the two controllers, the validators, `AddScoped` registrations in `Program.cs`, translation keys in `lang/{en,es}` (`receipts.posted`, `receipts.alreadyPosted`, `receipts.empty`, ...) |

`PostAsync` uses `Database.BeginTransactionAsync`, the conditional `ExecuteUpdateAsync` claim, then loads the affected `ProductStock` rows in one query, applies section 4 in memory, inserts movements, and calls `SaveChangesAsync` once (audit rows are written in that same transaction).

As built:

- The `ProductStock` rows are read `WITH (UPDLOCK, HOLDLOCK)`, in `ProductId` order. With only the concurrency token, several posts for the same product at once used up their retries and failed with 409 (found by the concurrency test). With the lock they wait their turn. The token and a 3-attempt retry (concurrency conflict, deadlock, unique clash) stay as a backstop.
- `PUT` and `DELETE` load the receipt and refuse it if it isn't a Draft (409). If a post lands between that check and the save, the concurrency token catches it: posting bumps `intConcurrencyId`, and an edit always updates the receipt row, so the late edit or delete gets 409 and changes nothing.
- `ProductStock` and `StockMovement` have read-only controllers (no generic POST/PUT/DELETE). `GET /api/StockMovement/get` also accepts `?productId=`, newest first by default.
- `BaseBusinessLayer.DeleteAsync` is now virtual, and a `ListQuery()` hook lets the receipt list include the vendor.
- "Today" (default `ReceivedAt`, and the not-in-the-future rule) uses the server's time zone.

## 10. Implementation order

1. Vendor entity, map, migration, controller, validator.
2. `ProductStock` and `StockMovement` entities, maps.
3. `StockReceipt` and `StockReceiptItem` entities, maps, sequence; one migration for steps 2-3.
4. Draft create / update / delete with validation.
5. `PostAsync` with the arithmetic and ledger.
6. Read endpoints for balance and movements.

There is no test project yet. Before step 5 ships, add one (xUnit + SQL Server or SQLite in memory is not enough for the conditional update and sequence, so use a real SQL Server test database) covering the acceptance cases below.

## 11. Acceptance criteria

- A draft saves and edits without changing stock; deleting a draft works.
- Posting adds `QtyReceived - QtyDamaged` to available and `QtyDamaged` to damaged, one movement per line with the right `After` balances and the receipt id.
- Weighted cost: 10 at 100 + 10 at 200 gives 150; first receipt takes the unit cost; a line without cost leaves cost unchanged.
- Posting twice (sequentially or concurrently) changes stock once; the second call gets 409.
- A posted receipt cannot be edited or deleted (409).
- `QtyDamaged > QtyReceived`, `QtyReceived < 1`, negative cost and duplicate product lines are rejected (400).
- A vendor with receipts cannot be deleted; an inactive vendor cannot be picked; vendor names are unique.
- A product with receipt history cannot be deleted (409).
- Non-admin users get 403.

## 12. Risks

| Risk | Handling |
|---|---|
| Stock added twice (double click, two tabs) | Conditional `UPDATE ... WHERE Status = Draft` claims the receipt; only one wins |
| Wrong quantity posted | Draft step for counting; fix with a stock adjustment now, Void later |
| Two writers change the same balance | Balance rows read under `UPDLOCK, HOLDLOCK`; `intConcurrencyId` token plus retry as backstop |
| Balance drifts from history | Balance and movement are written in the same transaction; `AvailableAfter` on the ledger allows an audit query comparing the last movement to `ProductStock` |
| Receipt number collision | SQL Server sequence, unique index as backstop |
| Variants added later | Documented migration path (nullable `ProductVariantId`, unique indexes widened); no data rewrite needed for existing product-level rows |
| Wrong unit cost skews the average | Receipt keeps its original `UnitCost`; a manual cost override endpoint is a later addition |
