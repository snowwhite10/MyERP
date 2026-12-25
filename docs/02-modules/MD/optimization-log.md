# MD 優化記錄

| 日期 | 問題 | 原因 | 改進 | 效果 |
|---|---|---|---|---|
| 2026-10-26 | WU-MD-029e 五路由的已提交列表查詢只存元件記憶體；首輪 E2E 3/10，付款條件的非法 `filter` 留在 URL，其餘幾頁有未模擬參照請求造成 404 守衛失敗；審查發現 JS 安全整數頁碼仍可能超出後端 `PagedRequest.Skip` 上限 | 付款頁同步時沒有清理非本頁篩選；測試 fixture 未涵蓋資金帳戶與工序頁原有的參照 API；原有 URL 規則只查 `Number.isSafeInteger` | 三個頁元件按各自排序及篩選白名單同步 URL；付款頁明確清除 `filter`；E2E 補齊參照 API fixture，保留 404 守衛，並對五頁增加分頁位移上限與 `page=2147483648` 邊界測試。按 Web Interface Guidelines 檢查搜尋標籤、鍵盤提交、URL 狀態、空／錯誤狀態及亮暗模式；五頁 50 張三語亮暗截圖逐張檢視，無新增 P1／P2。資料模型與 API 契約無變更 | 首輪 URL 專項 E2E 10/10、五頁 QA 20/20、前端 714/714；最終回歸及 DocGen 結果見 progress.md；SQL 停止，真實 API／schema 未驗 |
| 2026-10-26 | WU-MD-029a：客戶分類搜尋、分頁及排序只存元件記憶體，分享網址和返回導覽會遺失查詢；QA 暗色截圖偶爾在主題 CSS 載入前擷取；載入 400／500 後仍顯示「無結果」 | 路由尚未訂閱 query；舊 QA 截圖未等待載入動畫與主題；共用分類頁錯誤時仍渲染空表 | 僅在客戶分類路由啟用 `CategoryList` URL 同步，解析時驗證頁碼、筆數和排序；切公司重設頁碼，瀏覽器返回還原；載入錯誤時隱藏空表；QA 截圖等待暗色 class、列表載入與動畫結束。按 web guidelines 審查 URL 狀態、搜尋標籤、鍵盤、空狀態及深色畫面 | URL 專項 E2E 2/2；完整驗證及截圖結果見 progress.md；未改後端或資料結構 |
| 2026-10-25 | 隔離 DocGen 一致性報告 `UNKNOWN_REQ_F` 12 個（027b1 六個、027b2 六個） | `test-plan.md` 的 Related REQ_F 欄用「同上」，產生器依逐列追溯把它當成未定義的需求 ID；027b1 的文件缺陷在上一輪未被報告攔下 | 兩段所有案例均填明對應的兩個 REQ_F ID，保留原案例與狀態；重新產生隔離 SRS／SDS／xlsx 與一致性報告 | 隔離產出 0 Error／574 Warning；SQL schema 因服務停止仍僅可標 Warning |
| 2026-10-25 | WU-MD-027b2 最後回歸 29 個前端測試連鎖失敗：首個單位測試找不到刪除鈕，後續 `HttpTestingController.verify` 報殘留 DELETE，TestBed 不能重新設定 | 新增停用鈕文字斷言的測試沒有授予 `MD.UOM.DELETE`；權限指令正確隱藏按鈕，斷言在 flush DELETE 前中斷，連帶污染同檔後續測試 | 用 `uom-page.spec.ts` 單檔 5 測試建立穩定紅燈，僅在該斷言所在測試提供授權 stub；單檔重跑 5/5，原斷言與 API 請求完整執行，未改產品權限 | 確認根因是測試 fixture；全量前端回歸後續記錄於 progress.md |
| 2026-10-25 | MD-F04：`ItemPage`、`UomPage` 重複列表標題／搜尋／排序／分頁，翻頁時會套用尚未提交的搜尋文字；載入失敗被誤顯為空列表 | 兩頁未使用共用 `erp-list-page`／`table-query`，列表錯誤與操作錯誤共用提示 | 兩頁改用共用範本與 `nextTableState`／`sortOrderOf`，只以已提交關鍵字查詢；列表失敗隱藏表格，提供追蹤碼與重試；單位換算區獨立呈現。檢查 [Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md) 的輸入標籤、語意、焦點、空狀態及深色模式，搜尋框補 `name`／`aria-label`／`autocomplete`；刪除執行期間的停用鈕改顯示三語「處理中」。20 張 `tests/qa/MD/screenshots/8.11-*`、`8.45-*` 已逐張目視，未見未處理 P1／P2 問題。原頁未按 ui-conventions 第 5 節將篩選寫入 URL，列 WU-MD-029 後續處理 | 新增測試先紅後綠；物料／單位專項 Vitest 16/16、Playwright 14/14，三語及亮暗提示與資料一致；SQL 服務停止，真實 smoke 待驗 |
| 2026-10-25 | MD-F04：`PartnerList` 兩路由自行處理標題、搜尋、分頁；輸入中的文字會在非搜尋重查時意外套用；空列表與搜尋無結果相同，載入失敗與操作錯誤混用 | 未接上共用 `erp-list-page`／`table-query`，直接用 `searchControl.value` 當每次查詢條件 | 客戶及供應商頁共用範本與排序白名單，將已提交搜尋值獨立保存；載入失敗隱藏表格並提供重試和追蹤碼，操作錯誤保留獨立提示；三語增加搜尋無結果。逐張目視審查 `tests/qa/MD/screenshots/8.1-*`、`8.6-*` 亮暗及三語；依 web guidelines 檢查搜尋標籤、語意、空狀態、深色對比。發現失敗時仍顯示「無結果」的 P1 問題並修正 | 單元先紅後綠；測試與完整 E2E 結果見 progress.md。剩餘列表留 WU-MD-027b2；SQL 停止，未重驗真實 API |
| 2026-10-25 | MD-F04：`CategoryList` 三路由自行排標題／搜尋／錯誤與 `nzQueryParams`；截圖發現空列表及搜尋無結果同顯「沒有分類」，搜尋缺可讀標籤；載入失敗無重試 | 舊頁未採 `erp-list-page`／`table-query`，`nzNoResult` 固定一個 key；操作錯誤與載入錯誤共用狀態 | 分類頁搬入共用範本，保留舊標題 testId；只接受 `code`／`name` 排序並略過不變狀態；搜尋標籤及已套用關鍵字獨立保存；分開操作／載入錯誤，後者可重試並顯示 500 traceId；三語區分空列表與搜尋無結果，表單補必填標記。逐張檢視 `tests/qa/MD/screenshots/8.30-*`、`8.33-*`、`8.39-*` 亮暗及三語截圖；依 web guidelines 檢查標籤、語意、空狀態、焦點及主題，無未解 P1／P2 | `CategoryList` 三路由既有 E2E 6/6，新 QA 8/8；前端全量 700/700（最終回歸見 progress.md）；其餘 MD 頁留 027b |
| 2026-10-13 | 四份「載入全部分頁」helper 停止條件不一致；往來對象與單位頁下拉只取第一頁，單位頁每次翻頁重載 200 筆選項（MD-F02、F03） | 各頁面各自實作，部分直接用 `page: 1` | 抽出 `shared/list-page/fetch-all-pages.ts`（`OPTION_PAGE_SIZE` = 200，筆數達 totalCount 或遇空頁停止），6 個頁面／對話框改用；單位頁選項另立 `loadOptions()`，只在切換公司與單位異動後呼叫 | 移除約 40 行重複代碼；翻頁少一次 200 筆查詢；fetch-all-pages.spec 4 個案例 |
| 2026-10-13 | 404／409 後列表保留舊版本，重試一直 409；要判斷「過期」的頁面各自讀 `status` 或錯誤 key（MD-F06） | 409 同時用於版本衝突、使用中、已在審批中，不能只看狀態碼 | `shared/list-page/stale-row.ts`：404 或 409 且 `errorCode` 為 `COMMON.CONCURRENCY.CONFLICT` 才算過期；`isMissingRowError` 給子表對話框放棄編輯。刪除錯誤時先 `reload()` 再設錯誤，因 `reload()` 會清空錯誤 | 12 個列表頁、4 個子表對話框一致；IN_USE 不多打一次查詢 |
| 2026-10-13 | 稅額試算結果以 JS 數字顯示，100.5 美元顯示成 100.5（MD-F12） | 回應沒有幣別小數位，JSON 也不保留尾端 0 | 契約 `TaxCalculation` 加 `DecimalPlaces`（後端本來就取幣別主檔小數位捨入），前端 `Intl.NumberFormat` 依介面語言補零加千分位 | 無額外查詢；之後 SD／PUR 使用契約時也知道捨入位數 |
| 2026-10-12 | 物料匯入若逐列查單位、品牌與分類，1,000 列會放大資料庫往返並在提交時增加競態窗口 | 參照以代碼輸入，每列需要同公司啟用資料 | 預先蒐集各欄代碼、每種參照批次查一次；提交在 `md_item_import` 公司鎖中重新讀取與驗證 | ItemImportTests 覆蓋參照停用後拒絕、並行同碼只建立一次；不建立庫存 |
| 2026-10-12 | 客戶匯入預覽若在換檔後才回應，可能顯示舊檔結果；提交衝突後沿用舊預覽也不可靠；新狀態翻譯鍵違反 camelCase 規範 | 檔案請求非同步，提交時資料庫狀態可變；API 狀態名稱以大寫字母開頭 | 對話框以請求序號忽略遲到回應，換檔／切公司清空預覽；409／422 後要求重新預覽；狀態翻譯鍵轉小寫 | 定向 Vitest 4/4、完整前端 537/537；docgen 帶資料庫 0 Error／52 Warning |
| 2026-10-12 | 客戶匯入若按列呼叫主檔建立 API，預覽會寫入、整批提交會有中途成功，且每列重查分類 | 主檔 CRUD 以單筆保存為單位 | 匯入先批量讀本公司代碼與啟用分類，在記憶體逐列驗證；提交用公司級交易鎖重做驗證，一次保存客戶，再保存可選的預設聯絡人／地址 | 預覽無寫入；任一錯誤不提交；重複匯入全部略過；相關整合測試通過 |
| 2026-10-12 | docgen 報 `DUPLICATE_ID`：8.1 Client Management 子功能重複出現 | 匯入需求獨立章節又宣告一次既有子功能編號 | 刪除重複的 8.1 表，只在文字中引用原編號 | 無資料庫 docgen 0 Error／53 Warning；降級產物未提交 |
| 2026-10-12 | 工序頁若沿用扁平分類列表需改動 5 個既有頁面共用元件；標準工價後端允許 decimal(19,6)，JS 數字超過 15 位有效數字會失真；020a／021a 需求缺子功能表，收支類別 REQ 對照仍標「未開始」 | 工序類別多排序號與工序數、工序多三個參照欄位；JSON 數字經 JS double 往返 | 另建 `ProcessPage`（同收支設定頁模式）共用兩路由，不動 `CategoryList`；前端工價限 9 位整數＋6 位小數並以文字輸入、送出時才轉數字；補 8.5／8.12／8.7／8.15 子功能表與對照狀態 | 前端 526/526、E2E 105 通過 3 略過；docgen MISSING_SUBFUNCTION 警告減少 |
| 2026-10-12 | 收支設定頁在切換公司後可能顯示上一家公司的參照選項；Cash 轉換後可能殘留不適用的銀行輸入；新三語類型鍵未符合 camelCase 規則 | 參照查詢與表單類型變更分屬非同步路徑；第一版文案直接用後端列舉名稱當 key | 參照查詢用 latestRequest 取消舊回應，Cash 清空銀行欄位並於送出時再正規化；類型鍵改為 `typeCash` 等 camelCase，銀行帳號按後端 50 字元及字元規則驗證 | 前端 517/517、收支設定 E2E 4/4；跨公司參照不會回填舊資料，Client 與 API 驗證一致 |
| 2026-10-12 | 收支設定 E2E 取消按鈕與錯誤提示斷言逾時 | 取消按鈕不是 `.ant-btn-default`；`nz-alert` 沒有 `role=alert` | 改用其他規格相同的 `:not(.ant-btn-primary)` 選擇器，錯誤提示以文字斷言 | 收支設定 E2E 4/4；完整 E2E 101 通過、3 略過 |
| 2026-10-11 | 模組骨架若預先建立空資料 API 會形成無意義的公開端點 | WU-MD-001 尚未有主檔實體 | 只註冊權限與前端入口；CRUD 隨資料模型加入 | API 與權限可逐功能對應，減少空端點 |
| 2026-10-12 | 前端完整測試在多 worker 下因 VM 記憶體耗盡而無法完成 | Vitest 預設並行數過高，與 SQL Server 和其他常駐程序爭用記憶體 | 將 `maxWorkers` 設為 2，維持原測試案例 | 前端 432/432 通過；E2E 67 通過、3 略過 |
| 2026-10-12 | 客戶分類頁首次 E2E 有瀏覽器 404 與圖示錯誤 | 側欄用了尚未註冊的 `database` 圖示 | 將 `DatabaseOutline` 加入集中圖示清單 | 客戶分類 E2E 2/2，完整 E2E 69 通過、3 略過，無 console error |
| 2026-10-12 | 客戶分類資料表的追溯被 docgen 視為未知需求 | Markdown 以 `REQ_F4118.7.1–4` 縮寫多個 ID | 改為逐一列出四個 ID，並採用 docgen 可解析的介面及測試欄名 | docgen 一致性檢查 0 Error；保留 45 個未完成模組相關 Warning |
| 2026-10-12 | 客戶頁只有服務層測試，表單驗證、分類權限、重複送出與錯誤顯示未受保護 | 上一輪中斷前只完成 API 服務 spec | 新增 `customer-list.spec.ts`（3 個案例）：無效代碼／空白名稱不送出、無 `MD.CUSTOMER_CATEGORY.VIEW` 不查分類、連按儲存只送一次、409 保留對話框並顯示錯誤、搜尋回第 1 頁 | 前端 437/437；客戶頁邏輯修改有回歸保護 |
| 2026-10-12 | 分類參照完整性只靠服務檢查時，競態或直接寫入可指向別公司分類 | 單欄 FK 無法表達「同公司」 | 分類加備用鍵 `(company_id, id)`，客戶以 `(company_id, category_id)` 複合 FK 參照 | 整合測試證實跨公司寫入在資料庫層即被拒絕 |
| 2026-10-12 | 供應商分類若照抄客戶分類，服務、EF 設定與前端頁面會重複約 400 行，之後每改一條分類規則要改兩處 | 兩種分類欄位、規則、API 形狀完全相同，只差資料表、錯誤碼前綴與刪除前引用檢查 | 後端抽出 `MasterCategory` 基底、`MasterCategoryModel.Configure<T>` 與 `MasterCategoryService<T>`（引用檢查用可覆寫的 `EnsureNotInUseAsync`）；前端抽出 `MasterCategoryService` 與共用 `CategoryList`，路由以 `CATEGORY_PAGE` 提供 API／權限／i18n 前綴。客戶分類 schema 無變更（migration 只新增 `md_supplier_category`） | 客戶分類 5 個整合測試與 E2E 不改即通過；新增供應商分類只需約 20 行設定 |
| 2026-10-12 | 新增的供應商分類頁元件測試顯示原始 i18n key | `testing/i18n-fixtures.ts` 沒有登記 `md` 語言檔，md 三語 key 一致性也因此未受 `i18n-keys.spec` 檢查 | 三種語言都登記 `md.json` | md 文字可在元件測試中驗證；三語 key 一致性檢查涵蓋 md |
| 2026-10-12 | 供應商主檔若照抄客戶，服務、EF 設定與前端頁面會有三份近乎相同的代碼 | 客戶與供應商只差資料表、錯誤碼前綴、分類型別與文字 | 後端抽出 `BusinessPartner<TCategory>`、`BusinessPartnerService<TPartner,TCategory>`、`BusinessPartnerModel`；前端抽出 `BusinessPartnerService` 與 `PartnerList`（`PARTNER_PAGE` 提供 API、權限、i18n 與 testid 前綴），`customerErrorKey` 改為各服務的 `errorKey` | 客戶 migration 無差異（`MasterData_Supplier` 只新增 `md_supplier`），客戶原有後端 5 個、前端 4 個、E2E 2 個案例不改斷言全部通過 |
| 2026-10-12 | 供應商分類刪除改查 `md_supplier` 後，舊的分類整合測試只註冊分類模型 | 分類引用檢查需要供應商實體在 EF 模型中 | `SupplierCategoryTests` 的 DbContext 加入 `SupplierDbModel`（與客戶分類測試做法一致） | 供應商分類 4 個整合測試維持通過 |
| 2026-10-12 | 供應商 E2E 首次執行因重複代碼 409 的瀏覽器 console 訊息失敗 | 自動 fixture 把任何 console error 視為失敗，預期中的 409 也被計入 | 該測試以 `pageErrors.allow(/status of 409/)` 明確允許（與審批頁 E2E 一致） | 完整 E2E 75 通過、3 略過 |
| 2026-10-12 | 計量單位若另寫一套 CRUD，代碼、名稱、軟刪除、版本規則會與分類重複 | 單位只比分類多一個小數位數欄位 | `UnitOfMeasure` 繼承 `MasterCategory`；`MasterCategoryService` 新增受保護的 `CreateCoreAsync`／`UpdateCoreAsync`（可設定子類欄位），`UomService` 只加小數位數驗證及 IN_USE 檢查 | 客戶／供應商分類整合測試不改即通過，分類 migration 無差異 |
| 2026-10-12 | 換算係數原定 decimal(18,6)，前端 JS number 只保證 15 位有效數字，最大值往返會失真 | JSON 數字在瀏覽器內是雙精度浮點 | 係數改為 decimal(15,6)（9 位整數 + 6 位小數），試算數量以原文字放入查詢字串，數量運算全在後端（ADR-034） | 前端測試驗證 `999999999.999999` 序列化不變 |
| 2026-10-12 | 只靠服務檢查路徑時，並行新增 A→B 與 B→A 可能都成功，形成矛盾換算 | 兩個交易各自讀到沒有路徑 | 新增換算在交易內取公司級 `sp_getapplock` 再檢查路徑 | 兩個 DbContext 並行新增的整合測試只有一個成功 |
| 2026-10-12 | 物料分類 GET 一次回傳全部節點，若頁面照抄分頁列表，子分類可能與上層分在不同頁 | 樹需要完整節點才能排序與縮排 | 前端 `flattenCategoryTree` 一次組樹，搜尋改為前端過濾並保留命中節點的上層；不另加後端分頁 API | Vitest 組樹／過濾案例與 Playwright 搜尋案例通過 |
| 2026-10-12 | 上層下拉若列出全部分類，用戶常選到會被後端拒絕的節點（自己、子孫、停用、超過 5 層） | 錯誤要送出後才看到 | `parentOptions` 以子樹 Id 與子樹高度先排除，後端檢查不變，仍以錯誤碼兜底 | `MD-ICAT-004` 上層選項案例通過 |
| 2026-10-12 | 付款到期日試算在更換日期或關閉對話框後可能顯示舊回應 | 多次請求的完成順序不固定 | 試算改用 `latestRequest`，日期變更及關閉時取消舊請求並清除結果 | 頁面只顯示目前輸入日期的到期日；Playwright 試算流程通過 |
| 2026-10-12 | 物料若只檢查參照 Id，跨公司或停用單位／品牌／分類可能被寫入 | FK 僅保護公司一致，不表達啟用狀態 | 服務先驗證目前公司及新選參照啟用，資料庫另以三條 `(company_id, id)` 複合外鍵保護 | `MD-ITEM-001`／`002` 驗證公司隔離、停用參照與刪除引用；單位／品牌／分類有引用時回 409 |
| 2026-10-12 | 物料表單若只抓參照 API 第一頁，超過 200 筆的單位或品牌無法選取，既有物料的名稱也會空白 | 主檔列表 API 有每頁最多 200 筆限制 | 以 `allPages` 依總筆數載齊參照，並在公司切換時取消舊請求；補跨頁測試 | 參照選單覆蓋全部公司資料，仍只在有對應 VIEW 權限時請求 |
| 2026-10-12 | 重構換算時把 `FindRatio` 移出 try，分子分母累乘溢位會變成 500 而非 400 `quantity` | 原本累乘與相除都在同一個 try 內 | `Apply` 改收比率委派，在 try 內計算比率與相除，公司級與物料換算共用 | 公司級換算行為不變，`UomTests` 5/5 通過 |
| 2026-10-12 | 物料換算若可在基本單位改變後保留，係數會指向錯的單位；並行時檢查與修改可能交錯 | 係數的意義依附在基本單位上 | 有專屬換算時改基本單位回 409 `MD.ITEM.BASE_UOM_LOCKED`，新增換算與改基本單位共用公司級 applock；基本單位不變的修改不取鎖 | `MD-ITEM-CONV-002` 驗證鎖定與刪除後可改 |
| 2026-10-12 | 物料需求 ID 誤用 `REQ_F4118.11.x`（該編號屬 Income & Expense Category），日後建立收支分類時會撞號 | WU-MD-012a 未對照 4.1.1.8.3 Product Management | 改為 `REQ_F4118.3.1–3`，物料換算追加 `REQ_F4118.3.5`，同步 requirements／data-structure／api／ui-spec／test-plan／reference-notes | docgen 追溯檢查 0 Error |
| 2026-10-12 | 代碼／名稱驗證在 `MasterCategoryService`、`BusinessPartnerService`、`ItemService` 各有一份相同實作，倉庫與儲位會再多兩份 | 每個主檔服務各自複製驗證 | 抽出 `MasterDataInput`（`Code`／`Name`／`OptionalText`），MD 五個服務共用；分類基底加 `FilterByKeyword` 讓倉庫可多搜地址 | 規則只有一處；錯誤欄位與訊息不變，後端全量通過 |
| 2026-10-12 | 新增儲位與刪除倉庫若各自檢查，並行時儲位可能掛到剛刪除的倉庫 | 「倉庫存在且啟用」與「倉庫沒有儲位」是兩個交易內的讀取 | 兩者都在公司級 applock `md_warehouse` 內檢查（ADR-036），複合外鍵再保證同公司 | `MD-WH-003` 驗證刪除規則 |
| 2026-10-12 | 設定新本位幣時要先取消舊本位幣（篩選唯一索引），若之後名稱或代碼重複才失敗，交易雖回滾但 DbContext 仍記著舊本位幣已取消 | 取消舊本位幣需先 `SaveChanges`，之後的檢查失敗只回滾資料庫 | 幣別新增在取消前先驗證名稱、符號、小數位與重複代碼；修改先檢查版本、`BASE_REQUIRED`、`BASE_INACTIVE` 再取消 | `MD-CUR-002` 驗證本位幣切換與鎖定 |
| 2026-10-12 | 匯率重疊若在記憶體逐筆比較，每日匯率一年就有數百筆 | 只需要知道有沒有重疊 | 以單一 `AnyAsync`（其他.生效日 ≤ 本.到期日 且 其他.到期日 ≥ 本.生效日）在資料庫判斷；篩選唯一索引不能支援外鍵檢查，另建 `ix_md_exchange_rate_company_id_currency_id` | 四種重疊情況與期間空檔查詢皆由 `MD-CUR-003` 覆蓋 |
| 2026-10-12 | 含稅金額若獨立捨入稅額，淨額加稅額可能與原含稅金額差一個最小貨幣單位 | 三個金額各自捨入會累積尾差 | `Tax.Calculate` 先捨入含稅金額與反推未稅金額，再以差額得稅額；未稅路徑先捨入淨額，再計稅額 | `TaxTests` 驗證含稅／未稅、負數、精度覆寫與 `Net + Tax = Gross` |
| 2026-10-12 | 稅別列表逐筆查詢當日稅率會讓資料庫往返次數隨頁面筆數增加 | 列表最多 200 筆，逐筆查詢形成 N+1 | 先取得分頁稅別，再用同一查詢載入該頁所有稅別的有效稅率；業務日取自 `IClock`，可用 `on` 指定 | SQL Server 整合測試確認期間不重疊，使每稅別至多一筆有效稅率 |
| 2026-10-12 | 稅率對話框修改期間後，列表的「今日稅率」仍顯示舊值 | 今日稅率由列表 API 一次帶出，對話框只重新載入自己的期間 | 對話框在新增／修改／刪除成功後發出 `changed`，列表重新查詢 | 不需重新整理頁面即可看到正確的今日稅率 |
| 2026-10-12 | 試算 API 的 `direction` 原以數字序列化，前端需記住 0／1 的意義 | `TaxDirection` 未指定 JSON 轉換器 | 加上 `JsonStringEnumConverter<TaxDirection>`，與其他列舉一致以名稱傳遞（仍接受數字） | 請求與回應可讀，前端型別為 `Output`／`Input` |
| 2026-10-12 | `IChartOfAccounts.FindAsync` 先取科目，再分別查上層代碼與是否有子科目，共三次資料庫往返 | 初版逐步查詢；FI 過帳時每行傳票都會呼叫 | 改為單一投影查詢，上層代碼與子科目存在以子查詢取得（公司與軟刪除篩選同樣套用） | 每次查詢一次往返；`AccountTests` 驗證上層代碼、可過帳與停用結果不變 |
| 2026-10-12 | 修改科目後 API 原計畫重新載入整棵科目樹以取得 `isPostable` | 回應需要是否可過帳，但只有一筆變動 | 服務加 `IsPostableAsync`，只查該科目是否有子科目 | 修改回應不再隨科目數量增加成本 |
| 2026-10-12 | 會計科目頁需要與物料分類相同的組樹與搜尋邏輯 | `flattenCategoryTree`／`filterCategoryRows` 綁定 `ItemCategory` 型別，複製一份會重複約 40 行且兩邊行為可能分歧 | 抽出 `TreeNode`／`TreeRow<T>`，兩個函式改為泛型並保留額外欄位；`ItemCategoryRow` 改為 `TreeRow<ItemCategory>` 別名 | 物料分類既有 Vitest 不變仍通過，科目頁直接重用並保留類別、方向、可過帳欄位 |
| 2026-10-12 | 編輯科目時重設表單會觸發類別 `valueChanges`，可能把已存的貸方（備抵科目）覆蓋成類別預設方向 | 預設方向的訂閱不分新增或編輯 | 只有類別欄位可編輯（新增一級科目）時才帶出預設方向；子科目與編輯時類別欄位先停用且不發事件 | Vitest 驗證編輯時保留原方向、子科目預設方向來自上層類別 |
| 2026-10-12 | 刪除結算方式／付款條件時，使用檢查先另查一次代碼 | 初版在 `EnsureNotInUseAsync` 以 id 查詢代碼，但刪除流程已載入並追蹤該筆資料；而且目前沒有任何模組註冊 Usage 實作 | 沒有 Usage 實作時直接略過；有實作時以 `DbSet.FindAsync` 從追蹤器取代碼 | 刪除少一次資料庫往返；PaymentSetupTests 的 IN_USE 與刪除案例結果不變 |
| 2026-10-12 | 付款條件規則切換類型時，前端需先清空不適用欄位，否則可能被拒絕 | 規則欄位依 `dueType` 而不同 | `PaymentTermService.Normalize` 忽略不適用的欄位並存 null，資料庫再以 `ck_md_payment_term_rule` 保證 | API 對表單友善，資料仍只有一種合法形狀；MD-PAY-002 驗證 |
| 2026-10-12 | 資金帳戶與收支類別列表需要類型篩選，但既有分類基底只支援關鍵字 | 若各自重寫分頁會複製排序及公司隔離邏輯 | 分類基底加入受保護的 `ListCoreAsync`，可在分頁前套用子類查詢條件 | 沿用同一排序與隔離邏輯；FundSetupTests 覆蓋兩種篩選 |
| 2026-10-12 | 幣別刪除檢查新增資金帳戶引用後，精簡 EF 模型的既有幣別測試無該實體 | 測試只註冊幣別模型 | 先確認 DbContext 模型含資金帳戶才查引用；正式模組一定註冊 | 正式模型仍阻止刪除已引用幣別；既有精簡模型測試可運作 |
| 2026-10-12 | 工序類別與工序列表需要按排序號排序，但分類基底只允許代碼／名稱 | 若各自重寫分頁會複製公司隔離與分頁邏輯 | 分類基底加入可覆寫的 `SortFields`、`DefaultSortField`、`OrderBy`；工序兩服務共用同一排序實作 | 既有分類排序不變；ProcessTests 驗證預設、倒序與非法排序欄位 |
| 2026-10-12 | 查詢契約初版在 join 類別與單位時用了 `IgnoreQueryFilters` | 該方法作用於整個查詢，會連工序本身的公司篩選一起移除 | 改為一般 join；類別與單位被工序引用時不可刪除，不需要讀已刪除資料 | ProcessTests 的別公司查找為 null、清單為空 |
| 2026-10-12 | 子表在同一欄位組合 `(company_id, customer_id)` 需要外鍵索引與篩選唯一索引兩個索引 | EF 對同一屬性組合的 `HasIndex` 會回傳同一索引；改用具名索引後，命名慣例外掛仍把資料庫名稱改成 `..._customer_id1` | 用具名索引並明確 `HasDatabaseName`，在共用 `PartnerChildModel` 設定 | migration 產生 `ix_*` 與 `ux_*_default`；CustomerContactTests 檢查索引名稱與篩選定義 |
| 2026-10-12 | 設為預設時，取消原預設與設定新預設若在同一次 SaveChanges，SQL Server 逐句檢查篩選唯一索引，更新次序不定時會違反 | EF 批次內的 UPDATE 順序不保證 | 先單獨保存取消預設，再保存目標資料，兩步在 applock 交易內 | 預設切換測試穩定通過；交易失敗時一併回滾 |
| 2026-10-12 | 聯絡人／地址保存或刪除回 404（已被刪除）或 409（已被他人修改）時，列表仍顯示過期資料，使用者只能關閉對話框重開 | 子表只在成功後重新讀取 | `ChildSection` 遇 404 先取消編輯再重讀，遇 409 保留草稿並重讀（下次編輯取得新版本）；其他錯誤保留表單 | Vitest 驗證 409／404 後重讀、500 保留草稿；E2E 驗證已刪除聯絡人提示後從列表消失 |
| 2026-10-12 | 聯絡人與地址兩段的列表、表單、保存、刪除邏輯幾乎相同 | 兩種子資料共用同一後端模式（`PartnerChildService`） | 對話框內抽出泛型 `ChildSection<T, D>`，兩段只提供 API 函式與空白表單值；服務以 `clean()` 統一去空白與空白轉 null | 對話框邏輯只寫一次；WU-MD-008 供應商聯絡人可沿用 |
| 2026-10-12 | 供應商聯絡人若照客戶做法另寫對話框與服務，會複製約 300 行幾乎相同的程式 | 客戶對話框把 API 與 `MD.CUSTOMER.EDIT` 寫死 | 對話框改為 `PartnerContactDialog`，以 `kind` 選 API、權限、標題，地址段只在客戶顯示；服務抽出 `PartnerContactApi` 基底；後端只加 `SupplierContactService` 子類 | 供應商聯絡人前後端新增程式約 150 行；原客戶 Vitest／E2E 不改行為仍全過 |
| 2026-10-12 | 供應商匯入若複製 `CustomerImportService`、控制器與對話框，約 400 行重複，日後修正驗證規則要改兩處 | 客戶匯入把客戶型別、鎖名、錯誤碼、地址欄與 API 路徑寫死 | 後端抽出 `PartnerImportService<TPartner,TCategory>`（子類只提供建立主檔／聯絡人／地址與欄位清單），範本與上傳讀取移到 `ImportFiles`；前端改為 `PartnerImportService`／`PartnerImportDialog`，以 `kind` 決定路徑、錯誤碼、標題與 data-testid；`PartnerKind` 移到 `business-partner.service.ts`，`PartnerPage.imports` 由布林改為 kind | 供應商只新增子類、控制器與文字；客戶匯入 4 個整合案例、4 個 Vitest、2 個 E2E 不改斷言仍通過 |
| 2026-10-12 | 物料圖片的上傳、修改、刪除若以追蹤查詢載入同物料全部圖片判斷張數與主圖，每次會從資料庫讀出最多 10 × 2 MB 的內容 | 實體查詢會載入 `varbinary(max)` 欄位 | 鎖內只投影 `id, sort_order, is_primary, version`（`Slot`），只對要修改的 1–2 列以追蹤查詢載入（經稽核與版本遞增，不用 `ExecuteUpdate` 以免繞過稽核） | 每次維護最多讀 2 張圖片內容；MD-IMG-001～004 通過 |
| 2026-10-12 | 物料圖片若在 MD 另寫一份 PNG／JPEG 檔頭解析與限量讀取，會與 SYS 公司圖片重複約 80 行；MD 也不可引用 SYS 實作 | `ImageInspector` 放在 SYS Application 層 | 移到 `MyERP.Shared.Infrastructure.Imaging`，加入 `ReadLimitedAsync`、`SafeFileName`，SYS 改為呼叫共用版本 | SYS `CompanyImageTests` 13 個案例不改斷言仍通過 |
| 2026-10-12 | 物料屬性整批取代若先刪除全部舊值再新增，每次保存都會為未變更的屬性產生 DELETE＋INSERT 稽核、版本歸零 | 「整批取代」容易直接實作成刪除重建 | 鎖內以追蹤查詢載入物料現有值（最多 50 列），只刪除未列出的、更新值改變的、新增新的屬性；未變更的列不寫入 | 稽核只記錄實際變更、未變更列版本不變（MD-ATTR-002 驗證） |
| 2026-10-12 | 屬性值列表在投影成 `ItemAttributeValueView` 後才排序，EF 無法轉譯（整合測試 InvalidOperationException） | 排序鍵是 record 建構子參數，EF 只能轉譯成員存取 | 先以匿名型別投影並排序，最後才建構 record | 單一 SQL 查詢完成連結與排序；MD-ATTR-001～004 通過 |
| 2026-10-12 | 切換物料後，舊圖片上傳或屬性儲存的回應可能改變新對話框狀態 | HTTP 請求完成順序不保證；原回呼在確認請求世代前已更新 busy，屬性儲存未檢查世代 | 圖片回呼先檢查世代再更新狀態；屬性儲存也記錄並檢查對話框世代 | 兩個切換物料回歸案例通過；前端 558/558、E2E 117 通過／3 略過 |
| 2026-10-13 | 物料匯入若另建頁面服務與對話框，會複製客戶／供應商的檔案預覽、錯誤處理與重預覽邏輯 | 三種主檔使用同一匯入 API 形狀與列狀態 | 擴充共用匯入對話框的 `ImportKind` 為 `item`；物料頁只加權限入口與匯入後刷新清單 | 現有客戶／供應商對話框案例與新增物料案例共用驗證；三語只新增物料專屬提示 |
| 2026-10-13 | 供應商審批與刪除若照抄 WU-MD-023 的客戶實作，送審服務、結果回呼、刪除、核准查找與前端送審／刪除邏輯會各重複一份 | 客戶與供應商只差資料表、SYS 單據類型（同時是錯誤碼前綴）與使用方契約 | 後端 `ReviewStatus` 移到 `BusinessPartner<TCategory>`（enum 改名 `PartnerReviewStatus`，JSON 值不變），CHECK／預設值移入 `BusinessPartnerModel`；抽出 `PartnerApprovalService`、`PartnerApprovalResultHandler`，`DeleteAsync`／`RequireApprovedEntityAsync` 移入 `BusinessPartnerService`；前端 `submit`／`delete` 與審批錯誤碼移入 `BusinessPartnerService`，`PartnerList` 移除客戶專屬分支 | `MasterData_SupplierReview` 只改 `md_supplier`，客戶 migration 無差異；客戶 CustomerReviewTests 2 個、Vitest 與 Playwright 案例斷言不變全部通過（Vitest 只改呼叫的方法名稱） |
| 2026-10-13 | 客戶／供應商頁新增付款選項請求後，既有 Playwright 案例因未模擬的 `/payment-terms`、`/settlement-methods` 收到 404 console error 而失敗 | 靜態站台沒有 API；全權限使用者會載入所有選項 | E2E 共用 fixture 對兩個列表 GET 預設回空清單（測試後註冊的 route 優先，非 GET 交回 fallback），不必在每個往來對象案例重複模擬 | 既有 6 個往來對象案例恢復通過，新增案例仍可自訂選項 |
| 2026-10-13 | `payment-setup.spec` 在點擊儲存後立即同步斷言 POST 內容，主機負載高時偶發失敗（`created` 仍為 null） | 斷言未等待請求送達 | 改為 `expect.poll` 等待 POST 內容 | 斷言條件不變，消除時序造成的偶發失敗 |
| 2026-10-13 | 預設付款條件／結算方式的驗證若各寫在客戶與供應商服務，會重複兩份 | 兩者共用 `BusinessPartner` 基底與 `BusinessPartnerModel` | 欄位、複合外鍵、驗證（`ValidateDefaultsAsync`）與代碼帶出（`DefaultCodesAsync`）都放在共用基底；保留原 Create／Update 多載（Update 多載保留原值）避免既有呼叫端與匯入被迫改寫 | 一份實作覆蓋兩種往來對象，既有 255 處呼叫不需修改 |
| 2026-10-13 | `ITaxRateLookup.CalculateAsync` 每次試算以 `GetPrecisionAsync` 載入目前公司全部幣別，且未定義幣別默默用預設 2 位小數（MD-B04） | 只需要一個幣別的小數位 | 改用 `ICurrencyLookup.FindCurrencyAsync` 讀一筆幣別建立精度；不存在回 404 `MD.CURRENCY.NOT_FOUND` | 每次試算少讀 N-1 筆幣別；金額精度與幣別主檔一致（MD-TAX-002） |
| 2026-10-13 | 稅率修改若一律詢問使用方整個原期間，只延長到期日也會被已有單據擋下 | 延長只增加原本沒有稅率的日期，不會改變既有單據適用的稅率 | `TaxRateService.UncoveredPeriods`：百分比不變時只詢問原期間中不再涵蓋的頭尾，沒有則不詢問 | 延長期間不詢問；設定或縮短到期日只在被移除的尾段已有單據時才擋（MD-USAGE-004） |
| 2026-10-13 | `ICustomerLookup`／`ISupplierLookup.RequireApprovedAsync` 追蹤式載入往來對象，再各查一次付款條件與結算方式代碼（MD-B07） | 共用 `FindAsync` 是為維護流程設計的追蹤查詢 | 改為 `RequireApprovedPartnerAsync`：AsNoTracking 投影，以子查詢一次帶出兩個預設代碼；刪除不再使用的 `DefaultCodesAsync` | 每次契約呼叫 3 次往返減為 1 次；使用方 scoped DbContext 不累積追蹤實體（MD-PAY-DEF-001） |
| 2026-10-13 | 物料圖片修改排序／主圖、取消舊主圖、刪除時整筆載入最大 2 MB 的內容（MD-B08） | EF 追蹤實體必須整筆讀取；`ExecuteUpdate` 會繞過稽核與版本 | 鎖內已有不含內容的 Slot 投影，擴充為全部中繼資料；`Track` 以此附加實體（已追蹤則沿用），仍經 SaveChanges | 主圖切換最多少讀 2 張圖片（約 4 MB）；稽核、版本、樂觀鎖不變（MD-IMG-005） |
| 2026-10-13 | 匯入上傳端點靠 Kestrel 預設 30 MB 上限，服務才檢查 2 MB（MD-B09） | 與圖片上傳不同，未設定端點級上限 | `ImportFiles.MaxRequestBytes`（2 MB + 64 KB 表單欄位），六個 POST 加 `RequestSizeLimit`／`RequestFormLimits` | 超大請求在讀取本體前即被拒絕（MD-IMP-004） |
| 2026-10-13 | 資金帳戶、收支類別、工序查找傳入 null 代碼成為 500（MD-B10） | `code.Trim()` 未考慮 null；工序另有 `ThrowIfNull` | 改 `code?.Trim()`，與付款條件、稅別等查找一致 | null 回 null／404（MD-FUND-001／002、MD-PROC-003） |
| 2026-10-13 | `MasterCategoryService` 公開的簡化 Create／Update 讓科目、幣別、稅別、資金帳戶、物料分類等可繞過各自驗證與鎖（MD-B11） | 簡化多載放在所有分類型主檔共用的基底 | 新增 `SimpleCategoryService<T>` 只給客戶／供應商分類、品牌、結算方式；其他主檔只剩各自的多載。編譯後發現一個測試以簡化多載建立物料分類，改呼叫帶上層參數的多載 | 不變條件只能經各服務入口；編譯期即可擋下誤用 |
| 2026-10-13 | 約 12 處 `RequireCompany`、14 處 2601／2627 判斷、4 個代碼／名稱排序 switch 重複（MD-B12） | 各服務逐一複製 | `MasterDataQueries.RequireCompany`／`IsUniqueViolation`／`OrderByCodeOrName`（同 SYS `SystemQueries`），移除 11 個不再需要的 `Microsoft.Data.SqlClient` using；`PaymentTermLookup.RequireCompany` 併入 | 行為不變，相關測試全部通過 |
| 2026-10-13 | 真實 API 測試只呼叫 JSON API，仍等待 Angular production 建置；客戶／供應商案例平行登入觸發登入限流 | 原腳本只支援前端站台，Playwright 預設平行執行 | `Invoke-RealApiE2E.ps1` 加 `-ApiOnly`，規格共用三個登入工作階段且依序執行；從授權端點取得公司 ID 並送 `X-Company-Id` | 純 API 規格不需前端建置，兩個真實 API 案例通過；保持正常限流與公司權限檢查 |
| 2026-10-13 | 物料刪除（WU-MD-028）審查：新增圖片與取代屬性值只在取鎖前確認物料存在，若物料在檢查後、取鎖前被刪除，會留下孤兒圖片或屬性值 | 原本沒有物料刪除，取鎖前檢查即足夠 | 兩個寫入端在鎖內再確認物料存在；物料刪除持有同名排他鎖（ADR-050）。刪除的多表排他鎖改為 `CompanyLock.RunAsync` 多表多載（依名稱排序），不手寫巢狀委派；圖片以中繼資料附加後刪除，不讀內容 | MD-ITEM-DEL-001／004 通過；子資料寫入與刪除互斥 |
| 2026-10-24 | WU-MD-028d 契約審查：既有數值換算在因子修正後不能證明當時路徑，且按目標 UOM 精度捨入 | `IUomConverter` 的回傳型別只有 decimal | 設計獨立收據 reader、逐段版本、精確有理數和六位基準結果；保持舊數值 API；以永久操作鍵和 90 天重放規範競態及逾時 | 文件情境 MD-CONV-EV-001–022；SQL 紅燈與產品效果待 WU-MD-028a 驗證 |
| 2026-10-26 | WU-MD-027b3 審查：倉庫／幣別／稅別列表各自複製標題、搜尋、排序及錯誤顯示；重查會取尚未提交的輸入，500 會呈現空表 | 三頁未沿用既有 `erp-list-page` 與 `table-query`，載入錯誤和操作錯誤共用狀態 | 搬入共用列表，搜尋提交值獨立保存，排序白名單限制 code／name；載入 500 顯示 traceId／重試並隱藏表，操作錯誤仍在頁內；刪除期間顯示「處理中」 | 倉庫單元測試先紅後綠，前端全量 707/707、模擬 E2E 372 通過／5 略過（專項 12/12）、DocGen 15/15、Debug 建置 0 警告／錯誤、隔離一致性 0 Error／574 Warning；8.17／8.79／8.83 共 30 張截圖逐張審查，無 P1／P2；SQL 待驗 |

