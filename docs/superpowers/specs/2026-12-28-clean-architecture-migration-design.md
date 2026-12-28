# MyFinances: migration from n-tier to Clean Architecture

Date: 2026-12-28

## Intent

MyFinances is a personal portfolio tracker (ASP.NET Core MVC, EF Core, SQL Server, Identity). It is built as three tiers: `MyFinancesApp` (web) → `MyFinances.Logic` (services) → `MyFinances.Domain` (entities + DbContext).

Daniel wants to move it to Clean Architecture, and to learn the architecture by doing it. The migration is as much a teaching exercise as a refactor, so each stage introduces one concept, on one entity, and leaves the app working.

## Goals

- Dependencies point inward: `Domain` references nothing; `Application` references only `Domain`; `Infrastructure` and `Web` reference inward.
- Business rules run and are tested without a database, HTTP or ASP.NET.
- Each stage is small, ends with a green build and green tests, and can be committed on its own.
- Each stage has a short "what you just learned" note for Daniel (in the plan, not in code).

## Non-goals

- No change to the database schema, table or column names, or existing data.
- No change to what the user sees: same pages, routes, JSON shapes and messages.
- No MediatR, CQRS library, AutoMapper or other new framework.
- No rewrite of the T-SQL in the portfolio reports.
- No new features, and no fixing of unrelated bugs found on the way (list them instead).

Two deliberate exceptions, both decided by Daniel:

- Code that nothing calls is deleted, not migrated (see stages 3 and 4).
- Creating or editing a movement gains validation (see stage 6).

## Anti-goals

- N-tier in new folders: services renamed and moved but still taking `DbContext`.
- A big-bang rewrite where the app is broken between stages.
- A report or possession figure that changes value because of the migration.
- Abstractions with no second use (generic repository base classes, a `Result<T>` hierarchy, a unit-of-work layer on top of EF).

## Constraints

- .NET SDK on the machine is 11.0.101; projects in git target `net8.0` with EF Core 9.0.8 and Identity 8.0.8. Daniel decided the solution moves to `net10.0`. Stage 0 retargets the three existing projects and moves the EF Core and ASP.NET Identity packages to their 10.x versions; all new projects target `net10.0`.
- `dev` is clean at `285fdf6`. The earlier uncommitted work (Holdings view, .NET upgrade attempt) was discarded by Daniel and is not part of this migration. There is no Holdings feature.
- There are no tests today.
- Code comments, log messages and UI strings are in Spanish and stay as they are. No new code comments other than doc comments on members.
- Commits carry no AI attribution.
- Daniel runs the app himself. Verification in the plan is `dotnet build` and `dotnet test`; anything needing the running app is listed as a manual check for him.

## Approaches

How the use cases are written was the open decision.

1. **Plain use-case classes (chosen).** One small class per action, for example `AddMovement` with a single `ExecuteAsync` method, registered in DI by hand. Every piece is visible and nothing is hidden by a library. Slightly more registration code.
2. **MediatR + CQRS.** The style most templates use: commands, queries, handlers, pipeline behaviours. More concepts at once and the indirection hides the architecture from someone learning it. Can be layered on later because approach 1 already has one class per action.
3. **Keep the services, swap `DbContext` for repositories.** Least work, but the fat services remain and it teaches little.

Daniel picked approach 1.

## Target structure

```
ZZApp.Web ──────────► ZZApp.Application ──► ZZApp.Domain
      │                              ▲
      └──► ZZApp.Infrastructure ┘ (also references Domain)
```

| Project | Contains | May reference |
|---|---|---|
| `ZZApp.Domain` (today `MyFinances.Domain`) | Entities, value objects, enums, domain services, domain exceptions | nothing (no NuGet packages) |
| `ZZApp.Application` | Use-case classes, ports (interfaces for repositories, external APIs, clock, report queries), request/response DTOs | `Domain`, `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.DependencyInjection.Abstractions` |
| `ZZApp.Infrastructure` | `ApplicationDbContext`, EF configurations, migrations, repository implementations, Yahoo and ExchangeRate-API clients, Identity (`ApplicationUser`), system clock, report SQL | `Application`, `Domain`, EF Core, Identity, Yahoo package |
| `ZZApp.Web` (today `MyFinancesApp`) | Controllers, views, web view models, `Program.cs` | `Application`, `Infrastructure` (only in `Program.cs` for wiring) |
| `ZZApp.Tests` | Unit tests (Domain, Application with fakes), integration tests, architecture tests | all |

