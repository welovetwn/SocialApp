# GearHost Deployment Notes

目前尚未部署。

已確認平台方向：

- GearHost/Octane 支援 .NET 10。
- GearHost database 文件目前以 SQL Server/MySQL 為主，未見原生 PostgreSQL。
- 初期 production database 以 MSSQL 為主。
- 優先評估 Git Deploy；備援為 publish profile 或 FTP。

## 預計 production 設定

部署時需要設定（不得寫入 Git）：

```text
ASPNETCORE_ENVIRONMENT=Production
Database__Provider=SqlServer
ConnectionStrings__SqlServer=<GearHost MSSQL connection string>
Authentication__Google__ClientId=<如有啟用 Google 登入才設定>
Authentication__Google__ClientSecret=<如有啟用 Google 登入才設定>
```

`Database:ApplyMigrations` 是否在 production 自動開啟，會在 Phase 4 依 GearHost 權限與實際部署流程決定。

實際部署流程會在 Phase 4 驗證後更新。
