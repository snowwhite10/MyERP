# PUR 介面規格

WU-PUR-008a51 僅公開後端 Draft HTTP，沒有新增畫面或 REQ_IO_A；三語亮暗畫面、錯誤提示與畫面／資料雙斷言留 008c。

WU-PUR-008a46 只有伺服器端來源模型與讀取器，沒有新增畫面或 REQ_IO_A；三語發票畫面仍待 008c。

WU-PUR-008a36 僅新增伺服器端離線組裝入口，沒有新增畫面或介面欄位。

WU-PUR-008a35 僅提供伺服器端離線 EF 變更組裝，無新增介面欄位或畫面；發票建立／修訂畫面仍由 008c 交付。

## WU-PUR-008c2b 介面 3.20／3.21 Purchase Invoice Create／Edit（2026-11-29T12:30:26+08:00，ADR-237）

路由 `/pur/purchase-invoices/new`（全公司 `PUR.INVOICE.CREATE`）與 `/pur/purchase-invoices/:id/edit`（全公司 `PUR.INVOICE.EDIT`，只有 Draft 可修改），未儲存離開守衛。4.19 列表「新增發票」（CREATE）、Draft 明細「修改」（EDIT）；儲存成功導向 `/pur/purchase-invoices?id=N` 並開啟明細。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.20.1 | Order Picker (Input) | Select dialog of Approved orders with invoiceable Posted receipt lines (order no., date, supplier code · name, currency, invoiceable lines; keyword = order no.). Changing the order after typing asks first. Locked on 3.21. Unreadable order (422) explained beside the lines. | Choose the invoiced order. | Select dialog | Company-wide CREATE / EDIT | — | Developer | REQ_F4113.8.2 |
| REQ_IO_A3.20.2 | Invoice Header (Input) | Supplier invoice number (required, ≤80 UTF-16, no invisible characters; hint: unique per supplier ignoring case / width), invoice date, supplier · currency read-only. 409 duplicate number shown beside the field and focused. | Identify the supplier document. | Text / date | Company-wide CREATE / EDIT | REQ_IO_A3.20.1 | Developer | REQ_F4113.8.2 |
| REQ_IO_A3.20.3 | Invoice Lines (Form) | One row per Posted receipt line with quantity left: receipt no. / date / line, order line, item code · name, received / returned / pending / invoiced / reserved by matching / invoiceable, order price and rate. Inputs: quantity (blank = not invoiced), unit price and tax rate prefilled from the order. Live net / tax / gross per line and totals (4 dp, half away from zero). Warnings: above invoiceable (MATCH will refuse), price / rate differs from order (MATCH difference). Saved rows first on 3.21 labelled with their invoice line number. | Enter what the supplier billed. | Row form | Company-wide CREATE / EDIT | REQ_IO_A3.20.1 | Developer | REQ_F4113.8.2, REQ_F4113.8.3 |
| REQ_IO_A3.20.4 | Save Draft (Button) | Disabled with reason until an order is chosen; local errors listed and first focused, nothing sent. Success toast names number and line count ("no receipt quantity reserved until matching"). 409 version → confirmed reload; NOT_DRAFT / 404 re-read; source 422 refresh lines keeping input; lock 409 keeps input; timeout / 5xx "cannot confirm whether saved" with trace ID. | Save a Draft invoice. | Button | Company-wide CREATE / EDIT | REQ_IO_A3.20.2, REQ_IO_A3.20.3 | Developer | REQ_F4113.8.2 |

4.21 uses the same form component as 4.20 but has its own saved-document fields and edit rules.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.21.1 | Not Editable (Notice) | A non-Draft invoice opened on 3.21 shows its state and that only a draft can be edited; no form. | Prevent edits the server would refuse. | Notice | Company-wide EDIT | — | Developer | REQ_F4113.8.2 |
| REQ_IO_A3.21.2 | Saved Order (Read-only Field) | Shows the saved order number, supplier and currency. The order cannot be changed during revision. | Keep the invoice tied to its saved source. | Read-only text | Draft only | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.2 |
| REQ_IO_A3.21.3 | Invoice Header (Input) | Edit the supplier invoice number and invoice date; a duplicate number is explained beside the number field. | Correct the saved supplier document. | Text / date | Draft; number required and at most 80 UTF-16 units | REQ_IO_A3.21.2 | Developer | REQ_F4113.8.2 |
| REQ_IO_A3.21.4 | Invoice Lines (Form) | Saved receipt lines appear first with their invoice line numbers, followed by currently invoiceable receipt lines; quantity, price and tax rate can be revised. Source quantities and amounts remain read-only. | Correct billed quantities and values against the current source. | Row form | Draft; 1–1000 billed rows | REQ_IO_A3.21.2 | Developer | REQ_F4113.8.2, REQ_F4113.8.3 |
| REQ_IO_A3.21.5 | Save Revision (Button) | Sends the loaded version. Local field errors are shown and focused without a request; 409 offers a confirmed reload, while source refusals refresh availability without discarding typed values. Success identifies the saved invoice and line count. | Save a corrected Draft invoice. | Button | Company-wide EDIT; Draft and matching version | REQ_IO_A3.21.3, REQ_IO_A3.21.4 | Developer | REQ_F4113.8.2 |

## WU-PUR-008c1 介面 3.19 Purchase Invoice View（2026-11-26T22:39:48+08:00）

