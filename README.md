# KoboTill — Shop Inventory and Sales (Strategy Pattern + Strict MVVM)

A retail POS Checkout, Stock Inventory, and Sales Receipt workspace built in **.NET 10**, **Blazor Interactive Server**, **MudBlazor 9.14.0**, and **strict MVVM** (`CommunityToolkit.Mvvm`) over an **EF Core + SQLite** database (`data/shopinventory.db`), styled with **YouTube Design System** tokens (`#FF0000` accent, `#065FD4` interactive blue, `#0F0F0F` / `#FFFFFF` / `#F9F9F9` / `#F2F2F2` surfaces, `Roboto` typography, zero glow effects, zero glassmorphism).

By default, the storefront identifies as **KoboTill** for **EkoFresh Supermarket** (`Victoria Island, Lagos`), configurable via the `ShopProfile` section in `src/ShopInventory.Web/appsettings.json`. Cashiers pick products from a pinned-search / internal-scroll catalog (with a docked bottom basket bar expanding into a full checkout sheet on tablets and phones), switch live between **5 swappable Discount Strategies**, record atomic checkouts with **7.5% post-discount Nigerian VAT**, manage SKU pricing/restocks, and inspect or void immutable receipts.

---

## Architecture

```mermaid
flowchart LR
    Web["ShopInventory.Web (Blazor Views, ShopWorkspaceViewModel, Scoped Service Adapters)"] --> App["ShopInventory.Application (InventoryService, SalesService, DiscountStrategyResolver, ShopResult)"]
    Web --> Infra["ShopInventory.Infrastructure (EF Core SQLite, Migrations, Repositories, Seeder)"]
    Infra --> App
    App --> Domain["ShopInventory.Domain (Product, Sale, MoneyMath, CheckoutPricer, IDiscountStrategy)"]
    CoreTests["ShopInventory.Tests (23 xUnit Domain, Application, Persistence Tests)"] --> Domain
    CoreTests --> App
    CoreTests --> Infra
    WebTests["ShopInventory.Web.Tests (8 xUnit ViewModel and Scope Adapter Tests)"] --> Web
    WebTests --> Infra
```

### Solution Layers

- **`ShopInventory.Domain`** — Pure C# (`net10.0`) with zero external dependencies. Contains `Product` (auto-assigned `SKU-0001`-style codes, unit prices stored as integer kobo `long`, stock adjustment/deduction/restoration, soft discontinuation via `IsActive`), `Sale` & `SaleLineItem` (immutable SKU/name/price snapshots and safe `Void`), `MoneyMath` (strict `<= 2` decimal validation via `TryNairaToKobo` and exact `long` kobo formatting), `CheckoutPricer` (`7.5%` post-discount VAT with `MidpointRounding.AwayFromZero`), `IDiscountStrategy`, five strategy implementations (`NoDiscountStrategy`, `PercentageDiscountStrategy`, `FixedAmountDiscountStrategy`, `BulkThresholdDiscountStrategy`, `BuyTwoGetOneFreeStrategy`), `PricingModels`, and `DomainRuleResult`.
- **`ShopInventory.Application`** — Use-case orchestration, contracts, and validation: `IInventoryService`, `ISalesService`, `InventoryService`, `SalesService` (live cart preview via `PreviewCheckoutAsync`, atomic multi-item checkout, receipt voiding), `IDiscountStrategyResolver`, `DiscountStrategyResolver`, `IProductRepository`, `ISaleRepository`, typed `ShopResult<T>`, DTOs (`ShopModels.cs`), and `AddApplication()`.
- **`ShopInventory.Infrastructure`** — Persistence and migrations: `ShopInventoryDbContext`, `CodeSequence` (transactional sequence generator for `SKU-0001` and `RCP-0001` codes), `EfProductRepository` & `EfSaleRepository` (detaches tracked entities before queries and wraps multi-step checkout/void mutations inside database transactions), `ShopInventorySeeder` (idempotent 10-SKU / 2-receipt Nigerian retail seed), `20261207174000_InitialCreate`, and `AddInfrastructure()`.
- **`ShopInventory.Web`** — Blazor Interactive Server frontend (`http://localhost:5270` / `https://localhost:7270`) styled with **YouTube Design System** component dimensions (`56px` header, `40px` pill search/primary actions, `36px` secondary pills, `32px` category chips, `12px` card radii): `ShopWorkspaceViewModel`, `ProductFormState`, `RestockFormState`, `ShopViewTypes`, `MvvmComponentBase<TViewModel>`, `ScopedInventoryService`, `ScopedSalesService`, `Home.razor`, and `app.css`. On desktop (`>= 1025px`), POS uses pinned search/chips with an internally scrolling catalog alongside a full-viewport checkout panel; on mobile/tablet (`<= 1024px`), a pinned bottom basket bar (`MobileBasketSummary` + total) opens the full checkout slip as a bottom sheet.
- **`ShopInventory.Tests` & `ShopInventory.Web.Tests`** — **31 total xUnit tests** (`23` Domain, Application, and SQLite persistence integration tests + `8` ViewModel and `Scoped*Service` tests).

