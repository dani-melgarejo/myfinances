# ZZApp Clean Architecture Migration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Move the MyFinances n-tier solution to a four-project Clean Architecture solution named ZZApp, one entity per stage, with the app working after every stage.

**Architecture:** `ZZApp.Web → ZZApp.Application → ZZApp.Domain`, with `ZZApp.Infrastructure` implementing the interfaces (ports) that `Application` declares. Each controller action that does real work calls one plain use-case class with a single `ExecuteAsync` method. Old services in `MyFinances.Logic` shrink method by method and the project is deleted at the end.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core 10 (SQL Server), ASP.NET Identity, xUnit, SQL Server LocalDB for database tests, NetArchTest.Rules.

**Spec:** `docs/superpowers/specs/2026-12-28-clean-architecture-migration-design.md`

## Global Constraints

- Target framework `net10.0` for every project.
- `ZZApp.Domain` has zero `PackageReference` entries from Task 2 onward.
- `ZZApp.Application` references only `ZZApp.Domain`, `Microsoft.Extensions.Logging.Abstractions` and `Microsoft.Extensions.DependencyInjection.Abstractions`.
- No database schema change. After any task that touches an entity or its EF mapping, run the **schema check** below; it must produce an empty migration.
- No change to routes, JSON property names, view model class names or property names, or Spanish UI/log strings, except the two deliberate changes in the spec (dead code deleted; movement validation).
- No MediatR, AutoMapper, mocking library, generic repository base class, `Result<T>` type.
- Use case: `public sealed class VerbNoun(...)` with one public method `ExecuteAsync(..., CancellationToken ct = default)`.
- Ports never return `IQueryable`.
- "Not found" keeps today's convention (`null` or `false`). Domain rule violations throw `ZZApp.Domain.DomainException`.
- No new code comments other than `///` doc comments on members. Existing comments stay.
- Commits: short Spanish messages in the style of the history, no AI attribution lines.
- Do not start the app. Manual smoke checks are listed for Daniel at the end of each task; report them, do not run them.
- `MyFinances.Logic` keeps its name and namespace until Task 13 deletes it.
- Not renamed: database `myfinance1`, the connection string, the repository folder.

**Schema check** (referred to by name in tasks):

```bash
dotnet ef migrations add SchemaCheck --project ZZApp.Infrastructure --startup-project ZZApp.Web
```

Expected: the generated `*_SchemaCheck.cs` has empty `Up` and `Down` bodies. Then `dotnet ef migrations remove --project ZZApp.Infrastructure --startup-project ZZApp.Web`. If `Up` is not empty, stop: the mapping changed the schema. (In Task 1 the projects still have their old names; use `MyFinances.Domain` and `MyFinancesApp`.)

**Test commands:** `dotnet build ZZApp.sln` and `dotnet test ZZApp.sln` (`MyFinances.sln` in Task 1). Both must be green before every commit; paste the summary line in the task report.

**Shrinking rule:** when a task replaces some methods of an old `MyFinances.Logic` service, delete those methods from the service and its interface in the same task. Delete the service, its interface and its DI registration when it has no methods left.

## Review Focus

Conditions the spec implies but does not spell out. Each has a test in the task named.

1. A movement row already in the database with quantity 0 or a negative price: it must still load, list and feed the possession rebuild; only saving invalid values is rejected. (Task 9, Task 10)
2. A movement row with an `Operation` value other than 0 or 1: it loads and counts as a negative quantity, as today. (Task 9, Task 10)
3. Rebuilding possessions for an asset with no market data: existing possessions are removed and nothing throws, as today. (Task 10)
4. The exchange-rate API is down or returns a failure: the user gets the existing error message, not an unhandled exception. (Task 6)
5. Yahoo has no data for one ticker during a portfolio refresh: that asset is skipped and the rest are still refreshed. (Task 8, Task 11)

## File Structure

```
ZZApp.sln
ZZApp.Domain/            Asset.cs Currency.cs CurrencyExchangeRate.cs MarketData.cs Movement.cs Possession.cs
                         DomainException.cs MovementOperation.cs MovementType.cs
                         MarketHours.cs PossessionCalculator.cs PossessionSnapshot.cs
ZZApp.Application/
  Common/                IClock.cs
  Assets/                IAssetRepository.cs AddAsset.cs UpdateAsset.cs DeleteAsset.cs GetAsset.cs GetAssetsPage.cs SearchAssets.cs PagedAssetsResult.cs
  Currencies/            ICurrencyRepository.cs GetActiveCurrencies.cs CurrencyViewModel.cs
  ExchangeRates/         IExchangeRateRepository.cs IExchangeRateProvider.cs UpdateExchangeRates.cs ExchangeRateUpdateModels.cs
  MarketData/            IMarketDataRepository.cs IMarketPriceProvider.cs DailyPrice.cs MarketDataUnavailableException.cs
                         GetMarketDataPage.cs GetMarketDataByAsset.cs GetMarketData.cs CreateMarketData.cs UpdateMarketData.cs DeleteMarketData.cs
                         ImportHistoricPrices.cs GetStockQuotes.cs SaveStockQuotes.cs + moved view models
  Movements/             IMovementRepository.cs AddMovement.cs UpdateMovement.cs DeleteMovement.cs GetMovement.cs GetMovementsPage.cs + moved view models
  Possessions/           IPossessionRepository.cs RebuildPossessionsForAsset.cs SyncPossessionCurrencies.cs RefreshUserPortfolio.cs
  Reports/               IPortfolioReportQueries.cs GetPortfolioReports.cs PortfolioReportViewModel.cs
  DependencyInjection.cs
ZZApp.Infrastructure/
  Persistence/           ApplicationDbContext.cs ApplicationDbContextFactory.cs Migrations/ Configurations/<Entity>Configuration.cs
                         Repositories/Ef<Entity>Repository.cs
  Identity/              ApplicationUser.cs
  ExchangeRates/         ExchangeRateApiProvider.cs ExchangeRateApiResponse.cs
  MarketData/            YahooMarketPriceProvider.cs
  Reports/               SqlPortfolioReportQueries.cs
  Time/                  SystemClock.cs
  DependencyInjection.cs
ZZApp.Web/               (today MyFinancesApp) Controllers/ Views/ Models/ Configuration/AppConfig.cs Program.cs
ZZApp.Tests/
  Support/               SqlServerFixture.cs PortfolioSeed.cs FakeClock.cs Approved.cs
  Fakes/                 InMemory<Entity>Repository.cs FakeExchangeRateProvider.cs FakeMarketPriceProvider.cs
  Characterization/      PossessionCalculationTests.cs PortfolioReportGoldenTests.cs Approved/*.json
  Domain/ Application/ Infrastructure/ Architecture/
```

---

### Task 1: Retarget to .NET 10 and add the safety net

**Files:**
- Modify: `MyFinances.Domain/MyFinances.Domain.csproj`, `MyFinances.Logic/MyFinances.Logic.csproj`, `MyFinancesApp/MyFinancesApp.csproj`, `.gitignore`, `MyFinances.sln`
- Create: `ZZApp.Tests/ZZApp.Tests.csproj`, `ZZApp.Tests/Support/SqlServerFixture.cs`, `ZZApp.Tests/Support/PortfolioSeed.cs`, `ZZApp.Tests/Support/Approved.cs`, `ZZApp.Tests/Characterization/PossessionCalculationTests.cs`, `ZZApp.Tests/Characterization/PortfolioReportGoldenTests.cs`, `ZZApp.Tests/Characterization/Approved/*.json`

**Interfaces:**
- Produces: `SqlServerFixture` (xUnit class fixture) with `ApplicationDbContext CreateContext()`; creates database `ZZApp_Tests_<guid>` on `(localdb)\MSSQLLocalDB` with `EnsureCreated()` and drops it on dispose. `PortfolioSeed.ApplyAsync(ApplicationDbContext db)` returning `PortfolioSeed.Ids(int AaaId, int BbbId, int Sp500Id)`; constant `PortfolioSeed.UserId = "u1"`. `Approved.Verify(string name, object actual)`.

- [ ] **Step 1: Branch.** `git switch -c clean-architecture` from `dev`.

