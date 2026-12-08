# SocialApp 後續改善建議

本文整理目前專案可進一步改善的方向，分為正式上線前建議優先處理、hashtag 功能強化、安全性與濫用防護、效能與資料庫、測試與維護等類別。

以目前狀態來看，最重要的不是繼續增加功能，而是優先完成部署驗證、資料一致性與測試補強。

## A. 正式上線前建議優先處理

### 1. 完成實際 GearHost 部署驗證

這是目前最大的 blocker。

目前只完成本機 production-like smoke test，尚未驗證：

- GearHost 是否正確執行 .NET 10
- MSSQL connection string 是否可用
- SQL Server migrations 是否能在 GearHost MSSQL 成功套用
- IIS/reverse proxy 下 cookie、HTTPS、Forwarded Headers 是否正確
- publish output 上傳後 `web.config` 是否正常啟動

建議優先順序：最高。

### 2. Tag slug 加上唯一索引與衝突處理 ✅ 已完成

已實作：

- `Tags.Slug` unique index 原本已存在於 model，確認無需補建
- `ReplaceTagsAsync` 改為先以 slug 去重、單次查詢既有 tags
- 新增 `SaveChangesWithTagSlugRetryAsync`：偵測 Tag slug unique violation 時，detach 衝突的新 Tag、重新查詢既存 tag 並重導 `PostTag` 關聯後重試
- 整合測試涵蓋同請求 slug 衝突 dedupe 與跨請求並發建立相同 tag

### 3. Feed cursor pagination 改成 composite cursor ✅ 已完成

~~目前 feed cursor 只用 `PublishedAt` ticks。若多篇內容同時間發佈，可能出現某篇內容被跳過、順序不穩定。~~

已實作：cursor 改為 `(publishedAtTicks, postId)` 編碼的 Base64URL 字串（`FeedCursor.Encode`），feed 查詢用 `(PublishedAt, Id)` 雙鍵排序（Id 統一小寫比較，避免 GUID 大小寫/collation 差異），非法 cursor 回 400。`FeedResponse.NextCursor` 型別改為 `string`，前端同步更新。新增單元測試與整合測試驗證同時間內容不重複、不遺漏。

### 4. 重新檢查 Forwarded Headers 安全設定

目前為了 GearHost reverse proxy，清空了 `KnownIPNetworks` / `KnownProxies`。這在 hosted environment 常見，但理論上若應用可直接被外部存取，client 可能偽造 `X-Forwarded-Proto` 或 `X-Forwarded-For`。

正式部署後建議依 GearHost 實際架構確認：

- 是否只有 IIS/reverse proxy 能連到 app
- 是否能限制 trusted proxy
- HTTPS redirect 是否正確

### 5. 決定 production 是否自動套用 migrations ✅ 策略已文件化

策略與操作步驟已寫入 `docs/database-migrations.md`：三套 provider 各自獨立 migration 目錄、新增 migration 指令、`ApplyMigrations` 自動/手動兩種 production 模式與上線前檢查清單。現行維持自動套用；未來多 instance 或嚴謹上線時改手動 SQL script。

### 6. 補 `/health/db` 或部署診斷端點 ✅ 已完成

已新增 `GET /health/db`：需要 `X-Health-Key` header 與設定 `HealthCheck:DbAccessKey` 相符，否則回 404（不暴露端點存在）；通過時執行 `SELECT 1` 驗證 DB 連線。整合測試涵蓋無 key、錯 key、正確 key 三種情境。部署時於環境變數設定 `HealthCheck__DbAccessKey`。

## B. Hashtag 功能還可改善

### 1. 標籤輸入改成 autocomplete ✅ 已完成

已實作：

- `GET /api/tags` 新增 `q` 參數（名稱/slug 不分大小寫篩選）
- 編輯器標籤輸入框：輸入最後一段（逗號分隔後）時即時顯示既有標籤建議（200ms debounce），點選後套用為該段內容
- 未來可再進一步改為 tag chip 鍵盤操作（backlog 保留）

### 2. `/tags/:slug` 加入分頁 ✅ 已完成

已實作：

- `GET /api/posts` 改回傳 `{ items, nextCursor }`，支援與 feed 相同的 composite cursor（`(PublishedAt, Id)`）
- `PostList` 新增 `paged` 模式與「載入更多」按鈕
- `/tags/:slug`、文章、Vlog、Profile 作者內容列表皆已改用分頁
- kind filter 與 sort 選項可列後續項目

### 3. 首頁或側欄顯示熱門標籤 ✅ 已完成

首頁「最新動態」上方新增「熱門標籤」區塊：取 `/api/tags?take=8`，顯示 `#名稱 數量` chip，可點擊進入該標籤頁。

### 4. 處理標籤顯示大小寫 ✅ 已定案

