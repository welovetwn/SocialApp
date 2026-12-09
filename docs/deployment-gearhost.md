# GearHost Deployment Notes

## 正式部署方式：CI / API push

本站部署於 **https://socialapp.gearhost.io**（Hobby 方案，us-east-01 節點）。

**一律使用 CI/API push 部署**（`https://octane.gearhost.com/push/`），不要使用 AI Publish（MCP）。原因見下方「磁碟事件紀錄」。

### 一鍵部署

```powershell
npm.cmd run publish          # 建置到 artifacts/publish
npm.cmd run deploy:gearhost  # 修剪 + 打包 + 推送 + 產出明細核對
```

`scripts/deploy-gearhost.mjs` 做的事：

1. 從 `D:\Try\` 讀取秘密檔（deploy token、OAuth 憑證），**不進對話、不進 Git**
2. 寫入 `appsettings.Production.json`（artifact 專用）：SqlServer provider、OAuth 設定
3. 修剪部署包（詳見下方）
4. zip 後 multipart POST 到 `https://octane.gearhost.com/push/`（Bearer token）
5. 產出 `artifacts/deploy-manifest.md` 並核對檔案數

### 部署明細核對機制

每次部署產出 `artifacts/deploy-manifest.md`：

- 每個檔案的路徑 + byte 數（依大小排序）
- 解壓縮總量 / zip 大小
- 本地檔案數 vs 伺服器回報檔案數

**核對基準**：伺服器檔案數通常 = 本地 + 1，因為 mirror 部署永遠保留伺服器上的 `env/`、`.well-known/`、`.git*`。delta 在 0~5 視為正常，超出則需調查。

容量核對：API 無查詢磁碟用量的端點，以 manifest 的「預期 webroot 用量」對照面板 usage。目前應用解壓後約 **21MB**。

### 部署包修剪規則

| 移除 | 原因 |
|---|---|
| `runtimes/linux*`、`osx*`、`unix`、`win-arm64` | 伺服器是 Windows x64 |
| `runtimes/win-x86/` | 不需要 32 位元 |
| `e_sqlite3*.dll` | production 用 SQL Server，SQLite native 按需載入用不到 |
| `msalruntime*.dll` | 只有 Azure AD 認證模式的 SQL 連線才需要；本站用基本帳密 |

效果：zip 從 43.8MB → **7.1MB**（解壓 21MB），遠低於 Hobby 100MB 配額。

## 環境組態

| 項目 | 方式 |
|---|---|
| `ConnectionStrings__SqlServer` | MCP `create_database` 建立時自動連結，存於伺服器 `env/`（mirror 部署會保留） |
| OAuth 憑證 | 寫入 artifact 的 `appsettings.Production.json`（不進 Git） |
| `Database:ApplyMigrations` | `true`，啟動時自動套用 EF migrations |
| `ASPNETCORE_ENVIRONMENT` | 未設定時預設即 Production |
| `HealthCheck__DbAccessKey` | MCP/push 均無法設任意環境變數；如需 `/health/db` 請在面板手動設定 |

## 秘密檔案（本機專案外，不進 Git）

```text
D:\Try\gearhost-deploy-token.txt   → CI/API deploy token（ocd_ 開頭）一行
D:\Try\oauth-google.txt            → 第一行 ClientId、第二行 ClientSecret
D:\Try\oauth-facebook.txt          → 第一行 AppId、第二行 AppSecret
D:\Try\gearhost-ai-key.txt         → MCP AI key（備用，部署已不需要）
```

## 磁碟事件紀錄（2026-12-08）

**現象**：第三次 AI Publish 失敗 `There is not enough space on the disk`，CI/API push 也回 502。

**診斷**：
- Hobby（免費）方案磁碟配額 100MB
- AI Publish（MCP）每次發佈都會**留存版本**供 rollback，且免費方案無法使用 rollback 卻照樣佔空間
- 2 次發佈 × ~30MB + staging 殘留 ≈ 70MB 隱藏佔用（面板 Files 看不到、無法自行刪除）
- 面板 usage 91MB/100MB = 21MB 應用 + ~70MB 孤立版本

**解決**：
1. 在面板手動清空 webroot 檔案
2. 改用 CI/API push 部署 —— 直接覆蓋、**不產生版本留存**（response `release` 為空確認），磁碟不再增長

**後續**：
- 面板 usage 若未下降，可請 support@gearhost.com 清除 AI Publish 孤立版本
- **不要再使用 AI Publish/MCP `publish_to_my_site` 部署本站**

## Live 驗證清單（部署後）

```text
/health                        200
/、/articles                   200 SPA
/api/auth/external-providers   200 列出 Google/Facebook
註冊/發文/tag/留言/按讚          201/200
/health/db 無 key               404（安全預設）
rate limit                     同一 IP 第 11 次 auth 請求回 429
```
