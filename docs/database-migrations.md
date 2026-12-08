# 資料庫 Migration 策略

## Provider 與 migration 結構

本專案以 EF Core 支援三套資料庫 provider，各自有獨立的 DbContext 與 migration 目錄：

| Provider | DbContext | Migration 目錄 |
|---|---|---|
| SQLite（開發/測試預設） | `SqliteApplicationDbContext` | `src/server/SocialApp.Infrastructure/Migrations/Sqlite/` |
| SQL Server（GearHost/production） | `SqlServerApplicationDbContext` | `src/server/SocialApp.Infrastructure/Migrations/SqlServer/` |
| PostgreSQL | `PostgreSqlApplicationDbContext` | `src/server/SocialApp.Infrastructure/Migrations/PostgreSql/` |

注意：SQLite 不支援 `DateTimeOffset` 的 SQL ORDER BY，因此 `SqliteApplicationDbContext` 透過 `UtcDateTimeOffsetConverter` 把 `DateTimeOffset` 存為 UTC ticks（`INTEGER`）。**改動 entity 或 index 時必須三套各產生一個 migration。**

## 新增 migration

`dotnet ef` 透過 design-time factories（`DesignTimeDbContextFactories.cs`）建立各 provider context：

```bash
# SQLite
dotnet ef migrations add <Name> --project src/server/SocialApp.Infrastructure \
  --context SqliteApplicationDbContext --output-dir Migrations/Sqlite

# SQL Server
dotnet ef migrations add <Name> --project src/server/SocialApp.Infrastructure \
  --context SqlServerApplicationDbContext --output-dir Migrations/SqlServer

# PostgreSQL（需 SOCIALAPP_DESIGNTIME_POSTGRESQL 或本機預設連線字串）
dotnet ef migrations add <Name> --project src/server/SocialApp.Infrastructure \
  --context PostgreSqlApplicationDbContext --output-dir Migrations/PostgreSql
```

產生後檢查三份 migration 的 `Up()`/`Down()` 語意一致（provider 型別映射差異除外）。

## 套用方式

### 開發 / 測試

`Database:ApplyMigrations=true`（`appsettings.json` 預設開啟）：app 啟動時自動 `Migrate()`，integration tests 亦依賴此行為。

### Production（GearHost / SQL Server）

兩種模式，目前範本使用自動套用：

- **自動套用（現行）**：環境變數 `Database__ApplyMigrations=true`，部署後首次啟動自動 migrate。適合單一 CloudSite 的第一版；缺點是無 staging 預檢、多 instance 併發啟動可能競爭。
- **手動套用（較嚴謹）**：設 `Database__ApplyMigrations=false`，部署前在本機產生 SQL script 並手動執行：

```bash
dotnet ef migrations script --project src/server/SocialApp.Infrastructure \
  --context SqlServerApplicationDbContext --output %TEMP%/socialapp-sqlserver-migration.sql
```

再透過 GearHost MSSQL 的管理工具或 `sqlcmd` 執行。可搭配 `--idempotent` 產生可重複執行的 script。

## 上線前檢查清單

1. 三套 provider migration 皆已產生且 build 通過。
2. Production 套用前先對正式資料庫備份，並準備 `Down()` 對應的回退 script。
3. 部署後以 `GET /health/db`（需 `X-Health-Key`）確認 DB 連線正常。
4. 未來若改為多 instance 部署，改用手動套用並保留 `ApplyMigrations=false`。
