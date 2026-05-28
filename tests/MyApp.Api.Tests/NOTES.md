# MyApp.Api 整合測試筆記

本專案用 **Testcontainers** 啟動真實的 PostgreSQL 容器，搭配 `WebApplicationFactory`
在記憶體中啟動 API，對 `/api/todos` 做端到端的 CRUD 驗證。

## 架構概觀

```
TodoEndpointsTests (IClassFixture<TodoApiFactory>)
        │  factory.CreateClient() → HttpClient
        ▼
TodoApiFactory : WebApplicationFactory<Program>
        │  覆寫 ConnectionStrings:Default
        ▼
記憶體中的 API (Program.cs) ──→ PostgreSqlContainer (postgres:16，跑完即丟)
```

一句話：**一次性的真實 Postgres + 一個指向它的 in-memory API**，讓測試在隔離、可重現的環境裡跑真正的 CRUD。

## `TodoApiFactory` 逐段解說

### 類別宣告

```csharp
public class TodoApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
```

- **`WebApplicationFactory<Program>`**（`Microsoft.AspNetCore.Mvc.Testing`）：在記憶體中啟動整個
  API，不用真的開 Kestrel 監聽埠口。`<Program>` 指向 `Program.cs`，所以那裡需要有
  `public partial class Program { }` 才能被測試專案參考。`CreateClient()` 會回傳直連 in-memory 伺服器的 `HttpClient`。
- **`IAsyncLifetime`**（xUnit）：提供非同步的建立/銷毀生命週期（`InitializeAsync` / `DisposeAsync`）。
  因為「啟動容器」「跑 migration」都是 async，需要這個介面而不是建構子。

### Postgres 容器欄位

```csharp
private readonly PostgreSqlContainer _db =
    new PostgreSqlBuilder("postgres:16").Build();
```

宣告一個 `postgres:16` 容器，**此時只是建立物件，容器尚未啟動**（啟動在 `InitializeAsync`）。
建構子帶 image 字串是 Testcontainers 4.x 的新寫法（取代已過時的 `.WithImage(...)`）。

### 覆寫連線字串（最關鍵）

```csharp
protected override void ConfigureWebHost(IWebHostBuilder builder) =>
    builder.ConfigureAppConfiguration((_, config) =>
        config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _db.GetConnectionString()
        }));
```

`Program.cs` 用 `builder.Configuration.GetConnectionString("Default")` 決定連哪個資料庫。
這裡注入一個 in-memory 設定來源，把它蓋成**測試容器**的連線字串。

- **覆寫順序**：`WebApplicationFactory` 會在預設設定來源（含環境變數）**之後**才套用這個 callback，後者勝出。
  所以即使 devcontainer 已設了環境變數 `ConnectionStrings__Default`（指向開發用的 `db`），測試時仍導向獨立容器，互不干擾。
- **執行時機**：`_db.GetConnectionString()` 只有容器啟動後才有效。這個 lambda 是**延遲執行**的 —
  在 host 第一次建立時（第一次存取 `Services` 或 `CreateClient()`）才跑，而那時 `StartAsync()` 已先執行過，能拿到正確連線字串。

### 測試前置：啟動容器 + 套用 migration

```csharp
public async Task InitializeAsync()
{
    await _db.StartAsync();                                   // 真正啟動 postgres 容器
    using var scope = Services.CreateScope();                // 觸發 host 建立、解析 DI
    var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await ctx.Database.MigrateAsync();                       // 對空白容器套用 InitialCreate
}
```

xUnit 在跑此 fixture 的測試**之前**呼叫一次：

1. `StartAsync()` 拉起容器（首次若本機無 image 會先 pull）。
2. `Services.CreateScope()` 第一次存取 `Services` → 觸發上面的設定覆寫 → host 用容器連線字串建好。
3. 從 DI 取出 `AppDbContext`，`MigrateAsync()` 套用 `InitialCreate` migration，建出 `Todos` 表。

用 `MigrateAsync()` 而非 `EnsureCreated()`，是為了連 migration 的正確性一起驗證，最貼近正式環境。

### 測試後清理

```csharp
async Task IAsyncLifetime.DisposeAsync() => await _db.DisposeAsync();
```

測試跑完銷毀容器（顯式實作介面，避免與 `WebApplicationFactory` 自身的 `DisposeAsync` 簽章衝突），不留殘留狀態。

### 如何被使用

測試類別以 `IClassFixture<TodoApiFactory>` 取得同一個 instance（整個 `TodoEndpointsTests`
共用一個容器、一次 migration），再用 `factory.CreateClient()` 對 `/api/todos` 發 HTTP 請求做端到端驗證。

## 如何用 CLI 執行

### 前置條件

整合測試需要能連到 Docker daemon。本 devcontainer 已配置好
（docker-outside-of-docker、掛載 socket、`TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal`），先確認：

```bash
docker ps          # 能列出容器代表 daemon 可連
```

> 測試**不需要**先啟動 devcontainer 裡的 `db` 服務 — Testcontainers 會起一個獨立、跑完即丟的容器。
> 第一次執行若本機沒有 `postgres:16` image 會自動 pull。

### 指令

```bash
# 只跑整合測試專案（最常用）
dotnet test tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj

# 跑整個方案的所有測試
dotnet test

# 只跑某個測試類別
dotnet test tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj \
  --filter "FullyQualifiedName~TodoEndpointsTests"

# 只跑單一測試方法
dotnet test tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj \
  --filter "FullyQualifiedName~TodoEndpointsTests.Delete_removes_todo_and_returns_204_then_404"

# 印出每個測試的明細
dotnet test tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj \
  --logger "console;verbosity=detailed"

# 跳過重建（已 build 過、想省時間）
dotnet test tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj --no-build
```

## 注意事項

- **`MSB3277` 警告**（EF Core 8.0.11 vs 8.0.27）是既有的版本不一致，良性，不影響測試。
- **`Failed to determine the https port for redirect` 警告**來自 `UseHttpsRedirection`，
  在測試伺服器下屬正常，請求仍以 http 成功。