WU-MD-027b3 前端提交前依 `web-design-guidelines` 檢查三頁：搜尋有可讀標籤、鍵盤 Enter 可提交，刪除有確認與進行中說明；未見本次改動引入的可及性或版面問題。`ui-conventions.md` 的列表範本與三語要求均符合。截圖僅驗證本次變更的列表狀態；表單驗證、409、422、權限由既有專項測試覆蓋，SQL 因服務停止未重跑。

| 2026-10-26 | WU-MD-027b4：付款條件、收支設定、工序三個頁面元件重複列表標題、查詢與排序；翻頁誤讀未提交的搜尋文字，載入 500 顯示空表 | 各頁直接讀 `searchControl.value`，自行拼接 `nzQueryParams` 排序；列表錯誤和操作錯誤共用畫面區塊 | 六路由搬入 `erp-list-page`，以 `nextTableState` 白名單限制排序，記住已提交搜尋及類型／類別篩選；失敗時顯示 traceId 與重試並隱藏表格，空資料與無搜尋結果分流；切公司清空工序類別篩選 | 工序 Vitest 先紅後綠、六路由專項 E2E 24/24；全量回歸及 SQL 證據見本輪進度 |

WU-MD-027b4 依 `web-design-guidelines` 及 `ui-conventions.md` 檢查三頁：搜尋及類型／類別欄位有可讀標籤和鍵盤操作，寫入按鈕保留權限限制，刪除仍需確認。六路由各 10 張亮暗、三語與錯誤截圖已逐張比對清單 A–E，沒有本次改動引入的 P1／P2。篩選及分頁尚未寫入 URL，沿用既有 WU-MD-029 工作單元處理；表單及保存拒絕由原專項測試覆蓋。

