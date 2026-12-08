# Architectural & Product Decisions (`Shop Inventory and Sales`)

This log records settled design decisions, trade-offs, and rejected alternatives for Project 04.

---

## ADR-01: Exact `decimal` Naira & `long` Kobo Minor-Unit Storage

- **Decision:** Perform pricing ratios and percentages with `decimal` (`₦`), convert inputs cleanly to integer `long` kobo (`1 NGN = 100 kobo`), and persist all monetary columns (`UnitPriceKobo`, `SubtotalKobo`, `DiscountKobo`, `VatKobo`, `TotalKobo`) as `long` minor units in SQLite.
- **Why:** Eliminates IEEE 754 binary floating-point rounding drift (`double`/`float`) and prepares for Nigerian banking/fintech ledger patterns in Phase 3 (`AGENTS.md` Section 4).
- **Alternative rejected:** Storing `double` or decimal text strings without minor-unit normalization.

## ADR-02: Strategy Pattern (`IDiscountStrategy`) with Single Active Strategy per Sale

- **Decision:** Model checkout discount calculation via `IDiscountStrategy` (`NONE`, `PCT10`, `VOUCHER2000`, `BULK_TIER`, `B2G1`) resolved from DI, allowing **one** selected discount strategy per checkout.
- **Why:** Demonstrates pure **Strategy Pattern** polymorphism—each pricing rule stays isolated, unit-testable, and swappable without conditional branching inside checkout orchestration or UI Views, while keeping receipt audits unambiguous.
- **Alternative rejected:** Hardcoded `if/else` discount chains or arbitrary multi-strategy stacking without clear precedence rules.

## ADR-03: Nigerian `7.5%` VAT Applied Post-Discount

- **Decision:** Calculate `7.5%` VAT on the net amount after subtracting discounts (`NetAfterDiscountKobo = SubtotalKobo - DiscountKobo`, `VatKobo = (long)Math.Round(NetAfterDiscountKobo * 0.075m, 0, MidpointRounding.AwayFromZero)`, `TotalKobo = NetAfterDiscountKobo + VatKobo`).
- **Why:** Matches standard Nigerian retail invoicing where VAT applies to the discounted transaction value and keeps subtotal, discount, VAT, and final total explicitly itemized on every receipt.
- **Alternative rejected:** Pre-discount VAT or tax-free receipts.

## ADR-04: Atomic All-or-Nothing Checkout Stock Deduction & Safe Void

- **Decision:** Validate available stock for every cart line and deduct quantities + persist `Sale` inside one database transaction on checkout. Voiding a `Completed` receipt transitions `Status` to `Voided` (`VoidedAtUtc`) and restores stock atomically in one transaction, rejecting duplicate void attempts.
- **Why:** Prevents partial checkouts where one SKU deducts while a subsequent SKU fails stock validation, and ensures receipts remain immutable accounting records rather than deleted rows.
- **Alternative rejected:** Sequentially updating product rows outside a transaction or physically deleting receipts on cancellation.

## ADR-05: Immutable Receipt Snapshots & Soft-Discontinue (`IsActive`)

- **Decision:** Store `SkuSnapshot`, `ProductNameSnapshot`, `UnitPriceKoboSnapshot`, and `LineTotalKobo` on every `SaleLineItem`, and use soft deactivation (`IsActive = false`) when discontinuing products from the active POS catalog.
- **Why:** Guarantees historical receipts never rewrite when a product price changes or an item is discontinued.
- **Alternative rejected:** Joining `SaleLineItem` to live `Product.UnitPriceKobo` or hard-deleting discontinued products.

## ADR-06: YouTube Design System UI Tokens

- **Decision:** Style the MudBlazor + Blazor Interactive Server UI using the **YouTube Design System** (`Roboto` typography, `#0F0F0F` primary ink/dark pill, `#606060` secondary ink, `#065FD4` interactive blue, `#FF0000` brand accent, `#FFFFFF` / `#F9F9F9` / `#F2F2F2` / `#E5E5E5` surfaces, `56px` topbar, `40px` search/primary pills, `36px` compact pills, `32px` category chips, `12px` card radii, `8px` spacing grid), with zero glow shadows and zero glassmorphism.
- **Why:** Delivers high visual contrast, familiar Material-aligned ergonomics, and clear component hierarchy across desktop and mobile without visual clutter.
- **Alternative rejected:** Unstyled default MudBlazor template or frosted/glowing card effects.

## ADR-07: Strict 2-Decimal Price Validation & `AwayFromZero` Kobo Rounding

- **Decision (Price Validation):** Reject product unit prices containing more than `2` decimal places (`1` kobo precision) with an explicit `Validation` failure (`MoneyMath.TryNairaToKobo`).
  - **Options considered:** *(A — Chosen)* Reject `> 2` decimal places; *(B)* Silently round `> 2` decimal places; *(C)* Restrict prices to whole Naira integers only.
  - **Why:** Silently rounding `₦100.555` to `₦100.56` hides cashier typos on catalog pricing, while whole-Naira-only pricing prevents legitimate kobo/promo amounts.
- **Decision (Discount & VAT Rounding):** Compute percentage discounts and `7.5%` VAT on `long` kobo totals using `decimal` multipliers rounded with `MidpointRounding.AwayFromZero` back to exact `long` kobo.
  - **Options considered:** *(A — Chosen)* `AwayFromZero` kobo rounding; *(B)* Banker's rounding (`ToEven`); *(C)* Floor/truncation to kobo.
  - **Why:** Retail POS receipts round half-kobo (`0.5 kobo`) consistently upward (`AwayFromZero`) as customers expect, while integer-kobo math prevents penny drift between cart preview and persisted receipts.

## ADR-08: Live Cart Re-Pricing Against Database Catalog Prices

- **Decision:** Always re-price the active POS basket preview through `ISalesService.PreviewCheckoutAsync` and sync cart line items against the latest `ProductDto` catalog prices whenever catalog prices change or the cart/strategy updates.
  - **Options considered:** *(A — Chosen)* Re-price live from database catalog prices; *(B)* Lock unit price at the moment `+ Add` is clicked; *(C)* Require a manual "Recalculate" button.
  - **Why:** Guarantees what the cashier and customer see in the basket totals strictly matches what the database checkout transaction charges, without adding extra UI buttons (`Hick's Law`).

## ADR-09: Configurable Storefront Profile via `appsettings.json`

- **Decision:** Read `ShopStoreProfile` (`AppBrandName`, `ShopName`, `ShopBranch`) from the `ShopProfile` section in `appsettings.json`, falling back cleanly to `ShopStoreProfile.Default` (`KoboTill`, `EkoFresh Supermarket`, `Victoria Island, Lagos`) when omitted.
  - **Options considered:** *(A — Chosen)* `appsettings.json` `ShopProfile` configuration with defaults; *(B)* Hardcode store branding directly inside `Program.cs`; *(C)* Add a SQLite `StoreSettings` table + Admin Settings page.
  - **Why:** Allows per-branch/per-environment store names without recompiling C#, while avoiding unnecessary database tables and UI clutter outside `docs/thinking.md`.
