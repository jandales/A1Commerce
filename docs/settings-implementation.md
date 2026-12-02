# Store Settings: Database Design and Process

Status: **implemented** (branch `feature/settings`, migration `AddStoreSettings`, tests in `A1Commerce.Tests/Settings`; admin screens in A1Commerce-admin). Modeled on the Settings area of CodaStore (`SettingController`, `GeneralSetting`, `CashOnDelivery`, the `admin/setting` views), after reading its code, adapted to A1Commerce's API plus admin app and to what already exists here: `ShippingMethod` (API only), `Order` and `OrderPayment`, and options that today live only in `appsettings.json` (`Reports:TimeZone`, `Reports:LowStock`).

A **Settings** area in the admin where staff change how the store behaves without a deployment: the store's identity and contact details, time zone and display formats, the low-stock level, which payment methods staff can use, and the shipping methods.

## 1. What CodaStore does, and what changes here

CodaStore keeps General, Company and Payment settings in one row (`GeneralSetting`, id 1), edited by plain forms, plus separate CRUD screens for shipping methods, couriers, pages, social sites and failed emails. Its weak spots, and the answer here:

| CodaStore weak spot | Here |
|---|---|
| The Email settings page has fields and no save route; Social update returns the request | Only screens that save are built. Mail settings stay in server configuration (they hold secrets) |
| Date format and time format are saved but not used outside the settings page | The admin reads them from the public settings endpoint and uses them to show dates and times (section 8) |
| A deleted shipping method stays in the COD list | The COD list is not copied. Payment methods are plain on/off flags (section 3.1) |
| Form requests say `authorize() = true`; only the route group is protected | Every write endpoint is admin only, and a test checks the attribute on the controller |
| No check that a timezone or format value is real | The server validates the time zone against the system list and the formats against an allow-list |
| Two writers overwrite each other silently | Every section carries the `intConcurrencyId` token; a stale save returns 409 "reload and try again" |
| Settings in config files cannot be changed without a deploy | A database value overrides the `appsettings.json` default; the file stays the fallback (section 4) |

### 1.1 Scope

In:

- One **StoreSetting** row with sections: General, Company, Inventory, Payment methods.
- Admin screens for each section, and an admin screen for **shipping methods** (the API exists, the screen does not).
- A public, read-only endpoint with the safe subset (store name, contact details, formats, enabled payment methods).
- Reports and the admin screens read the time zone, low-stock level, currency and formats from the settings.

Out (named so nobody builds them by accident):

- **Mail, payment gateway and JWT secrets.** They stay in configuration and user secrets, never in the database.
- **Couriers, CMS pages, social links, failed-email retry.** Separate features with their own plans. A failed-email screen needs the mail queue design first.
- **Cash on delivery rules** (fee, highest order total, orders per customer, allowed shipping methods). They belong to checkout, which does not exist yet. The shape is described in section 11 so checkout can add them without changing this design.
- **Per-user preferences and multiple stores or languages.** One store, one settings row.
- **A low-stock email digest.** There is no scheduled digest in A1Commerce yet; the setting is read by the Inventory report.

## 2. Process

```text
Admin opens Settings > General  -->  GET /api/Setting                    (whole row, all sections)
        |
        v
edits and saves  -->  PUT /api/Setting/general   { ..., intConcurrencyId }
        |
        |  1. Validate the section (FluentValidation) -> 400 with field errors
        |  2. Load the one row; if its intConcurrencyId differs -> 409 "reload and try again"
        |  3. Copy ONLY that section's fields onto the row, SaveChanges (audited, one transaction)
        |  4. Evict the cached copy so every request sees the change
        |  5. Answer with the saved section (new intConcurrencyId)
        v
Reports, the admin screens, and later checkout read the settings through IStoreSettings
```

A section save never touches another section's fields, so two admins on different pages do not overwrite each other, and the token only conflicts when the same section changed.

## 3. Entities

### 3.1 StoreSetting

One row, id 1, created by the migration (seed data) with defaults, so a fresh database already works. A check constraint `id = 1` makes a second row impossible. Inherits `BaseEntity` (concurrency token, timestamps, audit rows). Lengths are in `StoreSettingMap`, input rules in the validators. One class per file, in `Entities/Setting/`.