決策：**保留第一次建立的顯示名稱**。理由：slug 已不分大小寫去重（`markdown`/`Markdown` 共用同一 Tag），保留首次名稱最接近使用者第一次看到標籤的樣貌，且實作成本為零（現行行為）。後續若要改為「最常使用名稱」可在 `ReplaceTagsAsync` 依既有 tag PostTags 數量更新 `Name`，列入未來可選項目。

## C. 安全性與濫用防護

### 1. 發文/留言也應加 rate limiting ✅ 已完成

已新增 `content` rate limit policy：依登入使用者 ID（未登入則依 IP）固定視窗 20 次/分鐘，超出回 429。已套用於：

- `POST /api/posts`（發文）
- `PUT /api/posts/{id}`（編輯）
- `DELETE /api/posts/{id}`（封存）
- `POST /api/posts/{id}/comments`（留言）

既有 `auth` policy 維持不變。like/unlike 與 follow/unfollow 亦已套用 `content` policy（第二輪）。

### 2. Email 確認與密碼重設

目前 Identity 基礎已有，但沒有完整 email flow。

正式上線若要公開註冊，建議補：

- email confirmation
- password reset
- resend confirmation

若 GearHost email 不好設定，可先使用 SMTP 或外部服務。

### 3. ~~Google OAuth 完成實際設定~~ ✅ 已完成

Google 與 Facebook OAuth 皆已串接並部署上線（2025-12-08驗證通過）。provider 註冊已改為泛用模式，新增 provider 只需安裝套件並加設定。

## D. 效能與資料庫

### 1. Post list 查詢改用 projection ✅ 已完成（第三輪）

`PostsController` 公開列表與 `mine` 列表已改用 `PostListProjection.Selector`（`PostListRow`）：like/comment count 以 SQL subquery 計算、tags 以 projection 選取，不再 Include 整批 likes/comments/tag entities 於記憶體計數。Social feed 原本已是 batched group count。詳細頁查詢為單單筆，維持原方式。

### 2. 補齊 index 檢查 ✅ 已完成（本輪範圍）

檢查結果：

- `Tags.Slug` unique index：原本已存在
- `Posts.Status + PublishedAt + Id`：已由 `(Status, PublishedAt)` 擴充為三欄複合索引，支援 feed composite cursor
- `PostTags.TagId + PostId`、`Comments.PostId + CreatedAt`、Follows indexes：原本已存在，無需補建

已為三套 provider 產生 migration：`PostStatusPublishedAtIdIndex`（SQLite / SQL Server / PostgreSQL），皆為 drop 舊 index + 建三欄 index。

## E. 測試與維護

### 1. 增加真正的 browser smoke test 腳本 ✅ 已完成（初版）

已導入 Playwright（`@playwright/test` + Chromium）：`playwright.config.ts` 以 `npm.cmd run dev` 為 webServer（`reuseExistingServer`），測試位於 `e2e/smoke.spec.ts`，涵蓋首頁載入、API 註冊 + UI 發文（含 tag chip）+ 標籤分類頁導覽、詳細頁按讚/收回讚。執行 `npm.cmd run test:e2e`（3 tests）。後續可再補留言、追蹤、production build smoke。

### 2. 建立版本控制檢查點

目前專案規模已經不小，而且尚未 commit。雖然目前遵守「未經同意不 commit/push」的規則，但風險是：

- 無法快速比較變更
- 無法回退
- 若本機檔案損毀沒有版本保護

建議考慮允許至少建立本地 commit，不一定要 push。

## 建議的下一步優先順序

1. 先確認目前 hashtag 功能是否符合需求
2. 補 `Tag.Slug` unique index + race condition
3. 補 feed composite cursor
4. 完成 GearHost 實際部署
5. 部署後補 `/health/db`、rate limiting、production migration 策略
6. 再做 tag autocomplete、熱門標籤與 UX 強化

目前最值得馬上做的是：Tag slug 資料一致性、feed cursor 穩定性、GearHost 實際部署。

## 補充紀錄（2026-12-08）

- ✅ Forwarded Headers 驗證完成：發現 `ForwardLimit` 預設值 1 導致只取 proxy IP，已改為 10 並加入 `CF-Connecting-IP` 優先機制（Cloudflare 覆寫、用戶無法偽造）。
- ✅ 修復 `auth` rate limiter 原本為全域共用（10 次/分鐘全站共用）的設計缺陷，改為依用戶端 IP 分割。
- ⚠️ GearHost Hobby（免費）方案磁碟 100MB，AI Publish 版本留存會佔滿配額；瘦身發佈包（修剪 x86/SQLite/MSAL native，zip 7.1MB）後仍受舊版本限制，需清理舊版本、升級方案或改用 CI/API 部署。

