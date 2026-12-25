# MyERP 整體架構

> 來源：MASTER_PROMPT 第 4、5、7、8 節；版本一律見 [ADR-001](adr/ADR-001-技術版本固定.md)，專案結構與資料存取見 [ADR-003](adr/ADR-003-模組專案結構與資料存取.md)。
> 本檔是 SDS 第 3 章（System Architecture、Security Architecture、Software Architecture）與 SRS 4.2（NFR）的來源之一。
> 相關規範：[api-conventions.md](api-conventions.md)、[db-conventions.md](db-conventions.md)、[ui-conventions.md](ui-conventions.md)。

## 1. 系統全景

```mermaid
flowchart LR
  subgraph Client["瀏覽器（桌面 / 平板）"]
    SPA["Angular SPA<br/>ng-zorro-antd + AntV G2<br/>i18n / Dark mode"]
  end
  subgraph Server["Windows VM（不使用 Docker）"]
    API["MyERP.Api<br/>ASP.NET Core Web API<br/>（模組化單體，單一進程）"]
    REDIS[("Redis 相容<br/>Memurai")]
    DB[("SQL Server 2022<br/>localhost\\MSSQLSERVER2022<br/>myerp")]
    LOG["Serilog 滾動檔案"]
  end
  AI["Application Insights<br/>（可選）"]
  SPA -- "HTTPS / JSON<br/>JWT Bearer" --> API
  API -- "EF Core + Microsoft.Data.SqlClient<br/>Windows 驗證" --> DB
  API -- "Refresh Token / 快取" --> REDIS
  API --> LOG
  API -. "設定連線字串才啟用" .-> AI
```

- 前後端分離：SPA 只透過 `/api/v1/...` 存取後端；後端是**單一部署單位**（模組化單體），所有模組在同一進程、同一資料庫。
- 狀態：API 本身無狀態（JWT），Refresh Token 與共用快取存於 Redis，可水平擴充為多個執行個體。
- 背景工作（排程報表、月結批次）於同一 Api 進程以 `BackgroundService` 執行（BI 階段再評估是否獨立 Worker，屆時寫 ADR）。

## 2. 模組化單體與分層

### 2.1 解決方案結構（WU-P0-006 建立）

```
src/backend/
├─ MyERP.sln
├─ Directory.Build.props / Directory.Packages.props   # 共同設定、集中版本（ADR-001）
├─ MyERP.Api/                       # 組合根：Program.cs、中介層、模組註冊、Swagger
├─ MyERP.Shared/                    # 共用核心（無 EF 相依）：IClock、Money、ICurrentUser、ICurrentCompany、
│                                   #   分頁、Result/錯誤、領域事件介面、權限代碼型別
├─ MyERP.Shared.Infrastructure/     # MyErpDbContext、審計 / 版本 interceptor、Global Query Filter、
│                                   #   事件分派、SP 呼叫輔助
├─ MyERP.Migrations/                # 唯一的 migration 組件（含 database/procedures 部署）
└─ Modules/
   ├─ MyERP.Modules.Sales.Contracts/   # 對外公開：Application 介面、整合事件、跨模組 DTO
   └─ MyERP.Modules.Sales/             # 內部：Api / Application / Domain / Infrastructure 四個資料夾
tests/
├─ Directory.Build.props / Directory.Packages.props   # Import src/backend 的共同設定 + 共同測試套件（ADR-004）
├─ backend.unit/MyERP.<模組>.Tests/、MyERP.Shared.Tests/、MyERP.ArchitectureTests/
└─ backend.integration/MyERP.IntegrationTests/
```

- 模組註冊：每個模組實作專案提供一個 `IErpModule`（`MyERP.Shared.Infrastructure.Modules`），組合根以 `AddControllers().AddErpModules(configuration, new XxxModule(), ...)` 註冊；代碼必須存在於 `ErpModuleCatalog`（`MyERP.Shared.Modules`，即 2.3 表的程式版本），重複註冊即啟動失敗。
- 新模組步驟：複製 `Modules/MyERP.Modules.System(.Contracts)` 結構 → 在 `MyERP.Api` 加 ProjectReference 與 `AddErpModules` 參數 → 執行 `tools/scripts/New-BackendSolution.ps1` 加入 sln；ArchitectureTests 經 Api 的傳遞引用自動納入新模組。
- 存活檢查 `/health/live`（不查依賴）；就緒檢查 `/health/ready` 於 WU-P0-008（資料庫）與 WU-SYS-003（Redis）加入。

