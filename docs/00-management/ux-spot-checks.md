# 第一期緩衝期 UX 抽查

## WU-FI-OC-604-RESPONSIVE — 6.4 窄版其他收款列表（2026-12-20T11:29:42+08:00）

- 依 FI `ui-spec.md` 6.4 審查 1024／768px 英文亮暗正常有資料。初查 1024px Search 留首列、Reset 獨自換到第二列（P3），英文搜尋範圍提示在 260px 欄內截斷（P3）。兩鈕改同一 flex 群組，搜尋欄擴至 320px；保留表格內捲動與有資料才出現的提示。空列表、搜尋無結果、500、日期範圍錯誤及重試沿既有 FI-OC-UI-102；唯讀篩選沒有 409／422、批次部分成功／略過情境。本輪未重拍無權限或逾時。
- 臨時 Playwright 1/1 量測修後四組：頁面水平溢出 0、表格內可捲、付款人欄 210px、`999,999,999,999,999.9999 TWD` 完整、Search／Reset 同列；鍵盤 Enter 搜尋和重設的 URL 與 API query 一致。既有 FI-OC-UI-101 1/1（含前端 production 建置）；後端 Debug 0 警告／錯誤。臨時 spec 與既有六張重拍差異已撤回，第一期未新增正式測試。
- `tests/qa/FI/screenshots/6.4-responsive-{1024,768}-{light,dark}-en.png` 四圖逐張目視：英文搜尋提示、捲動引導、付款人與亮暗文字可讀，篩選列不重疊。清單 C2、D1～D2、E1～E3：P1 0、P2 0、P3 2 已修。Web Interface Guidelines 覆核 `other-collection-page.ts:57–94,113`：原生 form／button、輸入標籤、可見焦點、URL 篩選與表內捲動均符合；沒有新增問題。

## WU-FI-SETL-629-RESPONSIVE — 6.29 窄版收款核銷列表（2026-12-20T11:19:59+08:00）

- 依 FI `ui-spec.md` 6.29 覆核 1024／768px 英文亮暗正常有資料。初查 1024px Search 在首列、Reset 孤立下一列（P3）；768px 金額、狀態及操作需表格內捲，畫面卻無提示（P2）。兩鈕改同一 flex 群組，加入只在有資料時顯示的三語捲動提示。空列表、搜尋無結果、500 及重試沿既有 FI-SETL-UI-101；唯讀篩選的 409、422、部分成功、全部略過不適用。此輪未重拍無權限與逾時。
- 臨時 Playwright 1/1 量測 1024／768px 亮暗四組：頁面無水平溢出、表格內可橫捲、客戶欄 210px、大額與幣別同列，Search／Reset 均同列；鍵盤焦點加 Enter 操作的列表資料與 API query 一致，捲至右端可見金額及操作。既有 FI-SETL-UI-101 1/1（含前端 production 建置），後端 Debug 0 警告／錯誤；臨時 spec 撤回，未新增正式測試。
- `tests/qa/FI/screenshots/6.29-responsive-{1024,768}-{light,dark}-en.png` 四張重拍逐張目視：提示亮暗可讀、欄位與篩選列不重疊、頁面無橫向溢出。清單 C2、D1～D2、E1～E3：P1 0、P2 1 已修、P3 1 已修。Web Interface Guidelines 覆核 `collection-settlement-page.ts:47–92,151`：表單標籤、原生按鈕、可見焦點、表格內捲均符合；瀏覽器 URL 未保存篩選狀態屬導覽 P3，列第二期 `WU-FI-SETL-629-URL`。

## WU-FI-COLL-626-RESPONSIVE — 6.26 窄版收款列表（2026-12-20T11:10:51+08:00）

- 依 FI `ui-spec.md` 6.26 覆核 1024／768px 英文亮暗正常列表。接續前輪臨時截圖發現：右側金額、未核銷、狀態與操作需要表格內捲，但無引導（P2）；1024px Search 留首列而 Reset 孤立第二列（P3）。新增有資料時才出現的三語捲動提示，兩鈕以同一 flex 群組換行。空列表與搜尋無結果不顯示提示；唯讀篩選的 409、422、部分成功及略過不適用。本輪未重拍 500、逾時與無權限；既有 6.26 UX 圖及測試已涵蓋代表狀態。
- 臨時 Playwright 1/1 量測四組均無頁面水平溢出，表格內可捲、客戶／資金帳戶最小 210px、金額格內不截斷、Search／Reset 同列且提示可見；以 Enter 觸發 Search／Reset，核對 API URL 篩選值與顯示行數。既有 FI-COLL-UI-101 1/1（含前端 production 建置），後端 Debug 0 警告／錯誤；臨時 spec 撤回，第一期未新增正式測試。
- `tests/qa/FI/screenshots/6.26-responsive-{1024,768}-{light,dark}-en.png` 四圖逐張目視：篩選列不重疊、客戶與資金帳戶單行、捲動提示亮暗可讀，頁面無水平溢出。按清單 C2、D1～D2、E1～E3：P1 0、P2 1 已修、P3 1 已修。Web Interface Guidelines 覆核 `collection-receipt-page.ts:45–64,124`：原生 form／button、標籤、可見焦點、表格內捲與狀態提示均符合；無新增問題。

## WU-FI-PSET-615-FILTER-ACTIONS — 6.15 篩選操作成組換行（2026-12-20T07:01:44+08:00）

- 依 `REQ_IO_A6.15.1` 修正 1024px 英文 Search 留首列、Reset 孤立第二列：兩鈕置於同一 flex 群組，1024px 一起換行，768px 同列位於 To 後；DOM 順序及原生 submit／button 語意保留。空列表、搜尋無結果、422、過帳成功、500 沿既有 FI-PSET-UI-101 覆核；唯讀篩選沒有部分成功／全部略過情境。無權限與逾時本輪未重拍。
- 臨時 Playwright 1/1 量測 1024／768px 英文亮暗的兩鈕同列、群組範圍、頁面無水平溢出；核對 DOM 順序、Search→Reset 的 Tab 焦點及 Enter 對 URL 篩選／清除的結果。首次臨時測試從日期欄推算 Tab 路徑失敗，改為檢查 DOM 順序及操作鈕實際焦點後通過；臨時 spec 撤回，未新增正式測試。既有 FI-PSET-UI-101 1/1（含前端 production 建置），後端 Debug 0 警告／錯誤。
- `tests/qa/FI/screenshots/6.15-filter-actions-{1024,768}-{light,dark}-en.png` 四圖逐張目視：亮暗可讀、篩選欄與操作無重疊、表格僅內部橫向捲動。依清單 C2、D1～D2、E1～E3：P1／P2／P3 0。Web Interface Guidelines 審查 `payment-settlement-page.ts:63–77,179`：原生 form／button、可見焦點、輸入標籤、URL 篩選狀態符合；本輪無新增問題。

## WU-FI-PSET-615-RESPONSIVE — 6.15 窄版付款核銷列表（2026-12-20T06:52:00+08:00）

- 依 FI `ui-spec.md` 6.15 抽查 1024／768px 英文亮暗正常有資料。既有 FI-PSET-UI-101 涵蓋空列表、422 逐行拒絕、過帳成功、500 與資料一致；無權限、逾時及其他語言此輪未重拍。唯讀列表的驗證、409、部分成功、全部略過不適用。
- 臨時 Playwright 量測四組視口／主題均無頁面水平溢出、供應商欄 210px、金額 `600.5 TWD` 同列、表格可內捲；Search／Reset 可 Tab 聚焦與 Enter 操作，URL 篩選及重設與顯示資料一致。初查發現 P2：1024px Submit 在右緣截斷、768px 金額與操作在右側，但沒有捲動提示。依 6.7／6.10 模式加有資料時才顯示的三語捲動提示，說明金額、操作、狀態及傳票；空列表不提示。
- 修後 `tests/qa/FI/screenshots/6.15-responsive-{1024,768}-{light,dark}-en.png` 四圖逐張目視：提示在亮暗模式可讀，供應商單行，金額完整，頁面無重疊或水平溢出。1024px Reset 單獨換到第二列屬 P3，列 `WU-FI-PSET-615-FILTER-ACTIONS`。清單 C2、D1～D2、E1～E3：P1 0、P2 1 已修、P3 1 待做。
- 臨時 Playwright 1/1 與既有 FI-PSET-UI-101 1/1（含前端 production 建置）通過；臨時 spec 已撤回，既有截圖重拍差異已還原，第一期未新增正式測試。Web Interface Guidelines 審查 `payment-settlement-page.ts:63–132,177`：原生 form／button、輸入標籤、可見焦點、URL 篩選狀態與表格內捲動符合；本輪 P2 提示已補。無 migration 或後端產品碼變更。