**General**

| Field | Type | Notes |
|---|---|---|
| `StoreName` | string | Required, max 100. Default "A1Commerce" |
| `Tagline` | string? | Max 200 |
| `StoreUrl` | string? | Max 200, absolute `http(s)` URL |
| `StoreEmail` | string? | Max 256, valid email. Where store notices go |
| `TimeZone` | string | Required, max 64, an id the server knows. Default `Asia/Manila`. Used by reports |
| `DateFormat` | string | One of the allow-list in 3.2. Default `d MMM yyyy` |
| `TimeFormat` | string | `12h` or `24h`. Default `12h` |
| `CurrencyCode` | string | ISO 4217, 3 letters, upper case. Default `USD` (matches what the admin shows today) |

**Company** (printed on invoices later, shown on the storefront contact page)

| Field | Type | Notes |
|---|---|---|
| `CompanyName` | string? | Max 150 |
| `CompanyAddress` | string? | Max 200 |
| `CompanyCity` | string? | Max 100 |
| `CompanyRegion` | string? | Max 100 |
| `CompanyCountry` | string? | Max 100 |
| `CompanyPostalCode` | string? | Max 20 |
| `CompanyPhone` | string? | Max 50 |

All optional, unlike CodaStore where all seven are required: a store can start with nothing filled in.

**Inventory**

| Field | Type | Notes |
|---|---|---|
| `LowStockThreshold` | int | 0 to 1000. Default 5. Variants at or below it count as low stock |

**Payment methods** (which methods staff can pick on a new order)

| Field | Type | Notes |
|---|---|---|
| `CashOnDeliveryEnabled` | bool | Default `true` |
| `CashEnabled` | bool | Default `true` |
| `BankTransferEnabled` | bool | Default `true` |
| `GCashEnabled` | bool | Default `true` |
| `MayaEnabled` | bool | Default `true` |
| `OtherEnabled` | bool | Default `true` |

At least one must be on (validator). Turning a method off does not touch existing orders; it only hides the method on new orders and refuses it in the create and mark-as-paid requests.

### 3.2 Allowed values

Kept in code, one place, and shared by the validator and the `/api/Setting/options` answer:

- **Date formats:** `d MMM yyyy` (2 Nov 2026), `MMM d, yyyy` (Nov 2, 2026), `dd/MM/yyyy`, `MM/dd/yyyy`, `yyyy-MM-dd`.
- **Time formats:** `12h`, `24h`.
- **Time zones:** `TimeZoneInfo.GetSystemTimeZones()` ids with their UTC offset, for the picker. The saved id must resolve with `TimeZoneInfo.FindSystemTimeZoneById`.
- **Currency codes:** an allow-list of common codes (`USD`, `PHP`, `EUR`, `GBP`, `JPY`, `SGD`, `AUD`, `CAD`, `CNY`, `INR`) to start. The admin picker shows the code and its symbol.

### 3.3 ShippingMethod (existing, no schema change)

`Name` (unique), `Fee`, `IsActive`. Only the screen is new (section 7). A method that orders use cannot be deleted (409): deactivate it instead, which the screen explains.

## 4. Where each value is read

| Value | Read by | How |
|---|---|---|
| `TimeZone` | `ReportService` | replaces `Reports:TimeZone` |
| `LowStockThreshold` | `InventoryQueries` (Inventory report) | replaces `Reports:LowStock` |
| `DateFormat`, `TimeFormat`, `CurrencyCode`, `StoreName` | the admin app | from `GET /api/Setting/public`, loaded once after sign-in |
| Payment method flags | `ManualOrderRequestValidator`, `MarkOrderPaidRequestValidator`, the create-order form | a request with a disabled method is refused with a field error |
| `StoreEmail`, company fields | not read yet | stored for invoices, contact page and notices to come |

**Precedence:** the database value wins. `ReportOptions` and the other options classes in `appsettings.json` stay as defaults for a database that has no row, so a missing or unreadable row never stops the app. The migration seeds the row from the defaults in section 3.1, not from the config file.

**Reading:** `IStoreSettings.GetAsync()` returns an immutable snapshot from a memory cache (absolute expiry 5 minutes) and is evicted on every successful save. With more than one API instance the eviction only reaches the instance that saved, so the other instances see the change within 5 minutes. That is acceptable for these values, and it is stated in the risks.