### 2.2 模組內分層（MASTER_PROMPT 第 5 節）

| 層（資料夾） | 內容 | 可依賴 |
|---|---|---|
| `Api` | Controller、Request / Response DTO、Swagger 註解 | Application |
| `Application` | 應用服務（用例）、FluentValidation 驗證、權限檢查、交易邊界、領域事件處理 | Domain、本模組 Contracts、**其他模組 Contracts** |
| `Domain` | 實體、值物件、列舉、業務規則、領域事件 | 只依賴 `MyERP.Shared` |
| `Infrastructure` | EF Core 實體設定（`IEntityTypeConfiguration`）、Repository、SP 呼叫、Contracts 介面實作 | Domain、Application、`MyERP.Shared.Infrastructure` |

- 依賴方向單向：Api → Application → Domain；Infrastructure 實作 Application 定義的介面。
- `Domain` 不得引用 EF Core、ASP.NET Core 或其他模組。
- 分層與模組邊界由 `MyERP.ArchitectureTests`（xUnit + 反射檢查組件引用與命名空間，不另引入套件）自動檢查，違反即測試失敗。

### 2.3 模組清單與代碼

| 代碼 | 專案 | SRS 模組編號 | 資料表 / 路由 / 權限前綴 | Phase |
|---|---|---|---|---|
| SYS | MyERP.Modules.System | 1、8（部分） | `sys` | P0 |
| MD | MyERP.Modules.MasterData | 8（部分） | `md` | P1 |
| INV | MyERP.Modules.Inventory | 5 | `inv` | P1 |
| PUR | MyERP.Modules.Purchasing | 4 | `pur` | P1 |
| SD | MyERP.Modules.Sales | 2 | `sal` | P1 |
| FI | MyERP.Modules.Finance | 6 | `gl`、`ar`、`ap`、`fa`、`cm`、`tax` | P2 |
| CO | MyERP.Modules.Controlling | 10 | `co` | P2 |
| BI | MyERP.Modules.Reporting | 7 | `bi` | P2 |
| PP | MyERP.Modules.Production | 3 | `pp` | P3 |
| QM | MyERP.Modules.Quality | 11 | `qm` | P3 |
| PM | MyERP.Modules.Maintenance | 12 | `pm` | P3 |
| CRM | MyERP.Modules.Crm | 13 | `crm` | P4 |
| HR | MyERP.Modules.HumanResources | 14 | `hr` | P4 |
| PS | MyERP.Modules.Projects | 15 | `ps` | P4 |
| SCM | MyERP.Modules.SupplyChain | 16 | `scm` | P4 |

> 前綴同時用於資料表（`sal_order`）、API 路由（`/api/v1/sal/orders`）與權限代碼（`SAL.ORDER.APPROVE`），三者一致，詳見各 conventions。

## 3. 模組依賴圖

箭頭 `A --> B` 表示「A 依賴 B」（A 呼叫 B 的 Contracts 或訂閱 B 的事件）。依賴必須是**有向無環**；出現反向需求時改用領域事件（由被依賴方發佈、依賴方訂閱）。

```mermaid
flowchart BT
  SYS["SYS 系統管理"]
  MD["MD 主檔"] --> SYS
  INV["INV 庫存"] --> MD
  PUR["PUR 採購"] --> INV
  SD["SD 銷售"] --> INV
  FI["FI 財務"] --> PUR
  FI --> SD
  CO["CO 成本"] --> FI
  BI["BI 報表"] --> FI
  BI --> CO
  PP["PP 生產"] --> INV
  PP --> PUR
  QM["QM 品質"] --> PP
  PM["PM 設備維護"] --> INV
  CRM["CRM"] --> SD
  HR["HR 人資"] --> SYS
  PS["PS 項目"] --> FI
  SCM["SCM 供應鏈"] --> PUR
```

說明：