## WU-FI-PP-607-RESPONSIVE — 6.7 窄版付款列表（2026-12-20T06:42:18+08:00）

- 依 FI `ui-spec.md` 6.7 抽查 1024／768px 英文亮暗正常有資料狀態。空列表、搜尋無結果、500、付款科目未設定警告已由既有 FI-PP-UI-101 涵蓋；此輪未重拍無權限、逾時或其他語言。6.7 為唯讀列表，建立成功、409／422、部分成功與全部略過不適用。
- 臨時 Playwright 1/1：四組視口與主題均無頁面水平溢出，表格本身可橫向捲動，Search／Reset 均在可視區且以鍵盤 Enter 執行並核對 URL 和請求；單據連結可聚焦。臨時 spec 已撤回，第一期未新增正式測試。既有 FI-PP-UI-101 1/1（含前端 production 建置、正常／空列表／搜尋無結果／500／重試），後端 Debug 建置 0 警告／錯誤。
- `tests/qa/FI/screenshots/6.7-responsive-{1024,768}-{light,dark}-en.png` 四圖逐張目視：篩選欄、操作鈕不重疊；1024px 表格首屏顯示付款與未核銷金額，768px 後段欄位透過表內捲動可達並有明確提示；深色文字與表格可讀。依清單 C2、D1～D2、E1～E3：P1／P2／P3 均 0。
- Web Interface Guidelines 審查 `purchase-payment-page.ts:79–126`：原生表單、標籤、按鈕與連結，焦點外框、表格內捲動、URL 篩選狀態符合；本次無新增問題。未改產品碼、migration 或介面需求。

## WU-FI-OP-610-FILTER-ACTIONS — 6.10 操作鈕成組換行（2026-12-20T06:35:25+08:00）

- 6.10 唯讀列表篩選表單的 Search／Reset 改置同一 flex 群組，1024px 兩鈕一起換至第二列，768px 兩鈕留在日期旁；DOM 順序及原生 submit／reset 行為未改。無資料、搜尋無結果、500 與重試沿用既有 FI-OP-UI-101／102 檢查；建立、409／422、部分成功與略過不屬此列表篩選操作。
- 臨時 Playwright 1/1 量測四種視口／主題組合的按鈕同列、順序及頁面無水平溢出，Tab 到 Reset、Enter 執行 Reset、Enter 執行 Search 並核對 URL；臨時 spec 已撤回。既有 6.10 E2E 2/2（正常、空列表、搜尋無結果、500、重試），前端 production 建置及後端 Debug 建置 0 警告／錯誤。
- `tests/qa/FI/screenshots/6.10-responsive-{1024,768}-{light,dark}-en.png` 四張逐張目視：亮暗對比可讀、篩選欄無重疊、兩鈕同列、表格僅內部橫向捲動；P1／P2／P3 0。其他既有測試重拍圖已還原。Web Interface Guidelines 審查 `other-payment-page.ts:60–72,106`：原生按鈕與表單、可見焦點、輸入標籤及 URL 篩選狀態符合；本次修改無新增問題。

## WU-FI-UX-SPOT-610-RESPONSIVE — 6.10 窄版篩選列（2026-12-20T06:27:02+08:00）

- 依 FI `ui-spec.md` 6.10 覆核 320px 搜尋欄在 1024／768px 英文亮暗正常有資料畫面。空列表、搜尋無結果、500、日期驗證與重試沿用既有 FI-OP-UI-101／102 截圖與上一輪審查；本頁是唯讀列表，建立成功、409／422、批次部分結果與略過不適用。無權限、逾時與其他語言本輪未重拍。
- 臨時 Playwright 1/1 通過（production 前端建置成功）：四種組合各量測搜尋、狀態、日期、Search、Reset 幾何位置，`documentElement.scrollWidth === clientWidth`；Tab 逐一到達兩個按鈕，Search／Reset 都以 Enter 執行並核對 URL、輸入和列表。原生日期欄位有內部分段 Tab 停點，臨時檢查流程依實際焦點前進後通過；臨時 spec 已撤回，沒有新增正式測試。
- `tests/qa/FI/screenshots/6.10-responsive-{1024,768}-{light,dark}-en.png` 四圖逐張目視：768px 搜尋／狀態在第一行，日期／兩操作鈕在第二行，沒有遮蓋或裁切；1024px Search 在第一行末、Reset 獨自落第二行。亮暗文字、焦點框及表格內捲動可讀。清單 C2、D1～D2、E1～E3：**P1 0、P2 0、P3 1**；P3 排版列 `WU-FI-OP-610-FILTER-ACTIONS`。
- Web Interface Guidelines 審查 `other-payment-page.ts:60–72,106`：使用原生 form／button、輸入有 `name`、`autocomplete` 和可讀標籤、焦點框可見，篩選狀態寫入 URL；兩個按鈕分開 flex item 導致 1024px 孤立換行，列上項。無產品碼或 migration 變更。

## WU-FI-OP-610-SEARCH-WIDTH — 6.10 英文搜尋欄（2026-12-20T06:19:02+08:00）

- 6.10 搜尋欄原最多 260px，1280px 英文圖將「Search document, payee or reference…」截斷。欄寬改為 320px，保留 flex 縮小及篩選列換行；`aria-label` 仍提供完整搜尋範圍。唯讀列表沒有建立、409、422、部分成功或全部略過；其他錯誤／空態沿用既有審查。
- 既有 FI-OP-UI-101／102 E2E 2/2（包含 production 前端建置、三語正常、空列表、搜尋無結果、500 與重試）；重拍並逐張目視 `tests/qa/FI/screenshots/6.10-normal-{light,dark}-en.png`。1280px 兩圖均完整顯示英文搜尋範圍，Search／Reset 仍在同一列，無頁面水平溢出。其他自動重拍圖片已還原。後端 Debug 建置 0 警告／錯誤；沒有 migration。
- 清單 C2、D1～D3、E1～E3：搜尋範圍完整、亮暗文字可辨、空態與搜尋無結果用詞分明、篩選控制沒有重疊；P1／P2／P3 0。Web Interface Guidelines 審查 `other-payment-page.ts`：搜尋輸入具 `name`、`autocomplete`、`aria-label`，鍵盤 Enter 提交及焦點框保留，長列表在表格內橫向捲動；本輪無新增問題。第一期 §14 未新增正式測試。

## WU-FI-MAP-632-STALE-HINT — 6.32 保存衝突提示（2026-12-20T06:10:48+08:00）

- 6.32 對照保存遇 409 時編輯框關閉，頁面自動重讀科目。原本沿用付款單據通用訊息「Reload it before trying again」，與畫面不符；改用三語專屬訊息，明確指出最新科目已顯示、核對後再儲存。付款單據其他錯誤文字保持原有行為。
- 臨時 Playwright 截圖流程 1/1，確認保存 409 後表內由 `6101` 更新為 `6102`、提示與可見資料一致；重拍並逐張目視 `tests/qa/FI/screenshots/6.32-409-{light,dark}-en.png`，亮暗文字、紅色提示與科目均可讀。臨時流程撤回；既有 `finance-other-payment-editor.spec.ts` 2/2、定向單元 2/2。前端 production 建置、後端 Debug 建置 0 警告／錯誤。
- 依清單 A5／A6、B1、D1～D3、E1～E3 核對：409 原因及下一步與重讀結果一致，無未翻譯 key、重疊或溢出。單筆修改沒有部分成功、全部略過情境；其他狀態沿用 WU-FI-UX-SPOT-632 的審查。Web Interface Guidelines 審查 `other-payment-map-editor.ts`：錯誤有下一步、表單標籤及可見焦點維持，無新發現。P1／P2／P3 0。
- 相鄰 6.10 列表搜尋提示在 1280px 英文畫面被截斷，另列 P3 `WU-FI-OP-610-SEARCH-WIDTH`，本單元沒有修改該列表。

## WU-FI-UX-SPOT-632 — 其他付款費用科目維護 6.32（2026-12-20T00:25:15+08:00）

