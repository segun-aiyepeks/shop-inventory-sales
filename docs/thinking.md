# Project 04: Shop Inventory and Sales (Strategy Pattern) — Thinking

> Think first (no code). Review and confirm these rules before Step 1 (mock UI).

## What it is

A Nigerian retail **Shop Inventory & Point-of-Sale (POS)** application built in **.NET 10, Blazor Interactive Server, MudBlazor, strict MVVM** (`CommunityToolkit.Mvvm`), and **EF Core + SQLite** (`data/shopinventory.db`).

Store operators and cashiers manage product stock, ring up customer baskets at the POS counter, apply pluggable checkout discount rules via the **Strategy Pattern** (`IDiscountStrategy`), generate immutable numbered receipts (`RCP-0001`), and view or safely void past sales—with exact **`decimal` / kobo (`long` minor unit)** money arithmetic and atomic all-or-nothing stock deduction.

---

## Entities & Value Concepts

| Concept | Holds |
|---|---|
| **`Product`** | `Id` (`Guid`), `Sku` (auto-generated immutable `SKU-0001`, `SKU-0002`, ...), `Name` (required, trimmed, max `120` chars), `Category` (`Beverages`, `Groceries`, `Electronics`, `PersonalCare`, `Household`, `Stationery`), `UnitPriceKobo` (`long` minor units, `> 0`, exposed as `decimal` Naira `₦`), `StockQuantity` (`int >= 0`), `ReorderLevel` (`int >= 0`), `IsActive` (`bool` — soft-discontinue), `CreatedAtUtc`, `UpdatedAtUtc` |
| **`Sale`** | `Id` (`Guid`), `ReceiptNumber` (auto-generated immutable `RCP-0001`, ...), `CustomerName` (optional, trimmed, max `100` chars), `PaymentMethod` (`Cash`, `CardPos`, `BankTransfer`), `DiscountStrategyCode`, `DiscountDescription`, `SubtotalKobo` (`long`), `DiscountKobo` (`long`), `VatKobo` (`long` — `7.5%` Nigerian VAT applied after discount), `TotalKobo` (`long`), `Status` (`Completed`, `Voided`), `CreatedAtUtc`, `VoidedAtUtc` |
| **`SaleLineItem`** | `Id` (`Guid`), `SaleId`, `ProductId`, `SkuSnapshot` (`string`), `ProductNameSnapshot` (`string`), `UnitPriceKoboSnapshot` (`long`), `Quantity` (`int > 0`), `LineTotalKobo` (`long`) — immutable point-in-time snapshot so future price edits never rewrite old receipts |
| **`IDiscountStrategy`** | Pluggable pricing Strategy (`Code`, `DisplayName`, `Description`, `Calculate(DiscountContext)`) returning a `DiscountOutcome` (`DiscountKobo`, `AppliedSummary`) |

---

## Discount Strategies (`IDiscountStrategy`)

Every checkout prices the cart dynamically by delegating to the selected `IDiscountStrategy`:

| Strategy Class | Code | Rule |
|---|---|---|
| **`NoDiscountStrategy`** | `NONE` | Standard retail pricing (`₦0.00` discount). |
| **`PercentageDiscountStrategy`** | `PCT10` | `10%` off the cart subtotal (rounded deterministically with `MidpointRounding.AwayFromZero` in kobo). |
| **`FixedAmountDiscountStrategy`** | `VOUCHER2000` | Flat `₦2,000` (`200,000` kobo) voucher discount, clamped so discount never exceeds subtotal. |
| **`BulkThresholdDiscountStrategy`** | `BULK_TIER` | `5%` off orders with subtotal `>= ₦25,000`, escalating to `10%` off orders with subtotal `>= ₦50,000`. |
| **`BuyTwoGetOneFreeStrategy`** | `B2G1` | Every 3rd unit of any SKU with `Quantity >= 3` is free (`floor(qty / 3) * UnitPriceKobo` per eligible line item). |

---

## Invariants (Must Always Be True)

1. **Exact money arithmetic (zero floating-point):** Currency values use `decimal` (`₦`) in Domain/Application/UI calculations and `long` **kobo** minor units (`1 NGN = 100 kobo`) in SQLite persistence (`100` kobo exact integer math prevents IEEE 754 rounding drift).
2. **Non-negative stock & atomic checkout:** `StockQuantity` can **never** drop below `0`. Checking out a multi-item basket validates all line items and deducts every product's stock + saves the `Sale` inside **one database transaction** (all-or-nothing).
3. **Bounded discounts & non-negative totals:** `0 <= DiscountKobo <= SubtotalKobo`, ensuring `TotalKobo >= 0` under every Strategy and rounding edge case.
4. **Immutable receipt snapshots:** Changing a `Product`'s name or `UnitPriceKobo` (or discontinuing it) later never modifies historical `SaleLineItem` prices, totals, or receipts.
5. **Safe idempotent Void:** Voiding a `Completed` sale transitions `Status` to `Voided`, sets `VoidedAtUtc`, and restores every line item's `Quantity` back to `Product.StockQuantity` atomically in one transaction. A `Voided` receipt cannot be voided a second time.
6. **Active catalog rule:** Discontinued products (`IsActive == false`) cannot be added to new POS carts or checked out, while historical receipts referencing them remain intact.