## 5. Validation

`StoreSettingValidators` (FluentValidation, `Web/Validator/Setting/`), one validator per section request, lengths mirrored in `StoreSettingMap`:

| Section | Rules |
|---|---|
| General | `StoreName` required, max 100. `Tagline` max 200. `StoreUrl` empty or absolute http or https URL, max 200. `StoreEmail` empty or valid, max 256. `TimeZone` must resolve on the server. `DateFormat` and `TimeFormat` in the allow-lists. `CurrencyCode` in the allow-list |
| Company | Every field within its max length. Nothing required |
| Inventory | `LowStockThreshold` an integer from 0 to 1000 |
| Payment methods | At least one method enabled |

Text is trimmed; an empty string is saved as null, so "not set" is one value.

## 6. API

Admin only (`[Authorize(Roles = Roles.Admin)]`) except `public`. `SettingController` is a plain `ControllerBase`, not a `BaseController`: there is exactly one row, so generic create, list and delete must not exist. Routes at `api/[controller]` and `api/v{version}/[controller]` like every controller.

| Method and URL | Purpose |
|---|---|
| `GET /api/Setting` | The whole row as four section objects, each with the row's `intConcurrencyId` |
| `PUT /api/Setting/general` | Saves General. Body: the General fields and `intConcurrencyId` |
| `PUT /api/Setting/company` | Saves Company |
| `PUT /api/Setting/inventory` | Saves Inventory |
| `PUT /api/Setting/payments` | Saves Payment methods |
| `GET /api/Setting/options` | The allow-lists: date formats, time formats, time zones (id, display, offset) and currencies |
| `GET /api/Setting/public` | **Anonymous.** Store name, tagline, URL, company contact, date format, time format, currency and the enabled payment methods. Never the store email. The settings themselves come from the 5-minute memory cache |

Shipping methods keep `api/ShippingMethod` (the standard base controller, admin only).

Errors use the usual envelope: 400 with field errors, 409 for a stale token, 401 and 403 for access. Messages are translation keys in `lang/en` and `lang/es` (`settings.saved`, `settings.stale`, `settings.invalid_time_zone`, `settings.payment_required`).

## 7. Admin UI (A1Commerce-admin)

New sidebar group **Settings** (gear icon) with:

| Item | Route | Content |
|---|---|---|
| General | `/settings/general` | Store name, tagline, URL, email, time zone (searchable picker showing the offset), date and time format with a live preview of today's date, currency |
| Company | `/settings/company` | The seven address fields |
| Inventory | `/settings/inventory` | Low-stock level with the help text "Variants with this many or fewer units left show as low on the Inventory report" |
| Payment methods | `/settings/payments` | One switch per method, a note that PayPal keys and other secrets are in the server configuration, and an error if none is on |
| Shipping methods | `/settings/shipping` | List (name, fee, active) with add, edit, delete; the form is a `FormCard` like Vendors; deleting a used method explains "Deactivate it instead" |

Each section screen is one `FormCard`, loaded from `GET /api/Setting`, saved with its own `PUT`, with a success toast and field errors under the inputs (the existing `applyApiErrors`). A 409 shows "Someone else changed these settings. Reload to see their changes" with a Reload button that re-reads the section.

**Consuming the settings:** a `SettingsProvider` loads `GET /api/Setting/public` once after sign-in and exposes `formatDate`, `formatTime` and `formatMoney` built from the saved formats and currency. The admin's existing `utils/format.ts` helpers read from it instead of fixed US formats. After a save, the provider reloads, so the whole admin changes without a refresh.

## 8. Implementation

1. **Core:** `StoreSetting` entity (`Entities/Setting/`), `StoreSettingMap` (`Configuration/Setting/`) with lengths, the `id = 1` check constraint and the seed row; DTOs per section and the options DTO (`DTO/Setting/`, one class per file).
2. **Migration** `AddStoreSettings`: table, constraint and seed.
3. **Business layer:** `IStoreSettings` (read, cached snapshot) and `IStoreSettingService` (the four saves, options, public view) in the `Interface` folder; implementations in `Implementation/Setting/`.
4. **Web:** `SettingController`, the section validators, the payment-flag check added to the order validators, language files in `en` and `es`, registrations in `Program.cs`.
5. **Consumers:** `ReportService` and `InventoryQueries` read from `IStoreSettings` (with the options as fallback).
6. **Admin UI:** `SettingsProvider`, the four section screens, the shipping methods screens, sidebar group and routes.
7. **Tests** (`A1Commerce.Tests/Settings`, real SQL Server like the other suites).