- 依 FI `ui-spec.md` 6.32 抽查正常、無費用類別、空白科目代碼、保存 409／422／500、未變更及成功。單筆對照沒有部分成功或批次略過；無權限、網絡中斷、讀取失敗與其他語言既有 6.32 測試及 FI 共用錯誤流程覆蓋，本輪未重拍。
- 臨時 Playwright 流程與既有 `finance-other-payment-editor.spec.ts` 合計 3/3 通過；前端 production 建置由 webServer 完成。`tests/qa/FI/screenshots/6.32-{normal,empty,validation,409,422,500,unchanged,success}-{light,dark}-en.png` 共 16 張逐張目視，其中 14 張為本輪新增，未變更兩圖沿用既有截圖；臨時 spec 已撤回，既有 6.11／6.12／6.32 重拍差異還原。Mock 422 初稿用了不受支援的錯誤碼，改用 `ACCOUNT_INVALID` 後重拍；最終顯示明確原因，初稿截圖未保留。
- A1／A5／A6：未變更為黃色「No account mapping changed」，成功為綠色且表內科目由 `6101` 更新成 `6201`；測試流程分別回傳 `changed=false`／`true`，提示與資料一致。B1／B2／B5：422 指出要選啟用且可過帳的費用或成本科目，500 顯示 `fi-632-trace`，輸入保留。C2：無類別顯示「No expense categories found」。D1／E1～E3：英文無未翻譯 key，亮暗畫面文字及表格可讀，無重疊或頁面水平溢出。
- **P1 0、P2 1 已修、P3 1。** B4：空白代碼原本只有紅字、無欄位錯誤邊框與焦點；`other-payment-map-editor.ts` 已補 `aria-invalid`、錯誤描述關聯、紅框與焦點，重拍亮暗圖可見。P3（B1）：409 後表單已關並自動重讀，但英文訊息仍要求「Reload it before trying again」，列 WU-FI-MAP-632-STALE-HINT；對照未寫入，表格仍顯示已存值。
- Web Interface Guidelines 審查 `other-payment-map-editor.ts`：操作為 button、輸入有標籤與 name／autocomplete、成功／警告為 live region、表格內可捲動；缺少驗證聚焦與錯誤視覺提示已修。第一期 §14 未新增正式測試，沒有 migration 或後端碼變更。

## WU-FI-SRC-631-RETRY-WIDTH — 6.31 錯誤重試按鈕（2026-12-19T21:17:40+08:00）

- `sales-source-page.ts` 的 Retry read 加 `.retry{justify-self:start}`，與 6.33 一致；不改重試讀取、資料或訊息。6.31 為唯讀查詢，建立成功、409／422、批次部分結果不適用；其餘狀態已有 WU-FI-UX-SPOT-631 審查。
- 既有 FI-SRC-UI-002/007 臨時加英文 500／斷網亮暗截圖及寬度／Tab 焦點斷言，1/1 通過；前端 production 建置成功。四張 `tests/qa/FI/screenshots/6.31-{server,offline}-{light,dark}-en.png` 逐張目視：按鈕為文字寬度、亮暗焦點外框可見，500 Trace ID 與斷網原因可讀；P1／P2／P3 0。臨時 spec 與中文重拍圖差異已撤回。
- Web Interface Guidelines：重試操作使用 button，Tab 焦點有可見外框，錯誤有下一步提示，長文字未溢出；本次修改無新發現。後端 Debug 建置 0 警告／錯誤；第一期 §14 未新增正式測試。

## WU-FI-UX-SPOT-631 — 應收／應付來源檢視 6.31／6.33（2026-12-19T21:06:47+08:00）

- 依 FI `ui-spec.md` 6.31／6.33 抽查正常已過帳來源、空列表、搜尋無結果、讀取 500 及網絡中斷；兩頁均為唯讀查詢，建立／修改成功、409、422、批次略過不適用。驗證錯誤、逾時、無權限、明細及 URL 恢復已有原 E2E 案例與截圖，本輪不重拍。
- 用既有 `finance-ar-sales-source.spec.ts`／`finance-ap-purchase-source.spec.ts` 的路由資料編寫臨時英文亮暗截圖流程，兩頁 2/2 通過；Playwright webServer 完成前端 production 建置。20 張正常／空列表／搜尋無結果／500／斷網英文亮暗圖逐張目視；臨時 spec 已刪除、三張既有重拍圖還原，新圖在 `tests/qa/FI/screenshots/6.31-*` 與 `6.33-*`。首跑臨時斷言寫錯英文空態原文，修正夾具後 2/2；產品碼沒有改動。
- A1／A5：正常列表金額、幣別、應收／應付未清數與模擬來源一致；唯讀頁無成功提示。B2／B3：500 有英文原因與 `fi-spot-631` Trace ID，網絡中斷有「Unable to reach the server」及 Retry read，表格明示讀取失敗。C2：兩頁的無資料與搜尋無結果用詞不同。D1／D4／E1～E3：沒有原樣 i18n key，亮暗文字及金額可讀，表格在內容區內。
- **P1 0、P2 0、P3 1。** E2：`6.31-server-{light,dark}-en.png`、`6.31-offline-{light,dark}-en.png` 的 Retry read 按鈕在 `.trace` grid 容器橫跨整列；6.33 的 `.retry{justify-self:start}` 為一般寬度。列 WU-FI-SRC-631-RETRY-WIDTH。
- Web Interface Guidelines 審查 `sales-source-page.ts` 與 `purchase-source-page.ts`：篩選有標籤、操作用 button、明細用真實連結、數字等寬、表格內部捲動及可見焦點；6.31 重試按鈕寬度見上列 P3，其餘無新發現。後端 Debug 建置 0 警告／錯誤；第一期 §14 未新增正式測試或 migration。

## WU-FI-UX-SPOT-623 — 科目對照 6.23／6.24／6.25（2026-12-19T20:59:10+08:00）

- 依 FI `ui-spec.md` 6.23～6.25 抽查銷售發票、採購發票、銷售收款三個科目對照頁。三頁共用 `AccountMapView`，既有 E2E 已有繁中全狀態與三語正常圖；本次補英文亮暗的未設定警告、空白驗證、422 科目不可用（主檔無此代碼／有子科目／已停用）、儲存 500、建立成功、未變更（changed=false）、409 版本衝突。讀取 500／網絡錯誤、無權限、唯讀與公司切換已由既有繁中案例覆蓋，本次未重拍英文。
- 既有 `finance-gl-sales-map.spec.ts`、`finance-gl-purchase-map.spec.ts`、`finance-gl-collection-map.spec.ts` 22/22 通過，另加臨時英文截圖流程 3/3（儲存 500 以後註冊的 `page.route` 模擬），共 25/25；臨時碼已撤回，既有重拍圖還原。新增 `tests/qa/FI/screenshots/6.2{3,4,5}-{unconfigured,validation,account-invalid,save-error,created,unchanged,stale}-{light,dark}-en.png` 共 42 張並目視。
- A1／A2：建立成功為綠色並寫版本 1 及「可以過帳」；未變更為黃色「Nothing changed … version 1 kept」，沒有誤報成功。B1／B2：422 頂部說「Nothing was saved」並在各欄寫原因；500 顯示重試訊息與 Trace ID，表單輸入保留；409 說明未保存並已顯示最新科目與版本。C1：表單未改時 Undo 停用。D1／E1：無原樣 i18n key，亮暗錯誤文字可辨；錯誤框在表單內與欄位有間距。科目名稱中文為主檔測試資料，不屬未翻譯。
- **P1 0、P2 0、P3 0。** 6.24 摘要中「Purchases or expense account」標籤換兩行，仍與值對齊易讀，不列問題。Web Interface Guidelines：表單標籤、必填標示、錯誤提示與焦點移至首個錯誤欄均符合，無新增問題。本輪無產品碼、測試、資料結構或 migration 變更；前端 production 建置由 Playwright webServer 成功完成，第一期 §14 未新增測試。

## WU-FI-UX-SPOT-617 — 客戶信用額度 6.17／6.18／6.19（2026-12-19T20:49:05+08:00）