---

## Failure Modes & Explicit Result Messages

- **Blank / oversized product name:** `"Product name is required"` / `"Product name cannot exceed 120 characters"`
- **Invalid unit price (`<= 0`):** `"Unit price must be greater than ₦0.00"`
- **Negative stock / reorder level:** `"Stock quantity cannot be negative"` / `"Reorder level cannot be negative"`
- **Invalid restock quantity (`<= 0`):** `"Restock quantity must be at least 1"`
- **Oversized customer name (`> 100` chars):** `"Customer name cannot exceed 100 characters"`
- **Empty POS cart checkout:** `"Add at least one item to the cart before completing checkout."`
- **Invalid line quantity (`<= 0`):** `"Item quantity must be at least 1."`
- **Insufficient stock:** `"Only {available} unit(s) of {Name} left in stock."`
- **Discontinued product checkout:** `"{Name} is discontinued and cannot be sold."`
- **Double-void receipt:** `"Receipt {ReceiptNumber} has already been voided."`
- **Product or receipt not found:** `"Product was not found."` / `"Receipt was not found."`
- **Unknown discount strategy code:** `"Selected discount strategy is not supported."`

---

## Screen States (3 Views in One Clean POS Workspace)

| View / State | What the User Sees |
|---|---|
| **POS Checkout (Default Tab)** | Left/main catalog panel with category filter pills, search box (`Name` / `SKU`), clean product tiles (`SKU`, `Name`, price `₦`, stock badge including `Low Stock` / `Out of Stock`, `+ Add` button); right-side live Cart & Checkout drawer (`Qty +/-`, line subtotals, customer name input, `PaymentMethod` selector, **Discount Strategy selector** showing live discount preview, Subtotal / Discount / VAT / Total breakdown, `Complete Sale` CTA, plus immediate receipt confirmation modal). |
| **Inventory Tab** | Searchable stock table (`SKU`, `Product`, `Category`, `Unit Price`, `Stock` vs `ReorderLevel` status chip, `Status`), `"Show discontinued"` toggle, `+ New Product` CTA, inline `Restock`, `Edit`, and `Discontinue / Reactivate` actions. |
| **Sales & Receipts Tab** | Chronological receipt ledger (`RCP-0001`, date/time, customer, strategy badge, payment method, total `₦`, `Completed` / `Voided` badge), `View Receipt` printable/clean modal, and `Void Sale` action with confirmation + automatic stock restoration. |
| **Rule Rejected / Error** | Non-blocking alert banner (`Warning` / `Error`) for insufficient stock, discontinued items, or double-void attempts; inline field errors inside Create/Edit/Restock modals; safe general alert for unexpected persistence failures. |

---

## Build Order (`AGENTS.md` Section 2)

1. **Step 1 (UI with Mock Data):** Build `ShopInventory.Web` (`Blazor Server + MudBlazor`) using hardcoded Nigerian retail catalog & receipts so you can inspect POS checkout, Discount Strategy live previews, Inventory, and Receipts first.
2. **Step 2 (Domain + Application + Infrastructure + Tests):** Build `ShopInventory.Domain` (`Product`, `Sale`, `SaleLineItem`, `Money` / kobo helpers, `IDiscountStrategy` + 5 concrete strategies, `CheckoutPricer`), `ShopInventory.Application` (`IInventoryService`, `ISalesService`, repositories, `CheckoutRequest`, explicit `ShopResult<T>`), `ShopInventory.Infrastructure` (EF Core + SQLite, migrations, `ProductSkuSequence` / `ReceiptNumberSequence`, seeder), and full xUnit tests.
3. **Step 3 (ViewModels + Scoped Scope Adapters + ViewModel Tests):** Build `ShopWorkspaceViewModel` (plus focused tab/form state models), `ScopedInventoryService` / `ScopedSalesService`, and xUnit ViewModel tests.
4. **Step 4 (Wire Real Services):** Connect `.razor` views strictly to the real ViewModels backed by SQLite (`data/shopinventory.db`); remove mock data.
5. **Step 5 (Polish & Ship):** Write `README.md` (architecture diagram, **Strategy Pattern** spotlight, scaling notes), Conventional Commits, tag `v1.0`, push private GitHub repo, and update `ROADMAP.md`.

---

## Settled Decisions

All design decisions are recorded in [docs/decisions.md](decisions.md):
1. **Nigerian VAT (`7.5%`) applied post-discount:** `NetAfterDiscountKobo = SubtotalKobo - DiscountKobo`, `VatKobo = (long)Math.Round(NetAfterDiscountKobo * 0.075m, 0, MidpointRounding.AwayFromZero)`, and `TotalKobo = NetAfterDiscountKobo + VatKobo`.
2. **Single active `IDiscountStrategy` per checkout:** Cashiers select one discount rule per sale rather than stacking multiple discounts.
3. **YouTube Design System UI:** `Roboto` typography, `#0F0F0F` / `#606060` / `#065FD4` / `#FF0000` palette, `56px` topbar, `40px`/`36px`/`32px` controls, `12px` cards, `8px` spacing grid, zero glow effects, zero glassmorphism.
