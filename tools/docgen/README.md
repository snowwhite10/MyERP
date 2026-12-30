# MyERP 文件產生器

`MyERP.DocGen` 依 `MASTER_PROMPT.md` 第 15 節，從 Markdown 單一來源建立 SRS、SDS、需求試算表、HTML 介面原型、PNG 截圖和一致性報告。實作使用 .NET 10 與 OpenXML；不需 Python。

## 執行

在 repo 根目錄執行：

首次截圖前先依 `AGENTS.md` 的 E2E 指令安裝 `tests/e2e` npm 套件及 Chromium；截圖使用 repo 內的 Node 24.21.0 與 `.tools/ms-playwright`。缺少套件或瀏覽器時產生器會報錯，不會把缺圖當作成功。

```powershell
dotnet build src/backend/MyERP.sln -c Debug
dotnet tools/docgen/MyERP.DocGen/bin/Debug/net10.0/MyERP.DocGen.dll --root .
```

若正式 DOCX 正在 Word 中開啟，可將同一批來源產出到獨立目錄，仍執行完整一致性檢查：

```powershell
dotnet tools/docgen/MyERP.DocGen/bin/Debug/net10.0/MyERP.DocGen.dll --root . --output .tools/docgen-isolated
```

`--output` 可用絕對或相對路徑；相對路徑從 repo 根目錄計算。所有產出都放進指定目錄，不改正式 `docs/99-output/`。隔離目錄 `.tools/` 已被 Git 忽略。檢查有 Error 時仍會建立報告，並以非零退出碼表示未通過。

Mermaid PNG 依圖源、固定的 npm lockfile／CLI、Node 與 Chromium 版本存於 `.tools/docgen-mermaid-cache/`。重跑隔離產出時會重用；來源或工具改變、快取不是有效 PNG 時重新渲染。失敗的渲染不寫入快取；清除 `.tools/docgen-mermaid-cache/` 可強制全部重畫。

加入 `--connection '<SQL Server 連線字串>'` 後，SDS 4.1 欄位表會直接從資料庫 `INFORMATION_SCHEMA` 產生，一致性檢查也會比對 SRS 4.3 與實際資料表。不提供連線時仍產出文件空殼，但報告會有 `SCHEMA_NOT_CHECKED` 警告。SQL Server 連線錯誤或任何一致性 `Error` 會使程式以非零代碼結束；`Warning` 不阻擋骨架產出。不要把含機密的連線字串寫入 repo。

WU-P0-035（2026-10-27）真實 SQL 驗證：舊查詢逐欄以相關 `INFORMATION_SCHEMA` 子查詢取 PK/FK，1211 欄的資料庫在 45 秒內仍逾時；改由 `sys.indexes`／`sys.index_columns`／`sys.foreign_key_columns` 取得實際鍵資訊，仍以 `INFORMATION_SCHEMA.COLUMNS` 輸出 SDS 欄位。相同資料庫查詢約 0.7 秒；帶 `--connection` 的完整隔離產出 0 Error／573 Warning。出貨表 `REQ_DS43.86–87` 與真實 `sal_delivery`／`sal_delivery_line` 一致；剩餘警告屬其他來源待補。回歸測試在設定 `MYERP_DOCGEN_TEST_CONNECTION` 時連真實 SQL，檢查兩表、PK/FK、`decimal(19,6)` 與排除 migration 表；不設定時讓無 SQL 的 CI 維持可執行。

| 類別 | WU-P0-035 情境與結果 | 層級 |
|---|---|---|
| 正常、邊界 | 1211 欄內 20 秒讀完；檢查新增兩表、主鍵、同公司明細 FK、六位數量精度；排除 `__EFMigrationsHistory` | I，通過 |
| 重複與衝突、部分結果 | 只讀單次 schema 快照，沒有代碼重複、批次局部寫入；不適用 | 不適用 |
| 權限、狀態、關聯 | 使用連線身分唯讀 metadata；無公司業務狀態；PK/FK 關聯實測 | I，通過 |
| 錯誤、檔案 | SQL 不可連線或逾時應非零退出；完整產出 0 Error，缺來源 Warning 保留；無匯入檔 | CLI、I |

輸出在 `docs/99-output/`：`MyERP_SRS.docx`、`MyERP_SDS.docx`、`MyERP_Requirements.xlsx`、`consistency-report.md`、`prototypes/index.html` 及各介面的 HTML 與 PNG 原型。這些檔案由程式重建，不要手動修改。Word 封面保留人員與合約佔位符；敘述來源尚未建立時會在章節內標 `[Pending]`，並於報告列出缺少的檔案。