WU-MD-027b4 文件一致性除錯：首次隔離 DocGen 回報 6 個 `UNKNOWN_REQ_F`，皆指向本輪 test-plan 第 02–07 列的 `Related REQ_F` 文字「同上」。逐列查驗六個正式需求 ID 均已存在，故原因是文件追溯欄使用省略寫法，解析器將它視為 ID。已把六列改為完整 ID；用 `rg '^\| MD-LIST-027b4-0[2-7] \| 同上 \|'` 作快速紅綠檢查，正式 DocGen 重跑 0 Error／574 Warning（SQL schema 未連線）。

| 2026-10-26 | WU-MD-027b5：物料分類／會計科目仍自行組標題、搜尋與錯誤；載入失敗被呈現為空樹 | 兩頁為非分頁樹，不能直接套用 `table-query` 的伺服器分頁；但共用列表外框適用 | 兩頁改用 `erp-list-page`、搜尋加可讀標籤、已提交關鍵字與空狀態分流；載入 500 顯示 traceId 和重試、隱藏空表，保存 500 保留表單並顯示 traceId；刪除處理中顯示明確文字，操作錯誤保留原位置。完整樹及前端保留上層的篩選不變 | 先紅後綠 Vitest；保存 500 的元件狀態與實際彈窗另以 Vitest／E2E 驗證。8.36／8.87 的三語、亮暗與狀態截圖逐張審查，無未修正 P1／P2。最終測試結果見 progress.md |