- 依 FI `ui-spec.md` 6.17（列表）、6.18（新增對話框）、6.19（編輯對話框）抽查列表空列表、搜尋無結果、500、網絡錯誤，對話框驗證、儲存 409 重疊／422 本位幣未設定／500，以及編輯開啟與版本衝突 409。正常列表、建立／停用成功、權限已有既有三語截圖，本輪不重拍；單筆對話框的部分成功、全部略過不適用。
- 既有 finance-credit-limit.spec 9/9 加臨時英文截圖流程 2/2（首跑因編輯對話框開啟時無法切換主題而失敗，改為只拍暗色後通過，屬臨時碼問題）；臨時碼已撤回，重拍的既有圖還原，只保留受修正影響的 `6.17-overlap-light-zh-Hant.png`。新增並逐張目視 `tests/qa/FI/screenshots/6.17-{empty,no-results,server-error,network-error}-{light,dark}-en.png`、`6.18-{validation,save-409,save-422,save-500}-{light,dark}-en.png`、`6.19-edit-dark-en.png`、`6.19-stale-{light,dark}-en.png` 共 19 張；建立／修改成功圖因臨時 mock 不回寫列表而與提示不一致，沒有提交（成功狀態以既有 `6.17-created-*` 有狀態 mock 圖為準）。
- **對話框間距（本單元重點）：** 修正前 `erp-api-error-display` 放在 form 外且無間距，與 6.21 修正前相同。同輪比照修正：`credit-limit-page.ts` 對話框內容包入 `.credit-dialog`（`display:grid;gap:12px`）；臨時 E2E 量測 409／422／500 亮暗錯誤框與表單間距皆 12px，`6.17-overlap-light-zh-Hant.png` 重拍後亦見間距。
- A1～A6：409 重疊、422、500 都留在對話框並保留輸入，沒有誤報成功；422 說明「company base currency is not set…Master data > Currencies」可行動。B2／B3：列表與儲存 500 顯示 Trace ID；網絡中斷寫「Unable to reach the server…」並有 Retry，表格同時寫「could not be loaded」。C2：空列表與「No credit limits match these filters. Adjust the filters.」字句不同。驗證逐欄英文原因與紅框。D1／E1：英文無原樣 key，亮暗錯誤框、驗證紅字、狀態標籤可辨。對話框遮罩只到 720px 為 fullPage 截圖現象。
- **P1 0、P2 0、P3 1：** B2 `6.19-stale-{light,dark}-en.png`：編輯版本衝突後對話框關閉並已自動重讀列表，但訊息仍寫「Reload and try again.」，與畫面已重讀不符（不誤導資料）；已有共用鍵 `errors.COMMON.CONCURRENCY.CONFLICT_RELOADED`，列 `WU-FI-CREDIT-619-STALE-RELOADED`（2026-12-19T20:53:53+08:00 已修正：改用 CONFLICT_RELOADED，重拍兩張英文圖）。
- Web Interface Guidelines 審查 `credit-limit-page.ts` 對話框：欄位有 label 與必填標記、錯誤 role=alert 貼近欄位、焦點可見、金額 inputmode=decimal；錯誤框無間距即本輪已修項目。前端 production 建置由 Playwright webServer 成功完成；無後端或 migration 變更，第一期 §14 未新增測試。

## WU-FI-UX-SPOT-622 — 會計期間 6.20／6.21 與已過帳傳票 6.22（2026-12-19T20:31:00+08:00）

- 依 FI `ui-spec.md` 6.20（期間列表）、6.21（新增／改日期對話框）、6.22（已過帳傳票列表）抽查正常、空列表、搜尋無結果、500、網絡錯誤，6.21 另看驗證錯誤、儲存 500 與建立成功。重疊 409、Posted 422、版本衝突與刪除已由 FI-GL-UI-013/016/017/018 覆蓋並有繁中截圖，本輪不重拍；6.22 為唯讀查詢，驗證／409／422／批次結果不適用。
- 既有 FI-GL-UI-001/006、004/007 與 FI-GL-JNL-UI-001/006、004/007 共 4/4 通過，另加臨時英文截圖流程 2/2（`TEMP 6.20/6.21 english states`、`TEMP 6.22 english states`；首跑因對話框開啟時無法切換主題而失敗，改為先關閉對話框再切主題後通過，屬臨時碼問題）。臨時碼已撤回，重拍的既有圖還原。新增並逐張目視 `tests/qa/FI/screenshots/6.20-{empty,no-results,server-error,network-error}-{light,dark}-en.png`、`6.21-{validation,save-500,created}-{light,dark}-en.png`、`6.22-{empty,no-results,server-error,network-error}-{light,dark}-en.png` 共 22 張，另看重拍的 6.20／6.22 英文正常圖。
- A1～A6：建立成功為綠色並寫出日期、狀態與版本（`Period 2027-01-01 – 2027-01-31 was created as Open (version 1).`），列表即時出現該列；500 不關對話框、保留輸入，沒有誤報成功。B2／B3：列表與對話框 500 皆顯示「An unexpected error occurred…」及 Trace ID；網絡中斷寫「Unable to reach the server…」並提供 Retry，表格同時寫「could not be loaded」。C2：空列表（No accounting periods have been set up… / No journals have been posted…）與搜尋無結果（…match these filters. Change or reset the filters.）字句不同。D1／E1：英文無原樣 key，亮暗錯誤框、驗證紅字與狀態標籤可辨。對話框截圖的遮罩只到 720px 是 fullPage 截圖與固定遮罩的截圖現象，不是產品問題。
- **P1 0、P2 0。** P3 2：(1) D2／E3 `6.22-normal-{light,dark}-en.png`：1280px 英文已過帳傳票表格的 Source 欄把 `PUR / SupplierInvoice #501 v1` 拆成三行，大額借貸欄撐寬後表格與分頁比內容區右緣多出約 9px（元件沒有表格內橫向捲動容器），列 `WU-FI-GL-622-JOURNAL-WIDTH`；(2) D2 `6.21-save-500-{light,dark}-en.png`：對話框內錯誤框與下方「A new period is always Open…」說明之間沒有間距，列 `WU-FI-GL-621-DIALOG-ALERT-GAP`。
- **2026-12-19T20:34:51+08:00 WU-FI-GL-622-JOURNAL-WIDTH 已修：** `gl-journal-page.ts` 表格包入 `.table-scroll`（`overflow-x:auto`），Source 欄 `min-width:16em`；重拍 `6.22-normal-{light,dark}-en.png` 目視：Source 單行、金額不換行、表格與分頁止於內容區右緣，Posted at 欄在表格內橫向捲動，頁面無水平溢出。
- **2026-12-19T20:42:37+08:00 WU-FI-GL-621-DIALOG-ALERT-GAP 已修：** `gl-period-page.ts` 對話框內容包入 `.period-dialog`（`display:grid;gap:12px`），錯誤框與下方「A new period is always Open…」說明間距 12px；臨時 E2E 量測亮暗皆 12px 並重拍 `6.21-save-500-{light,dark}-en.png` 目視，臨時碼撤回；既有 finance-gl-period.spec 9/9，其他重拍圖還原。
- Web Interface Guidelines 審查 `gl-journal-page.ts` 樣式：篩選欄有 label、數字 tabular-nums 不換行、焦點可見；缺少表格內橫向捲動容器即上列 P3(1)。本輪無產品碼、migration 或資料變更；前端 production 建置由 Playwright webServer 成功完成，第一期 §14 未新增測試。

## WU-FI-UX-SPOT-627 — 銷售收款建立／編輯 6.27／6.28（2026-12-19T20:17:44+08:00）

- 依 FI `ui-spec.md` 6.27／6.28 審查必填與金額驗證、銀行參考重複 409、儲存成功（建立／編輯回列表）、編輯時狀態已變 422（`FI.COLLECTION.RECEIPT_INVALID_STATUS`）、儲存 500、版本衝突 409 及重載後成功。單筆表單的部分成功、全部略過不適用；無權限與網絡中斷已由既有 6.26 案例覆蓋，本輪不重評。
- 既有 FI-COLL-UI-102/103、104/105 加一個臨時英文亮暗截圖流程（`TEMP 6.27/6.28 english states`）執行 3/3（56.9 秒）；臨時碼已撤回，重拍的既有 6.26 圖還原。新增並逐張目視 `tests/qa/FI/screenshots/6.27-validation-{light,dark}-en.png`、`6.27-duplicate-reference-*`、`6.27-created-*`、`6.28-invalid-status-*`、`6.28-server-error-*`、`6.28-stale-version-*`、`6.28-saved-*` 共十四圖；流程同時斷言 422 後資料未變、重載後保存為 Draft 版本 10。
- 驗證錯誤逐欄英文原因、紅框並聚焦第一欄；重複參考在頂部與欄位旁說明「Nothing was saved」並保留輸入；建立成功提示含單號與「Submit it for approval when ready」，金額 123,456,789,012,345.6789 TWD 全位數；500 顯示可重試訊息與 `rc-save-500` 追蹤碼並保留表單；409 說明他人已修改並提供「Reload the latest saved collection」。亮暗文字、欄位與金額可讀，無原樣 i18n key。UX 清單 A1／A5／A6、B1／B2／B4／B5、C1／C5、D1／D4、E1～E4：**P1 0、P2 0、P3 1**。
- P3（B2）：編輯頁 422 共用訊息寫「The latest status is shown.」，但編輯頁沒有自動重載，表單仍顯示「This collection was rejected…」舊狀態提示，須按重載才看到最新狀態（`6.28-invalid-status-{light,dark}-en.png`）；沒有保存任何資料且重載按鈕就在下方，不致誤操作。收款／付款核銷表單（STALE_CODES）同一做法，記 `WU-FI-COLL-628-STALE-STATUS-HINT` 一併處理。另重複參考訊息同時出現在頂部與欄位旁（其他收款只在欄位旁），資訊一致不誤導，不列項。 → 已由 WU-FI-COLL-628-STALE-STATUS-HINT（2026-12-19T20:24:02+08:00）改為表單專用「修改未儲存，請按重新載入」訊息並重拍兩圖。
- Web Interface Guidelines 審查 `collection-receipt-form.ts`：欄位有 label、錯誤貼近欄位、`erp-api-error-display` 提供 alert、焦點可見、長文字 `overflow-wrap:anywhere`；無其他發現。前端 production 建置由 Playwright webServer 完成；無產品碼、migration 或新增測試，未跑後端建置（無後端變更）。

