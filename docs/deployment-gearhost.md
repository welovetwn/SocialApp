# GearHost Deployment Notes

## 實際部署方式：AI Publish（MCP）

本站已部署至 **https://socialapp.gearhost.io**（Hobby 方案，us-east-01 節點），使用 GearHost AI Publish（MCP server `https://mcp.gearhost.com/`）。

### 已部署資源

- CloudSite：`socialapp.gearhost.io`
- SQL Server database：`socialapp`（免費 25 MB）
- 連線字串：MCP `create_database` 建立時自動連結為網站環境變數 `ConnectionStrings__SqlServer`

### 部署流程（重現用）

1. `npm.cmd run publish` 建置到 `artifacts/publish/`
2. 寫入 `artifacts/publish/appsettings.Production.json`（artifact 專用，不進 Git）：

```json
{
  "Database": { "Provider": "SqlServer", "ApplyMigrations": true },
  "Authentication": {
    "Google": { "ClientId": "...", "ClientSecret": "..." },
    "Facebook": { "ClientId": "...", "ClientSecret": "..." }
  }
}
```

3. 複製 `wwwroot/index.html` 到 zip 根目錄（publish 工具要求）
4. 建立 zip 時**修剪 `runtimes/`**：只保留 `win`、`win-x64`、`win-x86`（否則超過 25 MB 限制；修剪後約 11 MB）
5. MCP `publish_to_my_site`（`domain` + `zip_base64`）發佈
6. 每次發佈自動存為版本，可用 `list_versions` / `rollback_website` 回滾

### 秘密管理

- AI Publishing Key、OAuth 憑證、DB 連線字串：**只存本機專案外檔案**（如 `D:\Try\*.txt`），由程式讀取，不進對話、不進 Git
- `.devin/mcp_config.local.json` 為本機 MCP 設定（gitignored）

### 限制與備註

- MCP 工具**不支援設定任意環境變數**；連線字串靠 `create_database` 連結，其餘組態（如 OAuth）目前寫入 `appsettings.Production.json` artifact。`HealthCheck__DbAccessKey` 若要啟用需在 GearHost 面板手動設定
- `ASPNETCORE_ENVIRONMENT` 未設定時預設即為 Production
- 部署後 `Database:ApplyMigrations=true` 會在啟動時自動套用 EF migrations

## Live 驗證清單（部署後）

```text
/health                        200
/、/articles                   200 SPA
/api/auth/external-providers   200 列出 Google/Facebook
註冊/發文/tag/留言/按讚          201/200
/health/db 無 key               404（安全預設）
```