---

## Discount Strategies & VAT Math

Only one active `IDiscountStrategy` runs per sale, selected dynamically at checkout and re-evaluated live in kobo:

| Code | Strategy Class | Display Name | Calculation Rule |
|---|---|---|---|
| `NONE` | `NoDiscountStrategy` | No Discount | `₦0.00` discount (standard retail pricing) |
| `PCT10` | `PercentageDiscountStrategy` | 10% Seasonal Sale | `10%` off cart subtotal, rounded `MidpointRounding.AwayFromZero` to kobo |
| `VOUCHER2000` | `FixedAmountDiscountStrategy` | ₦2,000 Promo Voucher | Flat `₦2,000.00` (`200,000` kobo) voucher, clamped cleanly at cart subtotal |
| `BULK_TIER` | `BulkThresholdDiscountStrategy` | Bulk Order Tier | `5%` off when subtotal reaches `₦25,000+`; `10%` off when subtotal reaches `₦50,000+` |
| `B2G1` | `BuyTwoGetOneFreeStrategy` | Buy 2 Get 1 Free | Every `3rd` unit of any single SKU in the basket is free (`qty / 3 * unitPriceKobo`) |

After subtracting `DiscountKobo` from `SubtotalKobo`, `CheckoutPricer` calculates:
- `NetAfterDiscountKobo = SubtotalKobo - DiscountKobo`
- `VatKobo = (long)Math.Round(NetAfterDiscountKobo * 0.075m, 0, MidpointRounding.AwayFromZero)`
- `TotalKobo = NetAfterDiscountKobo + VatKobo`

---

## Pattern Spotlight

### 1. Strategy Pattern (`IDiscountStrategy`, `DiscountStrategyResolver`, `CheckoutPricer`)
- **Problem solved:** Decouples promotional pricing rules from checkout orchestration and UI code. Each promotion (`NONE`, `PCT10`, `VOUCHER2000`, `BULK_TIER`, `B2G1`) is an isolated, DI-registered `IDiscountStrategy` resolved by `DiscountStrategyResolver`, so `CheckoutPricer` computes Subtotal, Discount, VAT, and Total without knowing which promotion is running.
- **Without it:** Every checkout and cart preview method would accumulate a fragile `switch`/`if-else` block over discount codes, forcing edits to `SalesService`, `CheckoutPricer`, and Razor dropdown logic every time a new promo campaign is added or retired.

### 2. Per-Operation Scope Adapter (`ScopedInventoryService`, `ScopedSalesService`) + Transactional Repository
- **Problem solved:** Each Blazor SignalR circuit keeps its own `ShopWorkspaceViewModel` and uncommitted customer basket isolated per user, while `ScopedInventoryService` and `ScopedSalesService` open a fresh short-lived `AsyncServiceScope` and `ShopInventoryDbContext` for every database read/write. Meanwhile, `EfProductRepository` and `EfSaleRepository` validate stock, decrement quantities, generate `RCP-xxxx` sequence codes, and insert receipts atomically inside one database transaction (and restore stock atomically on void).
- **Without it:** Holding one `DbContext` alive for a user's entire Blazor Server session causes stale cached stock levels across open browser tabs, concurrency drift, or partial checkouts when one cart line has sufficient stock and another does not.

