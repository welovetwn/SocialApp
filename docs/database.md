# Database

## Provider 策略

Phase 1 已完成 EF Core provider selection：

- 本地開發：SQLite
- GearHost production：MSSQL
- PostgreSQL：保留相容性，但不作為 GearHost 初始正式資料庫

設定方式：

```text
Database:Provider = Sqlite | SqlServer | PostgreSql
Database:ApplyMigrations = true | false
ConnectionStrings:Sqlite = ...
ConnectionStrings:SqlServer = ...
ConnectionStrings:PostgreSql = ...
```

目前 `appsettings.json` 預設：

```json
"Database": {
  "Provider": "Sqlite",
  "ApplyMigrations": true
},
"ConnectionStrings": {
  "Sqlite": "Data Source=socialapp-dev-v2.db",
  "SqlServer": "",
  "PostgreSql": ""
}
```

開發環境啟動時會自動套用 SQLite migrations。正式環境是否自動套用 migrations 需在部署階段依 GearHost 權限與發佈流程決定。

## DbContext 與 migration 結構

因 EF Core tools 對獨立 migration assemblies 的限制，本專案採用 EF Core 官方支援的另一種 multi-provider 模式：每個 provider 一個 DbContext subclass，並各有獨立 migration set。

DbContext 相關檔案：

```text
src/server/SocialApp.Infrastructure/Persistence/ApplicationDbContext.cs
src/server/SocialApp.Infrastructure/Persistence/ProviderDbContexts.cs
src/server/SocialApp.Infrastructure/Persistence/DesignTimeDbContextFactories.cs
```

Migration 目錄：

```text
src/server/SocialApp.Infrastructure/Migrations/Sqlite
src/server/SocialApp.Infrastructure/Migrations/SqlServer
src/server/SocialApp.Infrastructure/Migrations/PostgreSql
```

目前已建立三套 `InitialCreate` migrations。

## Migration 指令

日後 schema 變更時，三個 provider 都需要產生對應 migration。指令格式如下：

```powershell
dotnet ef migrations add <MigrationName> `
  --project src/server/SocialApp.Infrastructure `
  --startup-project src/server/SocialApp.Api `
  --context SqliteApplicationDbContext `
  --output-dir Migrations/Sqlite

dotnet ef migrations add <MigrationName> `
  --project src/server/SocialApp.Infrastructure `
  --startup-project src/server/SocialApp.Api `
  --context SqlServerApplicationDbContext `
  --output-dir Migrations/SqlServer

dotnet ef migrations add <MigrationName> `
  --project src/server/SocialApp.Infrastructure `
  --startup-project src/server/SocialApp.Api `
  --context PostgreSqlApplicationDbContext `
  --output-dir Migrations/PostgreSql
```

在 Git Bash 中請將 PowerShell 反引號換成單行指令或 `\` 接續。

## 目前已建模資料表

除了 ASP.NET Core Identity 內建資料表外，目前 domain model 包含：

- `Profiles`
- `Posts`
- `Tags`
- `PostTags`
- `Comments`
- `PostLikes`
- `Follows`

主要規則：

- `Profile.Handle` 唯一，長度上限 32。
- `Post.AuthorId + Slug` 唯一。
- `Post.Status + PublishedAt` 有索引，供 feed 查詢使用。
- `Tag.Slug` 唯一。
- `PostTag`、`PostLike`、`Follow` 使用 composite key。
- Comment 支援 parent/replies；刪除行為避免多路徑 cascade 問題。
- 時間統一使用 `DateTimeOffset` 並以 UTC 儲存。

## 注意事項

- 不把 SQLite 開發資料庫或測試資料提交到 Git。
- 不把正式環境 connection string、OAuth secret 或任何密碼寫入 Git。
- 查詢應優先使用 LINQ，避免 provider-specific SQL。
- 若未來需要 case-insensitive 搜尋或全文搜尋，需分別確認 SQLite、SQL Server、PostgreSQL 行為。

## SQLite DateTimeOffset conversion

因 SQLite 不支援直接對 `DateTimeOffset` 做 SQL ORDER BY，`SqliteApplicationDbContext` 使用 UTC ticks (`long`) conversion。這是 SQLite provider 專用行為；SQL Server/PostgreSQL 不改變原生 `DateTimeOffset` 型別。既有 `socialapp-dev.db` 未被刪除或重建，目前開發環境改用 `socialapp-dev-v2.db`。