WU-MD-027b5 依 `web-design-guidelines` 和 `ui-conventions.md` 審查兩頁：新搜尋框有顯示標籤、`name` 和鍵盤 Enter；刪除仍需確認、按鈕仍按權限顯示；錯誤和空列表不再混淆。兩頁仍一次取得完整樹，因 `table-query` 只處理伺服器分頁與排序，接入會拆散父子節點，故不適用。原有 URL 篩選狀態仍未同步，已在 WU-MD-029 排程；既有表單欄位的改造不屬本次列表外框切片。

WU-MD-027b5 保存 500 的 Vitest 首輪失敗屬測試定位錯誤：`nz-modal` 內容掛在全局 overlay，從 `fixture.nativeElement` 查詢會回 `undefined`，與頁面是否顯示 traceId 無關。最小重現是兩個保存 500 單元案例；改在單元層檢查 `saveTraceId` 狀態，另由模擬 E2E 斷言彈窗實際文字及保留輸入，兩層均通過。沒有留下除錯輸出。

| 2026-10-26 | WU-MD-029b：供應商分類及物料品牌分享 URL 無法還原查詢 | 共用 `CategoryList` 已支援 URL，但兩個路由設定尚未啟用 | 先寫兩路由共四個失敗 E2E，再在路由設定開啟 `urlQuery`；回歸涵蓋搜尋草稿、返回、切公司及非法值 | E2E 先 4/4 失敗，再 4/4 通過；其餘驗證見 progress.md |
| 2026-10-26 | WU-MD-029c1：客戶／供應商分享連結和返回導覽丟失搜尋及分頁 | `PartnerList` 僅保存元件內狀態，初始和後續 URL query 未同步 | 先寫兩路由四個失敗 E2E，按分類頁已驗證規則解析安全頁碼、筆數與排序；搜尋草稿不入 URL，切公司只重設頁碼 | 專項 E2E 先 4/4 失敗再 4/4 通過；API、權限及資料表契約未改 |
| 2026-10-26 | WU-MD-029c2：物料／計量單位分享連結及返回導覽丟失搜尋和分頁 | `ItemPage`、`UomPage` 的列表狀態只在元件記憶體 | 先寫兩路由四個失敗 E2E，按已驗證的 MD 列表規則還原安全頁碼、筆數和排序；僅提交的搜尋值寫 URL，切公司重設頁碼。檢查兩頁權限、輸入標籤、鍵盤、空狀態、500 traceId、亮暗與三語截圖，沒有本次變更新增的 P1／P2 | URL 專項先 4/4 失敗再 4/4 通過；前端 714/714、兩頁 QA 8/8；API、資料表、物料參照及單位換算契約未改 |