### 3. Explicit Result Pattern (`DomainRuleResult`, `ShopResult<T>`) & Strict MVVM
- **Problem solved:** Validation failures (`> 2` decimals on Naira price, negative stock, insufficient stock, empty cart, duplicate receipt void) return explicit typed failure results (`Validation`, `InsufficientStock`, `InvalidState`, `NotFound`) surfaced through ViewModel feedback banners without throwing flow-control exceptions. `Home.razor` contains zero SQL, calculation math, or domain conditionals.
- **Without it:** Business rule errors would throw exceptions up to Blazor error boundaries and pricing/stock checks would leak directly into `.razor` markup.

---

## Design Decisions & Invariants

All Architecture Decision Records (`ADR-01` through `ADR-09`) live in:
- [docs/thinking.md](docs/thinking.md)
- [docs/decisions.md](docs/decisions.md)

Key settled rules:
1. **Minor-unit (`long` kobo) persistence (`ADR-01`, `ADR-07`):** Prices validate strictly at `<= 2` decimal places via `MoneyMath.TryNairaToKobo` and store exact integer kobo, using `MidpointRounding.AwayFromZero` for percentage discounts and `7.5%` VAT.
2. **Live re-pricing (`ADR-08`):** Any basket mutation, discount change, or product price edit re-computes totals through `ISalesService.PreviewCheckoutAsync`, keeping UI basket totals identical to persisted checkout amounts.
3. **Immutable receipts & soft discontinue (`ADR-04`, `ADR-05`):** `SaleLineItem` stores SKU/name/unit-price snapshots; voiding restores stock once and marks receipts `Voided` without deleting history; discontinuing sets `IsActive = false`.
4. **Configurable store profile (`ADR-09`):** `ShopProfile` (`AppBrandName`, `ShopName`, `ShopBranch`) loads from `appsettings.json` with safe defaults in `ShopStoreProfile.Default`.

---

## How to Run & Test

```bash
# Run all 31 xUnit tests (Domain, Application, Infrastructure, ViewModels, Scope Adapters)
dotnet test ShopInventory.sln

# Run the Blazor Interactive Server app (auto-migrates and seeds data/shopinventory.db on first launch)
dotnet run --project src/ShopInventory.Web
```

Local URLs configured in `src/ShopInventory.Web/Properties/launchSettings.json`:
- HTTP: `http://localhost:5270`
- HTTPS: `https://localhost:7270`

Storefront customization in `src/ShopInventory.Web/appsettings.json`:
```json
"ShopProfile": {
  "AppBrandName": "KoboTill",
  "ShopName": "EkoFresh Supermarket",
  "ShopBranch": "Victoria Island, Lagos"
}
```

---

## Scaling & Commercialization Notes

If graduating this project from a local single-store till into a multi-branch retail/acquiring platform:
- **Database & Concurrency:** Swap SQLite for PostgreSQL behind `IProductRepository` / `ISaleRepository`, add optimistic concurrency tokens (`xmin` / `RowVersion`) or `SELECT ... FOR UPDATE` row locks on `Products` during checkout so high-concurrency cashiers never oversell simultaneous last-unit carts, and scope `CodeSequence` per branch (`BranchId`).
- **Real-Time Stock Sync:** Broadcast stock-change and receipt events across open POS registers via SignalR backplane (Redis / Azure SignalR) so multi-till lanes refresh live without manual reload.
- **Auth, Audit & Payments:** Integrate ASP.NET Core Identity with Cashier/Manager roles (`VoidSale` restricted to supervisors), append immutable audit logs (`ActorId`, `TerminalId`, `TimestampUtc`), and attach a payment terminal/gateway adapter (`Paystack` Terminal / POS settlement) before marking `Card` or `Transfer` sales completed.
- **Operations:** Containerize with Docker, add `/healthz` DB readiness checks, and ship structured logs with Serilog/OpenTelemetry.