## WU-FI-OC-604-PAYER-WIDTH — 其他收款列表 6.4 付款人欄寬修正（2026-12-19T20:13:05+08:00）

- 依 WU-FI-UX-SPOT-605 的 P3（E3）修正付款人欄：表頭與資料各保留 15em 最小寬度（`payee-col`，做法同 5e2557a4）；長用戶文字仍換行並以 title 提供全文。表格保留內部橫向捲動，金額不換行，沒有更動 API、權限、資料或單據流程。
- 既有 FI-OC-UI-101／103 2/2；103 臨時加英文亮暗截圖及 90 秒時限，執行後撤回。重拍並逐張目視 `6.4-normal-{light,dark}-en.png` 與 `6.5-submit-rejected-{light,dark}-en.png`：`Insurance refund revised` 在列表單行，頁面無水平溢出。其他重寫的截圖已還原。
- UX 清單 D1／E1／E2／E3：英文亮暗標籤與欄位可讀，無原樣 i18n key；原 P3 已修，P1 0、P2 0。Web Interface Guidelines 審查 `other-collection-page.ts`：長內容換行、表格語義、表格內捲動保留，無新增發現。後端 Debug 0 警告／錯誤、前端 production 建置由 Playwright webServer 完成。第一期 §14 未新增測試。

## WU-FI-UX-SPOT-605 — 其他收款建立／編輯 6.5／6.6（2026-12-19T20:06:58+08:00）

- 依 FI `ui-spec.md` 6.5／6.6 審查必填驗證、草稿保存、送審 422（缺收入科目對照）、存入參考重複 409、版本衝突 409、送審 500、Pending／Posted 唯讀、撤回與刪除。單筆表單的部分成功、全部略過不適用；網絡中斷與無權限沒有本輪既有案例，未據此評分。
- 既有 FI-OC-UI-103／104 加臨時英文亮暗截圖後執行：104 首跑通過；103 因多拍四圖超過預設 30 秒逾時（非產品失敗），臨時加長時限重跑 1/1。臨時截圖碼已撤回，重拍的既有圖還原；新增並逐張目視 `tests/qa/FI/screenshots/6.5-validation-{light,dark}-en.png`、`6.5-submit-rejected-{light,dark}-en.png`、`6.6-duplicate-reference-{light,dark}-en.png`、`6.6-stale-version-{light,dark}-en.png`、`6.6-submit-server-error-{light,dark}-en.png` 十圖。
- 驗證錯誤逐欄顯示英文原因及紅框；422 說明缺收入科目對照並指示請 GL 對照維護者設定，草稿不變；重複參考只在欄位旁提示且保留輸入；409 說明另一用戶已修改並提供重載按鈕；500 顯示可重試訊息及 `oc-submit-500` 追蹤碼（亦提供重載，與其他付款一致）。英文亮暗文字、欄位、金額可讀，無原樣 i18n key。UX 清單 A1／A5／A6、B1／B2／B4／B5、C1／C5、D1／D4、E1～E4：**P1 0、P2 0、P3 1**。P3（E3）：英文列表付款人 `Insurance refund revised` 在 1280px 拆兩行（與已修的 6.10 收款對象相同），見 `6.5-submit-rejected-light/dark-en.png`，記 `WU-FI-OC-604-PAYER-WIDTH`。另 422 截圖列表「Income account setup」顯示 Ready for posting 是 E2E 夾具對照資料與 422 模擬不一致，非產品問題。
- Web Interface Guidelines 審查 `other-collection-editor.ts`：欄位有 label、錯誤有 role=alert／aria-invalid、狀態訊息 live region、單號為連結、焦點可見；與 other-payment-editor 結構一致，本輪無其他發現。前端 production 建置由 Playwright webServer 完成；無產品碼、migration 或新增測試，未跑後端建置（無後端變更）。

## WU-FI-PP-EMPTY-HINT — 採購付款列表 6.7 空狀態提示修正（2026-12-19T20:01:17+08:00）

- 修正與 6.4／6.10 相同的 P3：「Scroll the table sideways…」改為只在有資料列時顯示，空列表、搜尋無結果（含只看未核銷）、500 時不再出現；英文搜尋無結果改為「No purchase payments match these filters.」，與空列表「No purchase payments yet.」一致。繁簡中文不變。
- 單元 FI-PP-UI-005／006／007 加提示有無與新用詞斷言（12/12）；E2E FI-PP-UI-101 加斷言並補拍 `6.7-search-empty-light-en.png`（1/1）。目視英文搜尋無結果圖：無捲動提示、文字用詞正確；重拍的中文空列表、搜尋無結果、500 亮暗圖只少了提示行；正常狀態圖內容不變已還原。
- Web Interface Guidelines 檢視改動行：空狀態不顯示與表格無關的提示（Handle empty states），✓ pass。FI 其他列表（銷售收款、收款核銷等）searchEmpty 已與 empty 用詞一致，捲動提示均已有條件顯示，無同類遺留。

## WU-FI-OP-610-EMPTY-HINT — 其他付款列表 6.10 空狀態提示修正（2026-12-19T19:57:20+08:00）

- 修正與 6.4 相同的 P3：「Scroll the table sideways…」改為只在有資料列時顯示，空列表、搜尋無結果、日期反向後、500 時不再出現；英文搜尋無結果改為「No other payments match these filters.」，與空列表「No other payments yet.」一致。繁簡中文不變。
- 單元 FI-OP-UI-003／004 加提示有無與新用詞斷言（25/25）；E2E FI-OP-UI-101（有資料列時提示可見）／102（空、搜尋無結果、500 時提示不存在，補拍英文空列表與搜尋無結果亮暗圖）2/2。逐張目視 `6.10-{empty,search-empty}-{light,dark}-en.png` 及重拍的中文空狀態／500 圖；正常狀態圖內容不變已還原。
- Web Interface Guidelines 檢視改動行：空狀態不顯示與表格無關的提示（Handle empty states），✓ pass。採購付款列表 purchase-payment-page.ts 有相同問題，記 P3 `WU-FI-PP-EMPTY-HINT`。

## WU-FI-OC-604-EMPTY-HINT — 其他收款列表 6.4 空狀態提示修正（2026-12-19T19:53:26+08:00）

- 修正 WU-FI-UX-SPOT-604 的 P3：「Scroll the table sideways…」改為只在有資料列時顯示，空列表、搜尋無結果、日期反向後、500／網絡錯誤時不再出現；英文搜尋無結果改為「No other collections match these filters.」，與空列表「No other collections yet.」用詞一致。繁簡中文不變。
- 單元測試 FI-OC-UI-003／004 加提示有無與新用詞斷言；E2E FI-OC-UI-101（有資料列時提示可見）／102（空、搜尋無結果、500 時提示不存在，並補拍英文空列表與搜尋無結果亮暗圖）2/2。逐張目視 `6.4-{empty,search-empty}-{light,dark}-en.png` 及重拍的中文空狀態圖；正常狀態圖內容不變已還原。
- Web Interface Guidelines 檢視改動行：空狀態不再顯示與表格無關的提示（Handle empty states），✓ pass。其他付款列表 6.10 有相同問題，記 P3 `WU-FI-OP-610-EMPTY-HINT`。

## WU-FI-UX-SPOT-604 — 其他收款列表 6.4（2026-12-19T19:40:56+08:00）

- 依 FI `ui-spec.md` REQ_IO_A6.4.1～8 審查正常、空列表、搜尋無結果、日期反向、500（traceId 與重試）、網絡錯誤與重試。唯讀列表不適用 409／422、部分成功、全部略過；無權限由路由守衛處理，本輪未評分。
- 既有 FI-OC-UI-101／102／105／106 4/4 通過（正常三語亮暗、空／搜尋無結果／範圍錯誤／500 中文亮暗、URL 狀態、深連結）。臨時英文狀態截圖流程 1/1 後撤回；既有重拍圖還原差異。新增並逐張目視 `tests/qa/FI/screenshots/6.4-{empty,search-empty,server-error,network-error}-{light,dark}-en.png` 八圖。
- 空列表「No other collections yet.」與搜尋無結果「No collections match these filters.」可區分；500 顯示 Trace ID 與 Try again，網絡錯誤顯示檢查網絡提示與 Try again，表格同時寫明無法載入，不會誤顯示為空列表；重試成功後錯誤消失。英文亮暗文字、邊框、提示可讀，無原樣 i18n key、無水平溢出。UX 清單 A5、B2／B3、C2、D1／D2、E1～E3：**P1 0、P2 0、P3 1**。P3（D3／C2）：空、搜尋無結果與讀取失敗時仍顯示橫向捲動提示，且英文搜尋無結果用 collections 而非 other collections，記 `WU-FI-OC-604-EMPTY-HINT`。
- Web Interface Guidelines 檢視 `other-collection-page.ts`：搜尋欄有 label、按鈕與連結有可見焦點、金額等寬不換行、表格內捲動並以 overscroll-behavior 限制、分頁固定左側；本輪無其他發現。後端 Debug 建置 0 警告／錯誤、前端 production 建置成功；無產品碼、migration 或新增測試。

