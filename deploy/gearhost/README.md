# GearHost 部署操作範本

此目錄只包含範本與檢查清單，不包含任何真实密碼、連線字串或 publish profile。

## 已確認平台能力

- GearHost/Octane 支援 .NET 10。
- GearHost 支援 MSSQL 2025。
- GearHost 支援 Git Deploy、publish profile/Web Deploy 與 FTP。
- GearHost 沒有原生 PostgreSQL；本平台 production 使用 MSSQL。

## 目前建議部署方式

因為此專案是前端 npm build + 後端 `dotnet publish` 的 monorepo，在尚未驗證 GearHost Git build 是否會正確執行 npm 前，建議第一次部署採用：

1. 本機執行 `npm.cmd run publish`。
2. 使用 GearHost publish profile/Web Deploy 或 FTP 上傳 `artifacts/publish/` 內容。
3. 在 GearHost 設定 production 環境變數/連線字串。
4. 執行部署後 smoke test。

之後若確認 GearHost Git build 能正確執行 Node/npm 與 `dotnet publish`，再切換到 Git Deploy。

## GearHost 設定步驟

1. 建立或選擇 CloudSite。
2. Runtime 選擇 .NET 10。
3. 建立 MSSQL database。
4. 在 CloudSite 設定以下值（參考 `environment-variables.template.txt`）：
   - `ASPNETCORE_ENVIRONMENT=Production`
   - `Database__Provider=SqlServer`
   - `Database__ApplyMigrations=true`
   - `ConnectionStrings__SqlServer=<GearHost MSSQL connection string>`
5. 若啟用 Google 登入，另外設定：
   - `Authentication__Google__ClientId`
   - `Authentication__Google__ClientSecret`
6. 上傳 `artifacts/publish/` 的內容到網站根目錄。
7. 確認網站根目錄至少有：
   - `SocialApp.Api.dll`
   - `web.config`
   - `wwwroot/index.html`
   - `wwwroot/assets/*`

## 本機發佈與驗證

```powershell
npm.cmd run publish
npm.cmd run smoke:production
```

`npm.cmd run publish` 會：

1. 建置前端 `src/client/dist`。
2. 執行 `dotnet publish -c Release`。
3. 將前端靜態檔複製到 `artifacts/publish/wwwroot`。
4. 驗證 publish output 包含 `SocialApp.Api.dll` 與 `wwwroot/index.html`。

`npm.cmd run smoke:production` 會以 Production 模式啟動本機 publish output，檢查：

- `/` 回 200
- `/articles` SPA fallback 回 200
- `/health` 回 200
- 缺少 anti-CSRF header 的 mutating API 回 403
- 主要 security headers 存在

## 部署後 smoke test checklist

部署後依序檢查：

1. `https://<cloudsite-domain>/health` 回 200。
2. `https://<cloudsite-domain>/` 能看到 SocialApp 首頁。
3. `https://<cloudsite-domain>/articles` 直接重新整理不會 404。
4. 註冊新帳號成功。
5. 登出後重新登入成功。
6. 建立一篇 draft，確認公開列表看不到。
7. 發佈文章，確認首頁與文章列表看得到。
8. 建立 YouTube 或 Vimeo vlog，確認 iframe 正確顯示。
9. 留言、回覆、按讚、追蹤與 following feed 正常。
10. 檢查 response headers 包含：
    - `X-Content-Type-Options: nosniff`
    - `X-Frame-Options: SAMEORIGIN`
    - `Referrer-Policy`
    - `Content-Security-Policy`
    - `Strict-Transport-Security`（HTTPS 正式環境）

## Git Deploy 注意事項

Git Deploy remote 格式依 GearHost 文件為：

```text
https://<cloudsitename>.scm.gear.host/<cloudsitename>.git
```

username 通常是：

```text
$<cloudsitename>
```

但第一次部署前必須確認 GearHost 的 build 流程是否會：

1. 安裝 npm dependencies。
2. 執行前端 production build。
3. 執行 `dotnet publish` 並保留 `wwwroot` 複製結果。

若其中一步不成立，請改用 publish profile/Web Deploy 或 FTP 上傳本機 `artifacts/publish/`。

## 安全規則

- 不要提交真实 `ConnectionStrings__SqlServer`。
- 不要提交 GearHost publishing password。
- 不要提交 `.publishsettings` 或 publish profile 內的密碼。
- Google client secret 只能放在 GearHost 環境設定或本機 user secrets。
