# CLAUDE.md — MyERP（Claude Code 入口）

> 本檔只是入口。**唯一總指令是 `MASTER_PROMPT.md`**，兩者有衝突時以 MASTER_PROMPT 為準。
> Claude Code 讀 `CLAUDE.md`，Codex 讀本檔；兩者內容相同，共用同一份 `state.json` 與文件。

## 每輪開始

1. 讀 `MASTER_PROMPT.md` → `state.json` → `docs/00-management/progress.md` → `docs/00-management/backlog.md`。
2. 如 `git status` 有未提交變更，先處理（完成並提交，或還原）。
3. 只做一個工作單元（MASTER_PROMPT 第 14 節），更新狀態、寫日誌、提交，然後結束。

## 常用指令（Windows，repo 根目錄）

| 用途 | 指令 |
|---|---|
| 後端建置 | `dotnet build src/backend/MyERP.sln -c Debug` |
| 後端測試 | `dotnet test --solution src/backend/MyERP.sln --no-build`（Microsoft.Testing.Platform，ADR-004；單一專案用 `--project <csproj>`、篩選用 `--filter-method "*名稱*"`；主機記憶體不足時整合測試大量 SQL 連線逾時，加 `--max-threads 2`） |
| 後端覆蓋率 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/scripts/Get-BackendCoverage.ps1 [-TestProject MyERP.Shared.Tests] [-Minimum 80]`（先 build；coverlet 經 dotnet vstest，ADR-005） |
| 重建 sln | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/scripts/New-BackendSolution.ps1`（新增專案後加入 sln） |
| 禁用名稱掃描 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/scripts/Test-ForbiddenNames.ps1`（修改代碼註解或文件後、提交前執行；ADR-293） |
| 新增 migration | `dotnet ef migrations add <Module>_<Purpose> -p src/backend/MyERP.Migrations -s src/backend/MyERP.Api` |
| 套用 migration | `dotnet ef database update -p src/backend/MyERP.Migrations -s src/backend/MyERP.Api` |
| 前端安裝 / 建置 | PowerShell：`& ./tools/scripts/Invoke-Frontend.ps1 npm ci`、`& ./tools/scripts/Invoke-Frontend.ps1 npx ng build`（Node 24.21.0 可攜版，ADR-007；不要直接用系統 Node 22） |
| 前端測試 | `& ./tools/scripts/Invoke-Frontend.ps1 npx ng test --watch=false`（覆蓋率加 `--coverage`；輸出很長，可 `*> logs/fe-test.txt` 再搜尋 `Tests`） |
| E2E | PowerShell：首次 `& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npm ci`、`& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npx playwright install chromium`；執行 `& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npx playwright test`（自動 production 建置前端並啟動靜態伺服器；瀏覽器在 `.tools/ms-playwright`，ADR-009；見 docs/01-architecture/e2e.md） |
| 種子資料 | `dotnet run --project src/backend/MyERP.Api -- --seed`（只限 Development、冪等；帳號在 appsettings.Development.json 的 `SeedUsers`，ADR-023） |
| 真實 API E2E | PowerShell：`& ./tools/scripts/Invoke-RealApiE2E.ps1 [-NoBuild] *> logs/real-e2e.txt`（migration → 種子 → 啟動 API → `specs/real-api-*`；需 SQL Server 與 Redis） |
| 寫 AI 日誌 | `powershell -NoProfile -ExecutionPolicy Bypass -File tools/runner/Write-AiLog.ps1 -Module SD -Stage 測試 -Status OK -Message "..."` |
| 產生 SRS/SDS | 見 `tools/docgen/README.md`；重產後 `consistency-report.md` 必須 0 Error，並逐項確認 MASTER_PROMPT 15.9 第三方審查清單 |
| 需求重新編號 | 刪除／搬移需求、介面或資料表後：`& .tools/node-v24.21.0-win-x64/node.exe tools/scripts/renumber-requirements.mjs`（看 `.tools/renumber-plan.md` 後加 `--apply`；ADR-297） |

> 上表路徑在 Phase 0 建立骨架後，如有不同，AI 必須同步更新本檔與 `CLAUDE.md`（這兩個入口檔可由 AI 維護）。

## 硬性限制（摘要）

- 技術棧固定（MASTER_PROMPT 第 4 節）；不使用 Docker。
- 不得修改 `MASTER_PROMPT.md`、`tools/runner/Start-Runner.ps1`、`tools/runner/lib/`、`tools/runner/runner.config.json`。
- 不得提交 `docs/reference/`、`logs/`、密碼、金鑰、Token。
- 不得跨模組直接讀寫資料表；不得直接 UPDATE 庫存彙總或修改已過帳傳票。
- 全部測試通過才可 merge 到 `main`；不得刪除或削弱測試。
- 不使用 `DateTime.Now/UtcNow`（用 `IClock`）、不使用 `float/double` 處理業務數值、不使用 `System.Data.SqlClient`。
- 參考 `docs/reference/legacy-source/`（舊系統原始碼）只可理解業務規則，不得複製代碼。
- 需求 ID、介面編號、模組與子功能編號必須連續不跳號；新 ID 接續最後編號，不得預留空號；子功能要有真實名稱；每個模組同時要有功能需求與介面（未實作的寫規劃中介面）；全部介面仍為規劃中的模組（第二期未開發）不輸出到 SRS／SDS／需求總表，模組次序為第一期 1–7、第二期 8–15（MASTER_PROMPT 15.1 v1.17、ADR-298）；第一期模組內未開發的子功能／需求（登記在 `docs/05-doc-sources/undeveloped-functions.md`）與規劃中介面也不輸出，須用 renumber 工具 `--sub-last`／`--iface-last` 排在所屬模組最後（MASTER_PROMPT 15.1 v1.18、ADR-299）。
- SRS／SDS 來源（`docs/02-modules/*` 會輸出的表格、`docs/05-doc-sources/`）只寫美式英文；不得引用內部檔案、ADR、工作單元或文件產生器；不得描述雲端或外部網路存取（系統只限公司內網）；圖說只寫 `Figure <名稱>`，號碼由 DocGen 產生；SRS 不寫金額、價格、成本、預算或付款條款，不設 Budget Allocation 章節（MASTER_PROMPT v1.19、ADR-300）。

## Claude Code 補充

- 以 `-p` 無人值守模式執行，沒有人會回覆問題；不確定時寫 ADR 後繼續。
- 可用的 Skills / Plugins 以 MASTER_PROMPT 第 16 節為準；不存在時用最接近的方法並記錄於 ADR。
- 大型探索（例如閱讀參考文件、舊系統原始碼）優先使用 subagent，避免主上下文被佔滿。

## Skills（Codex 與 Claude Code 共用）

位置：Codex 讀 `.agents/skills/`，Claude Code 讀 `.claude/skills/`，兩處內容相同，修改時兩處同步。以下情況必須先使用對應 skill，並按其步驟執行：

| 情況 | Skill |
|---|---|
| 撰寫 test-plan、開始寫測試 | `myerp-test-scenarios` |
| 完成或修改前端畫面、模組 QA 工作單元 | `myerp-ux-review` |
| QA 回合中審查前端代碼、提交前端變更前 | `web-design-guidelines` |
| 測試失敗或錯誤原因不明、同一問題修正失敗一次以上 | `diagnosing-bugs` |

與 MASTER_PROMPT 衝突時，以 MASTER_PROMPT 為準：

- `diagnosing-bugs` 如要求執行 `setup-matt-pocock-skills`、建立 GitHub issue 或讀取 `CONTEXT.md`，略過該步驟；調查結果寫入該模組的 `optimization-log.md`，無法解決的寫入 `blocked.md`。
- `web-design-guidelines` 的建議如與 `docs/01-architecture/ui-conventions.md` 衝突，以 ui-conventions 為準，並在 QA 報告註明。
- 不得使用上表以外的 skills（包括使用者層級安裝的 agentdb、swarm、sparc、v3-* 等）。
- 不得自行安裝、更新或刪除 skills；認為需要時寫入 `change-requests.md`。