## WU-FI-OP-610-PAYEE-WIDTH — 其他付款列表 6.10 欄寬修正（2026-12-19T19:34:45+08:00）

- 依 REQ_IO_A6.10.6 修正收款對象欄：表頭與資料各保留 15em 最小寬度；長用戶文字仍可換行並以 title 提供全文。表格保留內部橫向捲動，金額不換行，沒有更動 API、權限、資料或單據流程。
- 既有 FI-OP-UI-101／107 2/2 通過，核對列表金額及模擬資料、提交 422 拒絕後草稿仍在、頁面無水平溢出。重拍並逐張目視 `6.10-normal-{light,dark}-en.png` 與 `6.11-submit-rejected-{light,dark}-en.png`；`Electricity revised` 在列表保持單行。其他執行時重寫的截圖及臨時截圖碼已還原。
- UX 清單 D1／D2／E1／E2／E3：英文亮暗標籤、錯誤原因、表格與欄位可讀，無原樣翻譯 key 或頁面水平溢出；原 P3 已修，P1 0、P2 0。Web Interface Guidelines 審查 `other-payment-page.ts`：表格語義、單號連結、可見鍵盤焦點、金額等寬與表格內捲動保留；沒有新增發現。後端 Debug 0 警告／錯誤、前端 production 建置成功。第一期 §14 未新增測試。

## WU-FI-UX-SPOT-611 — 其他付款建立／編輯 6.11／6.12（2026-12-19T19:27:11+08:00）

- 依 FI `ui-spec.md` REQ_IO_A6.11.1～5、6.12.1～4 審查建立、必填驗證、草稿保存、編輯 409、提款參考重複、送審 422、500、Pending／Posted 唯讀、撤回與刪除。單筆表單的部分成功、全部略過不適用；網絡中斷與無權限沒有本輪既有案例，未據此評分。
- 既有 FI-OP-UI-107／108 2/2 通過，核對拒絕時模擬資料不變、成功時明細與列表同步、已過帳顯示傳票；首次 108 因長截圖流程超過預設 30 秒逾時，改 60 秒重跑通過，非產品失敗。既有 6.11／6.12 截圖重拍檢視後還原差異；新增並逐張目視 `tests/qa/FI/screenshots/6.11-submit-rejected-{light,dark}-en.png`、`6.12-stale-version-{light,dark}-en.png`、`6.12-submit-server-error-{light,dark}-en.png` 六圖。臨時 E2E 截圖碼已撤回。
- 422 指明缺少費用科目對照，草稿及金額不變；409 說明另一用戶已修改並提供重載按鈕，編輯中的提款參考仍在；500 顯示可重試訊息與 `op-submit-500` 追蹤碼。英文亮暗訊息、欄位、金額可讀，沒有原樣 i18n key。UX 清單 A1／A5／A6、B1／B2／B4／B5、C1／C5、D1／D4、E1～E4：**P1 0、P2 0、P3 1**。P3（E3）：英文列表 `Electricity revised` 在 1280px 拆兩行，見 `6.11-submit-rejected-light/dark-en.png`，記 `WU-FI-OP-610-PAYEE-WIDTH`。
- Web Interface Guidelines 審查 `other-payment-page.ts`、`other-payment-editor.ts`：表單欄位有 label／aria-label、錯誤與狀態有 live region、單號使用連結、數字欄等寬、表格內捲動及鍵盤焦點可見；本輪無其他發現。後端 Debug 建置、前端 Playwright webServer production 建置成功；無產品碼、migration 或新增測試。

## WU-FI-UX-SPOT-608 — 採購付款建立／編輯 6.8／6.9（2026-12-19T19:19:56+08:00）

- 依 FI `ui-spec.md` 的 REQ_IO_A6.8.1～4、6.9.1～5 抽查必填驗證、草稿建立、編輯 409／422／500、送審拒絕、過帳成功及 Pending／Posted 唯讀。這是單筆表單，空列表、搜尋無結果、部分成功及批次略過不適用；網絡中斷、無權限沒有本輪既有畫面案例，未據此評分。
- 既有 FI-PP-UI-102 1/1 通過，驗證精確金額寫入、草稿仍未過帳、422 送審拒絕時沒有保存過帳、成功後明細及列表同時顯示已過帳與未核銷全額。臨時 Playwright 截圖流程 1/1 通過；先前一次僅因臨時流程未接受取消編輯確認框而逾時，修正夾具後成功，臨時測試碼已撤回。六張既有 6.8／6.9 圖重拍檢視後還原差異；新增 `tests/qa/FI/screenshots/6.9-review-{409,422,500}-{light,dark}-en.png` 六張逐張目視。既有真實 API 圖 `6.8-real-draft-light-zh-Hant`、`6.9-real-pending-light-zh-Hant`、`6.9-real-posted-light-zh-Hant` 亦逐張檢視；本輪未重跑真實 API。
- 409 明確要求重新載入且仍顯示未儲存的提款參考；422 指明供應商需已核准、啟用且屬同公司，表單與列表仍是草稿；500 顯示可重試提示與 Trace ID，表單內容保留。亮暗畫面訊息、欄位及金額可讀；沒有原樣 i18n key 或頁面水平溢出。UX 清單 A1／A5／A6、B1／B2／B4／B5、C1／C5、D1／D4、E1～E4：**P1 0、P2 0、P3 0**。
- 程式與 migration 無變更。第一期 §14 不新增測試；Playwright webServer 的 production 前端建置成功、後端 Debug 建置 0 警告／錯誤。

## WU-FI-UX-SPOT-616 — 付款核銷建立／編輯 6.16（2026-12-19T19:10:07+08:00）

- 依 FI `ui-spec.md` 6.16 審查建立及編輯正常畫面、必填與超額驗證、409 版本衝突、422 行級拒絕、500、成功保存；此頁無列表搜尋或批次略過。網絡中斷、無權限及審批中唯讀沒有本輪既有截圖案例，未據此評定。
- 既有 FI-PSET-UI-102 1/1 通過：欄位錯誤、日期與金額限制、精確寫入、保存草稿提示與模擬伺服器資料相符；保存草稿沒有減少付款未核銷或應付未清。臨時 Playwright 截圖流程 1/1 通過，逐一模擬 409、422、500；臨時測試代碼已撤回。六張原有建立／編輯截圖重拍檢視後還原圖片差異，保留六張新增英文亮暗圖 `tests/qa/FI/screenshots/6.16-review-{409,422,500}-{light,dark}-en.png`，共逐張目視 12 張。
- 409 提示他人已修改並提供重讀，保留備註 `Review`；422 顯示第 2 行原因、重新讀出的未清 200 與擬核銷 200.5，沒有保存或沖抵；500 顯示可重試訊息與 `pset-form-500` 追蹤碼，表單保留。初版 422 模擬資料未反映未清變更，已修正臨時夾具後重拍；接續 500 前需把金額改為 200，否則前端正確地先擋下超額輸入。這是截圖流程的資料問題，產品碼無需修改。
- UX 清單 A1／A5、B1／B2／B4／B5、C1／C5、D1／D4、E1～E4：錯誤原因與欄位相鄰，暗色對比可讀，必填標示、金額及行資料一致，沒有原樣 i18n key。**P1 0、P2 0、P3 0。** Web Interface Guidelines 審查 `payment-settlement-form.ts`：欄位有 label／aria-label，錯誤有 role=alert，表格有欄頭與可見鍵盤焦點，金額等寬並於表格內捲動；本輪無新發現。後端 Debug 建置 0 警告／錯誤，前端 production 建置由 Playwright webServer 成功完成；第一期 §14 未新增測試或產品碼。

## WU-FI-PSET-615-COLUMN-WIDTH — 付款核銷列表 6.15 欄寬修正（2026-12-19T16:13:35+08:00）