- 上圖只畫直接依賴（與 backlog「依賴」欄一致）；傳遞依賴（例如 SD → MD → SYS）不重畫。所有模組都可使用 SYS 的共用服務（單號、審批、稽核、通知、權限）與 MD 的主檔查詢，圖中省略。
- **過帳**：各模組只經 FI Contracts 呼叫 FI 過帳服務；FI 擁有總帳與子帳。SD 銷售發票與 PUR 採購發票聲稱 Posted 時，來源狀態及 FI 應收／應付必須同一 SQL 交易提交；FI 未就緒即拒絕過帳，不留下已過帳來源。交易後事件只用於通知或可重建投影。信用額度與 AR 暴露亦由 FI Contracts 提供，詳見 ADR-071。依賴保持在 Contracts 層，不能引用 FI 實作或直讀 FI 表。
- **BI** 只讀：透過各模組 Contracts 的查詢介面或 BI 專用 SP（`usp_bi_*`，SP 內讀取多模組資料表屬「報表讀取」例外，見 db-conventions 第 7 節），不寫入其他模組資料。

## 4. 跨模組溝通規則

1. 只可經由對方的 **Contracts 專案**：Application 介面（同步查詢 / 命令）或**整合事件**（進程內發佈 / 訂閱）。
2. **不得**引用其他模組的實作專案、不得 `Set<OtherModuleEntity>()`、不得在 SQL / LINQ 中 JOIN 其他模組資料表（BI 報表 SP 例外）。
3. 跨模組只存 Id（`customer_id`、`item_id`），不建 navigation、不建 FK；顯示名稱時由 Application 層呼叫對方查詢介面批次取得（禁止逐行查詢造成 N+1）。
4. 交易：同一 HTTP 請求內所有模組共用同一個 scoped `MyErpDbContext`（ADR-003），因此同步呼叫與「交易內事件處理器」在同一資料庫交易中，一起提交或一起回滾。
5. 事件分兩類：
   - **交易內（pre-commit）**：必須與原單據一致的副作用，例如出貨 → 扣庫存（`inv_stock_move`）、單據過帳 → 傳票；在 `SaveChanges` 前分派，失敗則整個交易回滾。
   - **交易後（post-commit）**：通知、快取失效、寄信等；提交成功後分派，失敗只寫 Warning 日誌，不影響單據。
6. 共用服務（SYS）：單號產生 `IDocumentNumberService`、審批 `IApprovalWorkflowService`、通知 `INotificationService`；過帳（FI）：`IGlPostingService`。

## 5. 橫切關注點

| 關注點 | 做法 | 工作單元 |
|---|---|---|
| 時間 | 只用 `IClock.Now`（UTC+8，`App:TimeZoneOffset`）與 `IClock.Today`（DateOnly）；禁止 `DateTime.Now/UtcNow` | P0-007 |
| 金額 | `decimal` + `Money.Round(value, currency)` 於明細行取整；表頭 = 明細加總 | P0-007 |
| 多公司 | `ICurrentCompany` + EF Global Query Filter（`company_id`）；寫入時 interceptor 自動填入 | P0-007 |
| 審計 / 樂觀鎖 | SaveChanges interceptor 填 `created_*`、`updated_*`，遞增 `version`；寫 `sys_audit_log` 欄位級差異 | P0-007、SYS-007 |
| 錯誤 | 全域例外處理 → ProblemDetails（api-conventions 第 4 節） | P0-007 |
| 驗證 | FluentValidation 於 Application 層明確呼叫 | 各模組 |
| 權限 | `[RequirePermission("SAL.ORDER.APPROVE")]` + 資料範圍過濾；後端為準 | SYS-004 |
| 日誌 | Serilog 結構化，enricher：TraceId、UserId、CompanyId、Module；API > 1 秒寫 Warning（[logging.md](logging.md)） | P0-009 |
| 安全 | HTTPS/HSTS、CORS 白名單、Rate limiting、安全標頭、IP 白名單、Captcha、帳號鎖定（第 6 節） | SYS-003～006 |
| 快取 | `IDistributedCache`（Redis）；主檔下拉選單等讀多寫少資料，以事件失效 | 各模組 |

## 6. 安全架構（SDS 3.2 來源）

