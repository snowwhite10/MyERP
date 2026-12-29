# MD 介面規格

WU-MD-DIALOG-TITLES（2026-12-29）：新增與編輯共用的主檔對話框依狀態顯示不同標題（例：New customer／Edit customer、新增客戶／編輯客戶；單位換算為 New unit conversion／Edit unit conversion），i18n 鍵為各頁的 `createTitle`／`editTitle`；介面 7.45／7.46 結算方式與 7.84／7.85 付款條件的對話框標題改用單數（Settlement method、Payment term）。

WU-UI-ENTERSUBMIT（2026-12-19T04:08:46+08:00）：本模組有 `(ngSubmit)` 的 nz-modal 主檔／系統設定表單，單行文字欄按 Enter 與頁尾保存鈕走相同驗證及保存流程；多行文字欄按 Enter 保留換行。無障礙隱藏原生 `submit` 鈕不改可見版面、權限與 API。保存中或對話框正在關閉時再按 Enter，不會重複寫入（2026-12-25）。

WU-MD-029f：介面 7.32 物料分類及 8.87 會計科目維持完整樹前端篩選，搜尋子節點時保留上層。已提交關鍵字寫入 URL `keyword`；草稿不寫入，分享與返回／前進還原搜尋。切公司保留關鍵字並重讀完整樹；空白關鍵字清除 URL，`page`／`pageSize`／`sort` 不適用且移除。兩頁搜尋、空列表、無結果與錯誤訊息使用既有三語及亮暗樣式（REQ_F4117.9.1、REQ_F4117.36.1）。

WU-MD-027a：介面 7.26 客戶分類、8.33 供應商分類及 8.39 物料品牌使用同一 `CategoryList`。標題、主要動作、搜尋與載入錯誤沿用 `erp-list-page`；搜尋輸入以目前語言的提示作 `aria-label`。按查詢後才套用關鍵字；空列表與有條件卻無結果顯示不同三語提示；載入失敗保留已套用條件並提供重試。500 載入及新增失敗顯示追蹤碼，新增失敗保留輸入；刪除失敗只顯示操作錯誤，避免誤導的列表重試。表格只接受 `code`／`name` 排序，分頁或排序未變時不重查。既有權限與 CRUD 行為不變（REQ_F4117.7.1、REQ_F4117.8.1、REQ_F4117.10.1）。

WU-MD-CATEGORY-READONLY-COLUMN：共用 `CategoryList`（8.30／8.33／8.39 及 FI 資產類別等）的「操作」欄頭與儲存格只在有該頁 EDIT 或 DELETE（`allowDelete: false` 的頁只看 EDIT）任一權限時渲染；只有 VIEW 時整欄隱藏，表格只剩代碼、名稱、狀態，不留空白欄。

WU-MD-029a：介面 7.26 客戶分類將已提交的 `keyword`、`page`、`pageSize`、`sort` 同步 URL query。預設值不顯示；初始分享連結、瀏覽器返回／前進還原表格與搜尋欄。切換公司保留已提交關鍵字並重設頁碼；非法頁碼、筆數或排序回退預設並修正 URL。只套用於客戶分類路由，其他共用分類路由由後續 029 子項處理（REQ_F4117.7.1）。
WU-MD-029b：介面 7.29 供應商分類與 8.39 物料品牌亦使用相同 URL query 行為。搜尋草稿不入 URL；分享連結、返回及切公司由兩路由 E2E 驗證，既有權限與資料隔離不變（REQ_F4117.8.1、REQ_F4117.10.1）。
WU-MD-029c1：介面 7.1 客戶與 8.6 供應商列表亦同步已提交的 `keyword`、`page`、`pageSize`、`sort`；搜尋草稿留在輸入框，分享連結和返回還原查詢，切公司保留關鍵字且頁碼回 1，非法參數回預設。既有匯入、聯絡人及主檔表單不變（REQ_F4117.1.1、REQ_F4117.2.1）。
WU-MD-029c2：介面 7.11 物料與 8.45 計量單位列表亦同步已提交的 `keyword`、`page`、`pageSize`、`sort`；搜尋草稿不寫入 URL，分享連結和返回還原查詢，切公司保留關鍵字且頁碼回 1，非法參數回預設。物料參照資料、子對話框及單位換算區獨立載入（REQ_F4117.3.1、REQ_F4117.12.1）。
WU-MD-029e：介面 7.83 付款條件、8.20 資金帳戶、8.42 收支類別、8.51 工序類別、8.27 工序列表同步已提交的 `keyword`、`page`、`pageSize`、`sort`；資金帳戶／收支類別／工序另同步 `filter`，各按業務類型或正整數類別 ID 驗證。初始連結與返回／前進還原查詢；搜尋草稿不寫 URL，切公司重設頁碼並清除工序類別。排序僅用各頁白名單；付款試算、主檔表單與參照下拉不進 URL（REQ_F4117.37.1、REQ_F4117.5.1、REQ_F4117.11.1、REQ_F4117.14.1、REQ_F4117.6.1）。

WU-MD-012a 僅交付物料後端；`/md/items` 的列表、編輯表單與三語欄位規格在 WU-MD-012b 落地後補入本檔。此段 API 可供後續前端直接接入，尚未對用戶開放新頁面。

| Interface | Route | Related requirement | Access | Fields |
|---|---|---|---|---|
| Master Data Portal Interface | `/md` | REQ_F4117.31.1 | `MD.MASTER.VIEW` | Title (Label), Description (Label) |

此頁採 lazy route、三語 `md.json` 與現有主框架的亮／暗模式。主檔維護頁由各後續工作單元依介面編號追加。

**MD 頁面共用行為（WU-MD-022c 審查修正）**
- 下拉選項（分類、品牌、單位、付款條件、結算方式、幣別、屬性定義等）以 `fetchAllPages` 每頁 200 筆載齊，不只取第一頁；計量單位頁的選項只在切換公司及單位異動後重載，翻頁不重載（MD-F02、F03）。
- 儲存或刪除回 404（資料已被刪除）或 409 `COMMON.CONCURRENCY.CONFLICT` 時，顯示錯誤並重新查詢列表，讓重試帶最新版本；子表對話框在 404 時放棄編輯中的資料。同為 409 的「使用中」「審批中」不重新查詢（MD-F06）。
- 刪除進行中停用所有刪除鈕，避免第二次確認帶舊版本（MD-F05）。
- 子資料對話框切換往來對象或物料後，舊對象的保存回應不再更新畫面（MD-F07）。
- 停用的參照選項不可選，但物料目前使用的單位、品牌、分類仍可選（MD-F13）。

## WU-MD-002 客戶分類

| Interface | Route | Related requirement | Access | Fields |
|---|---|---|---|---|
| Client Category View Interface (8.30) | `/md/customer-categories` | REQ_F4117.7.1, REQ_F4117.7.4 | `MD.CUSTOMER_CATEGORY.VIEW`；刪除另需 DELETE | 搜尋、代碼／名稱排序、分頁、狀態、編輯及刪除按鈕 |
| Client Category Create Interface (8.31) | 同頁對話框 | REQ_F4117.7.2 | `MD.CUSTOMER_CATEGORY.CREATE` | 代碼、名稱、儲存／取消 |
| Client Category Edit Interface (8.32) | 同頁對話框 | REQ_F4117.7.3 | `MD.CUSTOMER_CATEGORY.EDIT` | 唯讀代碼、名稱、啟用狀態、儲存／取消 |

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.26 | Client Category View Interface | REQ_F4117.7.1, REQ_F4117.7.4 |
| 7.27 | Client Category Create Interface | REQ_F4117.7.2 |
| 7.28 | Client Category Edit Interface | REQ_F4117.7.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.26.1 | Search (Input) | Input box to search current-company categories by code or name. | Enable the user to narrow the list. | Text | Any text | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.1 |
| REQ_IO_A7.26.2 | Category List (Table) | Table listing code, name and active status, sortable by code and name, with server-side paging. | Enable the user to view categories. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.27.1, REQ_IO_A7.28.1 | Developer | REQ_F4117.7.1 |
| REQ_IO_A7.26.3 | Delete (Button) | Button to soft-delete the selected category by version after a second confirmation. | Enable the user to remove unused categories. | Button | DELETE permission | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.4 |
| REQ_IO_A7.27.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the category uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.2 |
| REQ_IO_A7.27.2 | Name (Input) | Input box for the category name. | Enable the system to display the category to users. | Text | Non-blank, up to 200 characters | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.2 |
| REQ_IO_A7.28.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to prevent identity changes for historical references. | Text | Up to 30 characters | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.3 |
| REQ_IO_A7.28.2 | Name (Input) | Input box to edit the category name. | Enable the user to update the display name. | Text | Non-blank, up to 200 characters | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.3 |
| REQ_IO_A7.28.3 | Active (Checkbox) | Checkbox controlling whether the category can be used for new customers. | Enable the user to deactivate the category while keeping history. | Boolean | true / false | REQ_IO_A7.26.2 | Developer | REQ_F4117.7.3 |