- [ ] **Step 2: Retarget.** In the three `.csproj` files set `<TargetFramework>net10.0</TargetFramework>`. Move every `Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and `Microsoft.Extensions.Configuration*` package to its latest `10.0.x` version (`dotnet add package <name>` per package). Replace the path-specific `bin`/`obj` lines in `.gitignore` with `bin/`, `obj/`, `.vs/`.

- [ ] **Step 3: Verify.** Run `dotnet build MyFinances.sln`. Expected: `Build succeeded` with 0 errors. Then run the schema check with the old project names. Expected: empty migration. If it is not empty, stop and report the generated `Up` body to Daniel before continuing.

- [ ] **Step 4: Commit.** `git commit -am "migracion a net10"`.

- [ ] **Step 5: Create the test project.** `dotnet new xunit -n ZZApp.Tests -f net10.0`, add to the solution, reference all three existing projects, add `Microsoft.EntityFrameworkCore.SqlServer`. Write `SqlServerFixture` and `Approved` (`Verify` serialises `actual` with `System.Text.Json`, indented, and compares with `Characterization/Approved/<name>.json` located from the source directory via `[CallerFilePath]`; when the file is missing it writes it and fails with "approved file created, review and re-run").

- [ ] **Step 6: Write the seed.** `PortfolioSeed.ApplyAsync` inserts, for user `"u1"` (an `ApplicationUser` row with that id):

| Asset | Currency | Market data (date, close) | Movements (date, op, qty, price) |
|---|---|---|---|
| `AAA` | null (USD) | 2025-01-02 10; 01-03 11; 01-06 12; 01-07 12 | 01-02 buy 10 @ 10; 01-06 buy 5 @ 11.5; 01-07 sell 3 @ 12 |
| `BBB` | 2 (EUR) | 2025-01-02 20; 01-03 21 | 01-02 buy 2 @ 20 |
| `^GSPC` | null | 2025-01-02 5000; 01-03 5050; 01-06 5100; 01-07 5075 | none |

All movements `Type = 0`, `CurrencyId` equal to the asset's. One `CurrencyExchangeRate`: from 1 (USD) to 2 (EUR), rate 0.5, date 2025-01-02, `IsLatest = true`, source `"Test"`.

- [ ] **Step 7: Write the possession test.** In `PossessionCalculationTests`, one test per asset that seeds, calls `new PossessionService(db, NullLogger).UpdatePossessionsForAssetAsync(assetId, "u1")`, reloads possessions ordered by date from a fresh context and asserts `(Date, Quantity, TotalPrice, Worth)`:

```csharp
// AAA
(2025-01-02, 10m, 100m, 0m), (2025-01-03, 10m, 110m, 10m),
(2025-01-06, 15m, 180m, 12.5m), (2025-01-07, 12m, 144m, 0m)
// BBB, and every row has CurrencyId == 2
(2025-01-02, 2m, 40m, 0m), (2025-01-03, 2m, 42m, 2m)
```

Also `Rebuild_with_no_market_data_removes_existing_possessions`: seed, rebuild AAA, delete AAA's market data, rebuild again, assert zero possessions for AAA and no exception.

- [ ] **Step 8: Write the report golden tests.** In `PortfolioReportGoldenTests`: seed, rebuild possessions for the three assets, then for each of `GetPortfolioReportAsync`, `GetMonthlyPortfolioReportAsync`, `GetDailyPortfolioReportAsync`, `GetPortfolioChartComparisonAsync` call it with `(2025-01-02, 2025-01-07, "u1", targetCurrencyId)` for `targetCurrencyId` null and 2, and `Approved.Verify("<method>-<usd|eur>", result)`. Eight approved files.

- [ ] **Step 9: Run.** `dotnet test MyFinances.sln`. First run: the golden tests fail with "approved file created". Read the eight JSON files and confirm each has rows (an empty array means the seed does not reach the report; fix the seed, not the report). Second run: all pass.

- [ ] **Step 10: Commit.** `git add ZZApp.Tests MyFinances.sln && git commit -m "tests de caracterizacion"`.

**What you just learned:** you cannot tell whether a refactor broke something unless the current behaviour is written down as tests first. The golden files do not say the reports are *right*; they say what the reports *do today*, which is the only thing a migration has to preserve.

**Smoke for Daniel:** start the app on .NET 10, log in, open the portfolio report.

---

### Task 2: Skeleton, dependency rule and rename to ZZApp

**Files:**
- Rename (with `git mv`): `MyFinances.sln` → `ZZApp.sln`; `MyFinances.Domain/` → `ZZApp.Domain/`; `MyFinancesApp/` → `ZZApp.Web/`; the `.csproj` files inside to match.
- Create: `ZZApp.Application/ZZApp.Application.csproj`, `ZZApp.Infrastructure/ZZApp.Infrastructure.csproj`
- Move: `ZZApp.Domain/Model/ApplicationDbContext.cs`, `ApplicationDbContextFactory.cs`, `ZZApp.Domain/Migrations/` → `ZZApp.Infrastructure/Persistence/`; `ApplicationUser.cs` → `ZZApp.Infrastructure/Identity/`
- Modify: `ZZApp.Domain/Movement.cs`, `ZZApp.Domain/Possession.cs`, every `using`/`namespace`/`@using`/`@model` that names `MyFinances.Domain` or `MyFinancesApp`, `ZZApp.Web/Program.cs`
- Test: existing characterization tests

**Interfaces:**
- Produces: namespaces `ZZApp.Domain`, `ZZApp.Infrastructure.Persistence` (`ApplicationDbContext`), `ZZApp.Infrastructure.Identity` (`ApplicationUser`), `ZZApp.Web`. Project references: `Application → Domain`; `Infrastructure → Application, Domain`; `MyFinances.Logic → Infrastructure, Application, Domain`; `Web → Application, Infrastructure, MyFinances.Logic`; `Tests → all`.

- [ ] **Step 1: Rename.** Do the `git mv` renames, fix project paths in the `.sln`, set `<RootNamespace>` and `<AssemblyName>` implicitly by file name, replace namespaces `MyFinances.Domain` → `ZZApp.Domain` and `MyFinancesApp` → `ZZApp.Web` across `.cs` and `.cshtml`. `MyFinances.Logic` namespaces stay.

- [ ] **Step 2: Create the two projects** (`dotnet new classlib -f net10.0`), add to the solution with the references above.

- [ ] **Step 3: Move persistence and Identity to Infrastructure.** Move the files; move all EF Core, Identity and `Microsoft.Extensions.Configuration*` packages from `ZZApp.Domain.csproj` to `ZZApp.Infrastructure.csproj`. In `ApplicationDbContextFactory` change the base path segment `"MyFinancesApp"` to `"ZZApp.Web"`. Keep migration class names and ids unchanged.

- [ ] **Step 4: Cut the Identity dependency out of the entities.** In `Movement` and `Possession` remove the `User` navigation property and its `[ForeignKey]`; keep `string? UserId`. In `ApplicationDbContext.OnModelCreating` add for both entities `HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId)`. Confirm first with a search that nothing reads `.User` on these entities.

- [ ] **Step 5: Verify.** `ZZApp.Domain.csproj` contains no `PackageReference`. `dotnet build ZZApp.sln` succeeds. `dotnet test ZZApp.sln` passes with the approved files unchanged (`git status` shows none modified). Schema check is empty.

- [ ] **Step 6: Commit.** `git add -A && git commit -m "esqueleto clean architecture y rename a ZZApp"`.

**What you just learned:** the dependency rule. Before this task "Domain" knew about SQL Server and Identity; now it compiles with nothing but the .NET base library. The arrows in the `.csproj` files are the architecture: `Domain` cannot use EF even by accident, because the compiler will refuse.

**Smoke for Daniel:** open `ZZApp.sln`, start `ZZApp.Web`, log in, open each menu entry once.

---

### Task 3: Asset

**Files:**
- Create: `ZZApp.Domain/DomainException.cs`, `ZZApp.Application/Assets/*`, `ZZApp.Infrastructure/Persistence/Configurations/AssetConfiguration.cs`, `ZZApp.Infrastructure/Persistence/Repositories/EfAssetRepository.cs`, `ZZApp.Tests/Fakes/InMemoryAssetRepository.cs`, `ZZApp.Tests/Application/Assets/AssetUseCaseTests.cs`, `ZZApp.Tests/Infrastructure/EfAssetRepositoryTests.cs`
- Modify: `ZZApp.Domain/Asset.cs`, `ApplicationDbContext.cs`, `ZZApp.Web/Controllers/AssetController.cs`, `ZZApp.Web/Program.cs`, `MyFinances.Logic/Services/AssetService.cs` + `IAssetService.cs`, callers that write `new Asset { ... }`
- Move: `MyFinances.Logic/Models/PagedAssetsResult.cs` → `ZZApp.Application/Assets/`

**Interfaces:**
- Produces:

```csharp
// ZZApp.Domain
public class DomainException(string message) : Exception(message);
public class Asset {                       // private setters; EF maps them
    public static Asset Create(string ticker, int? currencyId);   // ticker stored upper-case
    public void Update(string ticker, int? currencyId);           // ticker stored upper-case
}
// ZZApp.Application.Assets
public interface IAssetRepository {
    Task<Asset?> GetByIdAsync(int id, CancellationToken ct);                 // with Currency
    Task<Asset?> GetByTickerAsync(string ticker, CancellationToken ct);
    Task<IReadOnlyList<Asset>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken ct);  // with Currency
    Task<(IReadOnlyList<Asset> Items, int Total)> GetPageAsync(int page, int perPage, CancellationToken ct); // order by Id
    Task<IReadOnlyList<Asset>> SearchAsync(string query, int limit, CancellationToken ct);         // Contains, order by Ticker
    Task<bool> IsInUseAsync(int id, CancellationToken ct);   // any movement, market data or possession
    Task AddAsync(Asset asset, CancellationToken ct);
    Task UpdateAsync(Asset asset, CancellationToken ct);
    Task DeleteAsync(Asset asset, CancellationToken ct);
}
AddAsset.ExecuteAsync(string ticker, int? currencyId, ct) : Task
UpdateAsset.ExecuteAsync(int id, string ticker, int? currencyId, ct) : Task<bool>
DeleteAsset.ExecuteAsync(int id, ct) : Task<bool>          // false when missing or in use
GetAsset.ExecuteAsync(int id, ct) : Task<Asset?>
GetAssetsPage.ExecuteAsync(int page, int perPage, ct) : Task<PagedAssetsResult<Asset>>
SearchAssets.ExecuteAsync(string query, int limit, ct) : Task<IReadOnlyList<Asset>>
```

- [ ] **Step 1: Write failing use-case tests** in `AssetUseCaseTests` against `InMemoryAssetRepository`:
  - `AddAsset_stores_ticker_upper_case`: add `"aapl"` → repository holds `"AAPL"`.
  - `UpdateAsset_returns_false_when_missing`, `UpdateAsset_upper_cases_ticker`.
  - `DeleteAsset_returns_false_when_in_use`, `DeleteAsset_returns_false_when_missing`, `DeleteAsset_removes_unused_asset`.
  - `GetAssetsPage_returns_items_and_total`: 3 assets, page 2, perPage 2 → 1 item, `Total == 3`.

- [ ] **Step 2: Run** `dotnet test --filter AssetUseCaseTests`. Expected: compile failure (types missing).

- [ ] **Step 3: Implement** `DomainException`, `Asset.Create`/`Update` (remove `required`, setters private, delete `ToDict()`), the port, the six use cases and the fake. Replace remaining `new Asset { Ticker = ... }` in `MyFinances.Logic` with `Asset.Create(...)`.

- [ ] **Step 4: Move the mapping.** Create `AssetConfiguration : IEntityTypeConfiguration<Asset>` with table `assets`, identity key, `Ticker` `varchar(10)` required, column `currency_id`, and the Asset–Currency relationship that is in `OnModelCreating` today. Remove the attributes from `Asset` and that relationship from `OnModelCreating`; add `modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly)`.

- [ ] **Step 5: Write `EfAssetRepository` and its tests** (`EfAssetRepositoryTests`, using `SqlServerFixture` + `PortfolioSeed`): `IsInUseAsync` true for AAA and false for a new asset; `SearchAsync("A", 10)` returns AAA only, with `Currency` loaded for BBB-style assets; `GetByIdsAsync` returns exactly the requested ids.

- [ ] **Step 6: Switch `AssetController`** to the six use cases (it keeps using `ICurrencyService` for `GetCurrencies` until Task 5). Register the repository and use cases in `Program.cs`. Apply the shrinking rule: `AssetService` keeps only `GetAssetsByIdsAsync` (still called by `HistoricController`); `GetAllAssetsAsync` has no caller and is deleted.

- [ ] **Step 7: Verify.** Build, full test run, schema check empty.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "asset a clean architecture"`.

**What you just learned:** ports and adapters. `IAssetRepository` (the port) lives in `Application` and says what the use cases need; `EfAssetRepository` (the adapter) lives in `Infrastructure` and says how. The use-case tests ran with a list in memory, with no database, which was impossible when `AssetService` took a `DbContext`.

**Smoke for Daniel:** Assets page: create, edit, delete an unused asset, try deleting one with movements, search box in the movement form.

---

### Task 4: Currency

**Files:**
- Create: `ZZApp.Application/Currencies/ICurrencyRepository.cs`, `GetActiveCurrencies.cs`, `ZZApp.Infrastructure/Persistence/Configurations/CurrencyConfiguration.cs`, `Repositories/EfCurrencyRepository.cs`, `ZZApp.Tests/Fakes/InMemoryCurrencyRepository.cs`, `ZZApp.Tests/Application/Currencies/GetActiveCurrenciesTests.cs`
- Move: `CurrencyViewModel` class → `ZZApp.Application/Currencies/CurrencyViewModel.cs`
- Modify: `ZZApp.Domain/Currency.cs`, `ApplicationDbContext.cs`, `AssetController`, `StocksController`, `PortfolioController`, `ExchangeRateApiService`, `CurrencyService` + `ICurrencyService`, `Program.cs`
- Delete: `CurrencyFilterViewModel`, `CurrencyCreateEditViewModel`, `CurrencyListResponseViewModel`

**Interfaces:**
- Produces:

```csharp
public interface ICurrencyRepository {
    Task<IReadOnlyList<Currency>> GetActiveAsync(CancellationToken ct);   // IsActive, order by Code
    Task<Currency?> GetByIdAsync(int id, CancellationToken ct);
    Task<Currency?> GetDefaultAsync(CancellationToken ct);
}
GetActiveCurrencies.ExecuteAsync(ct) : Task<List<CurrencyViewModel>>   // returns an empty list if the repository throws, logging the error, as today
```

- [ ] **Step 1: Confirm the dead code.** For each of `GetCurrenciesAsync`, `GetCurrencyByCodeAsync`, `CreateCurrencyAsync`, `UpdateCurrencyAsync`, `DeleteCurrencyAsync`, `SetDefaultCurrencyAsync` search the solution (`.cs` and `.cshtml`) for callers. Expected: none outside `CurrencyService` itself. Anything with a caller is migrated as a use case instead of deleted; report it.

- [ ] **Step 2: Write failing tests:** `Returns_only_active_currencies_ordered_by_code` (seed USD active, EUR active, ARS inactive → `["EUR","USD"]`); `Maps_all_fields` (Id, Code, Name, Symbol, IsDefault, IsActive, CreatedAt, UpdatedAt); `Returns_empty_list_when_repository_throws`.

- [ ] **Step 3: Run** `dotnet test --filter GetActiveCurrenciesTests`. Expected: compile failure.

- [ ] **Step 4: Implement** port, use case, fake, `EfCurrencyRepository`. Create `CurrencyConfiguration` holding the table/column mapping, the two indexes and the 20-row seed moved unchanged from `SeedCurrencies`. Remove attributes and `ToDict()` from `Currency`; keep its navigation collections.

- [ ] **Step 5: Switch callers.** The three controllers' `GetCurrencies` actions and `ExchangeRateApiService` use `GetActiveCurrencies`. Shrink `CurrencyService` to `GetCurrencyByIdAsync` and `GetDefaultCurrencyAsync` (called by `PortfolioReportService` until Task 12). Delete the dead methods and the three dead view models.

- [ ] **Step 6: Verify.** Build, full tests, schema check empty (this one matters: the seed moved).

- [ ] **Step 7: Commit.** `git add -A && git commit -m "currency a clean architecture, se borra codigo sin uso"`.

**What you just learned:** migrating is also a chance to see what is actually used. Two thirds of `CurrencyService` had no caller; porting it would have meant writing tests for code nobody runs. Clean Architecture's "one use case per thing the user does" makes dead code visible, because a use case with no controller action stands out.

**Smoke for Daniel:** currency dropdowns in Assets, Movements and the portfolio report.

---

### Task 5: Clock and exchange-rate storage

**Files:**
- Create: `ZZApp.Application/Common/IClock.cs`, `ZZApp.Infrastructure/Time/SystemClock.cs`, `ZZApp.Tests/Support/FakeClock.cs`, `ZZApp.Application/ExchangeRates/IExchangeRateRepository.cs`, `ZZApp.Infrastructure/Persistence/Configurations/CurrencyExchangeRateConfiguration.cs`, `Repositories/EfExchangeRateRepository.cs`, `ZZApp.Tests/Fakes/InMemoryExchangeRateRepository.cs`, `ZZApp.Tests/Domain/CurrencyExchangeRateTests.cs`, `ZZApp.Tests/Infrastructure/EfExchangeRateRepositoryTests.cs`
- Modify: `ZZApp.Domain/CurrencyExchangeRate.cs`, `ApplicationDbContext.cs`

**Interfaces:**
- Produces:

```csharp
public interface IClock { DateTime UtcNow { get; } }
public sealed class FakeClock(DateTime utcNow) : IClock { public DateTime UtcNow { get; set; } = utcNow; }

// ZZApp.Domain.CurrencyExchangeRate
public static CurrencyExchangeRate CreateLatest(int fromCurrencyId, int toCurrencyId, decimal rate, string? source, DateTime utcNow);
    // Date = utcNow.Date, IsLatest = true, CreatedAt = utcNow
public void Demote(DateTime utcNow);   // IsLatest = false, UpdatedAt = utcNow

public interface IExchangeRateRepository {
    Task<CurrencyExchangeRate?> GetLatestAsync(int fromCurrencyId, int toCurrencyId, CancellationToken ct);
    Task ReplaceLatestAsync(CurrencyExchangeRate newLatest, DateTime utcNow, CancellationToken ct);
        // demotes every current latest row of the pair and inserts newLatest in one SaveChanges
}
```

- [ ] **Step 1: Write failing tests.** Domain: `CreateLatest_sets_date_to_utc_day_and_flags_latest`; `Demote_clears_latest_and_stamps_updated`. Infrastructure (LocalDB): `ReplaceLatest_leaves_exactly_one_latest_row_per_pair` (seed has one latest USD→EUR; replace with rate 0.6 → two rows, one latest with rate 0.6, the old one `IsLatest == false` with `UpdatedAt` set); `GetLatest_returns_null_for_unknown_pair`.

- [ ] **Step 2: Run** `dotnet test --filter "CurrencyExchangeRateTests|EfExchangeRateRepositoryTests"`. Expected: compile failure.

- [ ] **Step 3: Implement.** Move the mapping (table, columns, `decimal(18,8)`, both relationships with `Restrict`, the three index definitions including the filtered unique one, exactly as in `OnModelCreating`) into `CurrencyExchangeRateConfiguration`. Remove attributes and `ToDict()` from the entity. Register `IClock` → `SystemClock` as singleton.

- [ ] **Step 4: Verify.** Build, full tests, schema check empty.

- [ ] **Step 5: Commit.** `git add -A && git commit -m "repositorio de cotizaciones de moneda y reloj"`.

**What you just learned:** "only one latest rate per currency pair" used to be three lines buried in a service. Now the entity knows how to become latest and how to stop being latest, and the repository guarantees both happen together. `IClock` looks trivial, but it is what lets a test say "pretend it is 2025-01-03 at 15:00".

---

### Task 6: Exchange-rate update behind a provider port

**Files:**
- Create: `ZZApp.Application/ExchangeRates/IExchangeRateProvider.cs`, `UpdateExchangeRates.cs`, `ZZApp.Infrastructure/ExchangeRates/ExchangeRateApiProvider.cs`, `ZZApp.Tests/Fakes/FakeExchangeRateProvider.cs`, `ZZApp.Tests/Application/ExchangeRates/UpdateExchangeRatesTests.cs`
- Move: `ExchangeRateUpdateRequest`, `ExchangeRateUpdateResponse` → `ZZApp.Application/ExchangeRates/ExchangeRateUpdateModels.cs`; `ExchangeRateApiResponse` → `ZZApp.Infrastructure/ExchangeRates/`
- Modify: `ZZApp.Web/Controllers/HistoricController.cs`, `Program.cs`
- Delete: `ExchangeRateApiService` + interface, `CurrencyExchangeRateService` + interface, `MyFinances.Logic/Models/CurrencyExchangeRateViewModel.cs`

**Interfaces:**
- Consumes: `ICurrencyRepository.GetActiveAsync`, `IExchangeRateRepository`, `IClock`.
- Produces:

```csharp
public interface IExchangeRateProvider {
    /// <summary>Rates per currency code for one unit of the base currency; null when the provider reports failure.</summary>
    Task<IReadOnlyDictionary<string, decimal>?> GetLatestRatesAsync(string baseCurrencyCode, CancellationToken ct);
}
UpdateExchangeRates.ExecuteAsync(ExchangeRateUpdateRequest? request, ct) : Task<ExchangeRateUpdateResponse>
```

- [ ] **Step 1: Confirm the dead code.** Search for callers of every `ICurrencyExchangeRateService` member. Expected: only `GetLatestExchangeRateAsync(int,int)` and `SetLatestExchangeRateAsync`, both from `ExchangeRateApiService`. Report anything else and migrate it instead.

- [ ] **Step 2: Write failing tests** (fake provider returns `{USD:1, EUR:0.9, ARS:1000, XXX:5}`; active currencies USD(1), EUR(2), ARS(9); clock 2025-01-03 12:00 UTC):
  - `New_pair_counts_as_new`: no existing rates → `NewRatesAdded == 2`, `RatesUpdated == 0`, `TotalRatesProcessed == 2`, `Success`, `ProcessedCurrencies == ["EUR","ARS"]`.
  - `Existing_pair_counts_as_updated`: existing latest USD→EUR → `RatesUpdated == 1`, `NewRatesAdded == 1`.
  - `Skips_usd_and_unknown_currencies`: `SkippedCurrencies` contains `"USD (base currency)"` and `"XXX (not in database)"`, `RatesSkipped == 2`.
  - `Specific_currencies_filter`: `SpecificCurrencies = ["EUR"]` → ARS skipped with `"ARS (not in filter)"`.
  - `Same_day_same_rate_skipped_when_not_overwriting`: existing latest dated 2025-01-03 with rate 0.9, `OverwriteExisting = false` → `"EUR (already up to date)"`.
  - `Provider_failure_sets_error` (Review Focus 4): provider returns null → `Success == false`, `Error == "Failed to fetch exchange rates from API"`.
  - `Provider_exception_sets_error_and_does_not_throw` (Review Focus 4): provider throws `HttpRequestException("boom")` → `Success == false`, `Error == "boom"`.
  - `Missing_usd_sets_error`: no USD currency → `Error == "USD currency not found in database"`.
  - `Response_carries_source_and_time`: `Source == request.Source`, `UpdatedAt == clock.UtcNow`.

- [ ] **Step 3: Run** `dotnet test --filter UpdateExchangeRatesTests`. Expected: compile failure.

- [ ] **Step 4: Implement `UpdateExchangeRates`** following the loop in today's `ExchangeRateApiService.UpdateAllExchangeRatesAsync` (same order of skip checks: not in database, not in filter, USD; same per-currency try/catch adding `"Error processing {code}: {message}"`; `Success = TotalRatesProcessed > 0`), using `CurrencyExchangeRate.CreateLatest` + `ReplaceLatestAsync`.

- [ ] **Step 5: Implement `ExchangeRateApiProvider`** as a typed `HttpClient` client: the HTTP call, URL, key constant, snake-case JSON options and `Result == "success"` check move unchanged from `GetLatestExchangeRatesAsync`; it returns `ConversionRates` or null.

- [ ] **Step 6: Switch `HistoricController`.** `UpdateExchangeRates` action passes `new ExchangeRateUpdateRequest { Source = "ExchangeRate-API", OverwriteExisting = true }`; `UpdateSpecificExchangeRates` adds `SpecificCurrencies = currencyCodes`. JSON responses unchanged. In `Program.cs` replace `AddHttpClient<ExchangeRateApiService>()` with `AddHttpClient<IExchangeRateProvider, ExchangeRateApiProvider>()`. Delete the two old services and the dead view-model file.

- [ ] **Step 7: Verify.** Build, full tests.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "actualizacion de cotizaciones como caso de uso"`.

**What you just learned:** an external API is just another port. `UpdateExchangeRates` holds every business decision (what to skip, what counts as new) and has nine tests that never touch the network. The class that talks HTTP has no decisions left in it, so there is little in it that can go wrong.

**Smoke for Daniel:** Historic page → "update exchange rates" button; check the message counts.

**Found on the way, not fixed:** the ExchangeRate-API key is a constant in source code. It moves as-is.

---

### Task 7: MarketData CRUD

**Files:**
- Create: `ZZApp.Application/MarketData/IMarketDataRepository.cs`, `GetMarketDataPage.cs`, `GetMarketDataByAsset.cs`, `GetMarketData.cs`, `CreateMarketData.cs`, `UpdateMarketData.cs`, `DeleteMarketData.cs`, `ZZApp.Infrastructure/Persistence/Configurations/MarketDataConfiguration.cs`, `Repositories/EfMarketDataRepository.cs`, `ZZApp.Tests/Fakes/InMemoryMarketDataRepository.cs`, `ZZApp.Tests/Application/MarketData/MarketDataUseCaseTests.cs`, `ZZApp.Tests/Infrastructure/EfMarketDataRepositoryTests.cs`
- Move: `MarketDataViewModel`, `EditMarketDataViewModel`, `MarketDataPagedResult`, `MarketDataFilterViewModel` → `ZZApp.Application/MarketData/`
- Modify: `ZZApp.Domain/MarketData.cs`, `ApplicationDbContext.cs`, `MarketDataController.cs`, `MarketDataService` + interface, `Program.cs`

**Interfaces:**
- Produces:

```csharp
// ZZApp.Domain.MarketData
public static MarketData Create(int assetId, DateTime date, decimal close, int? currencyId = null);  // Date = date.Date
public void ChangeClose(decimal close);

public interface IMarketDataRepository {
    Task<MarketData?> GetByIdAsync(int id, CancellationToken ct);                     // with Asset
    Task<MarketData?> GetLastForAssetAsync(int assetId, CancellationToken ct);        // highest Date
    Task<IReadOnlyList<MarketData>> GetForAssetAsync(int assetId, DateTime? from, DateTime? to, CancellationToken ct); // with Asset, Date descending
    Task<MarketDataPagedResult> GetPageAsync(MarketDataFilterViewModel filter, CancellationToken ct);
    Task<IReadOnlySet<DateTime>> GetExistingDatesAsync(int assetId, CancellationToken ct);
    Task AddAsync(MarketData item, CancellationToken ct);
    Task AddRangeAsync(IReadOnlyCollection<MarketData> items, CancellationToken ct);
    Task UpdateAsync(MarketData item, CancellationToken ct);
    Task DeleteAsync(MarketData item, CancellationToken ct);
}
GetMarketDataPage.ExecuteAsync(MarketDataFilterViewModel filter, ct) : Task<MarketDataPagedResult>
GetMarketDataByAsset.ExecuteAsync(int assetId, DateTime? fechaDesde, DateTime? fechaHasta, ct) : Task<IEnumerable<MarketDataViewModel>>
GetMarketData.ExecuteAsync(int id, ct) : Task<MarketDataViewModel?>
CreateMarketData.ExecuteAsync(EditMarketDataViewModel model, ct) : Task<MarketDataViewModel>
UpdateMarketData.ExecuteAsync(EditMarketDataViewModel model, ct) : Task<bool>      // changes Close only
DeleteMarketData.ExecuteAsync(int id, ct) : Task<bool>
```

- [ ] **Step 1: Write failing use-case tests:**
  - `Create_rejects_duplicate_asset_and_day`: existing AAA 2025-01-02; create with `Date = 2025-01-02 15:30`, `Ticker = "AAA"` → `ArgumentException` with message `"Ya existe un registro para el asset AAA en la fecha 2025-01-02"`.
  - `Create_stores_date_without_time_and_returns_view_model` (Ticker filled from the asset).
  - `Update_changes_only_close`: model with a different `Date` and `AssetId` → stored row keeps its date and asset, `Close` updated.
  - `Update_returns_false_when_missing`, `Delete_returns_false_when_missing`.
  - `GetByAsset_filters_by_date_range_inclusive_and_orders_descending`.

- [ ] **Step 2: Run** `dotnet test --filter MarketDataUseCaseTests`. Expected: compile failure.

- [ ] **Step 3: Implement** entity methods (remove attributes and `ToDict()`), port, use cases, fake. `GetPageAsync` in `EfMarketDataRepository` is the existing `GetMarketDataPagedAsync` query moved unchanged (filters, sort switch, paging, projection).

- [ ] **Step 4: Move the mapping** to `MarketDataConfiguration`: table `stocks_data`, column names, `Close` precision (10,2), unique index on (AssetId, Date), the MarketData–Currency relationship.

- [ ] **Step 5: Repository tests** (LocalDB): `GetLastForAsset_returns_highest_date` (AAA → 2025-01-07); `GetExistingDates_returns_all_dates_of_asset` (BBB → 2 dates); `GetPage_sorts_by_date_descending_by_default`.

- [ ] **Step 6: Switch `MarketDataController`** to the six use cases. Shrink `MarketDataService` to `GetLastMarketDataAsync` (called by `HistoricController` until Task 11).

- [ ] **Step 7: Verify.** Build, full tests, schema check empty.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "market data a clean architecture"`.

**What you just learned:** the same pattern a second time is faster, which is the point of having a pattern. Also note the paged grid query went into the repository whole and returns a view model: reads that exist only to fill a screen do not need to pass through the domain entity.

**Smoke for Daniel:** Market data page: filter, sort, create (including a duplicate date), edit, delete.

---

### Task 8: Market hours, price provider, historic import and quotes

**Files:**
- Create: `ZZApp.Domain/MarketHours.cs`, `ZZApp.Application/MarketData/IMarketPriceProvider.cs`, `DailyPrice.cs`, `MarketDataUnavailableException.cs`, `ImportHistoricPrices.cs`, `GetStockQuotes.cs`, `SaveStockQuotes.cs`, `ZZApp.Infrastructure/MarketData/YahooMarketPriceProvider.cs`, `ZZApp.Web/Configuration/AppConfig.cs`, `ZZApp.Tests/Fakes/FakeMarketPriceProvider.cs`, `ZZApp.Tests/Domain/MarketHoursTests.cs`, `ZZApp.Tests/Application/MarketData/ImportHistoricPricesTests.cs`, `StockQuoteUseCaseTests.cs`
- Move: `StockQuoteRequestViewModel`, `StockQuoteResultViewModel`, `StockQuoteResponseViewModel` → `ZZApp.Application/MarketData/`; `OoplesFinance.YahooFinanceAPI` package → `ZZApp.Infrastructure.csproj`
- Modify: `HistoricController.cs`, `StockQuoteController.cs`, `Program.cs`
- Delete: `HistoricService` + interface, `StockQuoteService` + interface, `MyFinances.Logic/Configuration/MarketHours.Example.cs`, the logic methods of `MarketHoursConfig`

**Interfaces:**
- Consumes: `IAssetRepository`, `IMarketDataRepository`, `IClock`.
- Produces:

```csharp
// ZZApp.Domain
public sealed class MarketHours(TimeSpan openUtc, TimeSpan closeUtc) {
    public bool IsOpenAt(DateTime utc);                 // weekdays, open <= time < close
    public DateTime EffectiveDataDateAt(DateTime utc);  // previous business day while open; Friday on weekends
}
// ZZApp.Application.MarketData
public sealed record DailyPrice(DateTime Date, decimal Close, decimal? Open, decimal? High, decimal? Low, long? Volume);
public sealed class MarketDataUnavailableException(string message, Exception inner) : Exception(message, inner);
public interface IMarketPriceProvider {
    /// <summary>Daily prices from the given date. Throws MarketDataUnavailableException when the source has no data for the ticker.</summary>
    Task<IReadOnlyList<DailyPrice>> GetDailyPricesAsync(string ticker, DateTime from, CancellationToken ct);
}
ImportHistoricPrices.ExecuteAsync(int assetId, DateTime dateFrom, DateTime? dateTo, ct) : Task
GetStockQuotes.ExecuteAsync(string ticker, DateTime fechaDesde, DateTime fechaHasta, ct) : Task<StockQuoteResponseViewModel>
SaveStockQuotes.ExecuteAsync(string ticker, List<StockQuoteResultViewModel> quotes, ct) : Task<bool>
```

`AppConfig`, `FmpConfig` and `MarketHoursConfig` (properties only: `OpenTimeUtc`, `CloseTimeUtc`, `TimeZone`, `Comment`) move to `ZZApp.Web/Configuration/AppConfig.cs`. `Program.cs` registers `MarketHours` as a singleton built from `TimeSpan.Parse` of the two configured strings.

- [ ] **Step 1: Write failing `MarketHoursTests`** with hours 14:30–21:00:
  - `Open_on_weekday_inside_hours`: Fri 2025-01-03 15:00 → open. `Closed_before_open` 14:29 → closed. `Closed_at_close_time` 21:00 → closed. `Closed_on_weekend`: Sat 2025-01-04 15:00 → closed.
  - `Effective_date_is_previous_business_day_while_open`: Fri 2025-01-03 15:00 → 2025-01-02; Mon 2025-01-06 15:00 → 2025-01-03.
  - `Effective_date_is_today_after_close`: Fri 2025-01-03 22:00 → 2025-01-03.
  - `Effective_date_on_weekend_is_friday`: Sun 2025-01-05 10:00 → 2025-01-03.

- [ ] **Step 2: Write failing use-case tests.**
  - `Import_adds_only_missing_days_up_to_effective_date`: AAA has 2025-01-02; provider returns 01-02, 01-03, 01-06; clock Mon 2025-01-06 15:00 (market open → effective 01-03) → only 01-03 is added, with `CurrencyId == null`.
  - `Import_uses_explicit_date_to_when_given`.
  - `Import_skips_asset_when_provider_has_no_data` (Review Focus 5): provider throws `MarketDataUnavailableException` → no exception, nothing added.
  - `Import_throws_for_unknown_asset`: message `"Asset con ID 99 no encontrado"`.
  - `GetStockQuotes_requires_ticker`: `""` → `Success == false`, `Error == "El ticker es requerido"`.
  - `GetStockQuotes_rejects_inverted_dates`: `Error == "La fecha desde no puede ser mayor a la fecha hasta"`.
  - `GetStockQuotes_returns_all_provider_rows_newest_first_with_upper_ticker` (rows are not filtered by `fechaHasta`, as today).
  - `GetStockQuotes_wraps_provider_error`: provider throws with message `"x"` → `Error == "Error al obtener cotizaciones: x"`.
  - `SaveStockQuotes_creates_missing_asset_and_skips_existing_days`; `SaveStockQuotes_returns_false_for_empty_list`; `SaveStockQuotes_returns_true_when_nothing_new`.

- [ ] **Step 3: Run** `dotnet test --filter "MarketHoursTests|ImportHistoricPricesTests|StockQuoteUseCaseTests"`. Expected: compile failure.

- [ ] **Step 4: Implement** `MarketHours` (logic moved from `MarketHoursConfig`, taking the time as an argument), the three use cases (`SaveStockQuotes` returns false and logs when the repository throws, as today) and the fake.

- [ ] **Step 5: Implement `YahooMarketPriceProvider`.** It calls `new YahooClient().GetHistoricalDataAsync(ticker, DataFrequency.Daily, from)`, maps each row to `DailyPrice` (`Date.Date`; `Open`/`High`/`Low` null when the source value is 0), and converts an `InvalidOperationException` whose message contains `"Requested Information Not Available On Yahoo Finance"` into `MarketDataUnavailableException` with the same message.

- [ ] **Step 6: Switch controllers.** `StockQuoteController` uses the two quote use cases. `HistoricController` takes `MarketHours`, `IClock` and `IOptions<AppConfig>`: `Index` fills the same five `ViewBag` values (`OpenTimeUtc`/`CloseTimeUtc` strings from the options); `CompleteAllAssets` calls `ImportHistoricPrices` where it called `GetPostsAsync`. Remove `AddHttpClient<HistoricService>()`. Delete the old services and `MarketHours.Example.cs` (confirm no reference first).

- [ ] **Step 7: Verify.** Build, full tests. `MyFinances.Logic.csproj` no longer references the Yahoo package.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "horario de mercado al dominio y yahoo detras de un puerto"`.

**What you just learned:** two kinds of "outside world" got pushed out in one task. Yahoo became a port like the exchange-rate API. Time became a parameter: `MarketHours` no longer asks what time it is, it is told, so "is the market open on a Saturday" is a one-line test instead of something you can only check on a Saturday.

**Smoke for Daniel:** Stock quotes page: fetch and save a ticker. Historic page loads and shows market status.

---

### Task 9: Movement

**Files:**
- Create: `ZZApp.Domain/MovementOperation.cs`, `MovementType.cs`, `ZZApp.Application/Movements/IMovementRepository.cs`, `AddMovement.cs`, `UpdateMovement.cs`, `DeleteMovement.cs`, `GetMovement.cs`, `GetMovementsPage.cs`, `ZZApp.Infrastructure/Persistence/Configurations/MovementConfiguration.cs`, `Repositories/EfMovementRepository.cs`, `ZZApp.Tests/Fakes/InMemoryMovementRepository.cs`, `ZZApp.Tests/Domain/MovementTests.cs`, `ZZApp.Tests/Application/Movements/MovementUseCaseTests.cs`, `ZZApp.Tests/Infrastructure/EfMovementRepositoryTests.cs`
- Move: `StockMovementViewModel`, `StockMovementFilterViewModel`, `StockMovementPagedResult` → `ZZApp.Application/Movements/`
- Modify: `ZZApp.Domain/Movement.cs`, `ApplicationDbContext.cs`, `StocksController.cs` (file `StockController.cs`), `ZZApp.Web/Views/Stocks/Index.cshtml` (`@model` namespace), `MovementService` + interface, `PossessionService.cs`, `PortfolioSeed.cs`, `Program.cs`

**Interfaces:**
- Produces:

```csharp
public enum MovementOperation { Buy = 0, Sell = 1 }
public enum MovementType { Stock = 0 }

// ZZApp.Domain.Movement — properties Operation: MovementOperation, Type: MovementType, private setters
public static Movement Create(int assetId, MovementOperation operation, DateTime date, decimal quantity, decimal price, MovementType type, int? currencyId, string? userId);
public void Update(int assetId, MovementOperation operation, DateTime date, decimal quantity, decimal price, MovementType type, int? currencyId);  // stores date.Date
public decimal SignedQuantity { get; }   // Quantity when Operation == Buy, otherwise -Quantity
// Create and Update throw DomainException("La cantidad debe ser mayor que cero.") when quantity <= 0
// and DomainException("El precio no puede ser negativo.") when price < 0.

public interface IMovementRepository {
    Task<Movement?> GetByIdAsync(int id, CancellationToken ct);
    Task<StockMovementViewModel?> GetDetailsAsync(int id, CancellationToken ct);
    Task<StockMovementPagedResult> GetPageAsync(StockMovementFilterViewModel filter, CancellationToken ct);
    Task<IReadOnlyList<Movement>> GetForAssetAsync(int assetId, string userId, CancellationToken ct);   // order by Date
    Task<IReadOnlyList<int>> GetAssetIdsForUserAsync(string userId, CancellationToken ct);              // distinct
    Task AddAsync(Movement movement, CancellationToken ct);
    Task UpdateAsync(Movement movement, CancellationToken ct);
    Task DeleteAsync(Movement movement, CancellationToken ct);
}
AddMovement.ExecuteAsync(int assetId, int operation, DateTime date, decimal quantity, decimal price, int type, int? currencyId, string? userId, ct) : Task
UpdateMovement.ExecuteAsync(StockMovementViewModel model, ct) : Task<bool>   // then rebuilds possessions for (AssetId, UserId)
DeleteMovement.ExecuteAsync(int id, ct) : Task<bool>
GetMovement.ExecuteAsync(int id, ct) : Task<StockMovementViewModel?>
GetMovementsPage.ExecuteAsync(StockMovementFilterViewModel filter, ct) : Task<StockMovementPagedResult>
```

View models keep `int Operation` and `int Type`; use cases cast.

Also produces `ZZApp.Tests/Support/TestMovements.cs` with `static Movement Loaded(int assetId, int operation, DateTime date, decimal quantity, decimal price, string? userId = "u1")`: builds a movement the way EF does when reading a row, setting the private setters by reflection without running validation. Tests use it for rows that break the new rules.

- [ ] **Step 1: Write failing `MovementTests`:**
  - `Create_rejects_zero_quantity` and `Create_rejects_negative_quantity` → `DomainException`, message `"La cantidad debe ser mayor que cero."`.
  - `Create_rejects_negative_price` → `"El precio no puede ser negativo."`. `Create_accepts_zero_price`.
  - `Update_applies_the_same_rules` and `Update_stores_date_without_time`.
  - `Create_keeps_time_of_day` (today's add does not truncate the date).
  - `SignedQuantity_is_positive_for_buy_negative_for_sell`.
  - `SignedQuantity_is_negative_for_unknown_operation` (Review Focus 2): `Movement.Create(..., (MovementOperation)2, ..., quantity: 4, ...)` → `SignedQuantity == -4`.

- [ ] **Step 2: Write failing use-case tests:**
  - `AddMovement_does_not_rebuild_possessions` (as today).
  - `UpdateMovement_rebuilds_possessions_for_asset_and_owner`; `UpdateMovement_returns_false_when_missing`.
  - `UpdateMovement_with_invalid_quantity_throws_and_saves_nothing`.
  - `DeleteMovement_does_not_rebuild_possessions` (as today).

- [ ] **Step 3: Write failing repository tests** (LocalDB):
  - `Loads_rows_that_break_the_new_rules` (Review Focus 1 and 2): insert with raw SQL a movement with quantity 0, price -1, operation 2; `GetForAssetAsync` returns it without throwing, `SignedQuantity == 0`, `Operation == (MovementOperation)2`.
  - `GetPage_totals`: for AAA and user `u1` → `TotalInvested == 157.5m`, `TotalSold == 36m`, `NetInvestment == 121.5m`, `Total == 3`.
  - `GetPage_filters_by_user`, `GetDetails_falls_back_to_USD_symbol_when_currency_null` (`CurrencyCode == "USD"`, `CurrencySymbol == "$"`).

- [ ] **Step 4: Run** `dotnet test --filter "MovementTests|MovementUseCaseTests|EfMovementRepositoryTests"`. Expected: compile failure.

- [ ] **Step 5: Implement.** Entity (remove attributes and `ToDict()`); `MovementConfiguration` (table `movements`, column names, `Quantity` `decimal(10,4)`, `Price` `decimal(10,3)`, `Operation` and `Type` with `HasConversion<int>()`, Currency relationship, the user foreign key from Task 2). `GetPageAsync` is today's `GetMovementsPagedAsync` query moved unchanged apart from enum comparisons. `UpdateMovement` depends on `IPossessionService` for now (Task 10 swaps it). Update `PossessionService` and `PortfolioSeed` to compile against the enums and `Movement.Create`; the seed inserts through the entity, so it must stay valid.

- [ ] **Step 6: Switch `StocksController`.** Use the five use cases. In `CreateOrEdit` (POST) and `Edit` (POST) add, before the existing `catch (Exception)`, a `catch (DomainException ex)` that sets `TempData["Error"] = ex.Message` and returns the same view with the model. Shrink `MovementService` to `GetAssetIdsByUserAsync`.

- [ ] **Step 7: Verify.** Build, full tests (the characterization and golden tests must pass with approved files unchanged), schema check empty.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "movement a clean architecture con validacion de cantidad y precio"`.

**What you just learned:** an invariant is a rule the entity itself refuses to break. Before, `Operation == 0` was scattered across services and a movement of minus five shares could be saved. Now `Movement.Create` is the only way to make one, and it says no. The rule is checked when a movement is *created or changed*, not when one is *read*, which is why old rows keep working.

**Smoke for Daniel:** Movements page: list, filter, create, edit, delete; try quantity 0 and a negative price and check the red banner text.

---

### Task 10: Possession calculation in the domain

**Files:**
- Create: `ZZApp.Domain/PossessionSnapshot.cs`, `PossessionCalculator.cs`, `ZZApp.Application/Possessions/IPossessionRepository.cs`, `RebuildPossessionsForAsset.cs`, `SyncPossessionCurrencies.cs`, `ZZApp.Infrastructure/Persistence/Configurations/PossessionConfiguration.cs`, `Repositories/EfPossessionRepository.cs`, `ZZApp.Tests/Fakes/InMemoryPossessionRepository.cs`, `ZZApp.Tests/Domain/PossessionCalculatorTests.cs`, `ZZApp.Tests/Application/Possessions/RebuildPossessionsForAssetTests.cs`
- Modify: `ZZApp.Domain/Possession.cs`, `ApplicationDbContext.cs`, `UpdateMovement.cs`, `HistoricController.cs`, `ZZApp.Tests/Characterization/PossessionCalculationTests.cs`, `PortfolioReportGoldenTests.cs`, `Program.cs`
- Delete: `PossessionService` + `IPossession.cs`

**Interfaces:**
- Consumes: `IAssetRepository.GetByIdAsync`, `IMarketDataRepository.GetForAssetAsync`, `IMovementRepository.GetForAssetAsync`, `Movement.SignedQuantity`.
- Produces:

```csharp
// ZZApp.Domain
public sealed record PossessionSnapshot(DateTime Date, decimal Quantity, decimal TotalPrice, decimal Worth);
public static class PossessionCalculator {
    /// <summary>One snapshot per price date, in date order. Values are not rounded.</summary>
    public static IReadOnlyList<PossessionSnapshot> Calculate(IReadOnlyList<Movement> movements, IReadOnlyList<(DateTime Date, decimal Close)> prices);
}
// ZZApp.Domain.Possession
public static Possession Create(DateTime date, int assetId, decimal quantity, decimal totalPrice, decimal worth, int? currencyId, string userId);

public interface IPossessionRepository {
    Task ReplaceForAssetAsync(int assetId, string userId, IReadOnlyCollection<Possession> possessions, CancellationToken ct);  // delete existing rows of the pair, insert the given ones
    Task<int> SyncCurrencyWithAssetsAsync(CancellationToken ct);   // sets CurrencyId to the asset's where different; returns rows changed
}
RebuildPossessionsForAsset.ExecuteAsync(int assetId, string userId, ct) : Task
SyncPossessionCurrencies.ExecuteAsync(ct) : Task
```

Calculation rules, taken from today's `PossessionService`:

- For each price, in date order: `Quantity` = sum of `SignedQuantity` of movements with `movement.Date <= price.Date`; `TotalPrice = Quantity * Close`.
- `Worth` of the first snapshot is 0. For the others: `TotalPrice - previous.TotalPrice - purchasesThatDay + salesThatDay`, where purchases are movements with `Operation == Buy` and sales are movements with `Operation == Sell` on the same calendar day, each summed as `Quantity * Price`.

- [ ] **Step 1: Write failing `PossessionCalculatorTests`:**
  - `Matches_the_characterized_figures_for_AAA`: movements and prices of the AAA seed → `(01-02, 10, 100, 0)`, `(01-03, 10, 110, 10)`, `(01-06, 15, 180, 12.5)`, `(01-07, 12, 144, 0)`.
  - `No_prices_gives_no_snapshots`.
  - `Prices_before_first_movement_give_zero_quantity`.
  - `Day_without_movements_worth_is_price_change_only`.
  - `Accepts_movements_that_break_the_new_rules` (Review Focus 1 and 2): `TestMovements.Loaded` with quantity 0, and another with operation 2 and quantity 4 → no exception; the operation-2 movement lowers `Quantity` by 4 and is counted in neither purchases nor sales.
  - `Does_not_round`: quantity 1.2345 at close 10.01 → `TotalPrice == 12.357345m`.

- [ ] **Step 2: Write failing `RebuildPossessionsForAssetTests`:**
  - `Replaces_possessions_with_calculated_ones_and_asset_currency` (BBB → two possessions with `CurrencyId == 2`).
  - `Unknown_asset_does_nothing` (existing possessions untouched).
  - `No_market_data_removes_existing_possessions` (Review Focus 3).

- [ ] **Step 3: Run** `dotnet test --filter "PossessionCalculatorTests|RebuildPossessionsForAssetTests"`. Expected: compile failure.

- [ ] **Step 4: Implement** calculator, `Possession.Create` (remove attributes, `required` and `ToDict()`; `Asset` navigation becomes nullable), `PossessionConfiguration` (table `possessions`, columns `asset_id`, `totalprice`, `currency_id`, precisions (10,2), (10,3), (12,5), Currency relationship, user foreign key), repository, the two use cases, fake.

- [ ] **Step 5: Retarget the safety-net tests.** `PossessionCalculationTests` and the rebuild step of `PortfolioReportGoldenTests` now call `RebuildPossessionsForAsset` built with the EF repositories. Assertions and approved files do not change.

- [ ] **Step 6: Switch callers.** `UpdateMovement` uses `RebuildPossessionsForAsset` (its Task 9 test now asserts through `InMemoryPossessionRepository` that the pair was replaced); `HistoricController` uses `RebuildPossessionsForAsset` and `SyncPossessionCurrencies` (`UpdatePossessionsCurrency` action and inside `CompleteAllAssets`). Delete `PossessionService`; `GetPossessionsByAssetAsync` has no caller and is not migrated (confirm with a search).

- [ ] **Step 7: Verify.** Build, full tests with approved files unchanged, schema check empty.

- [ ] **Step 8: Commit.** `git add -A && git commit -m "calculo de posesiones en el dominio"`.

**What you just learned:** this is the payoff. The one piece of real business logic in the app is now a static function that takes two lists and returns a list. Six tests check it in milliseconds, with no database. The use case around it only fetches, calls and saves. That split, pure rules inside and plumbing outside, is what the whole architecture is for.

**Behaviour note for Daniel:** today, if two movements of the same asset fall on the same day with *different times of day*, only one of them is counted in that day's worth, and which one is not defined. The calculator sums all movements of the calendar day. Rows entered through the form carry no time, so existing figures do not change; the characterization tests confirm it for the seed.

**Smoke for Daniel:** edit a movement, then open the portfolio report and check the figures move as expected.

---

### Task 11: RefreshUserPortfolio use case

**Files:**
- Create: `ZZApp.Application/Possessions/RefreshUserPortfolio.cs`, `ZZApp.Tests/Application/Possessions/RefreshUserPortfolioTests.cs`
- Modify: `HistoricController.cs`, `Program.cs`
- Delete: `AssetService` + interface, `MovementService` + interface, `MarketDataService` + interface

**Interfaces:**
- Consumes: `IMovementRepository.GetAssetIdsForUserAsync`, `IAssetRepository.GetByTickerAsync`/`GetByIdsAsync`, `IMarketDataRepository.GetLastForAssetAsync`, `ImportHistoricPrices`, `RebuildPossessionsForAsset`, `SyncPossessionCurrencies`, `MarketHours`, `IClock`.
- Produces:

```csharp
public sealed record RefreshUserPortfolioResult(bool IsMarketOpen, DateTime EffectiveDate);
RefreshUserPortfolio.ExecuteAsync(string userId, ct) : Task<RefreshUserPortfolioResult>
```

Flow, from today's `HistoricController.CompleteAllAssets`: asset ids of the user's movements, plus the asset with ticker `^GSPC` if it exists; for each asset, skip the import when its last market data date is on or after the effective date, otherwise import from 2020-01-01 or from the day after the last one; then rebuild possessions for every asset; then sync possession currencies.

- [ ] **Step 1: Write failing tests** (fakes; clock Fri 2025-01-03 22:00, market closed, effective date 2025-01-03):
  - `Imports_from_day_after_last_price`: AAA last price 2025-01-02 → provider asked for AAA from 2025-01-03.
  - `Imports_from_2020_when_asset_has_no_prices`: from 2020-01-01.
  - `Skips_import_when_prices_are_current`: last price 2025-01-03 → provider not called for that asset.
  - `Includes_sp500_even_without_movements`: `^GSPC` exists, user has none → it is imported and rebuilt.
  - `Rebuilds_every_asset_then_syncs_currencies`.
  - `Continues_when_one_ticker_has_no_data` (Review Focus 5): provider throws `MarketDataUnavailableException` for AAA → BBB is still imported and both are rebuilt.
  - `User_without_movements_and_no_sp500_succeeds_with_nothing_to_do`.
  - `Returns_market_state`: `IsMarketOpen == false`, `EffectiveDate == 2025-01-03`.

- [ ] **Step 2: Run** `dotnet test --filter RefreshUserPortfolioTests`. Expected: compile failure.

- [ ] **Step 3: Implement** the use case.

- [ ] **Step 4: Slim `CompleteAllAssets`.** It gets the user, calls the use case and builds the same JSON (same `message` text for open and closed market, same `marketStatus` object) from the result plus the options strings. Delete the three now-empty old services.

- [ ] **Step 5: Verify.** Build, full tests. `HistoricController` has no `MyFinances.Logic` using left.

- [ ] **Step 6: Commit.** `git add -A && git commit -m "actualizacion de portafolio como caso de uso"`.

**What you just learned:** a controller's job is to translate HTTP into a call and the result back into HTTP. `CompleteAllAssets` was doing a use case's job: deciding what to import and in which order. Moved into `Application`, that decision has eight tests, and the controller action is a dozen lines.

**Smoke for Daniel:** Historic page → "complete all assets"; check the message and that new prices appear.

---

### Task 12: Portfolio reports

**Files:**
- Create: `ZZApp.Application/Reports/IPortfolioReportQueries.cs`, `GetPortfolioReports.cs`
- Move (`git mv`, then edit): `MyFinances.Logic/Services/PortfolioReportService.cs` → `ZZApp.Infrastructure/Reports/SqlPortfolioReportQueries.cs`; `MyFinances.Logic/Models/PortfolioReportViewModel.cs` → `ZZApp.Application/Reports/`
- Modify: `PortfolioController.cs`, report views' `@model`/`@using`, `PortfolioReportGoldenTests.cs`, `Program.cs`
- Delete: `IPortfolioReportService`, `CurrencyService` + `ICurrencyService`

**Interfaces:**
- Consumes: `ICurrencyRepository.GetByIdAsync`/`GetDefaultAsync`.
- Produces:

```csharp
public interface IPortfolioReportQueries {
    Task<IEnumerable<PortfolioReportViewModel>> GetPortfolioReportAsync(DateTime fechaInicio, DateTime fechaFin, string userId, int? targetCurrencyId, CancellationToken ct);
    Task<IEnumerable<MonthlyPortfolioReportViewModel>> GetMonthlyPortfolioReportAsync(/* same parameters */);
    Task<IEnumerable<DailyPortfolioReportViewModel>> GetDailyPortfolioReportAsync(/* same parameters */);
    Task<IEnumerable<PortfolioChartComparisonViewModel>> GetPortfolioChartComparisonAsync(/* same parameters */);
}
public sealed class GetPortfolioReports(IPortfolioReportQueries queries) {
    // SummaryAsync, MonthlyAsync, DailyAsync, ChartComparisonAsync: same parameters and return types as the port; each delegates to it.
    // This is the spec's exception to "one ExecuteAsync per class": pure pass-through reads share one class per feature.
}
```

- [ ] **Step 1: Retarget the golden tests first.** Change `PortfolioReportGoldenTests` to call `SqlPortfolioReportQueries` through `IPortfolioReportQueries`. Run `dotnet test --filter PortfolioReportGoldenTests`. Expected: compile failure.

- [ ] **Step 2: Move the SQL.** After the `git mv`, change only the class shell: name, namespace, constructor (`ApplicationDbContext`, `ICurrencyRepository`, `ILogger`), the interface it implements, and `GetTargetCurrencyAsync` to use `ICurrencyRepository` (fallback stays `(1, "USD", "$")`). The four SQL strings and their parameter lists are not edited. Check with `git diff -M --stat`: the file is reported as a rename with a small number of changed lines.

- [ ] **Step 3: Add `GetPortfolioReports`** and switch `PortfolioController` to it. Delete the old interface and `CurrencyService`.

- [ ] **Step 4: Verify.** Build, full tests. The eight approved JSON files are unchanged (`git status` shows none modified). `MyFinances.Logic` now contains no services.

- [ ] **Step 5: Commit.** `git add -A && git commit -m "reportes de portafolio como consultas en infraestructura"`.

**What you just learned:** not everything goes through the domain model. The reports are 700 lines of SQL that read tables and return rows for a screen; pushing them through entities would be slower and no safer. Clean Architecture's answer is a query port: `Application` says "I need this report", `Infrastructure` answers with SQL. The golden files from Task 1 are what let you move 700 lines and know nothing changed.

**Smoke for Daniel:** all four report views, in USD and in another currency.

---

### Task 13: Close out and enforce the rule

**Files:**
- Create: `ZZApp.Application/DependencyInjection.cs`, `ZZApp.Infrastructure/DependencyInjection.cs`, `ZZApp.Tests/Architecture/DependencyRuleTests.cs`
- Modify: `ZZApp.Web/Program.cs`, `ZZApp.Web/ZZApp.Web.csproj`, `ZZApp.Tests/ZZApp.Tests.csproj`, `ZZApp.sln`
- Delete: `MyFinances.Logic/` (whole project)

**Interfaces:**
- Produces:

```csharp
public static IServiceCollection AddApplication(this IServiceCollection services);                              // every use case, scoped
public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration);
    // DbContext with the same SQL Server retry options, Identity stores, repositories, providers, SystemClock, report queries
