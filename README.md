# SocialApp

SocialApp 是一個 Threads 風格社群內容平台，MVP 優先支援文章與外部嵌入 Vlog。

## 技術棧

- Frontend：Vue 3、Vite、TypeScript、Vue Router、Pinia
- Backend：ASP.NET Core 10、ASP.NET Core Identity、分層架構
- Database：EF Core multi-provider；本地 SQLite、GearHost 正式環境 MSSQL；保留 PostgreSQL 相容性
- Deployment：GearHost Octane（後續階段設定）

## 專案結構

```text
src/client/                          Vue 3 + Vite frontend
src/server/SocialApp.Api/            ASP.NET Core Web API host
src/server/SocialApp.Application/    application services / DTO / validation
src/server/SocialApp.Domain/         domain entities and rules
src/server/SocialApp.Infrastructure/ EF Core / Identity / integrations
tests/                               backend automated tests
docs/                                architecture and deployment documentation
deploy/gearhost/                     GearHost deployment assets and checklists
scripts/dev.mjs                      同時啟動前後端的 development script
```

## 快速啟動

在專案根目錄執行：

```powershell
npm.cmd run dev
```

啟動後請開啟：

```text
http://127.0.0.1:5173/
```

此模式會同時啟動：

- Vite frontend：`http://127.0.0.1:5173/`
- ASP.NET Core backend：`http://localhost:5188/`

Vite 會把 `/api` 與 `/health` proxy 到 backend。

## 只啟動後端

如果前端已經執行過 production build，`src/client/dist` 會存在，此時只執行後端也可以看到 UI：

```powershell
dotnet run --project src/server/SocialApp.Api --urls http://localhost:5188
```

然後開啟：

```text
http://localhost:5188/
```

健康檢查：

```text
http://localhost:5188/health
```

> 注意：`dotnet run` 託管的是 `src/client/dist` 的 build 結果。前端原始碼修改後，若要反映在 `5188`，需要重新執行前端 build；開發時建議使用 `npm.cmd run dev` 並開啟 `5173`。

## 分別啟動

### 後端

```powershell
dotnet restore
dotnet build SocialApp.sln
dotnet test SocialApp.sln
dotnet run --project src/server/SocialApp.Api --urls http://localhost:5188
```

### 前端

```powershell
cd src/client
npm.cmd install
npm.cmd run dev
```

如需調整 proxy target，請複製 `src/client/.env.example` 為 `src/client/.env.local` 後修改。

## 驗證指令

根目錄：

```powershell
npm.cmd run test
npm.cmd run build
```

或分別執行：

```powershell
dotnet test SocialApp.sln
cd src/client
npm.cmd run lint
npm.cmd run test
npm.cmd run build
```

## 目前已實作功能

### 身分驗證與個人資料

- Email/密碼註冊、登入、登出
- ASP.NET Core Identity + HttpOnly Secure Cookie
- 註冊時自動建立 Profile
- 查詢目前登入使用者
- 查詢公開 Profile
- 更新 handle、顯示名稱、bio、avatar URL
- Google external login 基礎流程；需在設定中提供 client id/secret 後才會啟用
- 登入 rate limiting 與鎖定
- mutating API 需要 `X-Requested-With: XMLHttpRequest` anti-CSRF header

### 文章與 Vlog

- 建立、編輯、封存 Note/Article/Vlog
- Draft/Published/Archived 狀態
- Markdown 內容與即時預覽
- YouTube/Vimeo 白名單嵌入
- 標籤建立、關聯與篩選
- 最新動態、文章列表、Vlog 列表與詳細頁

### 社群互動

- 最新動態與 following feed cursor pagination
- 按讚/取消按讚與计數
- 留言與一層回覆
- 追蹤/取消追蹤作者
- 個人頁作者內容列表

### 前端流程

- 註冊、登入、登出
- 個人資料設定頁
- 公開 Profile 頁
- 依登入狀態切換導覽列
- 受保護頁面 route guard 與登入後 redirect

## 文件

- `docs/architecture.md`：整體架構與開發 runtime
- `docs/database.md`：資料庫 provider、migration 與設定
- `docs/api.md`：目前 API 與安全規則
- `docs/deployment-gearhost.md`：GearHost 部署注意事項

## 目前進度

- Phase 0：專案骨架與開發基礎已完成。
- Phase 1：資料庫與身分驗證已完成。
- Phase 2：文章／Vlog 內容功能已完成。
- Phase 3：社群互動已完成。
- Phase 4：部署與正式化進行中。