Folders inside `Application` are by feature, not by type: `Assets/`, `Currencies/`, `ExchangeRates/`, `MarketData/`, `Movements/`, `Possessions/`, `Reports/`, each holding its use cases, DTOs and ports together.

### Naming

Daniel decided the product is renamed from MyFinances to ZZApp.

- Renamed in stage 1: the solution file, the project folders and `.csproj` files, assembly names and root namespaces (`MyFinances.Domain` → `ZZApp.Domain`, `MyFinancesApp` → `ZZApp.Web`), plus `@using`/`@namespace` lines in the views. New projects are created as `ZZApp.*` from the start, including `ZZApp.Tests` in stage 0.
- `MyFinances.Logic` keeps its name and namespace until it is deleted in stage 9. The old name marks code that has not been migrated yet.
- Not renamed: the database (`myfinance1`) and its connection string, the repository folder, and any "MyFinances" text the user sees in pages (page titles, navbar brand). Those are outside "no change to the database" and "no change to what the user sees"; say so if the visible name should change too.

### Conventions

- **Use case:** `public sealed class AddMovement(IMovementRepository movements, ...)` with one public method `Task<TResponse> ExecuteAsync(TRequest request, CancellationToken ct)`. Named verb + noun. One per controller action that does real work; trivial reads may share one class per feature if they are pure pass-throughs to a query port.
- **Ports:** repository interfaces are specific (`IAssetRepository` with the methods the use cases need), not generic. They return domain entities or DTOs, never `IQueryable`.
- **Saving:** repository methods that change data save themselves, except where a use case needs several changes in one transaction; then an `IUnitOfWork` port with `SaveChangesAsync` is introduced, at the first stage that needs it and not before.
- **Errors:** domain rule violations throw a `DomainException` subtype; "not found" keeps today's convention (null or `false`) so controllers keep their messages. No `Result<T>` type.
- **DTOs:** the existing `*ViewModel` classes in `MyFinances.Logic/Models` that cross the service boundary move to `Application` as they are, keeping their names and property names, because views and JavaScript bind to them. Renaming them is out of scope.
- **Persistence mapping:** domain entities are mapped by EF directly (no separate persistence model). `[Table]`/`[Column]`/`[Key]` attributes are replaced by `IEntityTypeConfiguration<T>` classes in `Infrastructure`, producing the identical schema. After each such change, `dotnet ef migrations add Check` must generate an empty migration, which is then removed. This is the proof the schema did not move.
- **User identity:** domain entities keep `UserId` as a plain `string`. The navigation to `ApplicationUser` is removed from `Movement` and `Possession`; the foreign key is configured in `Infrastructure`. Controllers keep using `UserManager` to get the current user id and pass it to use cases.
- **Time:** an `IClock` port (`UtcNow`) replaces `DateTime.UtcNow` in market-hours logic.
- **`ToDict()` and `ToString()` on entities:** removed if unused; checked per entity in its stage.

## Stages

Each stage: write tests that pin current behaviour where the stage moves logic, make the change, build, run tests, manual smoke list for Daniel, commit.

