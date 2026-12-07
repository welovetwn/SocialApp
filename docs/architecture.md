# Architecture

## 目前狀態

Phase 0 已建立 monorepo 骨架、前後端啟動方式、health check、測試與 lint/build 驗證。

Phase 1 已完成 EF Core、多資料庫 provider、ASP.NET Core Identity、Auth/Profile API，以及前端註冊、登入、登出、個人資料設定與 route guard。

Phase 2 已完成文章／Vlog 內容功能，包括 Post CRUD、Draft/Published/Archived、slug、tags、Markdown 編輯與預覽、YouTube/Vimeo 白名單嵌入、列表與詳細頁。

Phase 3 已完成社群互動，包括留言與一層回覆、按讚、追蹤、latest/following feed cursor pagination，以及個人頁作者內容列表。

## 分層

- `SocialApp.Domain`：domain entities 與規則，不依賴 ASP.NET Core/EF Core。
- `SocialApp.Application`：use cases、DTO、validation 與 application interfaces。
- `SocialApp.Infrastructure`：EF Core、ASP.NET Core Identity、資料庫 provider selection 與外部服務實作。
- `SocialApp.Api`：HTTP API、authentication/authorization、static files、OpenAPI、health checks。

## Development runtime

根目錄 `npm.cmd run dev` 會透過 `scripts/dev.mjs` 同時啟動：

- Vite：`http://127.0.0.1:5173/`
- API：`http://localhost:5188/`

Vite proxy：

- `/api` → `http://localhost:5188`
- `/health` → `http://localhost:5188`

## Static hosting

若 `src/client/dist/index.html` 存在，API 會把 `src/client/dist` 當作 WebRoot，直接託管 Vue build 結果，並以 SPA fallback 支援 client-side routes。

因此以下兩種方式都可以看到 UI：

1. Development/hot reload：`npm.cmd run dev` → `http://127.0.0.1:5173/`
2. Backend-hosted build：`dotnet run --project src/server/SocialApp.Api --urls http://localhost:5188` → `http://localhost:5188/`

第二種方式使用 build 後的靜態檔；前端原始碼修改後需要重新 build。

## Authentication architecture

- 使用 ASP.NET Core Identity + cookie authentication。
- Auth cookie 名稱：`SocialApp.Auth`。
- Cookie 為 HttpOnly；正式環境使用 Secure cookie。
- SameSite 目前為 `Lax`。
- 前端與 API 正式部署採同網域，因此前端使用 `credentials: 'same-origin'`。
- Mutating API（POST/PUT/PATCH/DELETE）要求 `X-Requested-With: XMLHttpRequest` header；缺少時回傳 403。
- 註冊與登入 endpoint 使用 rate limiting policy `auth`。
- 登入使用 Identity lockout 防護。

## External login

已實作 external login callback/linking 基礎流程，並加入 Google provider 設定位置：

```json
"Authentication": {
  "Google": {
    "ClientId": "",
    "ClientSecret": ""
  }
}
```

若未設定 client id/secret，後端不註冊 Google provider，前端也不會顯示 Google 登入按鈕。Secret 不得寫入 Git；正式環境應使用平台環境變數或 secret 設定。

## Frontend architecture

- Vue Router 負責頁面路由。
- Pinia `auth` store 負責登入狀態與目前使用者。
- 前端 app mount 前會先呼叫 `/api/auth/me` 初始化登入狀態，避免重新整理後 header 狀態閃爍。
- `src/lib/api.ts` 統一處理 JSON、cookie credentials、anti-CSRF header 與 API error。
- 受保護頁面使用 route guard：
  - `/posts/new`
  - `/settings/profile`
- 未登入進入受保護頁面會導向 `/login?redirect=<原始路徑>`，登入成功後返回原始頁面。
- 已登入進入 `/login` 或 `/register` 會導回首页。

## Frontend dependency note

目前刻意不加入 `@vue/test-utils`，因為其近期版本的 transitive dependencies 在 npm audit 中回報 moderate vulnerabilities。現階段使用 Vitest 純單元測試；後續若需要 component tests，會重新評估已修復版本或替代方案。

## Content architecture

- Post kind：`Note`、`Article`、`Vlog`。
- Post status：`Draft`、`Published`、`Archived`。
- 公開詳細頁路由為 `/@handle/slug`；slug 在作者範圍內唯一。
- Vlog 僅支援 YouTube/Vimeo 白名單 URL，後端解析並儲存 canonical embed URL。
- Markdown 在前端以 `markdown-it` render，並以 `dompurify` 消毒後顯示；不接受任意 HTML/iframe。

## SQLite DateTimeOffset note

SQLite 不支援直接對 `DateTimeOffset` 做 SQL ORDER BY。SQLite 專用 DbContext 使用 UTC ticks (`INTEGER`) conversion；SQL Server/PostgreSQL 仍使用原生 `DateTimeOffset`。

## Social interaction architecture

- Comment 支援一層回覆；API 明確拒絕第二層以上回覆。
- PostLike 以 `(PostId, UserId)` composite key 保證同一使用者不可重複按讚。
- Follow 以 `(FollowerId, FolloweeId)` composite key 保證追蹤關係唯一，API 禁止追蹤自己。
- Latest/following feed 使用 cursor pagination；cursor 目前以 `PublishedAt` UTC ticks 表示。
- Feed 查詢在後端聚合 like/comment counts，前端不另行逐篇查詢。