```mermaid
flowchart LR
  R["請求"] --> FH["ForwardedHeaders<br/>（只信任設定的代理）"] --> SH["安全標頭"] --> HS["HTTPS 導向 / HSTS"] --> CO["CORS"] --> AU["JWT 驗證"] --> RL["Rate Limiter<br/>匿名按 IP / 登入按用戶"] --> IP["IP 白名單<br/>全系統 / 角色 / 用戶"] --> PZ["公司存取 + 權限代碼 + 資料範圍"] --> V["FluentValidation"] --> APP["應用服務"]
  APP --> AL["稽核日誌 sys_audit_log"]
```

- 中介層順序、設定鍵、前端 CSP 與部署檢查清單見 [security.md](security.md)（WU-SYS-005，ADR-018）。IP 白名單（WU-SYS-006）需要用戶與角色，放在 JWT 驗證之後。

- JWT：Access 15 分鐘；Refresh 7 天、每次使用輪替、存 Redis、登出即失效。
- 密碼：ASP.NET Core Identity `PasswordHasher`；連續失敗 5 次鎖定 15 分鐘；政策可在系統參數調整。
- Captcha：登入、註冊、忘記密碼；Development 萬用碼只在 Development 生效，其他環境偵測到設定即拒絕啟動。
- 機密：user-secrets / 環境變數，不入 Git。
- 漏洞與修補：每完成 3 個模組依 `dependency-log.md` 檢查套件更新與已知漏洞（`dotnet list package --vulnerable`、`npm audit`）。

## 7. 部署視圖

| 項目 | 說明 |
|---|---|
| 主機 | Windows VM；開發時 Kestrel，正式可用 IIS（ASP.NET Core Module）或 Windows Service |
| 資料庫 | SQL Server 2022 Windows 驗證；服務帳號（例如 IIS AppPool 身分）須建立登入並授權（部署文件記錄） |
| 前端 | `ng build` 產出靜態檔，由 IIS 或 Api 的靜態檔中介層提供 |
| 環境 | `Development` / `Staging` / `Production`；種子資料與萬用碼只在 Development |
| CI | GitHub Actions `windows-latest`：後端建置 + 單元測試、前端建置 + 測試；整合測試 / E2E 在 VM 本機 |

## 8. 非功能需求指標（SRS 4.2 來源）

ID 規則 `REQ_NF42{小節}.{序號}`（MASTER_PROMPT 15.2）。此表為 SRS 4.2 的量化指標來源；`05-doc-sources/srs/ch4-2-*.md` 撰寫敘述時引用這些 ID。量測方法欄說明驗證方式，測試結果記錄於對應模組 `test-plan.md` 或 `06-quality/`。

### 8.1 Performance（4.2.1）

| ID | Metric | Measurement |
|---|---|---|
| REQ_NF421.1 | Paged list APIs on a table with 100,000 records respond with P95 < 500 ms | Timed integration test after loading the data volume |
| REQ_NF421.2 | Single-record read / save APIs (excluding stored-procedure batch work) respond with P95 < 300 ms | Timed integration test after loading the data volume |
| REQ_NF421.3 | Any API taking more than 1 second writes a Warning log entry; under normal load warnings are < 1% of requests | Serilog slow-request log and log analysis |
| REQ_NF421.4 | First dashboard view (aggregate procedures) < 2 s; 12-month transaction volume report < 5 s | Playwright timing with seed data |
| REQ_NF421.5 | Initial front-end bundle (gzip) < 500 KB; modules are lazy-loaded and route changes complete in < 1 s | Angular build budgets and Playwright |
| REQ_NF421.6 | 200 concurrent online users with an ordinary API error rate < 0.1% | Local load test (run once before the BI phase acceptance) |
| REQ_NF421.7 | No N+1 queries: a single list request issues ≤ 5 SQL commands | Integration test counting EF commands with an interceptor |

### 8.2 Security（4.2.2）