WU-MD-029c1 依 `web-design-guidelines` 與 `ui-conventions.md` 審查 `PartnerList`：查詢欄有可讀標籤和 Enter 操作，已提交篩選與分頁反映在 URL，刪除保留確認，既有權限及錯誤處理不變。依 `myerp-ux-review` 逐張檢視介面 8.1／8.6 的正常、空列表、搜尋無結果、500 錯誤及三語亮暗截圖（`tests/qa/MD/screenshots/8.1-*`、`8.6-*`）；資料及提示相符，無新增 P1／P2 問題。URL 頁碼補測負數與超出安全整數邊界。

WU-MD-029c2 依 `web-design-guidelines` 與 `ui-conventions.md` 審查 `ItemPage`、`UomPage`：搜尋欄有可讀 `aria-label`、Enter 操作及關閉自動填寫；URL 只保存已提交條件，權限、刪除確認、空狀態與錯誤提示沿用。依 `myerp-ux-review` 逐張檢視介面 8.11／8.41 的正常、空列表、搜尋無結果、500 錯誤及三語亮暗共 20 張截圖（`tests/qa/MD/screenshots/8.11-*`、`8.45-*`）；沒有本次變更新增的 P1／P2 問題。非法頁碼補測負數與超出安全整數邊界；全量模擬 E2E 422 通過、5 略過。

