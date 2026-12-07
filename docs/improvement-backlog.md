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

### 2. Tag slug 加上唯一索引與衝突處理

目前 `Tag.Slug` 邏輯上應該唯一，但資料庫沒有明確唯一限制。若未來同時建立相同 tag，可能產生重複 slug。

建議：

- `Tags.Slug` 加 unique index
- 建立 tag 時處理 unique constraint race condition
- 若發生既存 tag，重新讀取而不是失敗

這是 hashtag 功能目前最值得補的資料一致性問題。

### 3. Feed cursor pagination 改成 composite cursor

目前 feed cursor 只用 `PublishedAt` ticks。若多篇內容同時間發佈，可能出現：

- 某篇內容被跳過
- 順序不穩定

建議改成：

```text
cursor = publishedAtTicks + postId
```

並用 `(PublishedAt, Id)` 做穩定排序。

### 4. 重新檢查 Forwarded Headers 安全設定

目前為了 GearHost reverse proxy，清空了 `KnownIPNetworks` / `KnownProxies`。這在 hosted environment 常見，但理論上若應用可直接被外部存取，client 可能偽造 `X-Forwarded-Proto` 或 `X-Forwarded-For`。

正式部署後建議依 GearHost 實際架構確認：

- 是否只有 IIS/reverse proxy 能連到 app
- 是否能限制 trusted proxy
- HTTPS redirect 是否正確

### 5. 決定 production 是否自動套用 migrations

目前規劃為：

```text
Database__ApplyMigrations=true
```

優點是部署方便；缺點是多人/多 instance 或未來 schema 改壞時風險較高。

建議至少：

- 第一版可以保留 true
- 但部署文件明確記錄
- 正式資料庫先有 backup/rollback 策略

### 6. 補 `/health/db` 或部署診斷端點

目前只有 `/health`，無法區分：

- app 活著但 DB 掛掉
- app 與 DB 都正常

建議加一個受保護的 `/health/db`，例如需要部署用 secret header，不要公開給匿名使用者。

## B. Hashtag 功能還可改善

### 1. 標籤輸入改成 autocomplete

目前是逗號輸入字串，例如：

```text
Markdown, 測試
```

可改善為：

- 輸入時顯示既有標籤
- 避免使用者建立 `csharp`、`CSharp`、`c sharp` 這類分散標籤
- 支援鍵盤新增/刪除 tag chip

### 2. `/tags/:slug` 加入分頁

目前標籤內容頁背後使用 `/api/posts?tag=...`，最多只拿固定數量，沒有 cursor pagination。

若某個 hashtag 有很多內容，之後會需要：

- 「載入更多」
- kind filter：全部/文章/Vlog/短文
- sort：最新/熱門

### 3. 首頁或側欄顯示熱門標籤

現在 `/tags` 是獨立頁，但使用者未必會主動進去。

可以在首页加：

```text
熱門標籤
#Markdown 3
#youtube 2
#dotnet 1
```

這會讓 hashtag 分類真正變成內容導覽入口。

### 4. 處理標籤顯示大小寫

例如使用者建立 `markdown` 與 `Markdown`，目前 slug 相同會共用同一個 Tag，但顯示名稱會保留第一次建立的形式。

這是可以接受的設計，但需要明確決定：

- 保留第一次建立名稱
- 或統一小寫
- 或保留最常使用名稱

## C. 安全性與濫用防護

### 1. 發文/留言也應加 rate limiting

目前只有 auth endpoint 有 rate limiting。正式社群系統容易被刷：

- 大量註冊後發文
- 洗留言
- 洗 like/unlike
- 建立大量 tags

建議加：

- 每使用者每分鐘發文限制
- 每使用者每分鐘留言限制
- 每 IP 基本限制

### 2. Email 確認與密碼重設

目前 Identity 基礎已有，但沒有完整 email flow。

正式上線若要公開註冊，建議補：

- email confirmation
- password reset
- resend confirmation

若 GearHost email 不好設定，可先使用 SMTP 或外部服務。

### 3. Google OAuth 完成實際設定

現在 Google provider 已有程式支援，但沒有真实 client id/secret。

若要用第三方登入，需要：

- Google Cloud OAuth client
- production redirect URL
- GearHost 環境變數設定

## D. 效能與資料庫

### 1. Post list 查詢改用 projection

目前部分查詢會 `Include` likes/comments/tags 後在 memory 計算。內容多時效能會變差。

建議逐漸改成 SQL projection：

- like count 用 subquery/group
- comment count 用 subquery/group
- tags 用必要 projection

Social feed 已有一部分優化，但 PostsController 仍可改善。

### 2. 補齊 index 檢查

目前有一些索引，但正式化前應完整檢查：

- `Tags.Slug` unique
- `Posts.Status + PublishedAt + Id`
- `PostTags.TagId + PostId`
- `Comments.PostId + CreatedAt`
- `Follows.FolloweeId/FollowerId`

EF migrations 要同步 SQLite/SQL Server/PostgreSQL。

## E. 測試與維護

### 1. 增加真正的 browser smoke test 腳本

目前是手動用瀏覽器驗證。建議之後補 Playwright 或類似工具，自動驗證：

- 登入
- 發文
- hashtag 分類
- 留言
- 追蹤
- production build smoke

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
