# Payment Service: Database Design and Process

Takes payment for website orders by cash on delivery (COD) or PayPal, and can be extended to GCash, Maya and others.
Status: the API is built. The store and admin apps are not updated yet (section 12).

## 1. Scope

Included:

- Creating a payment at checkout, capture, cancel, retry, full and partial refunds.
- PayPal webhooks with signature verification.
- A history of every attempt, and protection against duplicate payments.

Not included: GCash, Maya or Stripe providers, refunds of COD payments, saved cards.

## 2. Setup

1. Apply the migration. Until this is done, checkout saves the order and then fails.

   ```bash
   dotnet ef database update --project A1Commerce.Infrastructure/A1Commerce.Infrastructure --startup-project A1Commerce.Web
   ```

2. Fill in the `PayPal` section:

   | Setting | Purpose |
   |---|---|
   | `ClientId`, `ClientSecret` | PayPal app credentials |
   | `Environment` | `Sandbox` (default) or `Live`. The PayPal address is chosen from this. |
   | `WebhookId` | Id of the webhook in the PayPal dashboard. Without it every webhook is refused. |
   | `ReturnUrl`, `CancelUrl` | Store pages PayPal sends the customer back to. Sent only when both are set. |
   | `UnpaidOrderMinutes` | Age at which an unpaid order is cancelled. Default 60, minimum 15. |

   Keep `ClientSecret` out of source control. Use user secrets in development and environment variables
   (`PayPal__ClientSecret`) on a server:

   ```bash
   dotnet user-secrets init --project A1Commerce.Web
   dotnet user-secrets set "PayPal:ClientSecret" "<secret>" --project A1Commerce.Web
   ```

3. In the PayPal dashboard, create a webhook for `https://<api address>/api/webhooks/paypal` with these events:
   - `CHECKOUT.ORDER.APPROVED`
   - `PAYMENT.CAPTURE.COMPLETED`, `PAYMENT.CAPTURE.PENDING`, `PAYMENT.CAPTURE.DENIED`, `PAYMENT.CAPTURE.DECLINED`
   - `PAYMENT.CAPTURE.REFUNDED`

   PayPal needs a public HTTPS address, so it can't reach `localhost` directly.

The currency comes from the store settings, not from the `PayPal` section.

## 3. Structure

```
CheckOutBusinessLayer ─┐
PaymentController ─────┼─> PaymentService ─┬─> CodPaymentProvider
PayPalWebhookService ──┘                   └─> PayPalPaymentProvider ─> PayPalClient ─> PayPal
```

| Class | Job |
|---|---|
| `PaymentService` | The payment rules: ownership, amounts, attempts, refund limits, saving. Contains no PayPal calls. |
| `IPaymentProvider` | What every payment method must be able to do. Chosen by `PaymentMethod`. |
| `CodPaymentProvider` | Leaves the payment pending. Calls no outside service. |
| `PayPalPaymentProvider` | Translates PayPal's answers and errors into the system's own. |
| `PayPalClient` | Sends the web requests to PayPal and verifies webhook signatures. |
| `PayPalWebhookService` | Verifies, stores and handles PayPal's events. |
| `PayPalUnpaidOrderJob` | Every 10 minutes, records or cancels old unpaid PayPal orders. |
| `CurrentCustomer` | Finds the signed-in customer. |

## 4. Process

### 4.1 Checkout

`CheckOutBusinessLayer.CheckoutAsync`:

1. Checks that the payment method is available, before anything is saved.
2. Creates the order and deducts stock in one transaction.
3. Calls `CreatePaymentAsync` after that transaction is committed, so a slow PayPal answer never holds database locks.

`CreatePaymentAsync` checks the method, amount and currency against the saved order, then calls `ProcessPaymentAsync`,
which starts a payment or continues an existing one.

### 4.2 Cash on delivery

1. The payment is `Pending` and there is no payment link.
2. When staff mark the order as delivered, it becomes `Paid` with the date and the user.

Customers can't capture, cancel or refund a COD payment through the API. Staff cancel the order in the admin.

### 4.3 PayPal

1. Checkout returns `paymentUrl` and `providerPaymentId`. The payment is `Awaiting`.
2. The customer approves it, either at `paymentUrl` or with PayPal buttons using `providerPaymentId`.
3. The store calls `POST /api/payments/{id}/capture`. The `CHECKOUT.ORDER.APPROVED` webhook does the same if the customer
   closes the page.
4. The captured amount and currency are compared with the order, and the payment becomes `Paid`.

