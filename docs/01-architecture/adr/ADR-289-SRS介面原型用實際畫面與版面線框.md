# ADR-289：SRS 4.5 介面原型改用實際畫面與版面式線框

日期：2026-12-21T19:41:34+08:00
狀態：Accepted
工作單元：WU-DOC-P1-PROTO

## 背景

MASTER_PROMPT 15.5 規定 SRS 4.5 User Interface Prototype「依 4.4 產生 HTML 原型，Playwright 截圖」。原 DocGen 產生的 HTML 只把每個介面的 4.4 項目列成「名稱＋用途」清單，2026-12-21 人手驗收認為不像介面。WU-DOC-P1-UI-SHOTS 已用種子資料與真實 API 擷取 80 個介面的英文亮色實際畫面（`docs/05-doc-sources/ui-shots/system/{介面}-normal-light-en.png`，清單見 `docs/05-doc-sources/ui-shots-inventory.md`）。

## 決定

1. 已有實際亮色畫面的介面，SRS 4.5 直接嵌入該畫面（`RepositoryLayout.ActualScreenshot`），不再產生該介面的 HTML 原型。這偏離 15.5「依 4.4 產生 HTML 原型」，但實際畫面比任何推導出來的原型更準確，且同樣在英文介面下擷取。
2. 其餘介面（未擷取或未實作）仍由 DocGen 依 4.4 產生 HTML 再以 Playwright 截圖，但改為版面式線框（`WireframeLayout`）：應用框架（頁首、側欄）、標題列、工具列按鈕、列表介面的篩選列、表單介面的雙欄欄位、表格（灰條示意資料、操作欄、分頁）、提示框、資訊面板、對話框、頁尾按鈕。控件類型取自 4.4 Item 的「(Type)」後綴（Button、Input、Dropdown、Date Picker、Table、Alert、Description List、Select Dialog 等）；「A / B (Input, Select)」按次序配對，「A (X) + B (Y)」拆成多個控件。名稱以 `Select …` 開頭的介面畫成模態對話框。
3. 每個控件帶 4.4 項目序號標記，頁底圖例列出項目名稱、REQ_IO ID 與用途，保持原型與 4.4 的追溯；頁面標明「Wireframe」，避免讀者誤以為是實際畫面。
4. 圖說、編號、次序不變（`Figure 4.5.1.{模組}.{介面} {名稱}`），一致性檢查的 4.4／4.5 次序比對照舊。實際畫面日後補拍後，重產即自動改用實際畫面並刪除舊線框。

## 不採用

- 全部介面都用線框：已實作介面有實際畫面卻用推導圖，資訊較少且可能與系統不符。
- 未擷取介面留空或 `[Pending]`：4.5 每個介面都必須有圖（一致性檢查視 `[Pending]` 為 Error）。
- 用實際系統截圖代替 SDS 4.2：屬次序 15 WU-DOC-P1-SDS-UI，另行處理。

## 影響

- `docs/99-output/prototypes/` 只保留 120 個未擷取介面的 HTML／PNG；`index.html` 列出全部 200 個介面並註明來源。
- 15.5 的來源欄與實作不同，記錄於 change-requests 待人手決定是否修改 MASTER_PROMPT。
