# MyApp02

A .NET 8 Web API solution organised in Clean Architecture layers.

## Projects

| Project | Path | Description |
|---|---|---|
| `MyApp.Api` | `src/MyApp.Api` | ASP.NET Core Web API entry point (Swagger / Serilog / Seq). |
| `MyApp.Application` | `src/MyApp.Application` | Application services, use cases, DTOs. |
| `MyApp.Domain` | `src/MyApp.Domain` | Domain entities and business rules. |
| `MyApp.Infrastructure` | `src/MyApp.Infrastructure` | External concerns: persistence, integrations. |
| `MyApp.Api.Tests` | `tests/MyApp.Api.Tests` | API tests. |

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Build

```bash
dotnet restore
dotnet build
```

## Run the API

```bash
dotnet run --project src/MyApp.Api
```

Swagger UI is available at `https://localhost:<port>/swagger` when running in Development.

## Test

```bash
dotnet test
```

## Solution layout

```
.
├── MyApp02.sln
├── src/
│   ├── MyApp.Api/
│   ├── MyApp.Application/
│   ├── MyApp.Domain/
│   └── MyApp.Infrastructure/
└── tests/
    └── MyApp.Api.Tests/
```