目錄（2026-12-30）：Word 在開檔時更新目錄，會早於長文件排版，令頁碼全部變成 1。因此 DocGen 最後以本機 Microsoft Word 唯讀開啟 SRS／SDS，排版後讀取頁碼（`Word/WordPagination.cs`），再把目錄寫入檔案並移除「開檔時更新」（`Word/TableOfContentsPages.cs`）。沒有安裝 Word 時報告會有 `TOC_NOT_PAGINATED` 警告，該檔案不可交付。人手修改內容後，在 Word 完整排版後（捲到最後一頁）按 F9 更新目錄。

## SRS 4.5 介面原型（WU-P0-033）

`prototypes/index.html` 和 `4.5.1.<模組>.<介面>.html` 完全依 SRS 4.4 的 `OrderedInterfaces` 產生；每頁的規格項目按 `REQ_IO_A` 順序排列。檔名只用固定編號，來源文字經 HTML 轉義。無項目的介面保留明確空狀態；重新產出時清理已移除介面的舊 HTML／PNG。Playwright 以英文亮色、1280 像素寬及全頁截圖產生同名 PNG，SRS 4.5 按 4.4 同序內嵌並加 `Figure 4.5.1.<模組>.<介面>` 圖說；缺圖或截圖失敗即停止產出。這些是規格線框，並非實際系統畫面；SDS 4.2 的實際畫面仍須另行驗收。

WU-DOC-P1-PROTO（2026-12-21，ADR-289）起：`docs/05-doc-sources/ui-shots/system/<模組>.<介面>-normal-light-en.png` 存在的介面，SRS 4.5 直接嵌入該實際畫面，`prototypes/` 不再產生該介面的 HTML／PNG（重產時自動刪除）。其餘介面的 HTML 為版面式線框（`Generation/WireframeLayout.cs`）：依 4.4 Item 的「(Type)」後綴畫出頁首、側欄、標題列、工具列、篩選列或雙欄表單、表格（操作欄、分頁）、提示框、面板、對話框與頁尾按鈕；`Select …` 介面畫成模態對話框。控件帶 4.4 項目序號，頁底圖例列出項目、REQ_IO ID 與用途。`index.html` 仍列出全部介面並註明「real screenshot」或「wireframe」。補拍實際畫面後重產即可改用實際畫面。

> 上段「直接嵌入實際畫面」已由 ADR-295 撤回，見下方「SRS 4.5 全部用灰階線框」。