## WU-MD-003 客戶主檔

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.1 | Client View Interface | `/md/customers` | REQ_F4117.1.1, REQ_F4117.1.4, REQ_F4117.1.5, REQ_F4117.1.6 | `MD.CUSTOMER.VIEW`；送審／刪除另需 APPROVE／DELETE |
| 7.2 | Client Create Interface | 同頁對話框 | REQ_F4117.1.2 | `MD.CUSTOMER.CREATE` |
| 7.3 | Client Edit Interface | 同頁對話框 | REQ_F4117.1.3 | `MD.CUSTOMER.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.1.1 | Search (Input) | Input box for a code or name keyword. | Enable the user to narrow the current company's list. | Text | Any text | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.1 |
| REQ_IO_A7.1.2 | Customer List (Table) | Table listing code, name, category, active and approval status, and edit / submit / delete actions, sortable by code and name, with server-side paging. | Enable the user to view customers. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.2.1, REQ_IO_A7.3.1, REQ_IO_A7.1.3, REQ_IO_A7.1.4 | Developer | REQ_F4117.1.1, REQ_F4117.1.4, REQ_F4117.1.5, REQ_F4117.1.6 |
| REQ_IO_A7.1.3 | Submit (Button) | Button to submit a Pending / Rejected customer by version for SYS approval; approval or rejection is handled on the SYS to-do page. | Enable the system to control whether the customer may be used in transactions. | Button | APPROVE permission and not yet approved | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.4, REQ_F4117.1.5 |
| REQ_IO_A7.1.4 | Delete (Button) | Button to soft-delete the customer by version after a second confirmation. It is also shown for Pending customers because the front end cannot tell "never submitted" from "under approval": under approval the back end returns 422 `MD.CUSTOMER.APPROVAL_PENDING` and a message is shown; a customer referenced by documents shows an error; if the record has already been deleted (404) or a version conflict occurs, the list is reloaded (MD-B02, MD-F06). | Enable the user to remove unused customers. | Button | DELETE permission | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.6 |
| REQ_IO_A7.2.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the customer uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.2 |
| REQ_IO_A7.2.2 | Name (Input) | Input box for the customer name. | Enable the system to display the customer. | Text | Non-blank, up to 200 characters | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.2 |
| REQ_IO_A7.2.3 | Category (Dropdown) | Optional dropdown listing the company's categories; inactive categories cannot be newly selected. | Enable the user to classify the customer. | Category ID | An active category of the company, or empty | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.2 |
| REQ_IO_A7.3.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to keep the historical identity. | Text | Up to 30 characters | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.3 |
| REQ_IO_A7.3.2 | Name (Input) | Input box to change the name. | Enable the system to display the customer. | Text | Non-blank, up to 200 characters | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.3 |
| REQ_IO_A7.3.3 | Active (Checkbox) | Checkbox to activate or deactivate the customer. | Enable the user to deactivate the customer while keeping history. | Boolean | true / false | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.3 |
| REQ_IO_A7.2.4 | Default Payment Term (Dropdown) | Optional dropdown ("Not set") listing the company's payment terms; inactive terms cannot be newly selected, but a currently selected inactive value is kept when editing; there are no options without `MD.PAYMENT_TERM.VIEW`. The list also shows the default payment term name. | Enable the system to default the payment term on SD documents. | Payment Term ID | An active payment term of the company, or empty | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.8 |
| REQ_IO_A7.2.5 | Default Settlement Method (Dropdown) | Optional dropdown with the same rules as above; options require `MD.SETTLEMENT_METHOD.VIEW`. | Enable the system to default the settlement method on SD / FI documents. | Settlement Method ID | An active settlement method of the company, or empty | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.8 |
| REQ_IO_A7.3.4 | Default Payment Term / Settlement Method (Dropdown) | Dropdowns that behave as REQ_IO_A7.2.4–5 when editing; selecting "Not set" clears the value. | Enable the user to maintain default values. | ID | Same as create | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.8 |

WU-MD-027b1：8.1 Client View 與 8.6 Supplier View 共用 `erp-list-page`；搜尋框有三語可讀標籤，輸入時不立即改查詢，按查詢或 Enter 才套用。空列表與搜尋無結果使用不同提示；列表載入失敗時隱藏表格並顯示錯誤、追蹤碼與重試，操作錯誤不顯示列表重試。排序只接受代碼及名稱，分頁與排序保持原 API 參數及 `data-testid`。
WU-MD-027b2：8.11 Item View 與 8.45 Unit of Measurement View 採相同共用列表契約。單位載入失敗時，8.45 換算列表和試算仍顯示；物料換算、圖片、屬性及匯入對話框保持既有入口。刪除執行中，停用鈕以三語顯示「處理中」。兩頁皆保留原 `data-testid`、三語、亮暗模式及權限動作。

## WU-MD-004b 客戶聯絡人與地址

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.4 | Client Contact Management Interface | `/md/customers` 列「聯絡人」對話框 | REQ_F4117.38.1, REQ_F4117.38.2, REQ_F4117.38.3, REQ_F4117.38.4, REQ_F4117.39.1, REQ_F4117.39.2, REQ_F4117.39.3, REQ_F4117.39.4 | `MD.CUSTOMER.VIEW`；維護需 `MD.CUSTOMER.EDIT` |

對話框由客戶列表每列的「聯絡人」按鈕開啟（只有查看權限也可開啟，唯讀），不放在客戶編輯對話框內：子資料逐筆保存（ADR-043 第 5 條），與客戶主檔的「保存／取消」分開，避免使用者以為取消客戶編輯會一併撤銷子資料。對話框上下兩段：聯絡人與送貨地址，各有列表與新增／編輯表單；保存或刪除後重新讀取該段列表，因為設為預設會自動取消他筆。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.4.1 | Contact List (Table) | Table listing name (with default tag and remarks), title, mobile, phone, email, messaging account, status and edit / delete actions; the default contact is listed first, without paging. | Enable the user to view customer contacts. | Table | All non-deleted contacts | REQ_IO_A7.1.2 | Developer | REQ_F4117.38.1 |
| REQ_IO_A7.4.2 | Contact Form (Input) | Form inputs where the name is required; title, mobile, phone, email, messaging account and remarks are optional and trimmed, and blank values are sent as null; the email must be a single valid address. | Enable the user to add or edit a contact. | Text | Name / title 100, mobile / phone 50, email 200, messaging account 100, remarks 500 characters | REQ_IO_A7.4.1 | Developer | REQ_F4117.38.2, REQ_F4117.38.3 |
| REQ_IO_A7.4.3 | Default / Active (Checkbox) | Checkboxes where setting a contact as default clears the previous default; the contact can be deactivated when editing; if it is inactive and marked as default, the front end shows a message and does not submit. | Enable the user to choose the contact filled in on documents. | Boolean | A default contact must be active | REQ_IO_A7.4.1 | Developer | REQ_F4117.38.2, REQ_F4117.38.3 |
| REQ_IO_A7.4.4 | Delete Contact (Button) | Button to delete the contact by version after confirmation; after the default contact is deleted, the customer has no default contact. | Enable the user to remove a contact. | Action | `MD.CUSTOMER.EDIT` | REQ_IO_A7.4.1 | Developer | REQ_F4117.38.4 |
| REQ_IO_A7.4.5 | Address List (Table) | Table listing address (with default tag), postal code, recipient, phone, status and edit / delete actions; the default address is listed first, without paging. | Enable the user to view delivery addresses. | Table | All non-deleted addresses | REQ_IO_A7.1.2 | Developer | REQ_F4117.39.1 |
| REQ_IO_A7.4.6 | Address Form (Input) | Form inputs where the address is required and postal code, recipient and phone are optional; default and active rules are the same as for contacts. | Enable the user to add or edit an address. | Text / Boolean | Address 300, postal code 20, recipient 100, phone 50 characters | REQ_IO_A7.4.5 | Developer | REQ_F4117.39.2, REQ_F4117.39.3 |
| REQ_IO_A7.4.7 | Delete Address (Button) | Button to delete the address by version after confirmation. | Enable the user to remove an address. | Action | `MD.CUSTOMER.EDIT` | REQ_IO_A7.4.5 | Developer | REQ_F4117.39.4 |

## WU-MD-005c 客戶匯入

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.5 | Client Import Interface | `/md/customers`「匯入」對話框 | REQ_F4117.1.7 | `MD.CUSTOMER.IMPORT` |

客戶列表頂端以獨立 IMPORT 權限顯示入口。對話框可下載 xlsx／UTF-8 CSV 範本，選檔後須先預覽；預覽列出檔案實際列號、代碼、名稱、Create／Skip／Error 狀態及每個欄位錯誤。只要有 Error 即不可提交；換檔、切公司或關閉均清空預覽。提交重新上傳預覽的同一個 `File`；422／409 錯誤以三語提示並要求重新預覽，成功後更新客戶列表。介面沿用主框架亮／暗模式。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.5.1 | Template (Button) | Button to download an xlsx or CSV header template. | Enable the user to obtain the correct columns. | xlsx / UTF-8 CSV | Fixed English-key headers | REQ_IO_A7.5.2 | Developer | REQ_F4117.1.7 |
| REQ_IO_A7.5.2 | Import File (Input) | File input to choose a local file; changing the file clears the previous preview. A file that is not xlsx / csv or exceeds 2 MB is rejected in the front end with `COMMON.IMPORT.UNSUPPORTED_FORMAT` / `TOO_LARGE` and is not uploaded (MD-F09). | Enable the user to choose the data to import. | xlsx / CSV | Up to 2 MB and 1,000 data rows | REQ_IO_A7.5.3 | Developer | REQ_F4117.1.7 |
| REQ_IO_A7.5.3 | Preview (Button, Table) | Button and table showing the actual row number, code, name, Create / Skip / Error and field errors; field names are shown in the three supported languages (e.g. "Category code: not found"), and unknown fields are shown as is (MD-F08). | Enable the user to validate the data before submission. | Table | 20 rows per page | REQ_IO_A7.5.4 | Developer | REQ_F4117.1.7 |
| REQ_IO_A7.5.4 | Import (Button) | Button to re-upload the same file when there are no errors and refresh the list on success; a conflict requires a new preview. | Enable the user to write the whole batch. | Action | IMPORT permission and 0 Error rows in the preview | REQ_IO_A7.1.2 | Developer | REQ_F4117.1.7 |

## WU-MD-006 供應商分類

| Interface | Route | Related requirement | Access | Fields |
|---|---|---|---|---|
| Supplier Category View Interface (8.33) | `/md/supplier-categories` | REQ_F4117.8.1, REQ_F4117.8.4 | `MD.SUPPLIER_CATEGORY.VIEW`；刪除另需 DELETE | 搜尋、代碼／名稱排序、分頁、狀態、編輯及刪除按鈕 |
| Supplier Category Create Interface (8.34) | 同頁對話框 | REQ_F4117.8.2 | `MD.SUPPLIER_CATEGORY.CREATE` | 代碼、名稱、儲存／取消 |
| Supplier Category Edit Interface (8.35) | 同頁對話框 | REQ_F4117.8.3 | `MD.SUPPLIER_CATEGORY.EDIT` | 唯讀代碼、名稱、啟用狀態、儲存／取消 |

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.29 | Supplier Category View Interface | REQ_F4117.8.1, REQ_F4117.8.4 |
| 7.30 | Supplier Category Create Interface | REQ_F4117.8.2 |
| 7.31 | Supplier Category Edit Interface | REQ_F4117.8.3 |

客戶分類與供應商分類共用 `CategoryList` 元件（`category-list.ts`），路由以 `CATEGORY_PAGE` 提供 API、權限前綴（`MD.SUPPLIER_CATEGORY`）與 i18n 前綴（`md.supplierCategory`）；選單「主檔 → 供應商分類」。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.29.1 | Search (Input) | Input box to search current-company categories by code or name. | Enable the user to narrow the list. | Text | Any text | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.1 |
| REQ_IO_A7.29.2 | Category List (Table) | Table listing code, name and active status, sortable by code and name, with server-side paging. | Enable the user to view categories. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.30.1, REQ_IO_A7.31.1 | Developer | REQ_F4117.8.1 |
| REQ_IO_A7.29.3 | Delete (Button) | Button to soft-delete the selected category by version after a second confirmation; an error is shown when the category is referenced. | Enable the user to remove unused categories. | Button | DELETE permission | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.4 |
| REQ_IO_A7.30.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the category uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.2 |
| REQ_IO_A7.30.2 | Name (Input) | Input box for the category name. | Enable the system to display the category to users. | Text | Non-blank, up to 200 characters | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.2 |
| REQ_IO_A7.31.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to prevent identity changes for historical references. | Text | Up to 30 characters | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.3 |
| REQ_IO_A7.31.2 | Name (Input) | Input box to edit the category name. | Enable the user to update the display name. | Text | Non-blank, up to 200 characters | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.3 |
| REQ_IO_A7.31.3 | Active (Checkbox) | Checkbox controlling whether the category can be used for new suppliers. | Enable the user to deactivate the category while keeping history. | Boolean | true / false | REQ_IO_A7.29.2 | Developer | REQ_F4117.8.3 |

## WU-MD-007 供應商主檔

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.6 | Supplier View Interface | `/md/suppliers` | REQ_F4117.2.1, REQ_F4117.2.4, REQ_F4117.2.5, REQ_F4117.2.6 | `MD.SUPPLIER.VIEW`；送審／刪除另需 APPROVE／DELETE（WU-MD-024） |
| 7.7 | Supplier Create Interface | 同頁對話框 | REQ_F4117.2.2 | `MD.SUPPLIER.CREATE` |
| 7.8 | Supplier Edit Interface | 同頁對話框 | REQ_F4117.2.3 | `MD.SUPPLIER.EDIT` |

客戶與供應商共用 `PartnerList` 元件（`partner-list.ts`），路由以 `PARTNER_PAGE` 提供 API、分類 API、權限前綴（`MD.SUPPLIER`）、分類查看權限、i18n 前綴（`md.supplier`）與 data-testid 前綴（`md-supplier`）；選單「主檔 → 供應商」。沒有 `MD.SUPPLIER_CATEGORY.VIEW` 時不載入分類，分類欄顯示空白。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.6.1 | Search (Input) | Input box for a code or name keyword. | Enable the user to narrow the current company's list. | Text | Any text | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.1 |
| REQ_IO_A7.6.2 | Supplier List (Table) | Table listing code, name, category, active and approval status, and edit / submit / delete actions, sortable by code and name, with server-side paging. | Enable the user to view suppliers. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.7.1, REQ_IO_A7.8.1, REQ_IO_A7.6.3, REQ_IO_A7.6.4 | Developer | REQ_F4117.2.1, REQ_F4117.2.4, REQ_F4117.2.5, REQ_F4117.2.6 |
| REQ_IO_A7.6.3 | Submit (Button) | Button to submit a Pending / Rejected supplier by version for SYS approval; approval or rejection is handled on the SYS to-do page. | Enable the system to control whether the supplier may be used in transactions. | Button | APPROVE permission and not yet approved | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.4, REQ_F4117.2.5 |
| REQ_IO_A7.6.4 | Delete (Button) | Button to soft-delete the supplier by version after a second confirmation. It is also shown for Pending suppliers; under approval the back end returns 422 `MD.SUPPLIER.APPROVAL_PENDING` and a message is shown; a supplier referenced by documents shows an error; if the record has already been deleted (404) or a version conflict occurs, the list is reloaded (MD-B02, MD-F06). | Enable the user to remove unused suppliers. | Button | DELETE permission | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.6 |
| REQ_IO_A7.7.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the supplier uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.2 |
| REQ_IO_A7.7.2 | Name (Input) | Input box for the supplier name. | Enable the system to display the supplier. | Text | Non-blank, up to 200 characters | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.2 |
| REQ_IO_A7.7.3 | Category (Dropdown) | Optional dropdown listing the company's supplier categories; inactive categories cannot be newly selected. | Enable the user to classify the supplier. | Category ID | An active category of the company, or empty | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.2 |
| REQ_IO_A7.8.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to keep the historical identity. | Text | Up to 30 characters | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.3 |
| REQ_IO_A7.8.2 | Name (Input) | Input box to change the name. | Enable the system to display the supplier. | Text | Non-blank, up to 200 characters | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.3 |
| REQ_IO_A7.8.3 | Active (Checkbox) | Checkbox to activate or deactivate the supplier. | Enable the user to deactivate the supplier while keeping history. | Boolean | true / false | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.3 |
| REQ_IO_A7.7.4 | Default Payment Term (Dropdown) | Same as REQ_IO_A7.2.4, applied to suppliers; the list shows the default payment term name. | Enable the system to default the payment term on PUR documents. | Payment Term ID | An active payment term of the company, or empty | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.8 |
| REQ_IO_A7.7.5 | Default Settlement Method (Dropdown) | Same as REQ_IO_A7.2.5, applied to suppliers. | Enable the system to default the settlement method on PUR / FI documents. | Settlement Method ID | An active settlement method of the company, or empty | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.8 |
| REQ_IO_A7.8.4 | Default Payment Term / Settlement Method (Dropdown) | Dropdowns that behave as REQ_IO_A7.7.4–5 when editing; selecting "Not set" clears the value. | Enable the user to maintain default values. | ID | Same as create | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.8 |

## WU-MD-010 計量單位與換算

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.41 | Unit of Measurement View Interface | `/md/uoms` | REQ_F4117.12.1 | `MD.UOM.VIEW` |
| 7.42 | Unit of Measurement Create Interface | 同頁對話框（單位、換算） | REQ_F4117.12.2 | `MD.UOM.CREATE` |
| 7.43 | Unit of Measurement Edit Interface | 同頁對話框（單位、換算係數） | REQ_F4117.12.3, REQ_F4117.12.4 | `MD.UOM.EDIT`／`MD.UOM.DELETE` |

頁面 `UomPage`（`uom-page.ts`）由上而下：單位列表、單位換算表（顯示為「1 KG = 1000 G」）、換算試算（數量、來源、目標，由後端換算）。選單「主檔 → 計量單位」。換算對話框的單位選項列出本公司全部單位，停用單位不可選；編輯時只可改係數。前端不做數量運算。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.41.1 | Search (Input) | Input box for a code or name keyword. | Enable the user to narrow the current company's unit list. | Text | Any text | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.1 |
| REQ_IO_A7.41.2 | Unit List (Table) | Table listing code, name, decimal places, status and edit / delete actions, sortable by code and name, with server-side paging. | Enable the user to view units. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.42.1, REQ_IO_A7.43.1 | Developer | REQ_F4117.12.1 |
| REQ_IO_A7.41.3 | Conversion List (Table) | Table listing from unit, to unit, conversion rule and edit / delete actions. | Enable the user to view conversions. | Table | All conversions | REQ_IO_A7.42.4 | Developer | REQ_F4117.12.1 |
| REQ_IO_A7.41.4 | Calculator (Form) | Form with quantity, from unit, to unit, a convert button and the result. | Enable the user to trial-calculate a conversion result. | Decimal | Quantity up to 12 integer digits and 6 decimal places | REQ_IO_A7.41.3 | Developer | REQ_F4117.12.1 |
| REQ_IO_A7.42.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the unit uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.2 |
| REQ_IO_A7.42.2 | Name (Input) | Input box for the unit name. | Enable the system to display the unit. | Text | Non-blank, up to 200 characters | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.2 |
| REQ_IO_A7.42.3 | Decimal Places (Dropdown) | Dropdown for the number of quantity decimal places. | Enable the system to round conversion results. | Integer | 0–6 | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.2 |
| REQ_IO_A7.42.4 | From / To Unit (Dropdown) | Dropdowns for the units at both ends of the conversion; inactive units cannot be selected and the two units must differ. | Enable the user to define a conversion. | Unit ID | An active unit of the company | REQ_IO_A7.41.3 | Developer | REQ_F4117.12.2 |
| REQ_IO_A7.42.5 | Factor (Input) | Input box for the factor: 1 from-unit = factor to-unit. | Enable the user to set the conversion factor. | Decimal | Greater than 0, up to 9 integer digits and 6 decimal places | REQ_IO_A7.41.3 | Developer | REQ_F4117.12.2 |
| REQ_IO_A7.43.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to keep the historical identity. | Text | Up to 30 characters | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.3 |
| REQ_IO_A7.43.2 | Name / Decimal Places / Active | Inputs to change the name, decimal places and active status. | Enable the user to maintain the unit. | Text / Integer / Boolean | Same as create | REQ_IO_A7.41.2 | Developer | REQ_F4117.12.3 |
| REQ_IO_A7.43.3 | Factor (Input) | Input box where only the factor can be changed when editing a conversion. | Enable the user to correct a conversion. | Decimal | Same as create | REQ_IO_A7.41.3 | Developer | REQ_F4117.12.3 |
| REQ_IO_A7.43.4 | Delete (Button) | Button to delete a unit or conversion by version after confirmation; a referenced unit shows IN_USE. | Enable the user to remove incorrect data. | Action | - | REQ_IO_A7.41.2, REQ_IO_A7.41.3 | Developer | REQ_F4117.12.4 |

## WU-MD-012b 物料主檔

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.11 | Item View Interface | `/md/items`（列操作含刪除，REQ_IO_A7.11.3） | REQ_F4117.3.1, REQ_F4117.3.4 | `MD.ITEM.VIEW`；刪除 `MD.ITEM.DELETE` |
| 7.12 | Item Create Interface | 同頁對話框 | REQ_F4117.3.2 | `MD.ITEM.CREATE` |
| 7.13 | Item Edit Interface | 同頁對話框 | REQ_F4117.3.3 | `MD.ITEM.EDIT` |
| 7.14 | Item Import Interface | `/md/items` 的匯入對話框 | REQ_F4117.3.6 | `MD.ITEM.IMPORT` |

列表由伺服器按代碼／名稱／規格搜尋、分頁與代碼／名稱排序。單位、品牌、分類名稱只在擁有各自 VIEW 權限時載入。編輯時既有停用參照保留在下拉顯示，但不能重新選取；沒有參照權限時下拉無選項。頁面隨公司切換重新載入並關閉對話框。亮暗主題沿用共用色彩 token；三語欄位和錯誤碼分別由 `md.json`／`errors.json` 提供。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.11.1 | Search (Input) | Input box to search by code, name or specification. | Enable the user to find items of the current company. | Text | Any text | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.1 |
| REQ_IO_A7.11.2 | Item List (Table) | Table listing code, name, specification, unit, brand, category, tracking mode and status, sortable by code and name, with server-side paging; each row has a "Conversions" action that opens interface 7.71. | Enable the user to view items. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.12.1, REQ_IO_A7.13.1, REQ_IO_A7.71.1 | Developer | REQ_F4117.3.1 |
| REQ_IO_A7.11.3 | Delete (Button) | Row action shown only with `MD.ITEM.DELETE`. The confirmation dialog states that the item's own conversions, images and attributes are deleted as well and the code cannot be reused; after confirmation the item is soft-deleted by version, and the button is disabled while deleting to prevent duplicate submission (MD-F05). If the item has stock, transactions or documents, `MD.ITEM.IN_USE` is shown without reloading; if the record has already been deleted (404) or a version conflict occurs, the list is reloaded (MD-F06). | Enable the user to remove unused items. | Button | DELETE permission | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.4 |
| REQ_IO_A7.12.1 | Code (Input) | Input box for the code, converted to upper case on create and permanently unique within the company. | Enable the system to identify the item. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.12.2 | Name (Input) | Input box for the item name. | Enable the system to display the item. | Text | Non-blank, up to 200 characters | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.12.3 | Specification (Input) | Optional input box for the specification, trimmed of leading and trailing spaces. | Enable the user to distinguish models. | Text | Up to 500 characters | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.12.4 | Base Unit (Dropdown) | Required dropdown of the company's active units. | Enable the user to set the base unit of measure. | Unit ID | Active units visible with `MD.UOM.VIEW` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.12.5 | Brand (Dropdown) | Optional dropdown for the brand. | Enable the user to classify the item by brand. | Brand ID | Active brands visible with `MD.ITEM_BRAND.VIEW` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.12.6 | Category (Dropdown) | Optional dropdown of hierarchical categories, indented by tree level. | Enable the user to classify the item. | Category ID | Active categories visible with `MD.ITEM_CATEGORY.VIEW` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.2 |
| REQ_IO_A7.13.1 | Code (Label) | Label for the code, which cannot be changed when editing. | Enable the system to keep the existing identity. | Text | Up to 30 characters | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.3 |
| REQ_IO_A7.13.2 | Name / Specification / References (Form) | Form to edit the name, specification, unit, brand and category; existing references that are now inactive can be kept; changing the base unit while item-specific conversions exist shows BASE_UOM_LOCKED. | Enable the user to maintain the item. | Text / IDs | Same as create; sent with version | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.3 |
| REQ_IO_A7.13.3 | Active (Checkbox) | Checkbox to activate or deactivate the item. | Enable the user to control the item's availability. | Boolean | true / false | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.3 |
| REQ_IO_A7.12.7 | Tracking Mode (Dropdown) | Dropdown shared by create and edit: quantity only / lot / serial, defaulting to quantity only on create; a hint below states that it cannot be changed once stock or documents use the item, and a rejected change shows `MD.ITEM.TRACKING_MODE_LOCKED` and keeps the dialog open. The list adds a "Tracking Mode" column. | Enable the system to decide whether INV receipts and issues require a lot or serial number. | Code | `None` / `Lot` / `Serial` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.7 |
| REQ_IO_A7.14.1 | Template (Button) | Button to download an xlsx / CSV template with English keys. | Enable the user to obtain the correct columns. | File | xlsx / UTF-8 CSV | REQ_IO_A7.14.2 | Developer | REQ_F4117.3.6 |
| REQ_IO_A7.14.2 | Import File (Input) | File input that previews the chosen file, showing the actual row number, create / skip / error and field errors. | Enable the user to check items before submission. | File / Table | 2 MB, 1,000 rows | REQ_IO_A7.14.3 | Developer | REQ_F4117.3.6 |
| REQ_IO_A7.14.3 | Import (Button) | Button that submits only when there are no error rows; if the state has changed at submission, the user is prompted to preview again. | Enable the system to create item master data idempotently. | Action | `MD.ITEM.IMPORT` | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.6 |

## WU-MD-012c 物料專屬換算

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.71 | Item Unit Conversion Interface | `/md/items` 列「換算」對話框 | REQ_F4117.3.5 | `MD.ITEM.VIEW`；維護需 `MD.ITEM.EDIT` |

對話框標題含物料代碼，說明「同一單位以物料換算為準」。換算表以「1 單位 = 係數 基本單位」顯示；有 `MD.ITEM.EDIT` 才顯示新增表單與編輯／刪除按鈕。單位下拉排除基本單位，停用單位不可新選；編輯時單位唯讀。試算由後端以 decimal 計算，前端只驗證格式並顯示結果或錯誤。錯誤以三語 `errors.json` 顯示；切換公司時對話框關閉。亮暗主題沿用共用 token。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.71.1 | Conversion List (Table) | Table listing unit, conversion rule (1 unit = factor base unit) and edit / delete actions. | Enable the user to view item-specific conversions. | Table | All conversions of the item | REQ_IO_A7.11.2 | Developer | REQ_F4117.3.5 |
| REQ_IO_A7.71.2 | Unit (Dropdown) | Dropdown for the conversion unit; the base unit is excluded, inactive units cannot be newly selected, and it is read-only when editing. | Enable the user to choose a unit such as a package unit. | Unit ID | An active unit of the company | REQ_IO_A7.71.1 | Developer | REQ_F4117.3.5 |
| REQ_IO_A7.71.3 | Factor (Input) | Input box for the factor: 1 unit = factor base unit. | Enable the user to set the item conversion factor. | Decimal | Greater than 0, up to 9 integer digits and 6 decimal places | REQ_IO_A7.71.1 | Developer | REQ_F4117.3.5 |
| REQ_IO_A7.71.4 | Delete (Button) | Button to delete the conversion by version after confirmation. | Enable the user to remove a conversion so that the base unit can be changed. | Action | `MD.ITEM.EDIT` | REQ_IO_A7.71.1 | Developer | REQ_F4117.3.5 |
| REQ_IO_A7.71.5 | Calculator (Form) | Form with quantity, from and to units, a convert button and the result. | Enable the user to trial-calculate quantities for the item. | Decimal | Quantity up to 12 integer digits and 6 decimal places | REQ_IO_A7.71.1 | Developer | REQ_F4117.3.5 |

## WU-MD-011 物料分類與品牌

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.32 | Item Category View Interface | `/md/item-categories` | REQ_F4117.9.1, REQ_F4117.9.4 | `MD.ITEM_CATEGORY.VIEW`；刪除另需 DELETE |
| 7.33 | Item Category Create Interface | 同頁對話框（「新增」或列上的「新增子分類」） | REQ_F4117.9.2 | `MD.ITEM_CATEGORY.CREATE` |
| 7.34 | Item Category Edit Interface | 同頁對話框 | REQ_F4117.9.3 | `MD.ITEM_CATEGORY.EDIT` |
| 7.35 | Item Brand View Interface | `/md/item-brands` | REQ_F4117.10.1, REQ_F4117.10.4 | `MD.ITEM_BRAND.VIEW`；刪除另需 DELETE |
| 7.36 | Item Brand Create Interface | 同頁對話框 | REQ_F4117.10.2 | `MD.ITEM_BRAND.CREATE` |
| 7.37 | Item Brand Edit Interface | 同頁對話框 | REQ_F4117.10.3 | `MD.ITEM_BRAND.EDIT` |

品牌頁沿用共用 `CategoryList`（路由提供 `ITEM_BRAND_PAGE`），行為與供應商分類頁相同。分類頁 `ItemCategoryPage`（`item-category-page.ts`）一次載入公司全部分類，以 `parentId` 組樹：上層在前、同層按代碼排序，代碼欄按層級縮排，列帶 `aria-level`；上層不存在的節點當作最上層顯示。搜尋只在前端過濾，保留命中節點的所有上層。啟用且未到第 5 層的分類列有「新增子分類」，開啟時預選該上層。上層下拉只列啟用分類（編輯時保留目前的上層，即使已停用），排除自己與子孫，也排除掛上後整棵子樹會超過 5 層的節點；後端仍檢查並回 `INVALID_PARENT`／`CYCLE`／`TOO_DEEP`，錯誤留在對話框內顯示。有子分類時刪除顯示 `HAS_CHILDREN`。選單「主檔 → 物料分類／物料品牌」。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.32.1 | Search (Input) | Input box to filter the category tree by code or name, keeping the ancestors of matching nodes. | Enable the user to find a category. | Text | Any text | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.1 |
| REQ_IO_A7.32.2 | Category Tree (Table) | Table listing code (indented by level), name, status and add child / edit / delete actions. | Enable the user to view the category hierarchy. | Table | All non-deleted categories, up to 5 levels | REQ_IO_A7.33.1, REQ_IO_A7.34.1 | Developer | REQ_F4117.9.1 |
| REQ_IO_A7.32.3 | Delete (Button) | Button to soft-delete the selected category by version after a second confirmation; an error is shown when it has child categories. | Enable the user to remove unused categories. | Button | DELETE permission | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.4 |
| REQ_IO_A7.33.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the category uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.2 |
| REQ_IO_A7.33.2 | Name (Input) | Input box for the category name. | Enable the system to display the category to users. | Text | Non-blank, up to 200 characters | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.2 |
| REQ_IO_A7.33.3 | Parent (Dropdown) | Optional dropdown for the parent category (none means top level); options are indented by level. | Enable the user to set the category's position. | Category ID | An active category of the company; a new node may not exceed level 5 | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.2 |
| REQ_IO_A7.34.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to prevent identity changes for historical references. | Text | Up to 30 characters | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.3 |
| REQ_IO_A7.34.2 | Name / Active | Inputs to change the name and active status. | Enable the user to maintain the category. | Text / Boolean | Same as create | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.3 |
| REQ_IO_A7.34.3 | Parent (Dropdown) | Dropdown that moves the whole subtree; the category itself and its descendants are excluded. | Enable the user to adjust the hierarchy. | Category ID | An active category or the current parent; no more than 5 levels after the move | REQ_IO_A7.32.2 | Developer | REQ_F4117.9.3 |
| REQ_IO_A7.35.1 | Search (Input) | Input box to search current-company brands by code or name. | Enable the user to narrow the list. | Text | Any text | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.1 |
| REQ_IO_A7.35.2 | Brand List (Table) | Table listing code, name and active status, sortable by code and name, with server-side paging. | Enable the user to view brands. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.36.1, REQ_IO_A7.37.1 | Developer | REQ_F4117.10.1 |
| REQ_IO_A7.35.3 | Delete (Button) | Button to soft-delete the selected brand by version after a second confirmation. | Enable the user to remove unused brands. | Button | DELETE permission | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.4 |
| REQ_IO_A7.36.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the brand uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.2 |
| REQ_IO_A7.36.2 | Name (Input) | Input box for the brand name. | Enable the system to display the brand to users. | Text | Non-blank, up to 200 characters | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.2 |
| REQ_IO_A7.37.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to prevent identity changes for historical references. | Text | Up to 30 characters | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.3 |
| REQ_IO_A7.37.2 | Name / Active | Inputs to change the name and active status. | Enable the user to maintain the brand. | Text / Boolean | Same as create | REQ_IO_A7.35.2 | Developer | REQ_F4117.10.3 |

## WU-MD-015 倉庫與儲位

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.17 | Warehouse View Interface | `/md/warehouses` | REQ_F4117.4.1, REQ_F4117.4.4 | `MD.WAREHOUSE.VIEW`；刪除另需 DELETE |
| 7.18 | Warehouse Create Interface | 同頁對話框 | REQ_F4117.4.2 | `MD.WAREHOUSE.CREATE` |
| 7.19 | Warehouse Edit Interface | 同頁對話框 | REQ_F4117.4.3 | `MD.WAREHOUSE.EDIT` |
| 7.72 | Storage Location Interface | `/md/warehouses` 列「儲位」對話框 | REQ_F4117.4.5 | `MD.WAREHOUSE.VIEW`；維護需 `MD.WAREHOUSE.EDIT` |

倉庫頁 `WarehousePage`（`warehouse-page.ts`）由伺服器按代碼／名稱／地址搜尋、分頁與代碼／名稱排序；每列有「儲位」（只需 VIEW）、「編輯」（EDIT）、「刪除」（DELETE，二次確認後帶版本，有儲位時顯示 `HAS_LOCATIONS`）。儲位對話框 `StorageLocationDialog` 標題含倉庫代碼，提示「儲位只有一層，區／排／層寫在代碼中」；伺服器分頁（每頁 10）與搜尋；有 EDIT 才顯示新增表單與編輯／刪除按鈕。停用倉庫顯示警告並隱藏新增表單，既有儲位仍可編輯（編輯中表單保留）或刪除；後端仍回 `WAREHOUSE_INACTIVE`。頁面隨公司切換重新載入並關閉兩個對話框。選單「主檔 → 倉庫與儲位」。亮暗主題沿用共用 token，三語文字在 `md.json`（`warehouse`、`storageLocation`）與 `errors.json`。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.17.1 | Search (Input) | Input box to search by code, name or address. | Enable the user to find warehouses of the current company. | Text | Any text | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.1 |
| REQ_IO_A7.17.2 | Warehouse List (Table) | Table listing code, name, address, contact, phone and status, sortable by code and name, with server-side paging; each row has locations / edit / delete actions. | Enable the user to view warehouses. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.18.1, REQ_IO_A7.19.1, REQ_IO_A7.72.1 | Developer | REQ_F4117.4.1 |
| REQ_IO_A7.17.3 | Delete (Button) | Button to soft-delete the warehouse by version after a second confirmation; an error is shown while it still has locations. | Enable the user to remove unused warehouses. | Button | DELETE permission | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.4 |
| REQ_IO_A7.18.1 | Code (Input) | Input box for the code, converted to upper case on create and permanently unique within the company. | Enable the system to identify the warehouse. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.2 |
| REQ_IO_A7.18.2 | Name (Input) | Input box for the warehouse name. | Enable the system to display the warehouse. | Text | Non-blank, up to 200 characters | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.2 |
| REQ_IO_A7.18.3 | Address / Contact / Phone (Input) | Optional input boxes, trimmed of leading and trailing spaces; blank values are sent as null. | Enable the user to record contact and receiving information. | Text | Up to 300 / 100 / 50 characters | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.2 |
| REQ_IO_A7.19.1 | Code (Label) | Label for the code, which cannot be changed when editing. | Enable the system to keep the existing identity. | Text | Up to 30 characters | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.3 |
| REQ_IO_A7.19.2 | Name / Details / Active (Form) | Form to change the name, address, contact, phone and active status; sent with version. | Enable the user to maintain the warehouse. | Text / Boolean | Same as create | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.3 |
| REQ_IO_A7.72.1 | Location List (Table) | Table listing code, name, status and edit / delete actions, searchable by code or name, with server-side paging. | Enable the user to view warehouse locations. | Table | 10 rows per page | REQ_IO_A7.17.2 | Developer | REQ_F4117.4.5 |
| REQ_IO_A7.72.2 | Code (Input) | Input box for the code, converted to upper case when adding and permanently unique within the same warehouse; read-only when editing. | Enable the system to identify the location (which may encode zone / row / level). | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.72.1 | Developer | REQ_F4117.4.5 |
| REQ_IO_A7.72.3 | Name / Active (Input) | Input box for the location name; the active status can be changed when editing. | Enable the user to maintain the location. | Text / Boolean | Non-blank, up to 200 characters | REQ_IO_A7.72.1 | Developer | REQ_F4117.4.5 |
| REQ_IO_A7.72.4 | Delete (Button) | Button to delete the location by version after confirmation; its code remains reserved. | Enable the user to remove a location so that the warehouse can be deleted. | Action | `MD.WAREHOUSE.EDIT` | REQ_IO_A7.72.1 | Developer | REQ_F4117.4.5 |

## WU-MD-016 幣別與匯率

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.73 | Currency View Interface | `/md/currencies` | REQ_F4117.32.1, REQ_F4117.32.4 | `MD.CURRENCY.VIEW`；刪除另需 DELETE |
| 7.74 | Currency Create Interface | 同頁對話框 | REQ_F4117.32.2 | `MD.CURRENCY.CREATE` |
| 7.75 | Currency Edit Interface | 同頁對話框 | REQ_F4117.32.3 | `MD.CURRENCY.EDIT` |
| 7.76 | Exchange Rate Interface | `/md/currencies` 外幣列「匯率」對話框 | REQ_F4117.33.1, REQ_F4117.33.2, REQ_F4117.33.3, REQ_F4117.33.4 | `MD.CURRENCY.VIEW`；維護需 `MD.CURRENCY.EDIT` |

幣別頁 `CurrencyPage`（`currency-page.ts`）說明「每間公司一個本位幣、1 外幣 = 匯率 × 本位幣」；由伺服器按代碼／名稱搜尋、分頁與排序，本位幣代碼旁顯示「本位幣」標籤，本位幣列不顯示「匯率」與「刪除」。編輯本位幣時「設為本位幣」勾選鎖定並提示更換方式（ADR-037）。匯率對話框 `ExchangeRateDialog` 標題含幣別代碼，可按適用日期篩選或顯示全部，按生效日新到舊、每頁 10；到期日空白顯示「持續有效」。有 EDIT 才顯示新增表單與編輯／刪除；停用幣別顯示警告並隱藏新增表單，既有匯率仍可修改或刪除。匯率前端限 6 位整數及 8 位小數（14 位有效數字內 JSON 數值不失真；後端允許 11 位整數）。頁面隨公司切換重新載入並關閉兩個對話框。選單「主檔 → 幣別與匯率」。亮暗主題沿用共用 token，三語文字在 `md.json`（`currency`、`exchangeRate`）與 `errors.json`。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.73.1 | Search (Input) | Input box to search by code or name. | Enable the user to find currencies of the current company. | Text | Any text | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.1 |
| REQ_IO_A7.73.2 | Currency List (Table) | Table listing code (the base currency is tagged), name, symbol, amount decimal places and status, sortable by code and name, with server-side paging; foreign currency rows have rates / edit / delete actions, and the base currency row has edit only. | Enable the user to view currencies and the base currency. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.74.1, REQ_IO_A7.75.1, REQ_IO_A7.76.1 | Developer | REQ_F4117.32.1 |
| REQ_IO_A7.73.3 | Delete (Button) | Button to soft-delete the currency by version after a second confirmation; an error is shown when rates exist. | Enable the user to remove unused foreign currencies. | Button | DELETE permission; not shown for the base currency | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.4 |
| REQ_IO_A7.74.1 | Code (Input) | Input box for the ISO 4217 code, converted to upper case on submit and permanently unique within the company. | Enable the system to identify the currency. | Text | 3 letters | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.2 |
| REQ_IO_A7.74.2 | Name / Symbol (Input) | Input boxes where the name is required and the symbol is optional; a blank symbol is sent as null. | Enable the system to display the currency. | Text | Name non-blank, up to 200 characters; symbol up to 10 characters | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.2 |
| REQ_IO_A7.74.3 | Amount Decimals (Input) | Input box for the amount decimal places, used by `Money.Round` to round by currency. | Enable the user to set the amount precision. | Number | Integer 0–4, default 2 | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.2 |
| REQ_IO_A7.74.4 | Base Currency (Checkbox) | Checkbox to set the currency as the base currency; it replaces the existing base currency. | Enable the user to set the company's base currency. | Boolean | The back end returns BASE_LOCKED when rates exist | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.2 |
| REQ_IO_A7.75.1 | Code (Label) | Label for the code, which cannot be changed when editing. | Enable the system to keep the existing identity. | Text | 3 characters | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.3 |
| REQ_IO_A7.75.2 | Name / Symbol / Decimals / Base / Active (Form) | Form to change the name, symbol, decimal places, base currency and active status; sent with version. The base currency checkbox is locked with the hint "Set another currency as the base currency". | Enable the user to maintain currencies and change the base currency. | Text / Number / Boolean | Same as create | REQ_IO_A7.73.2 | Developer | REQ_F4117.32.3 |
| REQ_IO_A7.76.1 | Rate List (Table) | Table listing effective date, expiry date (blank shown as open-ended), rate and edit / delete actions, ordered by effective date from newest to oldest, with server-side paging. | Enable the user to view foreign currency rates. | Table | 10 rows per page | REQ_IO_A7.73.2 | Developer | REQ_F4117.33.1 |
| REQ_IO_A7.76.2 | Effective On (Date Picker) | Date picker that lists only the rates applicable on that date; "Show all" clears it. | Enable the user to look up the rate for a document date. | Date | yyyy-MM-dd | REQ_IO_A7.76.1 | Developer | REQ_F4117.33.1 |
| REQ_IO_A7.76.3 | From / To (Date Picker) | Date pickers where the effective date is required and the expiry date is optional (open-ended) and may not be earlier than the effective date. | Enable the user to set the rate period. | Date | Inclusive period; may not overlap another period of the same currency | REQ_IO_A7.76.1 | Developer | REQ_F4117.33.2, REQ_F4117.33.3 |
| REQ_IO_A7.76.4 | Rate (Input) | Input box for the rate: 1 foreign currency unit = rate × base currency. | Enable the user to set the bookkeeping rate. | Decimal | Greater than 0, up to 6 integer digits and 8 decimal places | REQ_IO_A7.76.1 | Developer | REQ_F4117.33.2, REQ_F4117.33.3 |
| REQ_IO_A7.76.5 | Delete (Button) | Button to delete the rate by version after confirmation. | Enable the user to remove an incorrect rate so that the period can be set again. | Action | `MD.CURRENCY.EDIT` | REQ_IO_A7.76.1 | Developer | REQ_F4117.33.4 |

## WU-MD-017 稅別與稅率

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.77 | Tax Code View Interface | `/md/tax-codes` | REQ_F4117.34.1, REQ_F4117.34.4 | `MD.TAX_CODE.VIEW`；刪除另需 DELETE |
| 7.78 | Tax Code Edit Interface | 同頁對話框 | REQ_F4117.34.2, REQ_F4117.34.3 | 新增需 `MD.TAX_CODE.CREATE`，修改需 EDIT |
| 7.79 | Tax Rate Interface | `/md/tax-codes` 稅別列「稅率」對話框 | REQ_F4117.35.1, REQ_F4117.35.2, REQ_F4117.35.3, REQ_F4117.35.4 | `MD.TAX_CODE.VIEW`；維護需 `MD.TAX_CODE.EDIT` |
| 7.80 | Tax Calculation Interface | `/md/tax-codes` 稅別列「試算」對話框 | REQ_F4117.35.5, REQ_F4117.35.6 | `MD.TAX_CODE.VIEW` |

稅別頁 `TaxCodePage`（`tax-code-page.ts`）說明「稅率以百分比按生效期間設定，單據按業務日期取稅率並保存」；由伺服器按代碼／名稱搜尋、分頁與排序，列出類型（銷項／進項／銷售與採購）與今日稅率（無適用期間顯示「今日無稅率」）。稅率對話框 `TaxRateDialog` 仿匯率對話框：可按適用日期篩選或顯示全部，按生效日新到舊、每頁 10，到期日空白顯示「持續有效」；有 EDIT 才顯示新增表單與編輯／刪除，停用稅別顯示警告並隱藏新增表單；稅率新增、修改、刪除成功後通知列表重新載入今日稅率。試算對話框 `TaxCalculatorDialog` 呼叫 `POST /api/v1/md/tax-rates/calculate`，方向選項依稅別類型限制，日期預設今日（瀏覽器本地日期），結果顯示稅率、未稅、稅額、含稅，金額依介面語言加千分位，並按回應的 `decimalPlaces`（幣別小數位）補零（MD-F12）；任何輸入改變即清除舊結果。`TaxDirection` 在 API 以名稱 `Output`／`Input` 傳遞。頁面隨公司切換重新載入並關閉所有對話框。選單「主檔 → 稅別與稅率」。亮暗主題沿用共用 token，三語文字在 `md.json`（`taxCode`、`taxRate`、`taxCalc`）與 `errors.json`。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.77.1 | Search (Input) | Input box to search by code or name. | Enable the user to find tax codes of the current company. | Text | Any text | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.1 |
| REQ_IO_A7.77.2 | Tax Code List (Table) | Table listing code, name, applies-to type, today's rate and status, sortable by code and name, with server-side paging; each row has rates / calculator / edit / delete actions. | Enable the user to view tax codes and their current rates. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.78.1, REQ_IO_A7.79.1, REQ_IO_A7.80.1 | Developer | REQ_F4117.34.1 |
| REQ_IO_A7.77.3 | Delete (Button) | Button to soft-delete the tax code by version after a second confirmation; IN_USE is shown when rates exist. | Enable the user to remove unused tax codes. | Button | DELETE permission | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.4 |
| REQ_IO_A7.78.1 | Code (Input) | Input box for the code, entered on create and converted to upper case; read-only when editing. | Enable the system to identify the tax code permanently and uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.2, REQ_F4117.34.3 |
| REQ_IO_A7.78.2 | Name (Input) | Input box for the name, which is required. | Enable the system to display the tax code. | Text | Non-blank, up to 200 characters | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.2, REQ_F4117.34.3 |
| REQ_IO_A7.78.3 | Applies To (Select) | Select for Output, Input or Both, defaulting to Both. | Enable the user to restrict the document directions in which the tax code can be used. | Enum | Output / Input / Both | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.2, REQ_F4117.34.3 |
| REQ_IO_A7.78.4 | Active (Checkbox) | Checkbox shown only when editing; submitted with version. | Enable the user to deactivate tax codes that are no longer used. | Boolean | Active / Inactive | REQ_IO_A7.77.2 | Developer | REQ_F4117.34.3 |
| REQ_IO_A7.79.1 | Rate List (Table) | Table listing effective date, expiry date (blank shown as open-ended), tax rate percentage and edit / delete actions, ordered by effective date from newest to oldest, with server-side paging. | Enable the user to view tax rate periods. | Table | 10 rows per page | REQ_IO_A7.77.2 | Developer | REQ_F4117.35.1 |
| REQ_IO_A7.79.2 | Effective On (Date Picker) | Date picker that lists only the tax rates applicable on that date; "Show all" clears it. | Enable the user to look up the tax rate for a document date. | Date | yyyy-MM-dd | REQ_IO_A7.79.1 | Developer | REQ_F4117.35.1 |
| REQ_IO_A7.79.3 | From / To (Date Picker) | Date pickers where the effective date is required and the expiry date is optional (open-ended) and may not be earlier than the effective date. | Enable the user to set the tax rate period. | Date | Inclusive period; may not overlap another period of the same tax code | REQ_IO_A7.79.1 | Developer | REQ_F4117.35.2, REQ_F4117.35.3 |
| REQ_IO_A7.79.4 | Rate % (Input) | Input box for the tax rate percentage. | Enable the user to set the tax rate. | Decimal | 0–100, up to 4 decimal places | REQ_IO_A7.79.1 | Developer | REQ_F4117.35.2, REQ_F4117.35.3 |
| REQ_IO_A7.79.5 | Delete (Button) | Button to delete the tax rate by version after confirmation. | Enable the user to remove an incorrect tax rate so that the period can be set again. | Action | `MD.TAX_CODE.EDIT` | REQ_IO_A7.79.1 | Developer | REQ_F4117.35.4 |
| REQ_IO_A7.80.1 | Direction / Date (Select, Date Picker) | Select and date picker where the direction is restricted by the tax code type and the business date defaults to today. | Enable the user to obtain the tax rate applicable on that date. | Enum / Date | Output / Input; yyyy-MM-dd | REQ_IO_A7.80.3 | Developer | REQ_F4117.35.5 |
| REQ_IO_A7.80.2 | Currency / Amount / Includes Tax (Input, Checkbox) | Inputs and checkbox where the currency code is converted to upper case, the amount may be negative, and checking the box means the amount already includes tax. | Enable the user to trial-calculate using the currency's precision. | Text / Decimal / Boolean | 3 letters; up to 11 integer digits and 4 decimal places | REQ_IO_A7.80.3 | Developer | REQ_F4117.35.6 |
| REQ_IO_A7.80.3 | Result (Label) | Label showing the rate, net amount, tax amount and gross amount, where gross = net + tax; an error is shown when the direction does not match or no rate exists. | Enable the user to confirm the tax calculation. | Decimal | Rounded to the currency's decimal places | REQ_IO_A7.80.1, REQ_IO_A7.80.2 | Developer | REQ_F4117.35.5, REQ_F4117.35.6 |

### WU-MD-027b5 樹狀列表外框

物料分類與會計科目頁共用 `erp-list-page` 的標題、權限動作、可讀標籤搜尋、載入錯誤 traceId 和重試。兩頁仍一次取得全公司樹，以前端 `flattenCategoryTree`／`flattenAccountTree` 與 `filterCategoryRows` 保留父子順序；搜尋僅在提交後套用，且不發新 GET。`table-query` 的伺服器分頁／排序不適合樹，故不接入。未搜尋的空樹與搜尋無結果有不同三語提示；載入失敗時隱藏空表，操作失敗仍顯示原頁面錯誤。既有 testId、`aria-level` 與編輯對話框不變。

## WU-MD-019 會計科目

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.81 | Account View Interface | `/md/accounts` | REQ_F4117.36.1, REQ_F4117.36.4 | `MD.ACCOUNT.VIEW`；刪除另需 DELETE |
| 7.82 | Account Edit Interface | 同頁對話框 | REQ_F4117.36.2, REQ_F4117.36.3 | 新增需 `MD.ACCOUNT.CREATE`，修改需 EDIT |

會計科目頁 `AccountPage`（`account-page.ts`）仿物料分類樹頁：`GET /api/v1/md/accounts` 一次載入目前公司全部科目，前端以 `parentId` 組樹（同層按代碼排序，`aria-level` 表示層級），搜尋只在前端過濾並保留命中節點的上層。頁首說明「子科目代碼以上層代碼開頭並沿用上層類別；只有啟用且沒有子科目的科目可以過帳；代碼、上層與類別建立後不可修改」（ADR-039）。「新增一級科目」須選類別，選擇後帶出預設餘額方向（資產、成本、費用為借方，其餘貸方），仍可改（例如備抵科目）；啟用科目列有「新增子科目」，對話框顯示上層、代碼預填上層代碼、類別沿用上層且唯讀，前端先檢查代碼前綴，送出時不帶類別由後端沿用。修改只可改名稱、方向與啟用狀態，帶 version 送出。樹的共用函式（`flattenCategoryTree`、`filterCategoryRows`）改為泛型，物料分類與會計科目共用。頁面隨公司切換重新載入並關閉對話框。選單「主檔 → 會計科目」。亮暗主題沿用共用 token，三語文字在 `md.json`（`account`）與 `errors.json`（`MD.ACCOUNT.*` 12 個，含 FI 過帳檢查用的 `INACTIVE`、`NOT_POSTABLE`）。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.81.1 | Search (Input) | Input box to search by code or name (case-insensitive), keeping the ancestors of matching accounts. | Enable the user to find an account in the account tree. | Text | Any text | REQ_IO_A7.81.2 | Developer | REQ_F4117.36.1 |
| REQ_IO_A7.81.2 | Account Tree (Table) | Tree table listing code (indented by level), name, type, normal balance, posting (postable / summary) and status; each row has add child (active accounts only) / edit / delete actions. | Enable the user to view the account hierarchy and postable accounts. | Tree Table | No paging; includes inactive accounts | REQ_IO_A7.82.1 | Developer | REQ_F4117.36.1 |
| REQ_IO_A7.81.3 | Delete (Button) | Button to soft-delete the account by version after a second confirmation; an account with child accounts shows HAS_CHILDREN and an account already in use shows IN_USE. | Enable the user to remove unused leaf accounts. | Button | DELETE permission | REQ_IO_A7.81.2 | Developer | REQ_F4117.36.4 |
| REQ_IO_A7.82.1 | Code (Input) | Input box for the code, entered when adding, with a child account prefilled with the parent code; read-only when editing. | Enable the system to identify the account permanently and uniquely within the company. | Text | 1–30 digits; a child code must start with the parent code and be longer | REQ_IO_A7.81.2 | Developer | REQ_F4117.36.2 |
| REQ_IO_A7.82.2 | Name (Input) | Input box for the name, which is required. | Enable the system to display the account. | Text | Non-blank, up to 200 characters | REQ_IO_A7.81.2 | Developer | REQ_F4117.36.2, REQ_F4117.36.3 |
| REQ_IO_A7.82.3 | Type (Select) | Select that is required for a top-level account; a child account inherits the parent's type as read-only; read-only when editing. | Enable the system to determine the account's report classification and default balance direction. | Enum | Asset / Liability / Equity / Cost / Revenue / Expense | REQ_IO_A7.82.4 | Developer | REQ_F4117.36.2 |
| REQ_IO_A7.82.4 | Normal Balance (Select) | Select defaulted by type and changeable; changing the direction of an account already in use shows IN_USE. | Enable the system to determine the positive and negative direction of balances. | Enum | Debit / Credit | REQ_IO_A7.82.3 | Developer | REQ_F4117.36.2, REQ_F4117.36.3 |
| REQ_IO_A7.82.5 | Active (Checkbox) | Checkbox shown only when editing; an account with active child accounts cannot be deactivated, and an account cannot be activated while its parent is inactive. | Enable the user to deactivate accounts that are no longer used. | Boolean | Active / Inactive | REQ_IO_A7.81.2 | Developer | REQ_F4117.36.3 |

## WU-MD-018 結算方式與付款條件

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.44 | Settlement Method View Interface | `/md/settlement-methods` | REQ_F4117.13.1, REQ_F4117.13.4 | `MD.SETTLEMENT_METHOD.VIEW`；刪除另需 DELETE |
| 7.45 | Settlement Method Create Interface | 同頁對話框 | REQ_F4117.13.2 | `MD.SETTLEMENT_METHOD.CREATE` |
| 7.46 | Settlement Method Edit Interface | 同頁對話框 | REQ_F4117.13.3 | `MD.SETTLEMENT_METHOD.EDIT` |
| 7.83 | Payment Term View Interface | `/md/payment-terms` | REQ_F4117.37.1, REQ_F4117.37.4, REQ_F4117.37.5 | `MD.PAYMENT_TERM.VIEW`；刪除另需 DELETE |
| 7.84 | Payment Term Create Interface | 同頁對話框 | REQ_F4117.37.2 | `MD.PAYMENT_TERM.CREATE` |
| 7.85 | Payment Term Edit Interface | 同頁對話框 | REQ_F4117.37.3 | `MD.PAYMENT_TERM.EDIT` |

兩頁均依目前公司以代碼或名稱搜尋、伺服器分頁與代碼／名稱排序；新增代碼轉大寫，編輯時唯讀，刪除帶版本並需確認。切換公司時清除對話框並重新載入。結算方式沿用扁平分類頁 `CategoryList`，可停用。付款條件列表顯示三語規則說明；表單依 `dueType` 顯示 `days`（NetDays）、`days + closingDay`（ClosingDays）、`closingDay + months + paymentDay`（ClosingMonthDay），只送出適用欄位。`days` 0–365、`closingDay`／`paymentDay` 1–31（31 代表月底）、`months` 0–12；同月付款日須大於結帳日。已存條件可輸入單據日期呼叫到期日 API 試算，停用條件顯示 INACTIVE。三語文字在 `md.json`、`layout.json` 與 `errors.json`，亮暗主題沿用共用 token。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.44.1 | Search / List (Input, Table) | Input box and table to search and list code, name, status and actions. | Enable the user to view settlement methods. | Text / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.45.1, REQ_IO_A7.46.1 | Developer | REQ_F4117.13.1 |
| REQ_IO_A7.44.2 | Delete (Button) | Button to soft-delete the entry by version after confirmation; IN_USE is shown when it is referenced. | Enable the user to remove unused entries. | Action | DELETE permission | REQ_IO_A7.44.1 | Developer | REQ_F4117.13.4 |
| REQ_IO_A7.45.1 | Code / Name (Input) | Input boxes for a code that is unique within the company and a name. | Enable the user to create a settlement method. | Text | Code 1–30 alphanumeric characters, `-` or `_`; name non-blank, up to 200 characters | REQ_IO_A7.44.1 | Developer | REQ_F4117.13.2 |
| REQ_IO_A7.46.1 | Name / Active (Input, Checkbox) | Inputs where the code is read-only and the name and active status can be changed; sent with version. | Enable the user to maintain settlement methods. | Text / Boolean | Same as create | REQ_IO_A7.44.1 | Developer | REQ_F4117.13.3 |
| REQ_IO_A7.83.1 | Search / List (Input, Table) | Input box and table to search and list code, name, rule description, status and actions. | Enable the user to view payment terms. | Text / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.84.1, REQ_IO_A7.85.1 | Developer | REQ_F4117.37.1 |
| REQ_IO_A7.83.2 | Due Date (Date Picker, Label) | Date picker and label: for a saved term, entering a document date shows the due date returned by the API; an error is shown for an inactive term. | Enable the user to verify the payment due date. | Date | yyyy-MM-dd | REQ_IO_A7.83.1 | Developer | REQ_F4117.37.5 |
| REQ_IO_A7.83.3 | Delete (Button) | Button to soft-delete the term by version after confirmation; IN_USE is shown when it is referenced. | Enable the user to remove unused terms. | Action | DELETE permission | REQ_IO_A7.83.1 | Developer | REQ_F4117.37.4 |
| REQ_IO_A7.84.1 | Code / Name (Input) | Input boxes where the code is converted to upper case when adding and is read-only when editing. | Enable the system to identify the payment term. | Text | Code 1–30 alphanumeric characters, `-` or `_`; name non-blank, up to 200 characters | REQ_IO_A7.83.1 | Developer | REQ_F4117.37.2 |
| REQ_IO_A7.84.2 | Due Type / Rule Fields (Select, Input) | Select and inputs whose fields switch by due type, clearing values that do not apply. | Enable the user to set the due rule. | Enum / Integer | NetDays / ClosingDays / ClosingMonthDay; days 0–365, day 1–31, month 0–12 | REQ_IO_A7.83.1 | Developer | REQ_F4117.37.2 |
| REQ_IO_A7.85.1 | Name / Rule / Active (Form) | Form to change the name, rule and active status; sent with version. | Enable the user to maintain payment terms. | Text / Enum / Integer / Boolean | Same as create; a same-month payment day must be later than the closing day | REQ_IO_A7.83.1 | Developer | REQ_F4117.37.3 |

## WU-MD-020b 收支類別與資金帳戶

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.20 | Fund Account View Interface | `/md/fund-accounts` | REQ_F4117.5.1, REQ_F4117.5.4 | `MD.FUND_ACCOUNT.VIEW`；刪除另需 DELETE |
| 7.21 | Fund Account Create Interface | 同頁對話框 | REQ_F4117.5.2 | `MD.FUND_ACCOUNT.CREATE` |
| 7.22 | Fund Account Edit Interface | 同頁對話框 | REQ_F4117.5.3 | `MD.FUND_ACCOUNT.EDIT` |
| 7.38 | Income Expense Category View Interface | `/md/income-expense-categories` | REQ_F4117.11.1, REQ_F4117.11.4 | `MD.INCOME_EXPENSE_CATEGORY.VIEW`；刪除另需 DELETE |
| 7.39 | Income Expense Category Create Interface | 同頁對話框 | REQ_F4117.11.2 | `MD.INCOME_EXPENSE_CATEGORY.CREATE` |
| 7.40 | Income Expense Category Edit Interface | 同頁對話框 | REQ_F4117.11.3 | `MD.INCOME_EXPENSE_CATEGORY.EDIT` |

兩頁依公司搜尋、類型／方向篩選、伺服器分頁與排序。代碼建立時轉大寫、編輯時唯讀；刪除先確認並帶版本。資金帳戶的 Cash 不顯示銀行欄位且送出時清空，Bank 可填銀行名稱與帳號；幣別建立後唯讀。收支類別的方向建立後唯讀。參照科目只列啟用且可過帳的對應類別，原有停用科目在編輯時保留供查看。沒有 `MD.ACCOUNT.VIEW` 或 `MD.CURRENCY.VIEW` 時不讀對應 API。切換公司清除編輯狀態及參照清單，重新查詢；列表與錯誤訊息均為三語並沿用亮暗主題 token。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.20.1 | Search / Type / List (Input, Select, Table) | Input, select and table to search, filter by Cash / Bank and list accounts with their status. | Enable the user to view fund accounts. | Text / Enum / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.21.1, REQ_IO_A7.22.1 | Developer | REQ_F4117.5.1 |
| REQ_IO_A7.20.2 | Delete (Button) | Button to soft-delete the account by version after confirmation; IN_USE is shown when it is referenced. | Enable the user to remove unused accounts. | Action | DELETE permission | REQ_IO_A7.20.1 | Developer | REQ_F4117.5.4 |
| REQ_IO_A7.21.1 | Code / Name / Currency / Type (Input, Select) | Inputs and select to enter the code, name, currency and type on create. | Enable the user to define a fund account. | Text / Enum | Code 1–30 characters; currency must be active | REQ_IO_A7.20.1 | Developer | REQ_F4117.5.2 |
| REQ_IO_A7.21.2 | Bank / Ledger Account (Input, Select) | Inputs where bank fields are shown for the Bank type; the ledger account is limited to leaf asset accounts. | Enable the user to set bank details and the mapped ledger account. | Text / Select | Bank account number 0–50 alphanumeric characters, spaces or hyphens | REQ_IO_A7.20.1 | Developer | REQ_F4117.5.2 |
| REQ_IO_A7.22.1 | Name / Type / Bank / Ledger / Active (Form) | Form where the currency and code are read-only when editing and the type can be changed; sent with version. | Enable the user to maintain the account. | Text / Enum / Boolean | Same as create | REQ_IO_A7.20.1 | Developer | REQ_F4117.5.3 |
| REQ_IO_A7.38.1 | Search / Direction / List (Input, Select, Table) | Input, select and table to search and filter by Income / Expense. | Enable the user to view income and expense categories. | Text / Enum / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.39.1, REQ_IO_A7.40.1 | Developer | REQ_F4117.11.1 |
| REQ_IO_A7.38.2 | Delete (Button) | Button to soft-delete the category by version after confirmation; IN_USE is shown when it is referenced. | Enable the user to remove unused categories. | Action | DELETE permission | REQ_IO_A7.38.1 | Developer | REQ_F4117.11.4 |
| REQ_IO_A7.39.1 | Code / Name / Direction / Ledger (Form) | Form where the ledger account of an income category is limited to Revenue and that of an expense category to Expense / Cost. | Enable the user to create an income or expense category. | Text / Enum / Select | Code 1–30 characters; account must be active and postable | REQ_IO_A7.38.1 | Developer | REQ_F4117.11.2 |
| REQ_IO_A7.40.1 | Name / Ledger / Active (Form) | Form where the direction and code are read-only; sent with version. | Enable the user to maintain income and expense categories. | Text / Select / Boolean | Same as create | REQ_IO_A7.38.1 | Developer | REQ_F4117.11.3 |

## WU-MD-021b 工序類別與工序

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.47 | Process Category View Interface | `/md/process-categories` | REQ_F4117.14.1, REQ_F4117.14.4 | `MD.PROCESS_CATEGORY.VIEW`；刪除另需 DELETE |
| 7.48 | Process Category Create Interface | 同頁對話框 | REQ_F4117.14.2 | `MD.PROCESS_CATEGORY.CREATE` |
| 7.49 | Process Category Edit Interface | 同頁對話框 | REQ_F4117.14.3 | `MD.PROCESS_CATEGORY.EDIT` |
| 7.23 | Process View Interface | `/md/processes` | REQ_F4117.6.1, REQ_F4117.6.4 | `MD.PROCESS.VIEW`；刪除另需 DELETE |
| 7.24 | Process Create Interface | 同頁對話框 | REQ_F4117.6.2 | `MD.PROCESS.CREATE` |
| 7.25 | Process Edit Interface | 同頁對話框 | REQ_F4117.6.3 | `MD.PROCESS.EDIT` |

兩頁共用 `ProcessPage`（路由以 `PROCESS_PAGE_KIND` 區分），依公司搜尋、伺服器分頁，預設按排序號（`sort=sortOrder`）排列，亦可按代碼、名稱排序。代碼建立時轉大寫、編輯時唯讀；排序號為 0–9999 整數；刪除先確認並帶版本，類別仍有工序時顯示 `HAS_PROCESSES`，工序已被生產資料引用時顯示 `IN_USE`。工序頁可按類別篩選（選項含停用類別以便查看），新增時預設帶入目前篩選的啟用類別；表單的類別與計件單位只列啟用項，編輯時保留原有停用值。標準工價以文字輸入，須 ≥ 0、最多 9 位整數及 6 位小數（前端限制 15 位有效數字以免 JSON 數字失真，後端欄位為 decimal(19,6)）。沒有 `MD.PROCESS_CATEGORY.VIEW` 或 `MD.UOM.VIEW` 時不讀對應 API，列表以 ID 顯示。切換公司清除編輯狀態、篩選與參照清單並重新查詢；文字三語並沿用亮暗主題 token。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.47.1 | Search / List (Input, Table) | Input box and table to search by code or name, listing code, name, sort order, process count and status. | Enable the user to view process categories. | Text / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.48.1, REQ_IO_A7.49.1 | Developer | REQ_F4117.14.1 |
| REQ_IO_A7.47.2 | Delete (Button) | Button to soft-delete the category by version after confirmation; HAS_PROCESSES is shown while it still has processes. | Enable the user to remove unused categories. | Action | DELETE permission | REQ_IO_A7.47.1 | Developer | REQ_F4117.14.4 |
| REQ_IO_A7.48.1 | Code / Name / Sort Order (Form) | Form to create a category. | Enable the user to define a process category. | Text / Integer | Code 1–30 alphanumeric characters, `-` or `_`; name non-blank, up to 200 characters; sort order 0–9999 | REQ_IO_A7.47.1 | Developer | REQ_F4117.14.2 |
| REQ_IO_A7.49.1 | Name / Sort Order / Active (Form) | Form where the code is read-only; changes are sent with version. | Enable the user to maintain process categories. | Text / Integer / Boolean | Same as create | REQ_IO_A7.47.1 | Developer | REQ_F4117.14.3 |
| REQ_IO_A7.23.1 | Search / Category / List (Input, Select, Table) | Input, select and table to search and filter by category, listing category, standard rate, piece unit, sort order and status. | Enable the user to view processes. | Text / Select / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.24.1, REQ_IO_A7.25.1 | Developer | REQ_F4117.6.1 |
| REQ_IO_A7.23.2 | Delete (Button) | Button to soft-delete the process by version after confirmation; IN_USE is shown when it is referenced. | Enable the user to remove unused processes. | Action | DELETE permission | REQ_IO_A7.23.1 | Developer | REQ_F4117.6.4 |
| REQ_IO_A7.24.1 | Code / Name / Category / Piece Unit (Form) | Form where the category and unit are optional and only active options are listed. | Enable the user to define a process. | Text / Select | Code 1–30 characters; name up to 200 characters | REQ_IO_A7.23.1 | Developer | REQ_F4117.6.2 |
| REQ_IO_A7.24.2 | Standard Rate / Sort Order (Input) | Input boxes for the standard rate and sort order. | Enable the user to set the piece rate and display order. | Decimal / Integer | Rate 0–999999999.999999; sort order 0–9999 | REQ_IO_A7.23.1 | Developer | REQ_F4117.6.2 |
| REQ_IO_A7.25.1 | Name / Category / Unit / Rate / Sort / Active (Form) | Form where the code is read-only and an existing inactive category / unit is kept; sent with version. | Enable the user to maintain processes. | Text / Select / Decimal / Boolean | Same as create | REQ_IO_A7.23.1 | Developer | REQ_F4117.6.3 |

## WU-MD-008 供應商聯絡人

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.9 | Supplier Contact Management Interface | `/md/suppliers` 列「聯絡人」對話框 | REQ_F4117.40.1, REQ_F4117.40.2, REQ_F4117.40.3, REQ_F4117.40.4 | `MD.SUPPLIER.VIEW`；維護需 `MD.SUPPLIER.EDIT` |

與客戶共用 `PartnerContactDialog`（`kind = supplier`）：只有聯絡人段，沒有送貨地址；標題「{代碼} 的聯絡人」，提示採購單據會帶出預設聯絡人。開啟方式、唯讀行為、保存後重新讀取與 404／409 處理同介面 7.4。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.9.1 | Contact List (Table) | Table listing name (with default tag and remarks), title, mobile, phone, email, messaging account, status and edit / delete actions; the default contact is listed first, without paging. | Enable the user to view supplier contacts. | Table | All non-deleted contacts | REQ_IO_A7.6.2 | Developer | REQ_F4117.40.1 |
| REQ_IO_A7.9.2 | Contact Form (Input) | Form inputs where the name is required and other fields are optional and trimmed, and blank values are sent as null; the email must be a single valid address. | Enable the user to add or edit a contact. | Text | Name / title 100, mobile / phone 50, email 200, messaging account 100, remarks 500 characters | REQ_IO_A7.9.1 | Developer | REQ_F4117.40.2, REQ_F4117.40.3 |
| REQ_IO_A7.9.3 | Default / Active (Checkbox) | Checkboxes where setting a contact as default clears the previous default; the contact can be deactivated when editing; if it is inactive and marked as default, the front end shows a message and does not submit. | Enable the user to choose the contact filled in on purchasing documents. | Boolean | A default contact must be active | REQ_IO_A7.9.1 | Developer | REQ_F4117.40.2, REQ_F4117.40.3 |
| REQ_IO_A7.9.4 | Delete Contact (Button) | Button to delete the contact by version after confirmation; after the default contact is deleted, the supplier has no default contact. | Enable the user to remove a contact. | Action | `MD.SUPPLIER.EDIT` | REQ_IO_A7.9.1 | Developer | REQ_F4117.40.4 |

## WU-MD-009 供應商匯入

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.10 | Supplier Import Interface | `/md/suppliers`「匯入」對話框 | REQ_F4117.2.7 | `MD.SUPPLIER.IMPORT` |

與客戶匯入共用 `PartnerImportDialog`（`kind = supplier`）：標題「匯入供應商」，提示每列可帶一位預設聯絡人；範本沒有地址欄。預覽、提交、換檔／切公司／關閉清空預覽、422／409 後重新預覽、亮／暗模式同介面 7.5。data-testid 前綴 `md-supplier-import-`。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.10.1 | Template (Button) | Button to download an xlsx or CSV header template (code, name, category code, contact name / mobile / phone / email). | Enable the user to obtain the correct columns. | xlsx / UTF-8 CSV | Fixed English-key headers | REQ_IO_A7.10.2 | Developer | REQ_F4117.2.7 |
| REQ_IO_A7.10.2 | Import File (Input) | File input to choose a local file; changing the file clears the previous preview. | Enable the user to choose the data to import. | xlsx / CSV | Up to 2 MB and 1,000 data rows | REQ_IO_A7.10.3 | Developer | REQ_F4117.2.7 |
| REQ_IO_A7.10.3 | Preview (Button, Table) | Button and table showing the actual row number, code, name, Create / Skip / Error and field errors. | Enable the user to validate the data before submission. | Table | 20 rows per page | REQ_IO_A7.10.4 | Developer | REQ_F4117.2.7 |
| REQ_IO_A7.10.4 | Import (Button) | Button to re-upload the same file when there are no errors and refresh the supplier list on success; a conflict requires a new preview. | Enable the user to write the whole batch. | Action | IMPORT permission and 0 Error rows in the preview | REQ_IO_A7.6.2 | Developer | REQ_F4117.2.7 |

## WU-MD-013c 物料圖片與屬性

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 7.15 | Product Image Interface | `/md/items` 列「圖片」對話框 | REQ_F4117.41.1, REQ_F4117.41.2, REQ_F4117.41.3, REQ_F4117.41.4 | `MD.ITEM.VIEW`；上傳、排序、設主圖、刪除需 `MD.ITEM.EDIT` |
| 7.16 | Product Details Interface | `/md/items` 列「屬性」對話框；屬性定義頁 `/md/item-attributes` | REQ_F4117.42.1, REQ_F4117.42.2, REQ_F4117.42.3, REQ_F4117.42.4, REQ_F4117.42.5, REQ_F4117.42.6 | 物料屬性 `MD.ITEM.VIEW`／`MD.ITEM.EDIT`；定義頁 `MD.ITEM_ATTRIBUTE.VIEW/CREATE/EDIT/DELETE` |

圖片對話框（`ItemImageDialog`）：以 HttpClient 取 Blob 轉 data: URL 預覽（前端 CSP 的 img-src 只允許 `'self' data:`），主圖排第一；用戶端先檢查 PNG／JPEG、非空、2 MB 與 10 張上限，寬高由伺服器檢查。可勾「設為主圖」後上傳；排序號在列內輸入 0–9999 整數，改變時帶版本儲存；非主圖列可「設為主圖」，主圖只能由另一張取代。修改後重新讀取列表（主圖與排序可能連帶改變），已載入的預覽按 id 保留；404／409 時顯示錯誤並重新讀取。

屬性對話框（`ItemAttributeDialog`）：沒有 `MD.ITEM.EDIT` 時以定義清單唯讀顯示；可編輯時每列選屬性並輸入值，選項為啟用屬性加物料已有值的停用屬性（標示停用），並排除其他列已選；最多 50 列；儲存以完整集合 PUT 整批取代，後端 `attributes[i].attributeId`／`value` 錯誤標在對應列。沒有 `MD.ITEM_ATTRIBUTE.VIEW` 時不讀屬性定義，只能修改或移除現有屬性。屬性定義頁沿用 `ProcessPage`（`PROCESS_PAGE_KIND = attribute`）：預設按排序號，顯示物料數，被使用時刪除顯示 `IN_USE`。切換公司關閉兩個對話框；文字三語並沿用亮暗主題 token。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.15.1 | Image List (Table) | Table listing preview, file name, size and dimensions, sort order, primary flag and delete action, without paging. | Enable the user to view item images. | Image / Table | Up to 10 images per item | REQ_IO_A7.11.2 | Developer | REQ_F4117.41.1 |
| REQ_IO_A7.15.2 | Upload / Set as Primary (File, Checkbox) | File input and checkbox: the chosen file is uploaded immediately and can be set as the primary image; the same file can be chosen again. | Enable the user to add item images. | PNG / JPEG | 1 B–2 MB, 16–4096 pixels | REQ_IO_A7.15.1 | Developer | REQ_F4117.41.2 |
| REQ_IO_A7.15.3 | Sort Order / Set Primary (Input, Button) | Input and button to change the sort order or set the image as primary; sent with version. | Enable the user to set the display order and the primary image. | Integer / Action | 0–9999 | REQ_IO_A7.15.1 | Developer | REQ_F4117.41.3 |
| REQ_IO_A7.15.4 | Delete (Button) | Button to delete the image by version after confirmation; when the primary image is deleted, the first image in sort order becomes primary. | Enable the user to remove an image. | Action | `MD.ITEM.EDIT` | REQ_IO_A7.15.1 | Developer | REQ_F4117.41.4 |
| REQ_IO_A7.16.1 | Attribute Definition List (Table) | Table searchable by code or name, listing code, name, sort order, item count and status; deleting an attribute in use shows IN_USE. | Enable the user to view and delete attribute definitions. | Text / Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.16.2 | Developer | REQ_F4117.42.1, REQ_F4117.42.4 |
| REQ_IO_A7.16.2 | Code / Name / Sort Order / Active (Form) | Form where the code is converted to upper case on create and is read-only when editing (sent with version); the attribute can be deactivated. | Enable the user to define item attributes. | Text / Integer / Boolean | Code 1–30 alphanumeric characters, `-` or `_`; name up to 200 characters; sort order 0–9999 | REQ_IO_A7.16.1 | Developer | REQ_F4117.42.2, REQ_F4117.42.3 |
| REQ_IO_A7.16.3 | Item Attributes (Select, Input) | Select and input with one attribute and value per row; rows can be added and removed and are saved as a batch. | Enable the user to describe item specifications. | Select / Text | Up to 50 attributes; value 1–200 characters | REQ_IO_A7.11.2, REQ_IO_A7.16.1 | Developer | REQ_F4117.42.5, REQ_F4117.42.6 |

## WU-MD-027b3 列表顯示補充（沿用既有介面編號）

8.17、8.79、8.83 的搜尋框使用各頁三語文字作可讀標籤，提交時才套用去空白後的搜尋條件；分頁、排序、重試維持最後已提交值。查詢失敗顯示錯誤與重試，500 附 traceId 並隱藏表格；無關鍵字且無資料時顯示「沒有倉庫／幣別／稅別」，已提交關鍵字而無結果時顯示「沒有符合條件的倉庫／幣別／稅別」。儲位、匯率、稅率及試算對話框入口、權限與原 testId 不變。三語與亮暗狀態的畫面證據在 `tests/qa/MD/screenshots/8.17-*`、`8.79-*`、`8.83-*`。
WU-MD-029d：三個列表的已提交關鍵字、頁碼、每頁筆數與代碼／名稱排序同步到 URL query；分享連結及瀏覽器返回／前進還原查詢，切公司保留關鍵字並重設頁碼。非法參數回安全預設，搜尋草稿不改 URL。儲位、匯率、稅率及試算子介面不寫入列表 URL。

## WU-MD-027b4 列表顯示補充（沿用既有介面編號）

8.89、8.20、8.42、8.51、8.27、8.16 的搜尋框有三語可讀標籤；查詢時才提交去空白關鍵字及各頁類型／類別篩選。翻頁與重試沿用已提交條件，排序僅接受各 API 規定的欄位。空列表與搜尋無結果顯示不同文字；載入失敗顯示重試，500 附 traceId 並暫時隱藏表格。付款到期日試算、資金與收支參照、工序類別與計件單位沿用原入口和權限。六介面亮暗及三語畫面證據在 `tests/qa/MD/screenshots/8.89-*`、`8.20-*`、`8.42-*`、`8.51-*`、`8.27-*`、`8.16-*`。

## Asset Class Maintenance Interface（WU-FI-012a2，2026-12-08T04:36:40+08:00）

公司內資產類別列表提供代碼／名稱搜尋、分頁及排序；Create／Edit 對話框分別要求 MD.ASSET_CLASS.CREATE／EDIT，唯讀依 MD.ASSET_CLASS.VIEW。代碼建立後不可修改；停用仍列出。刪除入口須待 FI 引用保護後另設計，不顯示。三語與亮暗模式沿用共用分類頁。對應 REQ_F4115.15.1、FI-FA-CLASS-006～010。

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.86 | Asset Class View Interface | REQ_F4117.43.1 |
| 7.87 | Asset Class Create Interface | REQ_F4117.43.2 |
| 7.88 | Asset Class Edit Interface | REQ_F4117.43.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.86.1 | Search (Input) | Input box to search current-company asset classes by code or name. | Enable the user to narrow the list. | Text | Any text | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.1 |
| REQ_IO_A7.86.2 | Asset Class List (Table) | Table listing code, name and active status, sortable by code and name, with server-side paging. | Enable the user to view asset classes. | Table | 10 / 20 / 50 / 100 / 200 rows per page | REQ_IO_A7.87.1, REQ_IO_A7.88.1 | Developer | REQ_F4117.43.1 |
| REQ_IO_A7.87.1 | Code (Input) | Input box for the code, entered on create and converted to upper case. | Enable the system to identify the asset class uniquely within the company. | Text | 1–30 alphanumeric characters, `-` or `_` | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.2 |
| REQ_IO_A7.87.2 | Name (Input) | Input box for the asset class name. | Enable the system to display the asset class to users. | Text | Non-blank, up to 200 characters | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.2 |
| REQ_IO_A7.88.1 | Code (Label) | Read-only label for the code when editing. | Enable the system to keep the identity of the asset class. | Text | Up to 30 characters | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.3 |
| REQ_IO_A7.88.2 | Name (Input) | Input box to edit the asset class name. | Enable the user to update the display name. | Text | Non-blank, up to 200 characters | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.3 |
| REQ_IO_A7.88.3 | Active (Checkbox) | Checkbox controlling whether the asset class is active. | Enable the user to deactivate the asset class while keeping it. | Boolean | true / false | REQ_IO_A7.86.2 | Developer | REQ_F4117.43.3 |
