# EF Core Migrations 教學指南

本文件說明如何在此專案中使用 EF Core CLI 工具建立與管理資料庫 Migration。

---

## 專案結構概覽

```ascii
MyApp02.sln
├── src/
│   ├── MyApp.Api/                        ← 入口專案（Program.cs、DI 設定）
│   ├── MyApp.Application/                ← 應用層
│   ├── MyApp.Domain/                     ← Domain Entity（Todo）
│   └── MyApp.Infrastructure/
│       ├── Persistence/
│       │   └── AppDbContext.cs           ← EF Core DbContext
│       └── Migrations/                   ← Migration 檔案存放處
│           ├── 20260528082936_InitialCreate.cs
│           ├── 20260528082936_InitialCreate.Designer.cs
│           └── AppDbContextModelSnapshot.cs
└── tests/
    └── MyApp.Api.Tests/                  ← 整合測試（使用 Testcontainers）
```

**資料庫**：PostgreSQL（透過 `Npgsql.EntityFrameworkCore.PostgreSQL` v8.0.11）

---

## 前置需求

### 1. 安裝 EF Core CLI 工具

```bash
dotnet tool install --global dotnet-ef
```

已安裝過的話可以更新至最新版：

```bash
dotnet tool update --global dotnet-ef
```

確認安裝成功：

```bash
dotnet ef --version
```

> **說明**：`Microsoft.EntityFrameworkCore.Design` 套件已包含在 `MyApp.Api` 專案中，提供 EF Core CLI 在設計時期（design-time）所需的功能，不需要另外安裝。

### 2. 準備 PostgreSQL 連線字串

此專案透過環境變數提供連線字串（見 `src/MyApp.Api/Program.cs`）：

```bash
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=myapp;Username=postgres;Password=postgres"
```

---

## Migration 檔案說明

每一個 Migration 由三個檔案組成：

| 檔案                              | 說明                                                                  |
| --------------------------------- | --------------------------------------------------------------------- |
| `YYYYMMDDhhmmss_名稱.cs`          | Migration 主體，包含 `Up()`（套用）與 `Down()`（還原）邏輯            |
| `YYYYMMDDhhmmss_名稱.Designer.cs` | EF Core 自動產生的 metadata，供內部使用                               |
| `AppDbContextModelSnapshot.cs`    | 目前 model 的完整快照，EF Core 在下次 `migrations add` 時用來比對差異 |

命名規則範例：`20260528082936_InitialCreate.cs`

- `20260528082936` → 產生時間（2026-05-28 08:29:36）
- `InitialCreate` → 自訂的 Migration 名稱

---

## 建立 Migration

### 第一次建立（InitialCreate）

當 `AppDbContext` 定義完成且尚無任何 Migration 時執行：

```bash
dotnet ef migrations add InitialCreate \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api \
  --output-dir Migrations
```

### 後續新增 Migration

每次修改 `AppDbContext` 或 Domain Entity 後，執行：

```bash
dotnet ef migrations add <Migration名稱> \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

**命名建議**：使用能描述異動內容的名稱，例如：

```bash
dotnet ef migrations add AddDescriptionToTodo \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

### 參數說明

| 參數                | 說明                                                                      |
| ------------------- | ------------------------------------------------------------------------- |
| `--project`         | 含有 `AppDbContext` 的專案路徑（`MyApp.Infrastructure`）                  |
| `--startup-project` | 入口專案路徑（`MyApp.Api`），EF Core 需要它來建立 DI 容器與取得 DbContext |
| `--output-dir`      | Migration 檔案的輸出資料夾（預設為 `Migrations`）                         |

---

## 套用 Migration 到資料庫

### 方法一：CLI 指令（開發環境）

```bash
dotnet ef database update \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

套用至特定版本：

```bash
dotnet ef database update InitialCreate \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

### 方法二：程式碼自動套用

在應用程式啟動或測試初始化時呼叫：

```csharp
using var scope = app.Services.CreateScope();
var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
await ctx.Database.MigrateAsync();
```

此專案的整合測試（`tests/MyApp.Api.Tests/TodoApiFactory.cs`）即採用此方式：Testcontainers 啟動 PostgreSQL 容器後，自動套用所有待套用的 Migrations。

---

## 還原 Migration

還原到上一個版本：

```bash
dotnet ef database update <上一個Migration名稱> \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

還原到初始狀態（清空所有 Migration）：

```bash
dotnet ef database update 0 \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

---

## 刪除最後一個 Migration

若 Migration 尚未套用到資料庫，可以直接移除：

```bash
dotnet ef migrations remove \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

> **注意**：若 Migration 已套用到資料庫，必須先執行 `database update` 還原後才能刪除。

---

## 常用查詢指令

列出所有 Migrations 及其套用狀態：

```bash
dotnet ef migrations list \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api
```

輸出範例：

```bash
20260528082936_InitialCreate (Applied)
```

產生 SQL 腳本（不直接執行，僅輸出 SQL）：

```bash
dotnet ef migrations script \
  --project src/MyApp.Infrastructure \
  --startup-project src/MyApp.Api \
  --output migration.sql
```

---

## 典型工作流程

```ascii
1. 修改 Domain Entity 或 AppDbContext
        ↓
2. dotnet ef migrations add <名稱> ...
        ↓
3. 確認產生的 Migration 檔案內容正確
        ↓
4. dotnet ef database update ...   （或透過 MigrateAsync() 自動套用）
        ↓
5. 執行測試驗證
```

---

## 相關檔案

| 檔案                                                   | 說明                                                         |
| ------------------------------------------------------ | ------------------------------------------------------------ |
| `src/MyApp.Infrastructure/Persistence/AppDbContext.cs` | EF Core DbContext，定義 DbSet 與 Model 設定                  |
| `src/MyApp.Infrastructure/Migrations/`                 | 所有 Migration 檔案                                          |
| `src/MyApp.Api/Program.cs`                             | 連線字串設定（從環境變數 `ConnectionStrings__Default` 讀取） |
| `tests/MyApp.Api.Tests/TodoApiFactory.cs`              | 整合測試工廠，使用 Testcontainers + `MigrateAsync()`         |
