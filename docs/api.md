# API Notes

## 通用規則

- API 採 JSON request/response。
- Cookie-based authentication。
- 前端正式部署與 API 同網域，因此前端使用 `credentials: 'same-origin'`。
- Mutating API（POST/PUT/PATCH/DELETE）必須帶：

```text
X-Requested-With: XMLHttpRequest
```

缺少此 header 時回傳：

```http
403 Forbidden
```

```json
{ "error": "Missing required anti-CSRF header." }
```

- Rate limiting：超出限制回 `429 Too Many Requests`。
  - `auth` policy：`/api/auth/*`，每 IP 10 次/分鐘。
  - `content` policy：發文、編輯、封存、留言，每使用者（未登入依 IP）20 次/分鐘。

## Health

- `GET /health`：基本存活檢查，回傳 `Healthy`。
- `GET /health/db`：受保護的資料庫健康檢查。需要 `X-Health-Key` header 與設定 `HealthCheck:DbAccessKey` 相符，否則回 404；通過時執行 `SELECT 1` 並回 `{ "status": "ok" }`。

## Auth

### `POST /api/auth/register`

建立 Identity user 與 Profile，成功後自動登入。

Request：

```json
{
  "email": "user@example.com",
  "password": "Password123",
  "handle": "testuser",
  "displayName": "測試使用者"
}
```

成功：`201 Created`

```json
{
  "id": "...",
  "email": "user@example.com",
  "handle": "testuser",
  "displayName": "測試使用者",
  "bio": null,
  "avatarUrl": null
}
```

### `POST /api/auth/login`

Request：

```json
{
  "email": "user@example.com",
  "password": "Password123",
  "rememberMe": true
}
```

成功：`200 OK`，回傳目前使用者。失敗時回傳 401；多次失敗可能觸發 Identity lockout。

### `POST /api/auth/logout`

需要登入。成功：`204 No Content`。

### `GET /api/auth/me`

需要登入。成功：`200 OK`，回傳目前使用者；未登入為 401。

### `GET /api/auth/external-providers`

回傳目前已設定的外部登入 providers（例如 Google、Facebook）。後端掃描 `Authentication:{Provider}:ClientId/ClientSecret` 設定，有值才啟用；皆未設定時回傳空陣列。

### `GET /api/auth/external/{provider}`

啟動外部登入流程。支援 `returnUrl` query string，但只允許 local URL。

## Profiles

### `GET /api/profiles/{handle}`

查詢公開 Profile。成功：`200 OK`；找不到為 404。

### `PUT /api/profiles/me`

需要登入。更新目前使用者 Profile。

Request：

```json
{
  "handle": "testuser",
  "displayName": "測試使用者",
  "bio": "繁體中文自我介紹",
  "avatarUrl": null
}
```

成功：`200 OK`，回傳更新後 Profile 與 follower/following/post counts。

## 目前驗證過的行為

- 缺少 CSRF header 的 mutation：403
- 註冊：201
- `GET /api/auth/me`：200
- 更新繁體中文 `displayName`/`bio`：200
- 查詢公開 Profile：200
- 登出：204
- 登入：200

## Posts

Enum 在 JSON 中以字串表示。

### `GET /api/posts`

查詢公開且已發佈內容，採 cursor 分頁。支援 query：

- `kind=Note|Article|Vlog`
- `tag=<tag-slug>`
- `author=<handle>`
- `cursor=<cursor>`：與 feed 相同的不透明分頁字串
- `take=1-50`

Response 格式同 feed：`{ "items": [...], "nextCursor": string | null }`。

### `GET /api/posts/mine`

需要登入。查詢目前使用者的內容，包含 draft/published/archived。

### `GET /api/posts/{id}`

查詢單篇內容。未發佈內容只有作者可見。

### `GET /api/posts/by-handle/{handle}/{slug}`

查詢公開詳細頁內容。

### `POST /api/posts`

需要登入與 anti-CSRF header。建立 Note/Article/Vlog。

```json
{
  "kind": "Article",
  "title": "文章標題",
  "summary": "摘要",
  "bodyMarkdown": "# Markdown 內容",
  "embedUrl": null,
  "coverImageUrl": null,
  "tags": ["markdown", "dotnet"],
  "status": "Published"
}
```

Vlog 的 `embedUrl` 必須是有效的 YouTube 或 Vimeo URL；後端會儲存 canonical embed URL。

### `PUT /api/posts/{id}`

需要登入且只有作者可編輯。Request 同 `POST /api/posts`。

### `DELETE /api/posts/{id}`

需要登入且只有作者可操作。此 endpoint 是封存內容，不是實體刪除。

## Tags

### `GET /api/tags`

查詢已發佈內容實際使用的標籤，依使用數量排序。支援 query：

- `q=<關鍵字>`：依標籤名稱或 slug 篩選（不分大小寫），供編輯器 autocomplete 使用
- `take=1-200`，預設 100

Response：`[{ "name": "Markdown", "slug": "markdown", "postCount": 3 }]`。

## Social Interaction

### Comments

- `GET /api/posts/{postId}/comments`：查詢可見留言與一層回覆。
- `POST /api/posts/{postId}/comments`：需要登入。建立留言或一層回覆。

Request：

```json
{
  "body": "留言內容",
  "parentCommentId": null
}
```

若 `parentCommentId` 指向已經是回覆的留言，API 回傳 400；目前只支援一層回覆。

### Likes

- `POST /api/posts/{postId}/like`：需要登入，按讚；重複呼叫不會重複計數。
- `DELETE /api/posts/{postId}/like`：需要登入，取消按讚。
- `GET /api/posts/{postId}/like-state`：回傳目前使用者是否已按讚與总數。

### Follows

- `POST /api/users/{handle}/follow`：需要登入，追蹤作者。
- `DELETE /api/users/{handle}/follow`：需要登入，取消追蹤。
- `GET /api/users/{handle}/follow-state`：查詢目前使用者是否追蹤與 follower/following counts。

不能追蹤自己；嘗試追蹤自己會回傳 400。

### Feeds

- `GET /api/feed/latest?cursor=<cursor>&take=20`：公開最新內容。
- `GET /api/feed/following?cursor=<cursor>&take=20`：需要登入，只回傳已追蹤作者內容。

Response：

```json
{
  "items": [],
  "nextCursor": null
}
```

`nextCursor` 為不透明（opaque）字串，由 `(publishedAtTicks, postId)` 編碼而成；客戶端應原樣帶回 `cursor` query 參數，不應自行解讀。`nextCursor` 為 null 表示沒有更多內容；格式不正確的 cursor 會回傳 400。
