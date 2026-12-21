# Reviews: Database Design and Process

Status: **built**: backend, admin moderation, and the website reviews on the product page (A1Commerce-store). Modeled on product reviews in CodaStore (`app/Models/Review.php`, `ReviewServices.php`, `Store/ReviewController.php`, `StoreReviewRequest.php`, admin `resources/views/admin/reviews/index.blade.php`), adapted to this repo's `Product`, `Customer` and `Order`.

A review is a star rating (1 to 5) and a comment a customer leaves on a product. Staff moderate reviews in the admin: block, unblock, delete. The website shows only unblocked reviews and the product's average rating.

## 1. Scope

In:

- Review entity: product, customer, rating, comment, blocked flag.
- One review per customer per product; a second submit edits the first (same as CodaStore).
- Moderation in the admin: list with filters, block/unblock, delete, bulk delete, Audit log.
- Rating summary per product (average, count) for the website and the admin product list.
- Customer-facing endpoints so the store repo can post, edit and delete the customer's own review.

Out:

- Photos on reviews, helpful votes, replies from the shop, email notification to staff.
- Staff creating a review on behalf of a customer.
- Review of a vendor or order (products only).

## 2. Process

```text
Customer (signed in) posts review on a product
   1. product exists and is active
   2. a Delivered order containing the product is linked when there is one ("Verified purchase"); not required
   3. no review yet  -> create, IsBlocked = false
      review exists  -> update rating and comment
Staff open Reviews list -> filter / search -> Block (hidden on site) or Delete
Website product page    -> unblocked reviews + average + count
```

Rules (same as CodaStore `StoreReviewRequest`):

- Rating: integer 1 to 5, required on create.
- Comment: required, trimmed, max 1000.
- A customer can edit or delete only their own review. Staff can block or delete any.
- Blocked review: not shown on the site, not counted in the average. The author still sees it (marked "pending") so a block is not a visible rejection. Plan: author sees it.

CodaStore's `block` was a nullable int that needed a backfill migration (null vs 0). Here `IsBlocked` is a non-null bool default false, so no backfill.

## 3. Entities

Inherit `BaseEntity`; `Entities/Review.cs`, `Configuration/ReviewMap.cs`; one class per file, same as the rest.

### 3.1 Review

| Field | Type | Notes |
|---|---|---|
| `ProductId` | int | FK, cascade delete, index. |
| `CustomerId` | int | FK, restrict. |
| `OrderId` | int? | The delivered order that qualified the review. Null if verification is off. |
| `Rating` | int | 1 to 5, check constraint. |
| `Comment` | string | Required, max 1000. |
| `IsBlocked` | bool | Default false. |

Unique index on `(ProductId, CustomerId)`: one review per customer per product. Index on `(ProductId, IsBlocked)` for the site list and the average.

Navigation: `Product`, `Customer` (`[JsonIgnore]` on back references).

### 3.2 Product rating summary

Do not store the average on `Product` in v1. Compute with one grouped query (`AVG`, `COUNT` where `IsBlocked = false`). Reviews are low volume; denormalizing adds a counter that must stay in sync. Revisit if the product list gets slow. Shortcut noted: upgrade to `Product.RatingAverage` and `RatingCount` updated in the same tracked save.

## 4. API

Admin (`[Authorize(Roles = Roles.Admin)]`), `ReviewController : BaseController<Review>`:

- `GET /api/Review` list with paging, search (comment, product name, customer name), filters `blocked` and `rating`. Response includes product name and customer name.
- `GET /api/Review/{id}`, `DELETE /api/Review/{id}`, `DELETE /api/Review/bulk` (ids).
- `PUT /api/Review/{id}/block` toggles `IsBlocked`. Tracked entity save so it shows in the audit log (not `ExecuteUpdate`).
- Create and update are not exposed to admin; reviews come from customers.

Customer (store):

`StoreReviewController`, route `/api/v1/store/products/{productId}/reviews`:

- `GET`, public: `{ summary: { average, count }, breakdown: [1-star .. 5-star counts], reviews, mine }`. `reviews` are the visible reviews, newest first, without the caller's own; `mine` is the signed-in customer's review, also when blocked (`isBlocked: true`). Each review has `author` as first name and last initial ("Ana C."), never the full name or email, and `verified`.
- `POST`, signed-in customer, `{ rating, comment }`: creates or edits their review and answers with the refreshed list. Field errors are keyed `rating` and `comment`.
- `DELETE mine`, signed-in customer: deletes their own review of the product.

Logic in `ReviewBusinessLayer` with `IReviewBusinessLayer` (link a delivered order, upsert, summary, store list, delete own); rating and comment are checked in `SubmitAsync`, which returns field errors; DI in `Program.cs`.

## 5. Admin (A1Commerce-admin)

- Sidebar: **Sales > Reviews**, after Customers.
- `/reviews` list (`ListCard`): Product, Customer, Rating (stars), Comment (truncated), Date, Status (Blocked / Visible). Search, filter by status and rating, row actions Block/Unblock and Delete, select rows for bulk delete.
- `/reviews/:id` read-only detail with full comment, links to product, customer and order, Block button, and the **Audit log** tab (`<AuditLog entityType="Review" entityId={id} />`).
- Product form: a **Reviews** tab is not v1; show average and count next to the product name in the list instead.
- Service `src/services/reviews.ts`, page folder `src/pages/reviews/`, lazy routes in `src/routes/index.tsx`.

## 6. Audit and reports

- Review changes audited automatically via `BaseEntity`. Entity name: `Review`.
- Reports: none in v1. Later: lowest-rated products.

## 7. Tests (A1Commerce.Tests/Reviews)

- Rating 0 and 6 rejected; 1 and 5 accepted. Empty and over-1000 comment rejected.
- Second post by same customer updates, does not duplicate.
- Customer without a Delivered order can review, unverified; with one, the review is verified.
- Store list: blocked reviews hidden from others but shown to the author; short author name; summary and breakdown.
- A customer deletes only their own review.
- Block removes the review from the public list and from the average; unblock restores it.
- Customer cannot edit or delete another customer's review.
- Deleting a product removes its reviews.

## 8. Build order

1. Backend: entity, map, DbContext, migration `AddReviews`, business layer, validator, controller, DI.
2. Backend: customer endpoints, purchase verification, summary, tests.
3. Admin: service, list page, detail page with Audit log, sidebar and routes.
4. Admin: rating average on the products list.

## 9. Open questions

1. Verified purchase only (Delivered order required), or any signed-in customer? **Decided: any signed-in customer, as on CodaStore's product page.** The delivered order is still linked when there is one and the website shows "Verified purchase".
2. Should new reviews wait for approval (hidden until staff unblock) or show at once? Plan: show at once, staff block after, same as CodaStore.
3. Can the author see their own blocked review? Plan: yes.
4. Can a customer edit a review after it is blocked? Plan: no.
5. Allow a rating without a comment? Plan: no, CodaStore requires both.