路由 `/pur/purchase-invoices`，選單「採購管理 → 採購發票」，需全公司 `PUR.INVOICE.VIEW`。本頁唯讀：建立／修訂（4.20／4.21）屬 008c2，MATCH／RESOLVE、匯出屬 008c3，POST 屬 008b；已比對狀態只說「尚未過帳到應付帳款」，不宣稱已入帳。金額以伺服器原始位數顯示（不經 double）。供應商／採購單／收貨行暫以 `#ID` 顯示，名稱隨 008c2 來源選項補上。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.19.1 | Invoice Filters (Input) | Supplier invoice number (≤80), status, date range, supplier ID and order ID; reversed range or non-positive ID is explained and never sent. | Find invoices. | Text / enum / date / ID | Current company | None | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.19.2 | Invoice List (Table) | Number, date, supplier (saved code · name), order (saved number; deleted or missing references fall back to #ID — INV-UX-P3), lines, net, tax, gross with currency and state tag; server sort (number / date / gross) and paging; distinct empty, no-result and load-failed messages. | Open an invoice. | Paged table | Company-wide VIEW | REQ_IO_A3.19.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.19.3 | Invoice Detail (Panel) | State and state hint, supplier code · name and order number (fallback #ID), totals, version, last change, saved lines (receipt line, quantity, price, tax rate, net, tax, gross). 404 explains deletion or other company and reloads the list. | Explain the saved invoice. | Panel | Company-wide VIEW | REQ_IO_A3.19.2 | Developer | REQ_F4113.8.1, REQ_F4113.8.3 |
| REQ_IO_A3.19.4 | Difference Decisions (Table) | Each RESOLVE decision: invoice version, line, Accept / Reject, reason, signed net / tax / gross difference, decider and time; empty state when none. | Audit difference handling. | Table | Company-wide VIEW | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.4, REQ_F4113.8.5 |
| REQ_IO_A3.19.5 | Match (Button) | Draft only, with PUR.INVOICE.MATCH. Confirms that receipt quantity is reserved and nothing is posted; sends the saved version. Toast: Matched "not yet posted to payables" or Disputed "decide each difference". 409 / 422 reason shown on the detail; conflict or status errors re-read the detail; lock timeout / insufficient quantity keep the screen. | Compare the invoice with order and receipts. | Button + confirm | Company-wide MATCH | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.3 |
| REQ_IO_A3.19.6 | Difference Resolution (Form) | Disputed only. Each differing line lists kind, order value → invoice value and signed difference (exact digits; tax rate in %). With PUR.INVOICE.RESOLVE: Accept / Reject radio and reason (1–500 after trimming) per line; missing input is explained per line and focused, nothing sent. Confirm shows accepted / rejected counts; success toast says Matched-not-posted or back-to-Draft-with-reservation-released. Errors appear beside the submit button; reasons for lines that still differ survive a reload. Without RESOLVE: differences only plus a permission note. No computable difference: explanation, no submit. | Decide every price / tax difference with a reason. | Form | Company-wide RESOLVE | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.4, REQ_F4113.8.5 |
| REQ_IO_A3.19.7 | Export CSV (Button) | Only with PUR.INVOICE.EXPORT. Downloads purchase-invoices.csv for the applied filters and sort (no paging) in the current language; saved only when X-Export-Row-Count matches the file. Success states the line count; 0 lines warns that no file was downloaded; mismatch, 422 10,000-line limit, 403, 400 (field reasons), 5xx (trace ID), timeout and network each explain why. Disabled with a reason while loading, after a failed list, with no invoices or no filter results, and while exporting; new filters, sort or company cancel a running export. | Take invoice lines to a spreadsheet. | Button + live result | Company-wide EXPORT | REQ_IO_A3.19.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.19.8 | Post to Payables (Button) | Matched only. Confirmation names the invoice, gross and currency, and explains that an AP item and journal will be created and the invoice cannot be revised. Sends the saved version; success identifies FI records, replay reports no new write, and refusals show their reason with trace ID for 500. | Post a matched invoice to payables. | Button + confirm | Company-wide POST; Matched only | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.5 |
| REQ_IO_A3.19.9 | Posting References (Panel fields) | Posted only: posting time and saved payable, journal and source IDs. With the corresponding FI view permission, payable and source link to FI Purchase Source Interface 5.28 using its saved FI source ID, and journal links to the GL journal page using its saved journal ID. Links support copy and new tab; without permission or a target ID, show plain text. | Trace the posted FI records. | Links / labels | PUR.INVOICE.VIEW; AP.PURCHASE_SOURCE.VIEW / GL.JOURNAL.VIEW for links | REQ_IO_A3.19.3 | Developer | REQ_F4113.8.1, REQ_F4113.8.5 |

WU-PUR-008c3b（2026-11-26T23:11:02+08:00）：4.19 新增 4.19.5／4.19.6；頁面不再是唯讀（建立／修訂仍屬 008c2，匯出屬 008c3c）。截圖：`tests/qa/PUR/screenshots/4.19-{match-draft,match-422,resolve-validation,resolve-filled,resolve-409,resolved-draft}-{light,dark}-zh-Hant.png`、`3.19-resolve-light-{en,zh-Hans}.png`。

WU-PUR-008c3c2（2026-11-26T23:37:15+08:00，ADR-203）：4.19 新增 4.19.7 匯出 CSV。截圖：`tests/qa/PUR/screenshots/4.19-export-{ready,success,empty,mismatch,disabled,400,403,422,500,view-only}-*.png`（成功三語亮暗、錯誤 zh-Hans 亮暗）；UX 審查無 P1／P2。

## WU-PUR-008d 三單比對介面預案（尚無畫面）

在既有 4.18 後追加 4.19～4.21，REQ_IO_A 欄位 ID 在 008c 實際畫面時分配。三語亮暗、每頁正常／空／無結果／無權／驗證／500／成功／差異狀態皆需截圖及畫面／資料雙斷言。

4.20／4.21 的供應商發票號輸入最多 80 個 UTF-16 字元；提交時顯示 BR-PUR-036a 的空值／非法字元原因，正規化重複由 008a 回 409 並指出該欄。此切片沒有前端畫面。
008a30 僅提供改號持有列離線寫入計畫，沒有新增畫面或欄位；畫面上的 409 重號提示由 008c 驗收。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.19 | Purchase Invoice View Interface | `/pur/purchase-invoices` | REQ_F4113.8.1, REQ_F4113.8.3, REQ_F4113.8.4, REQ_F4113.8.5, REQ_F4113.8.6 | `PUR.INVOICE.VIEW` |
| 3.20 | Purchase Invoice Create Interface | `/pur/purchase-invoices/new` | REQ_F4113.8.2 | `PUR.INVOICE.CREATE` |
| 3.21 | Purchase Invoice Edit Interface | `/pur/purchase-invoices/:id/edit` | REQ_F4113.8.2, REQ_F4113.8.3, REQ_F4113.8.4 | `PUR.INVOICE.EDIT`；差異另需 `RESOLVE` |

列表及詳情分開顯示訂單量、Posted 收貨、退貨／待審退貨、其他匹配預留、已開票與本單可開票量；每行顯示訂單基準、發票輸入、價差／稅差及原因。價稅差異接受按鈕只對 `RESOLVE` 可用，需填理由；數量超額僅提示修訂，不能覆核。POST 按鈕說明「已匹配、FI 可用且仍有可開票量」等停用原因。成功只在服務回保存狀態後顯示，零變更、拒絕、409、422、500／traceId、逾時顯示具體三語訊息；換公司或請求失敗清舊詳情。沒有檔案上傳；VIEW CSV 如實作沿用完整讀取與公式防護。

## WU-PUR-007d 收貨／退貨介面預案（尚無畫面）

Purchase Inbound View／Create／Edit Interface 為 4.4～4.6；退貨介面按既有 4.15 之後追加 4.16～4.18，不改原編號。正式 REQ_IO_A 欄位 ID 在前端畫面實作時分配；007d 只固定介面順序、權限與交互。INV 的 Purchase Inbound (Approval) 5.19 由 PUR 單據與 SYS 待審承載，不另設 INV 寫入畫面。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.4 | Purchase Inbound View Interface | `/pur/purchase-receipts` | REQ_F4113.2.1, REQ_F4113.2.4, REQ_F4113.2.5, REQ_F4113.2.6 | `PUR.RECEIPT.VIEW` |
| 3.5 | Purchase Inbound Create Interface | `/pur/purchase-receipts/new` | REQ_F4113.2.2 | `PUR.RECEIPT.CREATE` |
| 3.6 | Purchase Inbound Edit Interface | `/pur/purchase-receipts/:id/edit` | REQ_F4113.2.3 | `PUR.RECEIPT.EDIT` |
| 3.16 | Purchase Return View Interface | `/pur/purchase-returns` | REQ_F4113.7.1, REQ_F4113.7.3 | `PUR.RETURN.VIEW` |
| 3.17 | Purchase Return Create Interface | `/pur/purchase-returns/new` | REQ_F4113.7.2 | `PUR.RETURN.CREATE` |
| 3.18 | Purchase Return Edit Interface | `/pur/purchase-returns/:id/edit` | REQ_F4113.7.2 | `PUR.RETURN.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.4.1 | Receipt Filters (Input) | Filter saved receipts by receipt or purchase order number, business date range, status, purchase order ID and sort. | Find authorized receipts. | Text / date / enum / ID | Current company; end date ≥ start date; positive order ID | None | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.4.2 | Receipt List (Table) | Show saved number, date, purchase order number, supplier, status, currency, line count and total quantity with server paging. | Open a saved receipt. | Paged table | VIEW scope | REQ_IO_A3.4.1 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.4.3 | Saved Receipt Detail (Panel) | Show status with its stock effect, lines with order line, item, warehouse, six-place quantity, saved base unit cost and lot / serial capture. | Explain what was received and whether stock changed. | Panel | VIEW scope | REQ_IO_A3.4.2 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.4.4 | Export / Print (Button) | CSV uses applied filters and sort, all saved lines in VIEW ∩ EXPORT scope, 10000-line cap, BOM and formula guard; 0 rows or 422 downloads nothing. Print refetches the saved detail first and aborts on read error. The print has the company header, with the logo and stamp when switched on. | Share current saved receipts. | UTF-8 CSV / print | VIEW + EXPORT for CSV; VIEW for print | REQ_IO_A3.4.1 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.4.5 | Submit / Delete (Button) | Draft: SUBMIT (confirm explains that quantity is reserved now and stock is added only on final approval; zero-step posts at once) and DELETE (danger confirm; number never reused, stock and order unchanged). Rejected: SUBMIT disabled, revise first. PendingApproval / Posted: text only. Refusals shown on the detail with the receipt line for lot / serial reasons; 409 / status 422 re-read the saved receipt (list row follows); 404 reloads the list. | Send a saved draft receipt for approval or discard it. | Button / confirm dialog | SUBMIT / DELETE permission and scope; body or query version | REQ_IO_A3.4.3 | Developer | REQ_F4113.2.4, REQ_F4113.2.6 |
| REQ_IO_A3.5.1 | Receipt Header (Form) | Choose an approved purchase order that still has an open quantity (number, date, supplier, currency, open line count) and the business date; the supplier and currency follow the order. | Start a receipt from its purchase order. | Picker / date | CREATE; current company; valid ISO date | REQ_IO_A3.4.2 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.5.2 | Receipt Lines (Form) | One row per open order line: item code / name, tracking mode, ordered / received / pending / open quantity and saved base unit cost (missing cost warned). Received quantity (blank = not received, > 0, 13+6 digits), warehouse, lots (number ≤ 50, quantity, optional manufacture / expiry date) or serials (one per line, ≤ 100, whole quantity). Over-open and incomplete capture only warn; submit rechecks. | Record what arrived, where and with which lot / serial numbers. | Decimal(19,6) / picker / text / date | Total capture ≤ quantity; no repeats per line; 1–1000 received rows | REQ_IO_A3.5.1 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.5.3 | Save (Button) | Saves the whole draft once (no reservation, no stock); success names the number and line count and opens the saved detail; refusals explain in the user's language, mark the row a `lineNo` names and say nothing was saved; unsaved changes are protected. | Keep a draft receipt. | Button | CREATE | REQ_IO_A3.5.2 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.6.1 | Receipt Revision (Form) | Draft / Rejected only: saved rows first (also rows with no open quantity left), then open order lines; the purchase order is read-only; saved line numbers are kept and new rows are numbered above every saved number; PUT with the loaded version (Rejected returns to Draft); 409 offers a confirmed reload; a status change re-reads. | Correct a draft or rejected receipt without lost updates. | Form | EDIT; version | REQ_IO_A3.4.3 | Developer | REQ_F4113.2.3 |

WU-PUR-007e1（2026-11-28T21:57:23+08:00，ADR-228）：4.4 已實作 `/pur/purchase-receipts`（選單「採購收貨」，需 VIEW）。篩選與排序寫入 URL；列表顯示採購單號（摘要缺號時顯示「採購單 ID n」）；詳情面板依狀態說明庫存影響（草稿未變動、待審只預留、駁回已釋回、過帳已入庫），逐行顯示採購單行、物料、倉庫、數量、本位幣單位成本（註明不可修改）與批號（生產／有效日期）或序號。匯出僅 EXPORT 時顯示，停用原因以提示文字說明；成功／0 行警告／不完整／422 上限／403／400／逾時各自提示。列印先重新 GET 詳情。送審／刪除留 007e2，表單留 007e3。截圖：`tests/qa/PUR/screenshots/4.4-*.png`（21 張）。

WU-PUR-RECEIPT-DETAIL-NULL（2026-12-23T22:08:21+08:00）：4.4 詳情明細行未記錄倉庫或單位成本時顯示「未提供」（zh-Hans「未提供」、en「Not provided」），數量顯示已入庫數量；亮暗色、繁中與英文已截圖目視。REQ_IO_A 欄位不變。

WU-PUR-RECEIPT-NULL-HINT-P3（2026-12-23T22:56:19+08:00）：4.4 詳情為已過帳且任一明細未記錄倉庫或單位成本時，庫存說明改為「已過帳，但部分明細未記錄倉庫或單位成本，請查看下方標示「未提供」的明細。」，不再聲稱已按保存的單位成本入庫；其他狀態與資料完整的單據不變。英文亮暗、繁中與簡中亮色已截圖目視。REQ_IO_A 欄位不變。

WU-PUR-007e2（2026-11-29T01:28:37+08:00）：4.4 詳情加入送審／刪除（REQ_IO_A3.4.5）。Draft 顯示「送審」與「刪除」（各依 PUR.RECEIPT.SUBMIT／DELETE 權限）；無明細的 Draft 停用送審並說明；Rejected 只顯示停用的送審，說明須先修訂回草稿才可送審或刪除（後端只刪 Draft）；PendingApproval／Posted 不顯示按鈕並以文字說明。送審確認框說明數量即時預留、最終核准才入庫、追蹤物料須有足量批號／序號；成功提示依回應狀態（待審：核准前庫存不變；Posted：零步驟已入庫）。拒絕原因顯示在詳情，批序號錯誤另列「收貨行 n」；409 與狀態已變更的 422 重新讀取保存詳情並同步列表列；404 關閉詳情並重新載入列表。截圖：`tests/qa/PUR/screenshots/4.4-actions-*.png`（13 張）。

WU-PUR-007e3b（2026-11-29T02:04:00+08:00）：4.5 `/pur/purchase-receipts/new`（CREATE）與 4.6 `/pur/purchase-receipts/:id/edit`（EDIT）已實作（REQ_IO_A3.5.1～3、3.6.1）。4.4 列表加「新增收貨」（CREATE），詳情 Draft／Rejected 加「修改」（EDIT）。表單只需 RECEIPT.CREATE／EDIT（007e3a 選項 API），不需採購單或主檔查看權；倉庫標籤在修訂時沿用已保存 ID（`#n`），選擇後顯示代碼與名稱。保存錯誤使用表單專用用語（pur.receipt.form.error，「未儲存」），與送審用語（errors.PUR.RECEIPT）分開。截圖：`tests/qa/PUR/screenshots/4.5-*.png`、`4.6-*.png`。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.16.1 | Return Filters (Input) | Filter saved returns by return or purchase order number, business date range, status, purchase order ID and sort. | Find authorized returns. | Text / date / enum / ID | Current company; end date ≥ start date; positive order ID | None | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.16.2 | Return List (Table) | Show number, date, purchase order, supplier, status, currency, line count, total quantity and base-currency return amount, marked "Estimate" until posted, with server paging. | Open a saved return and see its value. | Paged table | VIEW scope | REQ_IO_A3.16.1 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.16.3 | Saved Return Detail (Panel) | Show status with its stock effect, lines with source receipt / line, item, warehouse, six-place return quantity, still-returnable quantity, unit cost (original inventory cost once posted, otherwise receipt cost marked estimate) and lot / serial. | Explain what is returned and whether stock changed. | Panel | VIEW scope | REQ_IO_A3.16.2 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.16.4 | Export / Print (Button) | CSV of applied filters and sort, one row per saved line in VIEW ∩ EXPORT scope, 10000-line cap; 0 rows or 422 downloads nothing. Print refetches the saved detail first and aborts on read error. The print has the company header, with the logo and stamp when switched on. | Share current saved returns. | UTF-8 CSV / print | VIEW + EXPORT for CSV; VIEW for print | REQ_IO_A3.16.1 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.16.5 | Submit / Delete (Button) | Draft: submit (reserves receipt-line quantity; stock leaves only on final approval or at once for zero-step flows) and delete (soft, number not reused), each confirmed; refusals name return lines and per receipt line requested vs returnable (and invoiced); 409 / changed status re-read the saved return; 404 reloads the list. | Move a return into approval or discard a draft. | Buttons + confirm | SUBMIT / DELETE permission; Draft only | REQ_IO_A3.16.3 | Developer | REQ_F4113.7.3 |

The create form at 4.17 uses the same component as the edit form, with a new order selection and no saved version.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.17.1 | Return Header (Form) | Choose a purchase order with at least one returnable Posted receipt line (number, date, supplier, currency, returnable line count) and the business date; supplier and currency follow the order. | Start a return from received goods. | Picker / date | CREATE or EDIT options only; valid ISO date | REQ_IO_A3.16.2 | Developer | REQ_F4113.7.2 |
| REQ_IO_A3.17.2 | Return Lines (Form) | One row per returnable Posted receipt line: receipt number / date / line, item, tracking mode, received / returned / pending / returnable, invoiced and not-yet-invoiced returnable, receipt unit cost. Return quantity (blank = not returned, > 0, 13+6 digits; whole units for serials); issuing warehouse defaults to the receipt warehouse (another active one may be chosen); lots captured on the receipt with a return quantity each (≤ received lot quantity), serials ticked from the receipt capture. Warnings: above returnable (save refused), above not-yet-invoiced (submit refused), picks short of quantity (submit refused). | Return exactly what was received. | Text / picker / checkbox | Picks ≤ quantity; 1–1000 rows | REQ_IO_A3.17.1 | Developer | REQ_F4113.7.2 |
| REQ_IO_A3.17.3 | Save (Button) | Saves the whole draft once (no reservation, no stock); success names number and line count and opens the saved detail; refusals explain in the user's language, mark the rows `lineNo` / `lineNos` name, show per receipt-line requested / returnable exact digits and say nothing was saved. | Keep a draft return. | Button | Unsaved-changes guard | REQ_IO_A3.17.2 | Developer | REQ_F4113.7.2 |

The edit form at 4.18 keeps the saved order and row identities while refreshing available receipt quantities.

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.18.1 | Return Revision (Form) | Draft / Rejected only: saved rows first (also fully returned ones), then returnable receipt lines; the purchase order is read-only; saved lot picks restored; saved line numbers kept, new rows numbered above them; 409 keeps input and offers a confirmed reload; a Rejected return goes back to Draft. | Correct a draft or rejected return. | Form | EDIT scope; version check | REQ_IO_A3.16.3 | Developer | REQ_F4113.7.2 |
| REQ_IO_A3.18.2 | Business Date (Date Picker) | Shows the saved return date and allows correction before resubmission. | Set the revised return's business date. | yyyy-MM-dd | Draft or Rejected; valid ISO date | REQ_IO_A3.18.1 | Developer | REQ_F4113.7.2 |
| REQ_IO_A3.18.3 | Save Revision (Button) | Sends the loaded version. A conflict keeps typed input and offers confirmed reload; a Rejected return becomes Draft on success. Refused rows and quantities are explained without a success message. | Save a revised return. | Button | EDIT scope; Draft or Rejected | REQ_IO_A3.18.1, REQ_IO_A3.18.2 | Developer | REQ_F4113.7.2 |

WU-PUR-007e5b（2026-11-29）：4.17 `/pur/purchase-returns/new`（CREATE）與 4.18 `/pur/purchase-returns/:id/edit`（EDIT）已實作（REQ_IO_A3.17.1～3、3.18.1～3），4.16 列表加「新增退貨」（CREATE），詳情 Draft／Rejected 加「修改」（EDIT）。選項只用 007e5a 端點，不需 ORDER／RECEIPT.VIEW 或 MD.VIEW。

WU-PUR-007e4（2026-11-29T02:31:32+08:00，ADR-230）：4.16 已實作 `/pur/purchase-returns`（選單「採購退貨」，需 PUR.RETURN.VIEW）。篩選與排序寫入 URL；列表顯示退貨金額（本位幣），未過帳標「暫估」並以畫面註解說明；詳情金額取同版本列表摘要（ADR-230），版本已變時顯示「—」直到重新搜尋。逐行顯示來源收貨單／行、尚可退量、單位成本及成本來源（入庫原成本或收貨單位成本暫估）與批號／序號。送審／刪除沿 4.4 模式：Draft 才可用，Rejected 停用送審並說明須先修訂，待審／過帳不顯示按鈕並說明；拒絕時列出受影響退貨行（表格標示）與各收貨行申請量／尚可退量（開票限制另列已開票或匹配量）；零步驟送審的 INV 庫存／批序號拒絕亦有三語原因。截圖：`tests/qa/PUR/screenshots/4.16-*.png`（36 張）。修改入口屬 007e5。
WU-PUR-007e7b（2026-11-29T11:28:36+08:00，ADR-233／234）：4.4／4.16 列表供應商與詳情供應商、物料、倉庫改顯示「代碼 · 名稱」（MD 無名稱只顯示代碼；API 回 null 退回 #ID），收貨詳情採購單行顯示「採購單號 #行號」。列表「採購單」篩選改為顯示所選單號的唯讀框＋「選擇…」（開啟採購單選擇視窗，依單號搜尋、新到舊）＋「清除」；選擇鈕需 PUR.ORDER.VIEW，無此權限時提示原因，連結帶入的篩選仍可清除；URL 與 API 仍傳 purchaseOrderId。截圖：`tests/qa/PUR/screenshots/3.4-order-filter-dialog-light-zh-Hant.png`、`3.16-order-filter-dialog-light-zh-Hant.png` 及重拍的 4.4／4.16 列表、詳情、動作狀態。

列表顯示狀態、已保存行數、來源量／已收或已退／待審預留／可用量，空列表、搜尋無結果與無權分開說明。表單以授權選擇器選來源行，逐行顯示物料、倉儲、批序號、六位量及原成本來源；不可編輯來源與成本。按鈕停用須說明狀態／權限／無餘量；送審確認框說明只有最終核准才改庫存。成功提示只用已保存回應與重讀後的庫存／餘量；零變更、409、422、500／traceId、逾時和斷線皆有具體三語提示。換公司、篩選或錯誤時清除舊詳情與來源選項。每頁正常、空、驗證、伺服器錯誤、成功、整單拒絕的亮暗截圖與畫面／資料雙斷言由前端子單元完成。無檔案上傳；CSV 沿完整讀取、BOM、10000 行和公式防護規則。

## WU-PUR-006d 採購單介面設計（尚無畫面）

介面為 4.1～4.3，名稱與順序固定。三語亮暗、正常／空／無搜尋結果／無權／逐欄錯誤／伺服器錯誤／成功及警告狀態由 006 前端單元實作並截圖審查。VIEW、CREATE、EDIT 路由各用本動作權限；沒有 VIEW 的 CREATE／EDIT 用戶仍可經專用選項與編輯詳情操作。所有停用按鈕標示狀態或權限原因；提交成功訊息須以保存後單號、行數與請購實際餘量核對，全部失敗不宣稱成功。列印先重新 GET 保存詳情；CSV 沿用完整讀取、10000 明細行上限與公式防護模式。

WU-PUR-006e4（2026-11-28T10:28:58+08:00）：4.1 已實作 `/pur/purchase-orders`（選單「採購單」，需 VIEW）。篩選為單號、起迄日、狀態、供應商 ID、請購行 ID 與單一排序（業務日期／單號升降），已套用條件寫入 URL；列表伺服器分頁；詳情面板顯示保存表頭、匯率、本位幣金額、來源詢價單（無則「人工建立」）、逐行決標 ID、請購單號／行號與原量／已轉量／餘量，以及 SYS 各輪審批（新到舊，輪次用訂單狀態同一詞彙）。匯出按鈕僅有 EXPORT 時顯示，停用原因以提示文字說明；成功／0 行警告／不完整／422 上限／403／400／逾時各自提示。列印先重新 GET 詳情、以回應覆蓋畫面再開列印，讀取失敗顯示原因不列印，404 重新載入列表。送審／刪除／取消按鈕留 006f。截圖：`tests/qa/PUR/screenshots/4.1-*.png`（21 張）。

WU-PUR-006f1（2026-11-28T10:43:40+08:00）：4.1 詳情加入生命週期按鈕（REQ_IO_A3.1.4）。Draft 顯示「送審」與「刪除」，Rejected 顯示「刪除」與停用的「送審」（提示須先修訂並儲存），無明細的 Draft 停用送審並說明；Approved 顯示「取消訂單」，開啟內嵌原因表單（必填、最多 500 字、自動聚焦、逐欄錯誤）；PendingApproval／Cancelled 不顯示按鈕，改以文字說明。各按鈕依 SUBMIT／DELETE／CANCEL 權限顯示，處理中全部停用並說明。送審、刪除、取消均先確認（刪除與取消為危險樣式並說明後果）；成功提示依保存結果（待審／立即核准／已刪除／已取消並釋回），之後更新列並重新讀取詳情（刪除則重新載入列表）。拒絕原因顯示在詳情：請購量不足逐行列出訂單行、需求與可用量，無效來源列出訂單行；409 與狀態已變更的 422 重新讀取保存詳情，404 關閉詳情並重新載入列表。截圖：`tests/qa/PUR/screenshots/4.1-actions-*.png`（14 張）。

WU-PUR-006f2b（2026-11-28T11:14:15+08:00，ADR-217）：4.2 已實作 `/pur/purchase-orders/new`（CREATE 守衛＋未保存提醒），列表右上「新增採購單」只在有 CREATE 時顯示。表頭：供應商選擇器（只列已核准啟用）、業務日期（有效時重讀 create-context）、幣別（只有一個時自動帶入）、備註 ≤500；明細 1～1000 行：物料、選填請購來源（先選物料，顯示單號／行號／請購量／已轉量／餘量，可清除，改物料時移除不符來源並說明，超過餘量軟性警告）、數量與單價（13 位整數＋6 位小數，以文字送出）、當日有效進項稅率。改日期使原稅率／幣別失效時清除並指出行號。金額不在前端預估，儲存後在 4.1 詳情顯示。逐欄錯誤、400 欄位、422 MD／來源／幣別、500 traceId 都附「採購單未儲存」；成功提示單號與行數並開啟 `/pur/purchase-orders?id=<id>` 的保存詳情（無 VIEW 則留在本頁顯示單號並重設）。截圖：`tests/qa/PUR/screenshots/4.2-{normal,filled-over,success,validation,422,500}-{light,dark}-zh-Hant.png`、`3.2-filled-light-{en,zh-Hans}.png`。

WU-PUR-SAVE-UNKNOWN-PO（2026-11-29T12:40:44+08:00，ADR-235）：4.2／4.3 儲存遇逾時／連線中斷（status 0）或 5xx 時，不再附「採購單未儲存，資料未變更」，改為「無法確認採購單是否已儲存。請先到採購單列表核對，再決定是否重新儲存。」（三語 key `pur.order.form.saveUnknown`），仍顯示 traceId 並保留輸入；400／409／422 維持「未儲存」。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.1 | Purchase Order View Interface | `/pur/purchase-orders` | REQ_F4113.1.1, REQ_F4113.1.4, REQ_F4113.1.5, REQ_F4113.1.6 | `PUR.ORDER.VIEW` |
| 3.2 | Purchase Order Create Interface | `/pur/purchase-orders/new` | REQ_F4113.1.2 | `PUR.ORDER.CREATE` |
| 3.3 | Purchase Order Edit Interface | `/pur/purchase-orders/:id/edit` | REQ_F4113.1.3 | `PUR.ORDER.EDIT` |
| 3.7 | Select Supplier Interface | `/pur/purchase-orders/new` (shared select dialog) | REQ_F4113.1.2 | `PUR.ORDER.CREATE` or `PUR.ORDER.EDIT`; options use the caller's scope |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.1.1 | Order Filters (Input) | Filter saved orders by number, date, supplier, state and requisition source. | Find authorized orders. | Text / date / ID / enum | Current company | None | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.1.2 | Order List (Table) | Show saved number, supplier, state, currency and amount with server paging. | Open a saved order. | Paged table | VIEW scope | REQ_IO_A3.1.1 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.1.3 | Saved Order Detail (Panel) | Show immutable award source, requisition quantities, lines, version and approval history. | Explain order and quantity changes. | Panel | VIEW scope | REQ_IO_A3.1.2 | Developer | REQ_F4113.1.1, REQ_F4113.1.4, REQ_F4113.1.5 |
| REQ_IO_A3.1.4 | Submit / Delete / Cancel (Button) | Show only allowed action and its disabled reason; confirm cancellation and quantity release. | Control order lifecycle. | Button | SUBMIT / DELETE / CANCEL | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.4, REQ_F4113.1.6 |
| REQ_IO_A3.1.5 | Export / Print (Button) | CSV uses applied filters and sort, all saved VIEW-visible lines, 10000-line cap, BOM and formula guard; 0 rows or 422 downloads nothing. Print refetches one saved detail before opening print, and aborts on read error. The print has the company header, with the logo and stamp when switched on, and the purchase order footer; approval history, award and requisition quantities are not printed. | Share current saved orders. | UTF-8 CSV / print | VIEW + EXPORT for CSV; VIEW for print | REQ_IO_A3.1.1 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.2.1 | Order Header (Form) | Select supplier, business date and currency from authorized current-company choices. | Define purchase terms. | Reference / date | Active supplier and currency | None | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.2 | Order Lines (Table) | Select active items and optional approved requisition lines; show remaining quantity, price, input tax and line amount. | Build a draft without reserving demand. | 1–1000 rows / decimal | Positive six-place quantity, nonnegative six-place price | REQ_IO_A3.2.1 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.3 | Save Draft (Button) | Save the whole draft and show actual order number and line count. | Confirm persisted creation. | Button | CREATE | REQ_IO_A3.2.2 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.3.1 | Order Revision (Form) | Edit eligible manual lines with version; show award lines as immutable. | Prevent changing awarded evidence. | Form / rows | Draft or revised rejection | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.3.2 | Save Revision (Button) | Show stale version, inactive reference and saved result distinctly. | Prevent lost updates. | Button | EDIT | REQ_IO_A3.3.1 | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.7.1 | Supplier Search (Input) | Search active, approved suppliers available to the current company and action scope; explain empty results and failed loads separately. | Find an eligible supplier. | Text | Current company and caller scope | None | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.7.2 | Supplier Results (Table) | Show supplier code and name with server paging; preserve the current draft if loading fails or the dialog is cancelled. | Review the supplier before selection. | Paged table | Eligible supplier options | REQ_IO_A3.7.1 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.7.3 | Confirm / Cancel (Button) | Confirm only a selected eligible row; cancellation leaves the purchase order draft unchanged. | Apply a supplier choice deliberately. | Buttons | One selected row for confirm | REQ_IO_A3.7.2 | Developer | REQ_F4113.1.2 |

WU-PUR-006f3（2026-11-28T11:30:57+08:00）交付 4.3：與 4.2 共用表單元件，路由帶 `:id` 即修訂模式，經 `GET /{id}/edit` 載入（只需 EDIT）。標題含單號；駁回單說明保存後回草稿需重送；含決標行時供應商停用、幣別唯讀，決標行以唯讀文字顯示物料／數量／單價／稅率並保留原行號，不可移除。非 Draft／Rejected 只顯示狀態原因、不提供輸入。409 保留輸入並經確認重新載入；422 `NOT_EDITABLE`／`AWARD_LINE_LOCKED` 說明後重讀；成功有 VIEW 時開保存詳情，否則留在本頁顯示結果並重讀。4.1 詳情在 Draft／Rejected 且有 EDIT 時顯示「修改」。供應商／物料沒有選項資料時顯示 `#ID`。

## WU-PUR-005a 詢價／報價／比價介面預案（005f 才交付畫面）

介面按 4.1～4.7 及既有請購 4.8～4.10 後追加，不改舊編號。預計所有畫面三語、亮暗；列表空、無搜尋結果、無權、驗證錯誤、伺服器錯誤、成功與無變更均有獨立提示。此切片只固定規格，截圖與 E2E 留 005f。

WU-PUR-005f1 先交付 4.11 的唯讀部分：服務端查單號／日期／狀態／請購來源及分頁，篩選與頁碼保存到 URL query 供分享與返回；點單號顯示已保存明細和受邀快照。換公司、重新查詢、換頁或請求失敗時關閉舊詳情。005f2b 在詳情補發送／關閉、確認和三語結果；報價與轉單屬 005f3。

WU-PUR-005f3a 交付 4.14 唯讀切片：以 `PUR.QUOTATION.VIEW` 路由守衛直接開啟詢價報價列表，按供應商 ID、狀態、指定有效日篩選並保存 URL query／頁碼；詳情逐版列出不可變修訂、原幣六位單價與稅率 ID。撤回、已決標及過期仍可查歷史；換公司、換篩選、換頁或錯誤清舊詳情。寫入按鈕由 005f3b 加入。

WU-PUR-005f3b 在 4.14 同頁加入首版／修訂／撤回：只有 `PUR.QUOTATION.QUOTE`、已發送詢價及目前有效報價才顯示對應動作。表單讀取保存行與受邀供應商；上下文讀取失敗時明示原因且不顯示寫入入口。005f3e 已改為 QUOTE 專屬讀取。首版表單由已保存詢價行及受邀供應商產生，修訂從目前不可變版本複製；供應商、日期、逐行原幣六位單價、幣別及進項稅率 ID 逐欄驗證。撤回以危險確認框說明歷史保留。成功後重新查詢列表與全部修訂；409 須確認丟棄未存草稿後才重載，422／404 清舊詳情，500 顯示 traceId，切換公司清舊表單。表單變動及離頁時保護未存內容；此介面無批次部分成功或檔案上傳。

WU-PUR-005f3e 修訂 4.14 上段權限缺口：表單上下文改由 `PUR.QUOTATION.QUOTE` 直接取得，無需 `PUR.RFQ.VIEW`；幣別與進項稅率改為目前公司選單，報價日變更時重讀有效進項稅率。選項載入失敗顯示錯誤且不把舊公司選項留在畫面。現有 `REQ_IO` 編號保持不變。

WU-PUR-005f3c1 交付 4.15 唯讀切片：以 `PUR.RFQ.COMPARE` 守衛由詢價詳情進入；顯示即時比價日、本位幣、每行數量、所有報價的原幣單價、匯率來源／有效期間、進項稅率有效期間、本位幣未稅／稅額／含稅及不可比原因。無行、無報價、422、500／traceId、斷線均有獨立提示；重新整理和換公司先清舊成本，且本頁沒有決標／轉單寫入按鈕。

WU-PUR-005f3c2 在同一 4.15 頁加入受權決標：COMPARE 可讀當前詢價版本與永久快照；AWARD 且 Sent 的可比行可選報價，填 1～500 字理由並確認後 POST，成功重讀快照；無 AWARD 權唯讀，已決標行不再給選擇按鈕。409／422／404 重讀最新狀態並顯示拒絕原因。轉單按鈕仍待 005f3d。

WU-PUR-005f3d 在 4.15 加入 CONVERT 操作：依同供應商、原幣、本位幣與保存匯率分組已決標未轉行；每組可取消勾選，0 行停用並說明。確認對話框列明供應商、幣別、行數及來源不可重用。成功須先核對 POST 回傳行數與 ID，再重讀保存決標來源確認單號／訂單 ID，才顯示綠色成功提示。409／422／404 重讀並逐行顯示已轉採購單號；Closed、0 決標、全部已轉各有獨立說明；400／500／逾時／斷線均不顯示成功。三語亮暗畫面沿用 4.15，無 CONVERT 權不提供寫入操作。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.11 | Request for Quotation View Interface | `/pur/rfqs` | REQ_F4113.4.1, REQ_F4113.4.4, REQ_F4113.4.5, REQ_F4113.4.6 | `PUR.RFQ.VIEW` |
| 3.12 | Request for Quotation Create Interface | `/pur/rfqs/new` | REQ_F4113.4.2 | `PUR.RFQ.CREATE` |
| 3.13 | Request for Quotation Edit Interface | `/pur/rfqs/:id/edit` | REQ_F4113.4.3, REQ_F4113.4.6 | `PUR.RFQ.EDIT` |
| 3.14 | Supplier Quotation Edit Interface | `/pur/rfqs/:id/quotations` | REQ_F4113.5.1, REQ_F4113.5.2, REQ_F4113.5.3, REQ_F4113.5.4 | `PUR.QUOTATION.VIEW/QUOTE` |
| 3.15 | Quotation Comparison Interface | `/pur/rfqs/:id/comparison` | REQ_F4113.6.1, REQ_F4113.6.2, REQ_F4113.6.3 | `PUR.RFQ.COMPARE` 進頁；`PUR.RFQ.AWARD` 決標；`PUR.RFQ.CONVERT` 轉單 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.11.1 | RFQ Filters (Input) | Filter number, date, status and requisition. | Find authorized requests. | Text / date / ID | Current company | None | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.11.2 | RFQ List (Table) | Show saved status, deadline and invited supplier count. | Open an RFQ. | Paged table | VIEW scope | REQ_IO_A3.11.1 | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.11.3 | Send RFQ / Close RFQ (Button) | Show allowed lifecycle action and disabled reason. | Freeze or close an RFQ. | Button | SEND / CLOSE | REQ_IO_A3.11.2 | Developer | REQ_F4113.4.4, REQ_F4113.4.5 |
| REQ_IO_A3.11.4 | Export CSV (Button) | Export every filtered saved RFQ line after checking all pages and details; report row count or the reason no file was downloaded. | Download a complete safe register. | UTF-8 CSV | VIEW + EXPORT, at most 10000 lines | REQ_IO_A3.11.1 | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.11.5 | Print (Button) | Fetch the selected saved RFQ again before opening the print view. The print has the company header, with the logo and stamp when switched on. Invited suppliers and the source requisition of each line are not printed. | Give a supplier the current saved lines without naming the other invited suppliers or showing internal requisition numbers. | Button | VIEW scope | REQ_IO_A3.11.2 | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.11.6 | Delete Draft (Button) | Deletes a draft request after a confirmation and removes it from the list; a refusal shows its reason and the saved status. | Remove a draft that is no longer needed. | Button | Draft, DELETE permission | REQ_IO_A3.11.2 | Developer | REQ_F4113.4.6 |
| REQ_IO_A3.12.1 | RFQ Header (Input) | Enter business date, response deadline and source. | Describe request terms. | Date / reference | Deadline ≥ business date | None | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.12.2 | RFQ Lines (Table) | Select active MD items, optional approved requisition lines with remaining quantity, and positive six-place quantity. | Define comparable demand. | 1–1000 rows | Current company | REQ_IO_A3.12.1 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.12.3 | Invited Suppliers (Select) | Select distinct active suppliers. | Record invitation list. | 1–50 IDs | Current company | REQ_IO_A3.12.1 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.13.1 | RFQ Revision (Form) | Replace draft with version; explain stale or sent state. | Prevent lost updates. | Form | Draft only | REQ_IO_A3.11.2 | Developer | REQ_F4113.4.3, REQ_F4113.4.6 |
| REQ_IO_A3.14.1 | Quotation Lines (Table) | Show saved RFQ lines and invited suppliers; select a current-company active currency and input tax rate effective on the quote date. When a list is empty, the field explains why (no active currency in this company; enter a valid quote date first; no input rate effective on this quote date) and the explanation becomes the field error on save; a failed or timed-out rate lookup never claims the date has no rate. Replies for an earlier company or quote date never replace current choices. | Record or revise saved offers with QUOTE permission. | Decimal / date / dropdown | Invited supplier, valid RFQ, effective choices | REQ_IO_A3.11.2 | Developer | REQ_F4113.5.1, REQ_F4113.5.2, REQ_F4113.5.3, REQ_F4113.5.4 |
| REQ_IO_A3.14.2 | Save / Withdraw (Button) | Save version or withdraw with clear reason. | Control offer lifecycle. | Button | QUOTE | REQ_IO_A3.14.1 | Developer | REQ_F4113.5.2, REQ_F4113.5.3, REQ_F4113.5.4 |
| REQ_IO_A3.14.3 | Quotation Filters (Input) | Filter saved offers by supplier, status and validity date with server paging. | Find authorized current and historical offers. | ID / date / enum | Current RFQ and VIEW scope | REQ_IO_A3.14.1 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.14.4 | Revision History (Table) | Show all saved revisions and lines without editing old versions. | Review exact historic price, currency, tax and validity. | Decimal(19,6) / date | VIEW scope | REQ_IO_A3.14.1 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.15.1 | Cost Comparison (Table) | Show original currency, base cost, rate date and ineligible reason. | Compare equivalent line costs. | Money / rate | Valid offers only | REQ_IO_A3.14.1 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.15.2 | Award / Convert (Button) | Save line choice and create order draft; show actual number and count. | Trace selection into order. | Button | AWARD / CONVERT | REQ_IO_A3.15.1 | Developer | REQ_F4113.6.2, REQ_F4113.6.3 |

## WU-PUR-000 請購介面（4.8 由 WU-PUR-004b 交付；4.9～4.10 由 004c 交付）

採購介面占用 4.1～4.7，請購追加 4.8～4.10。三語、亮暗、空列表、無搜尋結果、無權限、驗證錯誤、伺服器錯誤及成功狀態都須可辨識；禁用動作顯示原因。

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.8 | Purchase Requisition View Interface | `/pur/requisitions` | REQ_F4113.3.1, REQ_F4113.3.4, REQ_F4113.3.5, REQ_F4113.3.6 | `PUR.REQUISITION.VIEW` |
| 3.9 | Purchase Requisition Create Interface | `/pur/requisitions/new` | REQ_F4113.3.2 | `PUR.REQUISITION.CREATE` |
| 3.10 | Purchase Requisition Edit Interface | `/pur/requisitions/:id/edit` | REQ_F4113.3.3 | `PUR.REQUISITION.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.8.1 | Requisition Filters (Input) | Filter number, date, requester and state. | Find company requisitions. | Text / date / ID | Current company | None | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.8.2 | Requisition List (Table) | Show number, date, requester, state and saved quantity. | Open a requisition. | Paged table | VIEW | REQ_IO_A3.8.1 | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.8.3 | Saved Detail (Panel) | Show lines, converted quantity, version and approval history. | Explain actual progress. | Panel | VIEW | REQ_IO_A3.8.2 | Developer | REQ_F4113.3.1, REQ_F4113.3.5 |
| REQ_IO_A3.8.4 | Submit / Delete (Button) | Show allowed actions and disabled reasons. | Control draft lifecycle. | Button | SUBMIT / DELETE | REQ_IO_A3.8.2 | Developer | REQ_F4113.3.4, REQ_F4113.3.6 |
| REQ_IO_A3.8.5 | Export CSV (Button) | Export all filtered saved lines with a row count; show cancel, limit and failure reasons. | Download a safe complete register. | UTF-8 CSV | VIEW + EXPORT, at most 10000 lines | REQ_IO_A3.8.1 | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.8.6 | Print (Button) | Prints the saved requisition shown in the detail panel. The print has the company header, with the logo and stamp when switched on. | Produce a paper copy. | Button | VIEW permission | REQ_IO_A3.8.3 | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.9.1 | Header (Input) | Enter business date and remark. | Describe the request. | Date / text | Valid date; remark ≤ 500 | None | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.9.2 | Requested Items (Table) | Choose current company active MD items, due dates and quantities. | Define demand. | 1–1000 rows | Positive decimal(19,6) | REQ_IO_A3.9.1 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.9.3 | Save Draft (Button) | Save only after validation and show created number. | Create a draft. | Button | CREATE | REQ_IO_A3.9.2 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.10.1 | Revision Form (Table) | Edit saved header and all lines with version. | Correct a draft or rejection. | Date / rows | Editable state only | REQ_IO_A3.8.3 | Developer | REQ_F4113.3.3 |
| REQ_IO_A3.10.2 | Save Revision (Button) | Replace saved version; show conflict and reload option. | Prevent lost updates. | Button | EDIT | REQ_IO_A3.10.1 | Developer | REQ_F4113.3.3 |

WU-PUR-004c：物料由 `GET /item-options` 在 CREATE／EDIT 權限下搜尋並按代碼分頁；修訂以 `GET /{id}/edit` 及 `GET /{id}/saved-item-options` 在 EDIT 範圍守衛後顯示既有行、名稱與停用狀態。表單僅送目前行及表頭，伺服器仍最終驗證 MD 引用。介面 3.9／3.10 的日期、數量、行數、備註驗證錯誤與 API 錯誤顯示於表單；修改保存後回列表，未保存離開需確認。完整 CSV 留 004d。

WU-PUR-004d：介面 3.8 的匯出按目前已套用條件遍歷所有分頁，再依每張請購 VIEW 權限讀取保存明細；下載完成提示實際資料行數。待請求時可取消，0 行、超上限、版本／範圍變動及 API 錯誤均不下載部分 CSV，具體原因顯示於頁面。