| ID | Metric | Measurement |
|---|---|---|
| REQ_NF422.1 | All APIs are served only over HTTPS; HTTP is redirected and HSTS max-age ≥ 365 days (non-Development) | Integration test checking headers |
| REQ_NF422.2 | Access token valid for 15 minutes; refresh token valid for 7 days, rotated after use and invalid immediately after logout | SYS integration tests |
| REQ_NF422.3 | Five consecutive failed logins lock the account for 15 minutes | SYS unit / integration tests |
| REQ_NF422.4 | Rate limits: login / registration / forgotten password 5 per IP per minute; ordinary APIs 300 per user per minute; exports 10 per user per minute; excess requests return 429 | Integration tests |
| REQ_NF422.5 | 100% of business APIs check a permission code; missing permission returns 403 | Architecture tests reflecting over controller attributes |
| REQ_NF422.6 | 100% of data changes (create / update / delete / void / approval / posting) are written to `sys_audit_log` | Integration tests |
| REQ_NF422.7 | Responses include CSP, X-Content-Type-Options, X-Frame-Options and Referrer-Policy headers | Integration tests |
| REQ_NF422.8 | Logs and API responses never contain passwords, tokens, full identity numbers or bank account numbers | Masking unit tests and log analysis sampling |
| REQ_NF422.9 | Number of packages with known high / critical vulnerabilities = 0 (checked every 3 modules) | `dotnet list package --vulnerable` and `npm audit` |
| REQ_NF422.10 | Intranet-only access: client and API addressed by internal IP / host name, not published to external networks; production enables the IP whitelist and non-whitelisted addresses receive 403 with a security audit record | SYS IP whitelist integration tests and deployment checklist |

### 8.3 Quality（4.2.3）

| ID | Metric | Measurement |
|---|---|---|
| REQ_NF423.1 | Unit-test line coverage of the Domain and Application layers ≥ 80% | Coverlet report |
| REQ_NF423.2 | 100% of tests pass before merging into `main` | CI plus local integration / E2E runs |
| REQ_NF423.3 | All interface text is available in zh-Hant / zh-Hans / en with 0 missing keys | Front-end unit test comparing the three language files |
| REQ_NF423.4 | All pages support light / dark / follow-system themes; ordinary text contrast ≥ 4.5:1 (WCAG 2.1 AA) | Playwright screenshots and contrast checks |
| REQ_NF423.5 | Zero money calculation error: after `Money.Round` on lines the header equals the line total; journal debits equal credits | Unit tests |
| REQ_NF423.6 | Zero build warnings (back end `TreatWarningsAsErrors`, front end strict mode) | Build |

### 8.4 Availability（4.2.4）

| ID | Metric | Measurement |
|---|---|---|
| REQ_NF424.1 | Service-time availability ≥ 99.5% per month | Production monitoring (Application Insights availability) |
| REQ_NF424.2 | `/health/live` and `/health/ready` (checking SQL Server and Redis) respond in < 1 s | Integration tests |
| REQ_NF424.3 | Database backup RPO ≤ 24 hours (full) / ≤ 15 minutes (transaction log); RTO ≤ 4 hours | Deployment documentation and restore drill |
| REQ_NF424.4 | When Redis is unavailable, a signed-in user's access token remains usable until expiry; the system writes an Error log entry without stopping | Integration test simulating a Redis failure |
| REQ_NF424.5 | An exception in one module does not affect other module APIs (global handler returns ProblemDetails 500 and the process keeps running) | Integration tests |

### 8.5 Testability（4.2.5）

| ID | Metric | Measurement |
|---|---|---|
| REQ_NF425.1 | Every REQ_F maps to at least 1 automated test case (100% traceability matrix coverage) | Automated traceability consistency check |
| REQ_NF425.2 | The test database `myerp_test` is rebuilt automatically before each integration run in < 60 s | Timed integration test fixture |
| REQ_NF425.3 | 100% of time-dependent logic goes through `IClock` so that tests can fix the time | Architecture tests scanning forbidden APIs |
| REQ_NF425.4 | Each cross-module end-to-end flow (sales, purchasing, production) has ≥ 1 integration test | Module test plans |
| REQ_NF425.5 | Creation / approval / query of each principal document has Playwright E2E coverage; the full E2E suite runs in < 15 minutes | Playwright report |
| REQ_NF425.6 | Every testable element has a stable `data-testid` (UI conventions section 10) | Code review |