WU-DOC-P1-WIREFRAME（2026-12-23，ADR-291）起：線框按介面類型（`WireframeLayout.KindOf`：列表頁、建立／編輯頁、明細頁、對話框）畫完整版面，外觀對齊實際系統（白色側欄與頂部列）。`WireframeDataResolver` 以 REQ_F 重疊與名稱字詞選出 SRS 4.3 資料表，帶 `--connection` 時以實際欄位（略去技術與稽核欄）補足表單欄位、表格欄與明細行，`WireframeSamples` 產生固定英文示意值；無連線時只用標準版面。只有 4.4 項目帶編號，補足元素不編號並在圖例說明來源表。`n
WU-DOC-P1-SDS-UI（2026-12-21）起：SDS 4.2 按同一 `OrderedInterfaces` 次序，對有實際亮色畫面的介面嵌入該圖（`Figure 4.2.1.<模組>.<介面> <名稱>`），同名 `-normal-dark-en.png` 存在時另附 `(Dark mode)` 圖；未擷取的介面寫斜體「Planned: …」說明並指向 SRS `Figure 4.5.1.<模組>.<介面>` 原型，不再留 `[Pending]`。2026-12-21 帶 DB 重產：80 介面嵌圖（63 附暗色）、120 介面 Planned，0 Error。

| 類別 | 情境與驗證 | 層級 |
|---|---|---|
| 正常 | 亂序輸入時仍按 SRS 4.4 的模組／介面編號產生索引與頁面；頁內項目按編號排列 | U、隔離產出 |
| 邊界 | 介面沒有項目時顯示明確說明；標題與項目含 HTML 字元時安全轉義 | U |
| 重複與衝突 | 重複介面編號由既有 `DUPLICATE_ID` 一致性檢查報錯；重新產出時舊頁面清除 | U、既有檢查 |
| 部分結果 | 個別介面沒有項目時其餘介面仍產生；資料批次變更不適用 | U |
| 權限、狀態、關聯 | 離線唯讀文件，沒有登入、公司權限、單據狀態或資料關聯 | 不適用 |
| 錯誤、檔案 | 輸出目錄無法寫入時 DocGen 以非零碼失敗；來源缺項的畫面明示缺項，不假稱有實際 UI | U、執行時檢查 |

WU-P0-033b 截圖與嵌圖情境（基礎文件工具，沒有業務 REQ_F；對應 MASTER_PROMPT 15.5 的 SRS 4.5）：

| 類別 | 情境與驗證 | 層級 |
|---|---|---|
| 正常 | 亂序來源仍按 4.4 次序嵌入 PNG；圖說、檔名及一致性介面次序相同 | U、隔離產出 |
| 邊界 | 零介面時無截圖；無項目介面保留明確空狀態；長頁以全頁截圖 | U、隔離產出 |
| 重複與衝突 | 來源重複介面由既有一致性檢查處理；移除介面後清除其舊 HTML／PNG | U |
| 部分結果 | 缺任一 PNG 或 Playwright 失敗即整次產出失敗，不交付部分成功的 SRS | U、執行時檢查 |
| 權限、狀態、關聯 | 離線公開規格文件，無登入、公司範圍或業務狀態；4.4／4.5／SDS 4.2 次序由同一來源檢查 | 不適用、U |
| 錯誤、檔案 | 缺瀏覽器、壞 PNG、不可寫目錄、錯誤頁數須明確失敗；SQL 未連線另標 schema 警告 | U、執行時檢查 |

## 輸出語言、禁用名稱與截圖佔位檢查（WU-DOC-P1-LANG-CHECK）

產出三份正式文件後，`OutputTextChecker` 重新開啟 DOCX／XLSX 掃描全部文字（DOCX：文件標題屬性、內文全部段落含表格儲存格與圖說、頁首頁尾；XLSX：工作表名稱與每個儲存格），以 Error 回報：

| 代碼 | 規則 | 來源 |
|---|---|---|
| `OUTPUT_CJK` | 任何 CJK 字元：統一表意文字（含擴充、相容區）、部首、CJK 符號與標點、假名、注音、諺文、全形／半形字元（例如「（」「；」「、」「～」「／」） | CR-H10、MASTER_PROMPT 第 15 節 |
| `OUTPUT_FORBIDDEN_NAME` | 內部參考系統名稱的各種寫法（英文名中間可有空白、`-`、`_`，含中文簡繁與拼音），不分大小寫 | CR-H14 |
| `OUTPUT_PENDING_SCREENSHOT` | SRS 4.5 或 SDS 4.2（含子章）中以 `[Pending]` 開頭的段落 | 實際截圖／原型驗收 |

同一章節（最近的 Word 標題）或同一工作表欄的命中合併為一項，訊息列出總數、前五個段落序號或儲存格位置及首個片段；位置欄為 `<檔名> § <章節或工作表欄>:<段落序號>`。圖片內文字（Mermaid、原型 PNG）不掃描，須由來源清理。

| 類別 | 情境與驗證 | 層級 |
|---|---|---|
| 正常 | 純英文文件（含 em dash、省略號、項目符號、重音字母）無問題 | U |
| 邊界 | 只有全形標點、半形片假名、擴充 B 表意文字仍報錯；標題前（封面）及文件標題屬性亦檢查；「4.21」不誤當「4.2」子章；超過五個位置只列五個並保留總數 | U |
| 重複與衝突 | 同段同時有 CJK 與禁用名稱時兩個代碼各報一次；同章多段合併為一項 | U |
| 部分結果 | 只有部分章節或部分工作表欄命中時只報該處，其他乾淨部分不報 | U |
| 權限、狀態、關聯 | 離線唯讀文件檢查，無登入、公司或單據狀態；不適用 | 不適用 |
| 錯誤、檔案 | null 串流拋 ArgumentNullException；任何 Error 令 DocGen 以非零碼結束；工作表名稱含 CJK 亦報錯 | U、隔離產出 |

2026-12-21 對現行來源隔離產出：349 Error（`OUTPUT_CJK` 125 項、`OUTPUT_FORBIDDEN_NAME` 24 項、`OUTPUT_PENDING_SCREENSHOT` 200 項），由 WU-DOC-P1-LANG-FIX 及 WU-DOC-P1-SDS-UI 清理。

## Markdown 來源

### SDS 4.1 ER diagrams

DocGen outputs every `erDiagram` block of `docs/02-modules/*/data-structure.md`, except blocks that contain `%% undeveloped REQ_F411M.S` (ADR-307). Remove the marker together with the row in `undeveloped-functions.md` when the function is delivered.

### SRS 4.1 use case diagrams

`docs/05-doc-sources/srs/usecases/general.md` supplies the general diagram (Phase 1 modules only; Phase 2 modules are named in one sentence). Each `module-NN.md` supplies the diagram directly below the corresponding 4.1.1 module heading; modules with more than 10 sub-functions, and Settings with its two primary actors, use numbered `module-NN-part-XX.md` diagrams. All of them are generated from the functional requirement tables with `powershell -NoProfile -ExecutionPolicy Bypass -File tools/docgen/New-UseCaseSources.ps1`; do not edit them by hand. Named fallbacks cover design-stage modules without a sub-function table. An approval use case is drawn only when a requirement description contains the verb "approve". The diagrams describe intended access; server permissions and company scope remain authoritative.

Each source holds a fenced `usecase` block (ADR-292). `Word/UseCaseDiagram.cs` lays it out as UML (system boundary, stick-figure actors, ellipses, associations, dashed «extend» arrows) and `Word/UseCaseRenderer.cs` converts the SVG to PNG with the pinned offline Playwright Chromium through `tests/e2e/render-svg.mjs`; results share the diagram cache.

| Line | Meaning |
|---|---|
| `system <name>` | Title of the system boundary |
| `actor left\|right <id> <label>` | Actor outside the boundary, on that side |
| `case left\|right <id> <label>[\|<note>]` | Use case in that column, top to bottom in source order; optional small second line |
| `link <actor> <case>` | Association; both must be on the same side |
| `extend <right case> <left case>` | The right use case extends the left one and is placed on its row |

Unknown lines or IDs, duplicate IDs, an actor without a use case and labels that do not fit stop the generation. Keep actors in the same order as their use cases so that lines do not cross.

- 模組資料：`docs/02-modules/<module>/requirements.md`、`data-structure.md`、`ui-spec.md`、`test-plan.md`。解析器依表頭辨認資料，額外欄位可保留。
- 敘述章節：`docs/05-doc-sources/srs/` 與 `sds/`。預期檔名由產出後的 `MISSING_SOURCE` 清單指出。這些檔案的 Markdown 標題當作普通段落，Word 章節編號由產生器控制。
- 敘述章節的清單（WU-DOC-P1-LIST-NUMBER，2026-12-24）：以空行分隔的同類項目（`1.`／`-`）仍視為同一清單，編號清單沿用來源首項號碼並連續遞增；中間夾段落、標題或改用另一類清單才結束。不支援巢狀清單與縮排續行。
- 非功能指標：`docs/01-architecture/architecture.md` 或 `docs/05-doc-sources/srs/ch4-2-*.md` 中含 `REQ_NF` 的表。
- 參考對照：`docs/00-management/reference-notes.md` 第 5–7 節；只供一致性檢查，不輸出到 SRS、SDS 或需求總表（ADR-288）。

主要表頭：

| 用途 | 必要表頭 | 常用附加欄位 |
|---|---|---|
| 子功能 | `Sub-function No.`、`Sub-function` | |
| 功能需求 | `Requirement ID`、`Description` | `Version`、`Author`、`Acceptance Criteria`（只供閱讀，不輸出，ADR-288） |
| 資料結構 | `Requirement ID`、`Table Name` | `Description`、`Related REQ_F` |
| 介面 | `Interface No.`、`Interface` | `Related REQ_F` |
| 介面項目 | `Requirement ID`、`Item` | `Description`、`Purpose`、`Format`、`Valid Range`、`Related I/O`、`Related REQ_F` |
| 測試案例 | `Test Case ID`、`Related REQ_F` | `Description`、`Status` |

所有 ID 使用 `MASTER_PROMPT.md` 第 15.2 節規則。正式來源逐步加入時，追溯矩陣會連結需求、資料表、介面、測試；一致性報告檢查重複 ID、未定義引用、介面次序、資料表差異及 BlueWhale 對照進度。

測試：`dotnet test --project tests/backend.unit/MyERP.DocGen.Tests/MyERP.DocGen.Tests.csproj`。

清單測試（`MarkdownListTests`，WU-DOC-P1-LIST-NUMBER）：DOCGEN-LIST-001 空行分隔的編號項目為同一清單；002 沿用來源首項號碼；003 段落或另一類清單結束清單；004 尾隨空行不吞掉後面的標題；005 Word 輸出連續編號 1.／2.／3.。

## Mermaid 圖

敘述來源的 `mermaid` 程式碼區塊會轉成 PNG 內嵌至 SRS／SDS；圖後一段以 `Figure ` 開頭的文字會套用圖說樣式。產圖使用 `tests/e2e/package-lock.json` 固定的 Mermaid CLI、repo `.nvmrc` 指定的可攜 Node，以及 `.tools/ms-playwright` 的 Chromium。首次使用先執行：

```powershell
& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npm ci
& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npx playwright install chromium
```

圖語法錯誤、空圖或渲染逾時使 DocGen 回非零碼；不會把佔位文字當成成功。圖形來源和圖說均保留在 `docs/05-doc-sources/`，可在隔離輸出目錄重新生成。SRS 4.6.2 的依賴圖只顯示里程碑順序；正式甘特圖仍需核准日期與工期。

SDS 4.1 的 ER 圖來自 `docs/02-modules/<module>/data-structure.md` 的 `mermaid`／`erDiagram` 程式碼區塊，按 SRS 固定模組順序、各檔內來源順序編為 Figure 4.1.1 起的連續圖說。流程圖不納入 ER 圖；即使未提供 SQL 連線，仍可產生 ER 圖，但欄位表與 schema 一致性結論必須等實際資料庫連線。

WU-P0-034 圖像快取情境（基礎文件工具，沒有業務 REQ_F；對應 MASTER_PROMPT 15.8 的重複產出）：

| 類別 | 情境與驗證 | 層級 |
|---|---|---|
| 正常 | 同圖源及工具版本再次產出時命中快取，圖片內容一致 | U、隔離產出 |
| 邊界 | 空圖源拒絕；無 PNG 簽名或過短快取重新渲染 | U |
| 重複與衝突 | 圖源或工具指紋不同各自重畫，不取舊圖 | U |
| 部分結果 | 某圖渲染失敗不快取；其他已完成圖片可重用，整次文件仍失敗 | U |
| 權限、狀態、關聯 | 離線文件工具沒有用戶／公司授權或業務單據狀態；輸出目錄權限由檔案系統處理 | 不適用 |
| 錯誤、檔案 | 渲染失敗或快取不能寫入明確失敗；壞快取重畫，不把部分產出當作完整報告 | U、隔離產出 |

WU-P0-032 測試情境（`DocumentGenerationTests.SdsDatabaseDesign_EmbedsErDiagramsInModuleAndSourceOrderWithoutSchema`）：

| 類別 | 情境與驗證 | 層級 |
|---|---|---|
| 正常 | 兩模組多張 ER 圖內嵌成 PNG，圖說依模組與來源順序連號 | U、隔離產出 |
| 邊界 | 未連 SQL 時仍有 ER 圖，欄位表保留未讀 schema 說明；無 ER 來源時顯示明確佔位 | U |
| 重複與衝突 | 同模組多圖不覆蓋、不同模組同序號不衝突；資料庫併發修改不適用於文件產生 | U |
| 部分結果 | 缺少某模組 ER 圖時其餘圖照來源順序產生；批次資料變更不適用 | U |
| 權限、狀態、關聯 | DocGen 是離線文件產生器，沒有用戶／公司授權或業務單據狀態；來源關聯由既有一致性檢查負責 | 不適用 |
| 錯誤、檔案 | Mermaid 渲染錯誤應使產生失敗，不得把圖說當成成功；非 ER Mermaid 區塊不納入 | U、隔離產出 |

## SRS 4.5 全部用灰階線框（WU-DOC-P1-SRS-PROTO-ONLY、ADR-295）

SRS 4.5 是需求階段的原型，SDS 4.2 是實際系統畫面，兩者不得用同一張圖。SRS 4.5 全部介面使用 DocGen 線框圖，不讀取實際截圖。

- 版面來源：`docs/05-doc-sources/ui-shots/layout/<模組>.<介面>.json`，由 `Capture-RealUiShots.ps1 -Layout [-Batch …]` 產生。它沿用截圖腳本的頁面與步驟，但不截圖、不改動 `ui-shots/system/`，只以 `tests/e2e/extract-ui-layout.mjs` 讀出可見元件（文字、輸入框、按鈕、表格、區塊、圖表）的種類、位置、標籤與示範值；表格最多 5 列；出現 CJK 文字即失敗。單一介面重取：設定 `MYERP_DOC_SHOT_ONLY=2.4,8.2` 並加 `-NoBuild`。前端畫面改版後要重取版面再重產文件。
- 繪製：`Generation/WireframeScreen.cs` 按相同位置畫成灰階線框，圖表與圖片畫成交叉框，側欄簡化為模組群組。4.4 項目編號按控件類型與名稱字詞對應；對應不到的項目（多為其他狀態）在圖例註明「not marked in this view」。
- 沒有版面資料的介面（planned-interfaces.md）用 ADR-291 標準版面。
- 檢查：`InterfaceImageChecker` 以 SHA-256 比對 SRS 4.5 與 SDS 4.2 的全部內嵌圖片，相同即報 `OUTPUT_UI_IMAGE_SHARED`（Error）。

## 文件截圖示範資料（WU-DOC-P1-DEMO-DATA、ADR-290）

`tools/docgen/Capture-RealUiShots.ps1 [-NoBuild] [-Reset] [-Layout] [-Batch all|sys|lists|fi|md|bi|sd|forms|dialogs|none]`（`-Reset` 先以 dry run 確認庫名後刪除並重建示範庫，ADR-294） 只使用獨立的英文示範資料庫 `myerp_demo`（`-Database` 只接受 `myerp_demo*`），不碰共用開發庫 `myerp`：套用 migration → 以 `Seed:Language=en` 執行種子（英文馬來西亞公司 MY01、本位幣 MYR、分店、部門、角色、單號規則、幣別、科目）→ 啟動 API（Redis database 1）→ `tests/e2e/seed-demo-data.mjs` 經 API 冪等載入英文示範資料 → 擷取。`-Batch none` 只建立／補齊示範資料。示範資料只可用英文虛構名稱，不得使用 E2E 隨機名稱或中文；DocGen 無法讀圖內文字，重拍後須逐張目視並在進度記錄張數。

示範單據（WU-DOC-P1-DEMO-DATA-b）：`seed-demo-data.mjs` 在主檔之後經 API 建立 2026-11～12 月的 PUR（請購 6、詢價 5、採購訂單 10、收貨 8、退貨 4、採購發票 5）、INV（期初 5 批、其他入庫／出庫／調撥各 6、組裝／拆卸各 5、盤點 5）與 SD（價格規則 13、信用額度 12、報價 8、訂單 10、出庫 7、發票 5、退貨 4）。大多數單據經正常送審／過帳規則（無審批流程時即核准；有流程時以種子用戶核准），每類保留 1–2 張草稿供編輯頁擷取。冪等方式：各模組在其第一個列表仍為空時才建立（期初→採購→庫存→銷售→盤點），重跑「Created: nothing new」。中途失敗時以 `dotnet ef database drop`（`ConnectionStrings__MyErp` 指向 `myerp_demo`，先 `--dry-run` 確認庫名）刪除示範庫後重跑 `-Batch none`。寫入受 API 限流時腳本按 `Retry-After` 等待後重試，不放寬限流設定。

## SDS 4.2 每個介面都有圖（WU-DOC-P1-SDS-ALL-SHOTS）

`-Batch dialogs` 擷取從列表頁開啟的建立／編輯表單、對話框（選擇、聯絡人、匯入、匯率、稅率、權限等）與次要頁面：開啟頁面後依序點擊開啟按鈕，等表單或對話框出現、載入圖示消失後截圖，不保存、不確認（7.66 確認框拍完即離開）。對話框只截可視範圍（遮罩只蓋可視範圍，整頁截圖下方會露出未變暗的頁面）。

SDS 4.2 每個介面都內嵌圖片：有實際亮色截圖就用；`docs/05-doc-sources/ui-shots/planned-interfaces.md` 表中列出的未實作介面嵌入另行渲染、頂部有「Planned interface」橫幅的線框圖（`prototypes/4.2.1.<模組>.<介面>.png`），圖說為「Figure 4.2.1.x.y 名稱 (Wireframe – planned interface)」；其他沒有截圖的介面只寫 Missing 說明，`OutputTextChecker` 報 `OUTPUT_UI_IMAGE_MISSING`（Error，SRS 4.5／SDS 4.2 第 5 級介面標題之後到下一標題之前沒有圖片）。介面實作並擷取後，從 planned 表刪除該列。

ADR-298（MASTER_PROMPT 15.1 v1.17）起：全部介面都在 planned 表的模組（第二期未開發）由 `DocumentScope.Documented` 在載入後整個去掉，不輸出 SRS 2.2／4.1.1／4.4／4.5、SDS 4.1 ER 圖／4.2、需求總表與原型；需求保留在 `docs/02-modules/` 作草稿，模組第一個介面移出 planned 表後自動輸出。

ADR-299 起：已開發模組內的規劃中介面（planned 表）及其 REQ_IO 項目也不輸出，SDS 4.2 的 planned 線框因此不再出現；`docs/05-doc-sources/undeveloped-functions.md` 第一欄列出的子功能（`REQ_F411M.S`）或需求（`REQ_F411M.S.Q`）同樣去掉，子功能的需求全去掉時子功能也去掉。相關需求全部未開發的 REQ_DS43 也不輸出（ADR-308）；與已開發功能共用的資料表照常輸出，只移除指向這些需求的追溯；只驗證這些需求的測試案例不列入追溯。未開發的子功能與介面必須排在所屬模組最後，未開發的資料表排在全部資料表最後（`renumber-requirements.mjs --sub-last 5.13,6.3 --iface-last 7.69 --ds-last 150,151` 以目前編號指定），否則 `NUMBERING_GAP` 報 Error。

## 第三方文件審查檢查（ADR-297）

MASTER_PROMPT 15.9 的驗收清單中可自動判斷的項目由 DocGen 以 **Error** 報告（`consistency-report.md`），有 Error 不得提交輸出文件：

| Code | 檢查 |
|---|---|
| `NUMBERING_GAP` | 模組、子功能、REQ_F 序號、介面、REQ_IO 項目、REQ_DS43、REQ_NF 每層由 1 連續，不得跳號 |
| `MISSING_SUBFUNCTION` | 每個子功能都要在 `requirements.md` 的 `| Sub-function No. | Sub-function |` 表有真實名稱 |
| `MODULE_SECTION_MISMATCH` | 模組必須同時有功能需求與介面；SRS 4.1.1、4.4.1、4.5.1 與 SDS 4.2.1 的模組清單相同 |
| `HEADING_SEQUENCE`／`HEADING_LEVEL`／`HEADING_PLACEHOLDER` | 標題不跳號、層級等於編號深度、沒有 `Function N`／`Module N` 佔位標題 |
| `OUTPUT_FIGURE_NUMBER` | 章節 X 下第 n 張圖為 `Figure X.n` |
| `OUTPUT_INTERNAL_REFERENCE` | 不得引用 MASTER_PROMPT、`docs/` 路徑、`.md` 檔、ADR、工作單元、進度記錄、ai-runner、文件產生器 |
| `OUTPUT_SPELLING_VARIANT` | 英式拼寫（authorised、behaviour、colour…），全文用美式 |
| `OUTPUT_EXTERNAL_ACCESS` | internet、cloud、公開存取等字眼；系統只在公司內網使用 |

圖說由 `WordDocumentWriter.Caption` 自動編號：來源與產生器只寫 `Figure <名稱>`（已有號碼也會被改寫），編號為最近標題的號碼加流水號，換標題重新計算。

開發用功能（`DEV-` 內部 ID，例如種子資料）不分配 SRS 編號，不會輸出。

### 重新編號

刪除、合併或搬移需求、介面或資料表後執行：

```powershell
& .tools/node-v24.21.0-win-x64/node.exe tools/scripts/renumber-requirements.mjs            # 只產生 .tools/renumber-plan.md（開發用子功能可加 --internal <模組>.<子功能>=DEV-XXX 移出需求集）
& .tools/node-v24.21.0-win-x64/node.exe tools/scripts/renumber-requirements.mjs --apply
```

工具由模組來源計算新舊對照，改寫全部受版控文字檔中的 ID、章節引用、介面編號、截圖與版面檔名（不改 MASTER_PROMPT、`docs/reference/`、`docs/99-output/` 與 DocGen 測試資料；BlueWhale 對照表只改 MyERP 欄）。編號已連續時再執行不會有變更。之後更新 `state.json` 的 `idCounters`，重產文件並確認 0 Error。