全量模擬 E2E 首輪 417 通過、5 略過、物料分類既有案例 1 失敗：刪除 METAL 後 10 秒內列表仍有該列。該案例與本切片共用 `PartnerList` 無關；依 `diagnosing-bugs` 以同一 Playwright 案例作重現入口，單獨重跑及第二次全量執行中的該案例均通過，未能確定根因，故沒有修改物料分類代碼或削弱斷言。第二次全量最終結果以本輪進度記錄為準。

WU-MD-029b 依 `web-design-guidelines` 最新規則及 `ui-conventions.md` 審查 `CategoryList` 與兩路由：搜尋框有可讀 `aria-label`、鍵盤 Enter；列表查詢寫入 URL；刪除仍有確認、權限控制未改。`tests/qa/MD/screenshots/8.33-*` 與 `8.39-*` 共 32 張逐張檢視，三語正常與亮暗空列表、無結果、400／500、驗證及保存錯誤無新 P1／P2。此切片沒有改動頁面結構；搜尋提示未用省略號屬既有文案且與 `ui-conventions.md` 的既有搜尋提示一致，未另改共用元件。

WU-MD-029d：倉庫／幣別／稅別的分享連結及返回導覽丟失搜尋與分頁，因三頁列表狀態只存元件記憶體。接續上一輪四個未提交檔案，確認三路由 URL E2E 6/6；解析安全頁碼、筆數和排序，只同步已提交搜尋；切公司重設頁碼，保留儲位／匯率／稅率子介面。依 [Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md) 審查 URL、可讀標籤、鍵盤、空狀態與深色顯示；依 `myerp-ux-review` 逐張檢視 8.17／8.79／8.83 正常、空列表、無結果、500、三語亮暗共 30 張截圖，未發現新增 P1／P2。URL 專項 6/6、QA 12/12、Vitest 714/714；其餘回歸與文件一致性見 progress.md；API 與資料結構未改。

