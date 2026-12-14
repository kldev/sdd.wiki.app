---
title: C# conventions
summary: How the team writes C# - layout, naming, nullability, async, errors and tests.
tags: [dotnet, csharp, conventions]
---

These rules keep our services readable for whoever opens them next. The formatter and analyzers enforce most of them;
the rest is review.

## Tooling does the formatting

- **CSharpier** formats every file (`dotnet csharpier format .`); CI runs `dotnet csharpier check .`. Do not argue about braces or line breaks in review.
- **Analyzers** run in the build: `<AnalysisLevel>latest-recommended</AnalysisLevel>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in `Directory.Build.props`. A warning is a failed build.
- **Nullable reference types** are on in every project (`<Nullable>enable</Nullable>`). Do not silence them with `!` - check, or change the type.

## Layout

- **Vertical slices.** One file per operation: `Features/Orders/PlaceOrder.cs` holds the request, its validation, the handler and the endpoint mapping. Shared code goes to `Common/` only when a second slice needs it.
- **File-scoped namespaces**, one public type per file (small records that belong to it may stay).
- **Central package versions** in `Directory.Packages.props` - see [.NET 10 and 11](dotnet-10-and-11.md).

## Naming

| What | Style | Example |
|---|---|---|
| Types, methods, properties | PascalCase | `OrderTotal`, `PlaceAsync` |
| Locals, parameters | camelCase | `orderId` |
| Private fields | `_camelCase` | `_clock` |
| Async methods | end with `Async` | `LoadAsync` |
| Interfaces | `I` prefix | `IPaymentGateway` |

Names say what a thing is in the business, not how it is built: `UnpaidInvoices`, not `InvoiceListHelper`.

## Types

- **Records** for messages, requests and results; **sealed classes** for entities with behaviour.
- `sealed` by default. Inheritance is a decision, not a default.
- Prefer `IReadOnlyList<T>` in signatures; return empty collections, never `null`.
- `DateTimeOffset` and an injected `TimeProvider` instead of `DateTime.Now` - tests set the clock.

## Async

- Async all the way: no `.Result`, no `.Wait()`.
- Pass the `CancellationToken` down to every call that accepts one.
- `ConfigureAwait(false)` is not needed in ASP.NET Core code; use it in libraries.

## Errors

- **Expected outcomes are results, not exceptions.** "Order not found" or "already paid" return a result that the endpoint maps to `404` or `409` as `application/problem+json`.
- **Exceptions are for bugs and broken infrastructure.** Let them reach the global handler, which logs them once.
- Never catch `Exception` just to log and rethrow.

## Logging

- Structured logging with source-generated `[LoggerMessage]` methods: placeholders, not string interpolation.
- No personal data or secrets in logs - log the id, not the e-mail.

## Tests

- **xUnit v3**, one test class per slice, names as sentences: `Paid_order_cannot_be_cancelled`.
- Domain rules are tested without a database. Handlers and endpoints run against a real PostgreSQL in a container (Testcontainers), never against an in-memory fake.
- A bug fix starts with a failing test.