| # | Stage | What moves | Concept |
|---|---|---|---|
| 0 | Safety net | Retarget the solution to `net10.0` and update packages; build must be green before anything else. Add `ZZApp.Tests` (xUnit). Characterization tests for the possession/worth calculation and for one portfolio report, against SQL Server LocalDB with a small fixed data set. | Why refactoring needs tests first |
| 1 | Skeleton | Create `Application` and `Infrastructure`. Move `ApplicationDbContext`, factory, migrations, `ApplicationUser` and all EF/Identity packages to `Infrastructure`. `Domain` ends with zero package references. Rename to ZZApp (see Naming): `MyFinances.sln` → `ZZApp.sln`, `MyFinances.Domain` → `ZZApp.Domain`, `MyFinancesApp` → `ZZApp.Web`, with their namespaces. Services in `Logic` still work, now referencing `Infrastructure`. | The dependency rule |
| 2 | Asset | `IAssetRepository`, `EfAssetRepository`, use cases for add/update/delete/get/page/search, `AssetController` switched over, `AssetService` deleted. EF config class for `Asset`. | Ports and adapters; use cases |
| 3 | Currency | Only what the UI reaches is migrated: get active currencies, get by id, get default. Create, update, delete and set-default have no caller and are deleted with their view models. Seed data moves to the EF configuration. | Read-only use cases; deleting instead of porting |
| 4 | CurrencyExchangeRate | Only what runs is migrated: get latest rate for a pair, set latest rate (which demotes the previous latest, keeping "one latest rate per pair"), and the update-all / update-specific flows behind an `IExchangeRateProvider` port with the ExchangeRate-API client in `Infrastructure`. Exchange-rate CRUD, conversion, import and cleanup have no caller and are deleted with their view models. | Port for an external service |
| 5 | MarketData | Repository + use cases. `IMarketPriceProvider` port wrapping the Yahoo package. `MarketHours` becomes a domain service taking `IClock`; `MarketHoursConfig` stays as options, bound in `Infrastructure`/`Web`. `MarketHours.Example.cs` deleted if unreferenced. `StockQuoteService` and `HistoricService` become use cases. | Replaceable infrastructure; testable time |
| 6 | Movement | `Operation` and `Type` become enums stored as the same ints. `Movement` gets a `SignedQuantity` and a factory and an update method that reject quantity ≤ 0 and price < 0 with a `DomainException`. This is new, intended behaviour. It applies only when a movement is created or edited; rows loaded from the database are never validated, so existing data and possession figures are unaffected. The controller shows the message through the existing `TempData["Error"]` banner, in Spanish: "La cantidad debe ser mayor que cero." and "El precio no puede ser negativo." Repository + use cases. User navigation removed. | Invariants and behaviour on entities; Identity out of the domain |
| 7 | Possession | The calculation in `PossessionService` becomes a pure domain service: given movements and market prices, return possessions with quantity, total price and worth. Unit-tested without a database, and checked against the stage 0 tests. `RebuildPossessionsForAsset` use case. `HistoricController.CompleteAllAssets` orchestration becomes the `RefreshUserPortfolio` use case. | Pure domain logic; use cases that orchestrate |
| 8 | Portfolio reports | `IPortfolioReportQueries` port in `Application`; the four T-SQL queries move unchanged into `Infrastructure`. | Read side does not need the domain model |
| 9 | Close out | `AccountController` reviewed (Identity use from the web layer is acceptable; documented). `MyFinances.Logic` deleted. DI registration moves to `AddApplication()` and `AddInfrastructure()` extension methods. Architecture tests (NetArchTest) fail the build if a forbidden reference appears. | Composition root; enforcing the rule |

Stage order follows dependencies: Asset and Currency have none; exchange rates need currencies; market data needs assets; possessions need movements and market data; reports read everything.

During stages 2 to 8 old services and new use cases coexist. A service is deleted in the stage that replaces its last caller. Where an old service still needs something already migrated (for example `PossessionService` reading assets before stage 7), it keeps using `ApplicationDbContext` until its own stage.

## Testing

- **Domain:** plain unit tests, no mocks.
- **Application:** use cases tested with hand-written in-memory fakes of the ports. No mocking library.
- **Infrastructure:** repository and report tests against SQL Server LocalDB (the reports are T-SQL, so SQLite or the EF in-memory provider would not run them). Each test class creates and drops its own database.
- **Architecture:** added in stage 9.
- Every behaviour moved in a stage has a test written before the move that would fail if the behaviour changed.

## Left to the builder

- Exact use-case names and which trivial reads are grouped.
- File and folder names inside each feature folder.
- The fixed data set for stage 0, provided it includes at least: two assets in different currencies, buys and a sale, a day with a movement and a day without, and an exchange rate.
- Whether a given `ToDict()`/`ToString()` is dead code.
- Confirming, per method, that code marked for deletion in stages 3 and 4 has no caller (controllers, views, other services) before deleting it. Anything that turns out to be called is migrated instead.

## Calls made without Daniel (to check)

- What the ZZApp rename covers and leaves alone (see Naming).
- xUnit; LocalDB for integration tests; NetArchTest for architecture tests; no mocking library.
- EF maps domain entities directly rather than through a separate persistence model.
- Existing `*ViewModel` DTO names are kept.
- Controllers keep using `UserManager` directly.
- The two Spanish validation messages in stage 6.
- The `net10.0` retarget happens in stage 0, before the tests are written.