- 供應商欄設 15em 最小寬度，金額與幣別保持同列，表格超寬時只在列表內橫向捲動；為維持 1280px 首屏操作可見，把操作欄移至狀態與傳票之前，分頁固定在捲動區可見側。不改 API、資料、權限或單據狀態。
- 既有 FI-PSET-UI-101 首次跑出紅燈：供應商加寬後送審按鈕超出表格可見區。調整欄位順序後同案 1/1 通過，斷言操作可見、金額與模擬伺服器一致、頁面無水平溢出及 422／500 既有提示。後端 Debug 0 警告／錯誤，最終前端 production 建置成功。
- 重拍並逐張檢視 6.15 正常三語亮暗、拒絕行、已過帳亮暗、空列表及 500 亮暗共 12 張；供應商 `SUP1 · Acme Parts` 同列、金額與操作首屏可讀，狀態及傳票在英語草稿行可於表格內捲動查看；三語無原樣 key，亮暗對比與錯誤提示正常。重拍圖片差異已還原。UX 清單 D1／D2／D4／E1／E3：P1 0、P2 0。Web Interface Guidelines 審查 `payment-settlement-page.ts`：語義化表格、可見焦點、數字等寬及內部捲動保留，無新發現。第一期 §14 未新增測試。

## WU-FI-UX-SPOT-615 — 付款核銷列表 6.15（2026-12-19T16:04:04+08:00）

- 依 FI `ui-spec.md` 6.15 審查正常、已過帳、行級 422、空列表、搜尋無結果、500 及三語亮暗；表單驗證與 409 屬 6.16，不在本次列表抽查。網絡中斷無既有 6.15 截圖案例，第一期 §14 不新增測試，本輪未審。刪除／送審是既有案例的行為，沒有批次略過情境。
- 既有 `finance-payment-settlement.spec.ts` 的 FI-PSET-UI-101 1/1 通過，驗證拒絕行不改資料、過帳後應付未清與付款未核銷跟模擬伺服器一致、500 有追蹤碼、頁面無水平溢出。臨時補拍搜尋無結果，畫面字句「沒有符合篩選條件的核銷單」不同於空列表「尚無付款核銷單」；臨時 E2E 改動已撤回，保留 `tests/qa/FI/screenshots/6.15-search-empty-light-zh-Hant.png`。重拍並逐張目視 13 張 6.15 截圖，其餘圖片差異已還原。
- UX 清單 A1／A5／A6：拒絕後保留草稿，成功過帳後列表與明細顯示已過帳、傳票及真實未清數；B1／B2：422 有第 2 行應付單號與超額原因，500 顯示「發生未預期的錯誤」、追蹤碼與重試指引，表格寫載入失敗；C2／C5：三種空／錯狀態不同，草稿動作與已過帳唯讀狀態清楚；D1／D4／E1：三語無原樣 key，金額與日期可讀，亮暗對比正常。搜尋後依 URL 的 `settlement=1` 仍顯示已開啟明細，與空的搜尋結果各自獨立。
- **P1 0、P2 0。** P3 1（D2／E3，`6.15-normal-light-en.png`、`6.15-normal-dark-en.png`）：1280px 英文供應商 `SUP1 · Acme Parts` 被拆成三行，列 `WU-FI-PSET-615-COLUMN-WIDTH`。
- Web Interface Guidelines 審查 `payment-settlement-page.ts`：篩選有 label／aria-label、單號是真實連結、數字等寬、錯誤有 aria-live、動作有語義化按鈕及可見鍵盤焦點；本輪無產品碼或 migration 變更。後端 Debug 0 警告／錯誤，前端 production 建置由 Playwright webServer 成功完成。第一期 §14 未新增測試。

## WU-FI-PP-607-COLUMN-WIDTH — 採購付款列表 6.7 欄寬修正（2026-12-19T15:56:14+08:00）

- 依既有 REQ_IO_A6.7.4，供應商／資金帳戶欄各設 12em 最小寬度，將提款參考移到狀態與傳票之後，付款與未核銷金額留在首屏。同步修正三語橫向捲動提示；不改 API、資料或權限。
- 既有 FI-PP-UI-101 1/1 通過，覆蓋三語亮暗、空列表、搜尋無結果、500、精確金額及頁面無水平溢出。重拍並逐張目視 `tests/qa/FI/screenshots/6.7-*` 十張：1280px 英文代碼及名稱單行可讀，兩種金額與幣別完整；狀態、傳票與提款參考可在表格內捲動查看。空態及 500 仍有明確訊息與追蹤碼。
- UX 清單 D1／D2／D4／E1／E3：三語無原樣 key，亮暗對比可辨，原 P3 已修；A／B／C 行為未變。P1 0、P2 0。Web Interface Guidelines 審查 `purchase-payment-page.ts`：語義化表格、真實單號連結、可見焦點、金額等寬及表格內橫向捲動仍適用；本次修改無新增問題。第一期 §14 未新增測試。

## WU-FI-UX-SPOT-607 — 採購付款列表 6.7（2026-12-19T15:41:49+08:00）

- 依 FI `ui-spec.md` 6.7 抽查正常有資料（已過帳＋草稿、極大金額、未核銷／尚未過帳）、付款科目未設定警告、只看未核銷的搜尋無結果、空列表、500 與重試。驗證錯誤、409、422、成功屬 6.8／6.9 表單流程（FI-PP-UI-102 覆蓋），不在列表抽查範圍；網絡中斷沒有既有案例，第一期 §14 不新增測試，本輪未審。
- 既有 `finance-purchase-payment.spec.ts` 的 FI-PP-UI-101 1/1 通過（斷言精確金額、未核銷與尚未過帳、警告文字、unappliedOnly 查詢參數與 URL、500 追蹤碼、重試後錯誤消失、頁面無水平溢出）。重拍 `tests/qa/FI/screenshots/6.7-*` 共 10 張（三語正常亮暗、繁中空列表／搜尋無結果／500 亮暗），逐張目視後還原圖片差異。
- A1～A6：列表無寫入，未見成功提示；未核銷金額只在已過帳行顯示，草稿顯示「尚未過帳」，固定提示說明應付要到付款核銷核准才減少，不誤導。B2／B3：500 顯示「發生未預期的錯誤」、追蹤碼與重試按鈕，表格同時寫「無法載入採購付款」。C2：空列表「尚無採購付款」與搜尋無結果「沒有符合條件的付款」字句不同。D1／D4／E1：三語無原樣 key，金額千分位與幣別完整、日期 yyyy-MM-dd，亮暗警告框與錯誤框可辨。
- **P1 0、P2 0。** P3 1（D2／E3，`6.7-normal-light-en.png`、`6.7-normal-dark-en.png`）：1280px 英文 Supplier／Fund account 欄把 `SUP1 · Acme Parts`、`BANK · Main bank` 拆兩行；最重要的「Unapplied amount」、狀態與傳票欄在首屏被裁到表格內捲動區外（頁面有「左右捲動」提示，資料不遺失）。列 `WU-FI-PP-607-COLUMN-WIDTH`。
- Web Interface Guidelines 審查 `purchase-payment-page.ts`：篩選欄有 label／aria-label、刪除結果 `aria-live`、單號為真實連結、可見焦點、金額 tabular-nums 不換行、表格內橫向捲動且分頁 sticky；無新增問題。本輪沒有產品碼、測試、資料結構或 migration 變更；前端 production 建置由 Playwright webServer 成功完成。

## WU-FI-UX-SPOT-630 — 收款核銷建立／編輯 6.30（2026-12-19T14:01:16+08:00）

- 依 FI `ui-spec.md` 6.30 抽查正常填寫、必填與金額驗證拒絕、後端 422 行拒絕、409 版本衝突、500 伺服器錯誤、保存成功及審批中唯讀。此表單不提供列表搜尋、批次成功／略過；列表空態與網絡錯誤已由 WU-FI-UX-SPOT-629 覆核。無權限由既有 FI-SETL-UI-109 覆蓋，本輪不重拍。
- 既有 FI-SETL-UI-107、108 分別 1/1 通過；107 斷言錯誤欄位、精確金額、草稿保存與未清應收不變，108 斷言拒絕行原因、目前未清金額、409 不覆寫及審批中不可編輯。補拍英文驗證及 500 亮暗四張，檔案在 `tests/qa/FI/screenshots/6.30-*.png`；其他既有畫面重拍檢視後還原圖片差異。500 只在有效編輯明細上模擬，顯示重試訊息、Trace ID，保留原表單；該次 API 失敗後原案例仍能處理 422、409 與成功保存。
- 按 UX 清單 A1／A5／B1／B2／B4／B5／C1／C5／D1／D2／D4／E1～E4 逐張檢視：保存成功提示與資料一致，拒絕有行級原因，停用動作與唯讀狀態有解釋，英文亮暗文字可辨，無原樣 i18n key 或頁面溢出。客戶名稱及備註中的中文是測試資料，不屬介面未翻譯。**P1 0、P2 0、P3 0。**
- Web Interface Guidelines 審查 `collection-settlement-form.ts`：表單標籤、語義化表格、鍵盤焦點、錯誤提示、數字等寬與內部橫向捲動均符合；未見新增問題。原有 `type=date` 呈現由瀏覽器語系決定，與 `ui-conventions.md` 日期格式規則一致。後端 Debug 建置 0 警告／錯誤；前端 production 建置由 Playwright webServer 成功完成。此輪沒有產品碼或 migration 變更，第一期 §14 未新增獨立測試。

