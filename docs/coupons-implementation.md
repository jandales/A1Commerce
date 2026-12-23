# Coupons: Database Design and Process

Status: **implemented** (migration `AddCoupons`, tests in `A1Commerce.Tests/Coupons`; admin screens in A1Commerce-admin). Modeled on the coupons in CodaStore (`app/Models/Coupon.php`, `CouponServices.php`, `FrontCouponServices.php`, `OrderBuilder.php`, `CancelOrder.php`), adapted to this repo's entities, per-variant products, `Customer` and manual orders.

A coupon is a code that takes money off an order. Staff create coupons in the admin and enter a code when they create a manual order; shoppers enter a code at the website checkout. Both use the same rules (`CouponRules`).

## 1. Scope

In:

- Coupons: code, description, discount type (percent or fixed amount), amount, minimum and maximum spend, expiry, usage limits, product and category restrictions, active flag.
- Applying a coupon when staff create a manual order: validate, price the discount on the server, save it on the order.
- Counting uses, and giving a use back when an order is cancelled.
- Admin screens: list, create, edit (with the Audit log tab), delete.
- Reports: the existing Discounts report shows coupon orders by code.

Out (name them so nobody builds them by accident):

- **Fixed product discount** (CodaStore type 2: amount times the number of matching items). Dropped for v1; the two types below cover the deals in use. Can be added as a third `CouponType`.
- **Several coupons on one order**, free shipping coupons, buy-one-get-one, auto-applied coupons.
- **Per-customer coupon assignment** and emailing coupons.

## 2. Process

```text
Staff create coupon  --> Active, UsageCount 0
Staff create manual order, type a code
   server, in the order's transaction:
   1. find the coupon by code            (404 style message: "Coupon not found")
   2. validate it                         (inactive, expired, not started, limit reached,
                                           per-customer limit, minimum spend, no matching items)
   3. discount = coupon rules on the eligible subtotal, capped at the maximum
   4. save CouponId, CouponCode and the discount on the Order
   5. UsageCount + 1 (only if still under the limit), one CouponUsage row
Cancel order  --> UsageCount - 1, CouponUsage row marked Cancelled
```

Rules, checked in this order so the message names the first real problem:

1. The coupon exists and `IsActive`.
2. `StartsAt` has passed (when set) and `ExpiresAt` has not (when set).
3. `UsageLimit` is 0 (no limit) or `UsageCount < UsageLimit`.
4. `PerCustomerLimit` is 0 or the customer has fewer than that many non-cancelled uses. A guest order has no customer, so this limit is not checked for guests.
5. The order's eligible subtotal is at least `MinSpend`.
6. If the coupon is restricted to products or categories, at least one line matches; only matching lines count toward the eligible subtotal. If it also excludes products, those lines do not count.

Discount: reuse `OrderMath.Discount(type, amount, eligibleSubtotal)` (percent is capped at 100, the result never goes over the eligible subtotal). Then cap at `MaxDiscount` when it is above 0.

Two ways to take money off a manual order already exist (the order discount and now a coupon). **Decision:** an order has either a manual discount or a coupon, not both. The form hides one when the other is used, and the server rejects both. This keeps `Order.DiscountType/Value/Amount` meaningful: with a coupon, `DiscountAmount` holds the coupon's result.

The usage count is a counter on a hot row. Two staff entering the last use at the same time must not both win. Use the same pattern as orders: load the coupon tracked and save with the concurrency token (`intConcurrencyId`), so the loser gets a conflict and retries or fails with "coupon limit reached". Do not use `ExecuteUpdate` for the counter; it skips the audit trail (that is why order status moves were rewritten).

## 3. Entities

All inherit `BaseEntity`. Lengths in `*Map`, input rules in `*Validator`, one class per file, back-references `[JsonIgnore]`, same as the rest of the repo. Folder: `Entities/Coupon/`, `Configuration/Coupon/`.

### 3.1 Coupon

| Field | Type | Notes |
|---|---|---|
| `Code` | string | Required, max 40, **unique**, stored upper case, trimmed. What staff type. (CodaStore uses `name` as the code; here `Name` is a label.) |
| `Name` | string | Required, max 100. |
| `Description` | string? | Max 500. |
| `Type` | `CouponType` | `Percent = 0`, `Amount = 1`. |
| `Amount` | decimal(12,2) | Percent: 0 to 100. Amount: above 0. |
| `MinSpend` | decimal(12,2) | 0 means none. |
| `MaxDiscount` | decimal(12,2) | 0 means no cap. |
| `UsageLimit` | int | Total uses, 0 means unlimited. |
| `PerCustomerLimit` | int | 0 means unlimited. |
| `UsageCount` | int | Uses so far. Server-set, ignored from the client. |
| `StartsAt` | DateTime? | |
| `ExpiresAt` | DateTime? | |
| `IsActive` | bool | Default true. |

Check constraints: `Amount >= 0`, `MinSpend >= 0`, `MaxDiscount >= 0`, `UsageLimit >= 0`, `PerCustomerLimit >= 0`, `UsageCount >= 0`, percent not above 100.

### 3.2 CouponProduct

Restricts a coupon to products or excludes them (CodaStore `coupon_restriction_products`, with its `type` string replaced by a flag).