2026-10-26 WU-MD-029f：物料分類與會計科目樹的搜尋只存元件狀態，分享與瀏覽器導覽會遺失。先寫兩路由 URL E2E，首輪 4/4 失敗；共用 `tree-keyword-query` 僅保存已提交關鍵字，清除樹不適用的分頁與排序參數，保留一次載入完整樹、前端過濾上層與現有權限。再補命中子節點仍顯示上層、切公司用新標頭重讀的斷言。依 [Web Interface Guidelines](https://raw.githubusercontent.com/vercel-labs/web-interface-guidelines/main/command.md) 與 `ui-conventions.md` 審查兩頁：搜尋有可讀標籤、名稱及鍵盤 Enter；網址反映查詢，刪除有確認；沒有新增 P1／P2。`myerp-ux-review` 對 8.36／8.87 共 24 張正常、空列表、無結果、500、保存 500、三語亮暗截圖逐張檢視，錯誤有 traceId、無結果與載入失敗分流。資料結構及 API 未改，無 migration。

2026-10-27 WU-MD-029f 驗證補記：全量模擬 E2E 首輪 441 通過、5 略過、1 個既有登入案例失敗；第二次登入時仍顯示前一次錯誤。單獨重跑通過，檢查發現模擬驗證碼請求計數在圖片載入完成前遞增，測試等待請求數不足以保證表單可提交；補等新圖片可見並斷言第二次登入請求，連跑 10/10 通過。隔離 DocGen 首輪與大量瀏覽器／Vitest 並行時 Mermaid 60 秒超時，單獨重跑 0 Error／574 Warning；並行資源競爭是推測，未修改產圖邏輯。SQL 服務停止，schema 與真實 smoke 仍待驗。
2026-12-03T20:44:58+08:00 WU-P0-E2E-FLAKE-ERRCOLOR 第 1 輪診斷：原始模擬 E2E 失敗未留下可用 trace，`tests/e2e/test-results/.last-run.json` 是成功紀錄；本機含案例的 22 份日誌未記到這次失敗的具體斷言。以 `playwright test specs/account.spec.ts --grep MD-ACCOUNT-UI-ERRCOLOR --repeat-each=12 --workers=4` 執行 12/12，再以整檔 `--repeat-each=5 --workers=4` 執行 15/15。這些循環會驗深色表單必填錯誤文字、可讀對比、欄位標紅、焦點及無 POST，但尚未重現 2026-11-14 套件啟動的症狀；依 diagnosing-bugs 流程，缺少紅燈前不提出根因或修補。下一輪擴大相鄰套件並保留首次失敗 trace。

## 2026-12-03 WU-P0-E2E-FLAKE-ERRCOLOR 診斷（監測）

- 問題：模擬 E2E 套件啟動時 `MD-ACCOUNT-UI-ERRCOLOR` 曾有一次失敗，但原 trace 已被覆蓋，本機 22 份含該案例的日誌沒有該次斷言內容。
- 重現：既有單例四 worker 12/12、`account.spec.ts` 四 worker 15/15；本輪執行 `& ./tools/scripts/Invoke-Frontend.ps1 tests/e2e npx playwright test specs/account.spec.ts specs/approvals.spec.ts --workers=4 --repeat-each=10 --max-failures=1`，結果 90/90，目標案例 10/10。Playwright 設定 `trace: retain-on-failure`；此次無失敗 trace。
- 結論：無同症狀紅燈，無法進入最小重現及根因驗證。保留深色可讀、欄位標紅、焦點、無寫入的全部斷言；未改程式碼。新失敗若有相同斷言與 trace，再重開並縮小重現。

- 2026-12-19T04:11:47+08:00 WU-UI-ENTERSUBMIT：第一期 §14 暫停代碼檢查與優化；發現 nz-modal 頁尾保存鈕不屬於 form，雙文字欄位按 Enter 無原生提交。已依既有角色表單慣例在缺失表單加入隱藏原生 submit 鈕；下一階段可集中檢查可見按鈕與 form 的關聯及各表單 Enter 回歸。

- 2026-12-25T18:00:21+08:00 WU-UI-ENTERSUBMIT-T（MD 12 頁、13 個保存函式）：問題：保存成功後，對話框關閉動畫期間按住 Enter 會再次送出相同的寫入（測試中最多 18 次）。原因：保存函式只檢查 `saving`，成功後已重設，而表單在動畫結束前仍可收到 Enter。修改：保存前同時檢查對話框仍開啟。效果：每次只寫入一次；移除修正後測試失敗。