```

- [ ] **Step 1: Write failing architecture tests** (add package `NetArchTest.Rules`):
  - `Domain_depends_on_nothing_else`: types in `ZZApp.Domain` have no dependency on `ZZApp.Application`, `ZZApp.Infrastructure`, `ZZApp.Web`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`.
  - `Application_does_not_depend_on_infrastructure_or_web`: none on `ZZApp.Infrastructure`, `ZZApp.Web`, `Microsoft.EntityFrameworkCore`, `Microsoft.AspNetCore`.
  - `Controllers_do_not_touch_persistence`: types in `ZZApp.Web.Controllers` have no dependency on `ZZApp.Infrastructure.Persistence`.
  - `Domain_project_has_no_package_references`: parse `ZZApp.Domain/ZZApp.Domain.csproj`; zero `PackageReference` elements.
  - `No_project_references_the_old_logic_project`: no `.csproj` in the solution contains `MyFinances.Logic`.

- [ ] **Step 2: Run** `dotnet test --filter DependencyRuleTests`. Expected: the last test fails (`MyFinances.Logic` still referenced); fix any other failure before continuing, it is a real violation.

- [ ] **Step 3: Move registration.** Create the two extension methods and reduce `Program.cs` to `AddControllersWithViews`, `AddRazorPages`, `Configure<AppConfig>`, the `MarketHours` singleton, `AddIdentity` options, `AddApplication()`, `AddInfrastructure(builder.Configuration)` and the pipeline.

- [ ] **Step 4: Delete `MyFinances.Logic`.** Remove it from the solution and from every project reference, delete the folder. Search the repository for the text `MyFinances`; the only hits allowed are the two files under `docs/`, the migration files' history and the database name `myfinance1`.

- [ ] **Step 5: Review `AccountController`.** It may use `UserManager`, `SignInManager` and `ApplicationUser` from `ZZApp.Infrastructure.Identity`. If it reads or writes anything through `ApplicationDbContext`, stop and report; do not refactor it.

- [ ] **Step 6: Verify.** `dotnet build ZZApp.sln` with 0 warnings introduced by this plan, full `dotnet test ZZApp.sln` green, approved files unchanged, schema check empty.

- [ ] **Step 7: Commit.** `git add -A && git commit -m "se elimina la capa logic y se agregan tests de arquitectura"`.

**What you just learned:** `Program.cs` is the composition root, the one place allowed to know about everything, because something has to plug the adapters into the ports. And the architecture tests turn the dependency rule from a convention into a failing build: if someone adds `using Microsoft.EntityFrameworkCore` to a use case next year, a test says no.

**Smoke for Daniel:** full pass: register, log in, settings, assets, movements, market data, quotes, historic refresh, exchange rates, all reports.