| Situation | Result |
|---|---|
| PayPal doesn't answer while creating | `Processing`. The order is kept, and a retry repeats the same attempt. |
| PayPal doesn't answer while capturing | PayPal is asked for the real status before answering |
| PayPal declines | `Failed`. The order is kept and the customer can retry with a new attempt. |
| Not approved yet | 409, nothing changes |
| Wrong amount captured | Refunded, and the order is cancelled and restocked |
| Money arrives after the order was cancelled | Refunded |
| A refund fails | Logged as critical. Refund it in the PayPal dashboard. |

### 4.4 Refunds

- Admin only. Leave `amount` out to refund everything that remains.
- Refunds can't add up to more than the payment.
- If PayPal doesn't answer, repeat the refund with the same amount. It is not paid out twice.
- Refunds made in the PayPal dashboard are recorded through the webhook.
- A refund doesn't cancel the order or restock it, and cancelling an order in the admin doesn't refund it.

## 5. Database

Migration: `AddPaymentTransactionsAndWebhooks`. It adds two tables and changes no existing data.

### 5.1 OrderPayments (existing, no schema change)

Still one row per order; orders and reports depend on that. For PayPal, `Reference` holds the PayPal order id until
payment and the capture id afterwards. Refunds use the capture id.

### 5.2 PaymentTransactions

One row per attempt, capture, cancellation or refund.

| Column | Type | Description |
|---|---|---|
| OrderPaymentId | int | The payment. Deleted with it. |
| Provider | int | `None` = 0, `PayPal` = 1 |
| Type | int | `Create` = 0, `Capture` = 1, `Cancel` = 2, `Refund` = 3 |
| Status | int | `Pending` = 0, `Succeeded` = 1, `Failed` = 2, `Unknown` = 3 (no answer from the provider) |
| TransactionReference | nvarchar(100) | Our own reference, unique. Sent to PayPal so a repeated request isn't processed twice. |
| ProviderTransactionId | nvarchar(100)? | The provider's id |
| Amount | decimal(18,2) | Never negative |
| Currency | nvarchar(3) | |
| ResponseCode | nvarchar(100)? | The provider's code, such as `INSTRUMENT_DECLINED` |

For COD, a `Create` row that is `Succeeded` means the payment was set up, not that the money was collected.

### 5.3 PaymentWebhooks

| Column | Type | Description |
|---|---|---|
| Provider, ProviderEventId | int, nvarchar(100) | Unique together, so a repeated event is handled once |
| EventType | nvarchar(100) | |
| Payload | nvarchar(max) | The event as received. It can contain customer details. |
| ProcessingStatus | int | `Received` = 0, `Processed` = 1, `Ignored` = 2, `Failed` = 3 |
| ReceivedAt, ProcessedAt | datetime2 | |

Both tables also have the `BaseEntity` columns, and are left out of the audit log and model events.

### 5.4 Payment statuses

| Value | Status | Saved on the payment | Meaning |
|---|---|---|---|
| 0 | Pending | Yes | COD, not collected |
| 1 | Awaiting | Yes | Waiting for an online payment |
| 2 | Paid | Yes | Money received |
| 3 | Processing | No, API answer only | Not confirmed by the provider yet |
| 4 | Failed | No, API answer only | This attempt failed; the payment stays `Awaiting` so it can be retried |
| 5 | Expired | Yes | Not paid in time |
| 6 | Cancelled | Yes | Cancelled before payment |
| 7 | PartiallyRefunded | Yes | |
| 8 | Refunded | Yes | |

Values 0 to 2 are already stored in existing orders. Never renumber them.

## 6. API

All routes also exist under `/api/v1/`. Answers use the `ApiResponse` envelope, except the webhook's empty 200.
Enums are sent as numbers.

| Method | Route | Access |
|---|---|---|
| POST | `/api/store/checkout` | Signed-in customer |
| GET | `/api/payments/{id}` | Owner or admin |
| GET | `/api/payments/order/{orderId}` | Owner or admin |
| POST | `/api/payments/{id}/capture` | Owner |
| POST | `/api/payments/{id}/cancel` | Owner |
| POST | `/api/payments/{id}/retry` | Owner |
| POST | `/api/payments/{id}/refund` | Admin |
| POST | `/api/webhooks/paypal` | PayPal, checked by signature |

Someone else's payment answers 404, so its existence isn't revealed. Checkout ignores any `customerId` in the request and
uses the signed-in customer.

Checkout request (`paymentMethod`: 0 = COD, 6 = PayPal):

```json
{
  "address": { "firstName": "Ana", "lastName": "Reyes", "phone": "0917", "line1": "1 Main", "city": "Lima", "country": "Peru" },
  "shippingMethodId": 1,
  "paymentMethod": 6,
  "couponCode": null,
  "lines": [{ "productId": 15, "quantity": 1 }]
}
```