## WU-FI-SETL-629-COLUMN-WIDTH — 6.29 欄寬修正（2026-12-19T11:09:00+08:00）

- 範圍為 6.29 正常列表的客戶與金額欄；空列表、搜尋無結果與錯誤訊息沿用上一單元審查，驗證、409／422、批次結果不適用於本次純欄寬變更。
- 既有 FI-SETL-UI-101 1/1，涵蓋三語亮暗、精確金額、金額儲存格與頁面無溢出。重拍並目視 `tests/qa/FI/screenshots/6.29-normal-light-en.png`、`6.29-normal-dark-en.png`：`C002 · Harbor Foods` 單行可讀，大額 `999,999,999,999,999.9999 TWD` 保持同列，表格內橫向捲動可查看動作欄，頁面寬度不超出 1280px。保留兩張英文圖，其餘 E2E 重拍圖片還原。
- UX 清單 D2／E3 原 P3 已修正；E1 亮暗對比可辨，D1 無原樣翻譯 key。Web Interface Guidelines 審查修改頁面：語義化表格、數字 tabular-nums、表格內捲動與可見焦點仍適用；無新增 P1／P2。第一期 §14 未新增測試。

## WU-FI-UX-SPOT-629 — 收款核銷列表 6.29（2026-12-19T11:02:18+08:00）

- 按 FI `ui-spec.md` 6.29 抽查正常有資料、空列表、搜尋無結果、500 與網絡中斷，並看正常列表的草稿、審批中、已過帳、已駁回狀態及唯讀明細。驗證錯誤、409、422、成功與批次結果屬表單／動作流程，不在此次列表抽查範圍；既有 E2E 覆蓋，未改斷言。
- 既有 `finance-ar-collection-settlement.spec.ts` 的 FI-SETL-UI-101／105 2/2 通過。重拍 6.29 正常（繁中、簡中、英文亮暗）、空列表、搜尋無結果、500 亮色與網絡錯誤暗色，共 11 張，逐張目視；重拍圖片只作檢視，差異還原。先前版本的 500 截圖顯示英文 `Trace ID:`，現行元件已改用 `common.state.traceId`，重拍顯示「追蹤碼」，沒有現存 P2。
- A1～A6：此兩案無資料寫入，沒有錯誤卻顯示成功；表格內容與假資料四種狀態相符。B2／B3：500 有可理解訊息與追蹤碼，網絡錯誤有明確原因，搜尋可重試。C2／C5：空列表與搜尋無結果各有訊息，錯誤時寫「無法載入列表」；已過帳行無操作。D1／D4／E1：三語標籤無原樣 key，金額數字完整，亮暗訊息可讀。
- **P1 0、P2 0。** P3 1：1280px 英文正常列表的 `C002 · Harbor Foods` 被客戶欄拆為三行；大額行的 `TWD` 另起一行（`6.29-normal-light-en.png`、`6.29-normal-dark-en.png`，D2／E3）。記 `WU-FI-SETL-629-COLUMN-WIDTH`，調整表格內欄寬／橫向捲動，保持數字完整與頁面不水平溢出。
- 本輪無產品碼、測試、資料結構或 migration 變更；前端 production 建置由 E2E webServer 成功完成。

## WU-FI-UX-SPOT-626 — 銷售收款列表 6.26（2026-12-19T10:49:44+08:00）

- 依 FI `ui-spec.md` 6.26 審查正常有資料、空列表、搜尋無結果、500 與網絡中斷；正常畫面兼看已過帳、審批中、草稿、已駁回及相應操作。驗證錯誤、409、422、成功等表單／動作狀態不在本次列表抽查範圍，未據此評定。
- 執行既有 `finance-ar-collection-receipt.spec.ts` 的 `FI-COLL-UI-101|FI-COLL-UI-106`，2/2 通過；Playwright 重拍 `tests/qa/FI/screenshots/6.26-*` 共 11 張並逐張目視。畫面包括英文正常亮暗、繁中／簡中正常亮暗、簡中明細暗色、繁中空列表／搜尋無結果／500 亮色及網絡錯誤暗色。檢視後還原重拍造成的圖片差異，保留原有版本控制截圖。
- 清單 A1～A6：此兩案沒有資料寫入；有資料／空結果／搜尋空結果與表格相符，沒有錯誤卻顯示成功。B2／B3：500 有可理解訊息與 traceId，網絡中斷有明確原因；列表在錯誤時顯示載入失敗。C2／C5：空列表與搜尋無結果字句不同；草稿、審批中、已過帳、已駁回狀態及動作可辨。D1／D4／E1：未見原樣 i18n key，金額與日期可讀，亮暗色彩可辨。
- **P1 0、P2 0。** P3 1：在 1280px 繁中／簡中正常列表，客戶名稱與資金帳戶名稱被窄欄拆成三行，行高增加、掃讀較慢（D2／E3；例：`6.26-normal-light-zh-Hant.png`）。列入 `WU-FI-COLL-626-COLUMN-WIDTH`，需保留銀行參考號、金額及頁面無水平溢出的既有保護。
- 本輪只做抽查及記錄，沒有修改產品碼、需求、API 或資料表；沒有新 migration。後端 Debug 建置 0 警告／0 錯誤，前端 production 建置由上述 Playwright webServer 成功完成。

## WU-FI-COLL-626-COLUMN-WIDTH — 6.26 欄寬修正（2026-12-19T10:57:23+08:00）

- 範圍為 6.26 正常列表；空列表、搜尋空結果與錯誤提示已在上一單元抽查，此次欄寬變更不影響其文字或行為。驗證、409／422 與批次狀態不適用於本次純列表欄寬修正。
- 既有 FI-COLL-UI-101 1/1，包含金額完整顯示、銀行參考號可讀與頁面無水平溢出的斷言。重拍 6.26 正常繁中與英文亮暗截圖並逐張目視：中文客戶／資金帳戶代碼及名稱均為單行，銀行參考號仍最多兩行，金額與幣別同一行；截圖只作檢視後還原重拍差異。
- UX 清單 D2／E3 的原 P3 已修正；E1 亮暗可辨，D1 無原樣 i18n key，A／B／C 行為未變。Web Interface Guidelines：所改頁面仍有語義化表格、可見焦點、數字等寬與表格內橫向捲動；此變更無新增 P1／P2。
## WU-FI-UX-SPOT-634 — 付款與其他收款科目對照（2026-12-20T00:13:35+08:00）

- 依 FI `ui-spec.md` 6.34／6.35 抽查英文亮暗正常、未設定／空類別、必填驗證、422 科目不可用、500、409、未變更與儲存成功。6.35 另看讀取失敗與重試。單筆對照維護無部分成功、全部略過或檔案情境；逾時／斷網及無權限未有本輪截圖，沿用既有共用錯誤與權限測試。
- 沿用 `finance-purchase-payment.spec.ts` 的 FI-PAY-MAP-UI-101 與 `finance-other-collection-map.spec.ts` 的 FI-OC-MAP-UI-101／102；臨時英文流程 1/1、其他收款既有流程 2/2 通過，Playwright 的 production 建置成功。新增英文亮暗狀態圖各 14 張，位於 `tests/qa/FI/screenshots/6.34-*` 與 `6.35-*`；逐張目視。6.35「未變更」首次拍到載入遮罩，等待網絡閒置後重拍，畫面與保存資料一致。臨時碼及既有中文、正常圖的重拍差異已還原。
- 清單 A1／A3／A5／A6：兩頁未變更均為黃色警告，成功僅在映射實際變更後出現，畫面帳號與模擬保存列一致。B1／B2／B4／B5：422 理由在欄位旁、500 顯示 Trace ID 且保留輸入，409 顯示重讀後資料。C2／D1／D2／E1／E2：空態、讀取失敗與重試可區分；英文無原樣 i18n key，亮暗對比清楚，無頁面水平溢出。**P1 0、P2 0、P3 0。** 無產品碼或 migration 變更；後端 Debug 0 警告／錯誤，第一期 §14 未新增正式測試。