## 9. Order of work

| Order | Step | Depends on |
|---|---|---|
| 1 | Entity, map, seed, migration, `IStoreSettings` with cache, tests | none |
| 2 | `SettingController`, validators, save and concurrency, tests | 1 |
| 3 | Reports and order validators read the settings | 1 |
| 4 | Admin: `SettingsProvider`, General, Company, Inventory, Payment methods screens | 2 |
| 5 | Admin: shipping methods screens | the existing API |

## 10. Acceptance criteria

- A fresh database has the row with the defaults, with no setup step, and the check constraint refuses a second row.
- `GET /api/Setting` returns the four sections; each `PUT` changes only its own section's fields and leaves the others as they were.
- A save with a stale `intConcurrencyId` returns 409 and changes nothing; two admins saving different sections both succeed.
- Invalid values return 400 with the field named: an unknown time zone, a date format outside the list, a bad email, a threshold of 1001, a non-absolute URL, a bad currency, and all payment methods off.
- Empty strings are stored as null for the optional fields; text is trimmed.
- After a save the next request sees the new value (the cache is evicted), and the reports use the new time zone and low-stock level.
- With no database row (simulated), the app uses the `appsettings.json` defaults and does not fail.
- A disabled payment method is refused on create order and mark as paid, and existing orders that used it still display.
- `GET /api/Setting/public` works without a token, returns no store email, and changing a value changes the answer after the cache time.
- All write endpoints return 401 without a token (or with a customer token) and 403 for a non-admin; a test checks the `[Authorize]` attribute and that no action is `[AllowAnonymous]` except `public`.
- Settings changes appear in the audit log.
- Admin: each screen loads, saves, shows field errors and the stale-save message; dates and money across the admin follow the saved formats and currency; the shipping methods screen adds, edits, deactivates and explains why a used method cannot be deleted.

## 11. Later: cash on delivery rules

When checkout exists, the COD rules from CodaStore move here as new Payment methods fields, with no change to the structure above: `CodFee`, `CodMaxTotal`, `CodMaxOpenOrdersPerCustomer`, and a join table `CodShippingMethods (StoreSettingId, ShippingMethodId)` with a foreign key so a deleted shipping method can never stay in the list (CodaStore's weak spot). The server checks these when the order is placed; the payment page uses the same checks to explain why COD is not offered. `Order` would also gain a `PaymentFee` column then.

## 12. Risks

| Risk | How the plan handles it |
|---|---|
| A setting change breaks the app | One row with defaults from the migration, a config fallback when the row is unreadable, and strict validation |
| Two admins overwrite each other | A concurrency token on the row and per-section saves |
| Secrets in the database | Out of scope by design: only non-secret values are stored |
| Time zone changed after reports were read | Reports compute from the setting on each request, and every range response reports the zone it used |
| Other instances show old values for a few minutes | Stated, and the 5-minute expiry is the upper bound; a shared cache can replace it if the API is scaled out |
| A disabled payment method hides history | Only new orders are affected; existing orders keep their method and label |
| The public endpoint leaks something | It returns a fixed allow-listed DTO, never the entity, and a test asserts the field list |
| Settings screens used by staff who should not | Admin only, with the same authorization test as the other admin controllers |

## 13. Decisions to confirm

1. **One settings row** with four sections, saved section by section (instead of one big form).
2. **Default currency `USD`**, matching today's admin display. Set it to `PHP` if the store sells in pesos; the money format then follows.
3. **Default time zone `Asia/Manila`**, as in the reports plan.
4. **Cash on delivery rules wait for checkout** (section 11); only on and off per payment method now.
5. **Shipping methods screen is part of this work**, since the API already exists and orders need it.
6. **Couriers, pages, social links and failed emails are separate features** and are not in this plan.