The `data` of the answer:

```json
{
  "orderId": 16,
  "orderNumber": "ORD-000016",
  "status": "pending",
  "total": 100.00,
  "currency": "USD",
  "payment": {
    "paymentId": 16,
    "orderId": 16,
    "paymentMethod": 6,
    "provider": 1,
    "status": 1,
    "paymentUrl": "https://www.sandbox.paypal.com/checkoutnow?token=...",
    "providerPaymentId": "...",
    "message": "PayPal checkout started."
  }
}
```

Check `payment.status` even when the request succeeds: `Failed` (4) and `Processing` (3) are also returned with 200.

Refund request, where both fields are optional:

```json
{ "amount": 30.00, "reason": "Damaged item" }
```

## 7. Security

- Amounts and currency come from the saved order, never from the browser.
- Card numbers, CVV and PayPal credentials are never saved or logged.
- Webhooks are checked with PayPal before they are stored or handled.
- Checkout and retry are rate limited.

## 8. Adding a provider (example: GCash)

1. Add `GCash` to `PaymentProviderType`. `PaymentMethod.GCash` already exists.
2. Create a client for the GCash API, with its settings section.
3. Create `GCashPaymentProvider : IPaymentProvider`:
   - `EnsureAvailableAsync` checks the store setting and the credentials.
   - Throw `PaymentTimeoutException` when the outcome is unknown and `PaymentProviderException` when the request was refused.
     Retries depend on this difference.
   - Send `request.Reference` to the provider as its idempotency key.
4. Register it in `Program.cs`: `builder.Services.AddScoped<IPaymentProvider, GCashPaymentProvider>();`
5. Allow the method in `CheckOutBusinessLayer.CheckoutAsync`, which accepts only COD and PayPal.
6. Add a webhook service and controller, calling `SyncAsync` and `RecordRefundAsync`.
7. Give the failure messages neutral wording. `PaymentService` uses `checkout.paypal_failed` and `checkout.paypal_declined`,
   which name PayPal.
8. `PayPalUnpaidOrderJob` and the filter in `StoreCustomerOrderService` cover only PayPal. Extend both.

The rules in `PaymentService` need no other change.

## 9. Files

| Layer | Files |
|---|---|
| Core | `Entities/Payment/`, `Configuration/Payment/`, `DTO/Payment/`, `Enums/Payment/`, `Enums/Order/PaymentStatus.cs`, `Exceptions/Payment*Exception.cs`, `Exceptions/PayPal*Exception.cs` |
| Infrastructure | `I25DbContext.cs`, `Migrations/20261223142102_AddPaymentTransactionsAndWebhooks.cs` |
| BusinessLayer | `Implementation/Payments/`, `Implementation/Interface/Payment/`, `Implementation/CheckOutBusinessLayer.cs`, `Implementation/Checkout/PayPalUnpaidOrderJob.cs` |
| Web | `Controllers/PaymentController.cs`, `Controllers/PayPalWebhookController.cs`, `Controllers/Store/CheckoutController.cs`, `Customers/CurrentCustomer.cs`, `lang/{en,es}/payments.json`, `Program.cs` |

## 10. Tests (A1Commerce.Tests/Payments)

16 tests use a real SQL Server database and a fake PayPal client. They cover COD, capture, simultaneous captures, ownership,
timeouts, declines, retries, cancelling, wrong amounts, refunds and webhooks.

```bash
dotnet test A1Commerce.Tests --filter "FullyQualifiedName~Tests.Payments"
```

This drops and recreates the test database (see `CLAUDE.md`).

## 11. Sandbox checklist

Not done yet; the real PayPal service has not been used with this code.

- [ ] Pay with a sandbox account and capture. The payment is `Paid`.
- [ ] Approve, close the page before capture, and check that the webhook completes it.
- [ ] Cancel an unpaid payment. Stock comes back.
- [ ] Refund part of a payment, then the rest.
- [ ] Refund in the PayPal dashboard and check that it appears in the API.
- [ ] Repeat with the store's real currency, and confirm that the PayPal account accepts it.

## 12. Open items

- The store app still calls the old checkout endpoints.
- The admin app has no labels for statuses 3 to 8 and no refund button.
- Reports count refunded orders as full sales.
- Delivering a COD order doesn't add a "cash collected" row to `PaymentTransactions`.
- Capturing a COD payment answers "This payment has not been started", which is misleading.
- The old `CheckoutService` is still registered but no controller uses it.
- `PaymentWebhooks.Payload` is kept forever. Decide how long to keep it.
- Payments reversed by PayPal (`PAYMENT.CAPTURE.REVERSED`) and disputes are not handled.