| Field | Type | Notes |
|---|---|---|
| `CouponId` | int | FK, cascade delete. |
| `ProductId` | int | FK, restrict. |
| `Exclude` | bool | false: only these products qualify. true: these products never qualify. |

Unique index on `(CouponId, ProductId)`. Category restriction is a second table, `CouponCategory (CouponId, CategoryId, Exclude)`, only if the shop needs it in v1; start with products.

### 3.3 CouponUsage

One row per order that used a coupon (CodaStore `coupon_useds` and `coupon_usage_users`, merged).

| Field | Type | Notes |
|---|---|---|
| `CouponId` | int | FK, restrict. |
| `OrderId` | int | FK, restrict, **unique** (one coupon per order). |
| `CustomerId` | int? | FK, null for a guest order. Index with `CouponId` for the per-customer limit. |
| `Code` | string | Snapshot of the code used. |
| `Amount` | decimal(12,2) | Discount given. |
| `IsCancelled` | bool | Set when the order is cancelled. |

### 3.4 Order

Add `CouponId int?` (FK, restrict, index) and `CouponCode string?` (max 40, snapshot so the order still reads right if the coupon is edited or removed). `DiscountAmount` carries the money off; `DiscountType/Value` stay empty when a coupon is used.

## 4. API

`CouponController : BaseController<Coupon>`, admin only, standard list, get, create, update, delete. Create and update also accept the product restriction lists.

- `POST /api/Coupon/check` with `{ code, customerId?, lines[] }`: runs rules 1 to 6 against the lines and returns `{ valid, message, discount }`. No state is changed. Staff use it from the order form to preview the discount; the order create re-runs it inside its transaction and is the only thing that counts a use.
- Website checkout: `POST /api/v1/store/checkout/coupon` with `{ code, lines[] }` (signed-in customer, lines as the checkout sends them) previews a code the same way. `couponCode` on `POST .../checkout/cod` and `.../checkout/paypal` applies it: `Store.OrderBusinessLayer` prices it in its plan, counts the use in the order's transaction, and `CancelUnpaidAsync` gives it back, so a shopper leaving PayPal, a declined payment and the unpaid-order job all release the use. A refused code is a 422 with the reason on `CouponCode`. The customer's order list returns `couponCode`.
- `OrderRequest` has `CouponCode`. `OrderServices.PrepareOrderAsync` validates it with the other references (a bad code is a 422 with a message on `CouponCode`), `SaveOrderAsync` writes the coupon fields and the `CouponUsage` row, `CancelOrder` gives the use back.
- Delete is blocked (409) when a `CouponUsage` exists; deactivate instead. This mirrors how CodaStore soft-deletes but keeps order history readable.

Business logic lives in `CouponBusinessLayer` (find by code, validate, price) so the website cart reuses it. Controller stays thin.

## 5. Admin (A1Commerce-admin)

- Sidebar: **Sales > Coupons** (next to Orders and Customers).
- `/coupons` list: Code, Name, Type and amount, Used / limit, Expires, Status. Search, export, add, delete.
- `/coupons/new` and `/coupons/:id/edit`: form card with the Details, Restrictions and Audit log tabs, same layout as Products. Details: code, name, description, type, amount, expiry, active. Restrictions: minimum spend, maximum discount, usage limits, include and exclude product pickers.
- Order create form: a Coupon code field with an Apply button that calls `/Coupon/check` and shows the discount line; the manual discount fields disable while a coupon is applied.
- Order detail: show the coupon code next to the discount.

## 6. Reports and audit

- The Discounts report already groups by discount; group coupon orders by `CouponCode`.
- Coupon changes are audited automatically (`BaseEntity`). Entity name for the audit tab: `Coupon`.
- The usage counter changes on every order; it is a housekeeping-style column, so mark `UsageCount` `[AuditIgnore]` to keep the log readable.

## 7. Tests (A1Commerce.Tests/Coupons)

- Each rule in section 2 fails with its own message and passes at the boundary (exactly the minimum spend, the last allowed use, the expiry instant).
- Percent and amount discounts, the maximum cap, the eligible-lines-only subtotal, include and exclude restrictions.
- Two simultaneous orders on the last use: one wins, one gets the limit message.
- Cancel gives the use back once, not twice.
- A coupon and a manual discount together is rejected.
- Create, edit and delete validation (duplicate code, percent over 100, delete after use).

## 8. Build order

1. Backend: enum, entities, maps, DbContext, migration `AddCoupons`, business layer, validator, controller, DI.
2. Backend: `validate` endpoint, order integration (`CouponId`, `CouponCode`, `CouponUsage`, cancel), tests.
3. Admin: service, list, form with tabs, sidebar and route.
4. Admin: coupon field on the order form and the coupon on the order detail.
5. Reports: group by code.

## 9. Open questions

1. Is a coupon code case-insensitive? Plan: yes, stored and compared upper case.
2. Do coupons apply before or after shipping? Plan: to the items subtotal only, never to shipping.
3. Category restrictions in v1, or products only? Plan: products only.
4. Should a guest be limited per phone number? Plan: no, only customers have a per-customer limit.
5. Is "fixed product discount" from CodaStore used by the shop today? If yes it comes back as a third type.
