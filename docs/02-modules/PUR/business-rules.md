# PUR 業務規則

WU-PUR-INV-UX-P3b（2026-12-03T16:35:23+08:00）：4.19 只根據 PUR 已保存的三個 FI 參照生成唯讀導航。應付帳款的明細歸屬 FI 採購來源頁，以保存的 FI 來源 ID 作深連結；總帳依保存的傳票 ID 作深連結。導航不另讀 FI 表，也不推測來源鍵。目的頁仍各自執行 AP.PURCHASE_SOURCE.VIEW 或 GL.JOURNAL.VIEW 授權及公司範圍檢查。

WU-P0-CSV-CELL（2026-12-03T11:52:45+08:00）：發票匯出改用 Shared CSV writer 統一 RFC 4180 儲存格、試算表公式防護、單一 UTF-8 BOM 與 CRLF 行結尾；原有全公司授權、10000 行上限、數值／日期格式和 Snapshot 交易不變。writer 不關閉呼叫方輸出串流；採購單、收貨、退貨沿用發票 Cell 委派，亦因此使用同一 Shared 實作。

WU-PUR-007b1（2026-11-28T16:04:47+08:00，ADR-220）：收貨最終核准（SYS 結果處理器）與零步驟 SUBMIT 共用 `PurchaseReceiptPosting`，在同一 ReadCommitted 交易以 ADR-219 鎖序（採購單 → 收貨單 → 訂單行 ID 升冪）由保存行重建轉移（007a4／a5 計畫）：訂單行本單待審量轉已收量、收貨行 posted_received＝行量、經 INV 契約逐行寫 PURCHASE_INBOUND（收貨 ID、業務日、行號、物料、倉庫、保存的本位幣單位成本），收貨設 Posted。INV 拒絕或任一步失敗整筆回滾（SYS 實例仍待審／SUBMIT 零變更）；INV 重放 409 POSTING_CONFLICT；Posted 後重複決定 409 APPROVAL_STATE_CHANGED 不二次過帳。批序號物料在 007b2 前由 INV 422 INV.TRACKING.REQUIRED 拒絕。取代 007a9 的 APPROVAL_FLOW_REQUIRED／POSTING_NOT_AVAILABLE。
WU-PUR-007a9（2026-11-28T15:43:06+08:00，ADR-219）：收貨 SUBMIT（PUR.RECEIPT.SUBMIT，body version）只接受 Draft；ReadCommitted 交易先 UPDLOCK 採購單、再收貨單、再按訂單行 ID 升冪逐行鎖，以保存行聚合（007a3／a6 計畫）重驗訂單 Approved 與可收量，不足 422 QUANTITY_EXCEEDED、訂單非 Approved 422 INVALID_SOURCE、舊版 409、非 Draft 422 NOT_SUBMITTABLE，皆整單零變更；成功增加 `pending_receipt_reserved`、狀態 PendingApproval，同交易建立 SYS 實例（金額＝Σ 行量×本位幣單位成本，逐行 4 位）。本單預留由狀態與保存行推得。SYS 駁回以同一鎖序只釋回本單聚合量並設 Rejected，重複／過時決定 409 不二次釋回。007b 前 SYS 零步驟自動核准回 422 APPROVAL_FLOW_REQUIRED、最終核准回 422 POSTING_NOT_AVAILABLE，皆整筆回滾，避免未入庫即核准。
WU-PUR-007a8（2026-11-28T15:19:42+08:00）：收貨草稿 CREATE／EDIT 在單一 ReadCommitted 交易內先 UPDLOCK 採購單、再收貨單（EDIT）、再按 ID 升冪鎖訂單行，鎖內重讀同公司 Approved 訂單並按 007a2 規則驗可收量；任何拒絕整單回滾。草稿只寫 PUR 收貨表，不改訂單行待審／已收量、不呼叫 INV。EDIT 不可改來源訂單、同行號不可改訂單行或物料，供應商／幣別須與訂單一致；被開票／收貨引用的行不可移除。成本來自訂單行保存的本位幣未稅額，缺值或超 decimal(19,6) 422 COST_UNAVAILABLE。

WU-PUR-008b4（BR-PUR-043d，ADR-208）：過帳命令在供應商應用鎖（與 Draft／MATCH／RESOLVE 共用）下，依發票表頭→採購單表頭→收貨行 ID 升冪→FI 來源鍵取得與讀取；PUR 預檢、指紋與匯率快照錯誤先於 FI 回 422。FI 回 Posted 前不得修改任何追蹤中的 PUR 實體（共用 DbContext，FI 的 SaveChanges 會一併寫出）。收據須證明公司、發票、供應商、版本、指紋、原幣／本位幣含稅金額與正數 FI ID，否則 500 回滾。成功時逐收貨行 `matched_reserved` 減本張量、`posted_invoiced` 加本張量，發票 Posted 並保存 `posted_at`、`posted_from_version`、FI 三個 ID（CHECK `ck_pur_invoice_posted` 保證 Posted ⇔ 五欄齊全）。Posted 不可變：以過帳版本或結果版本重送只回保存結果，不呼叫 FI。

WU-PUR-008a51（BR-PUR-036j HTTP 接線）：已驗命令以服務端公司與凍結來源行 ID 建立交易 session；在鎖內讀權威訂單、收貨、價稅後才組裝 Draft，任何失效在 Prepare 前回滾。EDIT 必須載入同公司已保存 Draft；不存在回 404，版本不符回 409。即使表頭值不變，替換行也強制更新表頭，由稽核攔截器遞增版本。來源表無資料範圍歸屬欄位，分店／部門／本人授權一律拒絕。

WU-PUR-008a48（BR-PUR-036j 服務入口補充）：Draft 保存服務先區分建立與修訂。建立要求發票 ID 與期望版本皆空、暫存 ID 為正；修訂要求正數發票 ID 與期望版本、暫存 ID 為零。快照身份的公司／供應商／採購單 ID 須為正，幣別須為三個大寫 ASCII 字母，業務日非預設值，來源行非空且收貨 ID 皆為正。任一失效不建立 SQL session；交易鎖內的權威重驗仍是最終決定。

WU-PUR-008a45（BR-PUR-036j 補充）：Draft 鎖內讀取器要求現行交易，來源先以正數且不重複的收貨行 ID 排序，依序讀訂單、收貨和保存價稅；再以明確公司／供應商條件讀取所有永久號碼持有列（不套軟刪篩選），最後讀修訂表頭和全部行。來源資料表未建立，來源介面不可視為已完成真實 SQL 權威讀取。

WU-PUR-008a44（BR-PUR-036j 保存交易補充）：Draft SQL session 使用 Serializable 交易，先取公司與供應商範圍的交易所有排他應用鎖，再呼叫權威讀取器；讀取、EF 準備和保存各至多一次。回滾清除 DbContext 追蹤。應用鎖只串行同一供應商的保存；讀取器仍須在該交易內依固定順序鎖定採購單、收貨來源、號碼持有列及既存 Draft，並以真實 SQL 驗證。

## WU-PUR-008d 三單比對設計（尚未實作）

| ID | 規則 | 需求 |
|---|---|---|
| BR-PUR-036 | PUR 擁有採購發票與比對結果；FI 擁有應付。發票只引用一張同公司 Approved 採購單及該單供應商的 Posted 收貨行。Draft 不佔可開票量，也不產生 FI 應付；供應商發票號按公司、供應商、正規化號碼永久唯一，軟刪後不重用。 | REQ_F4113.8.1～2 |
| BR-PUR-036o | `PurchaseInvoiceDraftSaveIntent.PlanDraftRows` 從同一重驗保存意圖映射發票表頭與行，寫入者指定正數 ID；修訂 ID 須等於已保存 ID 且保留期望版本。行按行號排序，逐行公司／發票 ID 與表頭一致，總額與原幣價稅均取自已驗快照；返回的行清單不可改寫。計畫不設定審計、版本、狀態或刪除欄位，留給 008a 的同交易持久化及攔截器處理。 | REQ_F4113.8.2～3 |
| BR-PUR-036p | `PurchaseInvoiceDraftRowPlan.Materialize` 每次建立獨立 Draft EF 實體圖，核對正數發票身份、修訂版本、公司與發票行參照、行號唯一及表頭／行三種總額一致；保留已驗行量及價稅。審計欄位不由離線計畫設定。這只表示可交給寫入者的實體，尚未執行 SQL、權限或競態驗收。 | REQ_F4113.8.2～3 |
| BR-PUR-036q | `PurchaseInvoiceDraftSaveIntent.PlanNumberClaimEntities` 從已驗身份和完整持有列 EF 快照產生有序變更：新鍵建立活動實體，改號先停用舊活動實體，再回啟本張歷史實體或建立新實體；原號修訂零變更。既有實體保留追蹤參照，`Apply` 前重新核對公司、供應商、發票 ID、正規鍵、活動旗標及保存 ID；重複列 ID 或異常快照拒絕。寫入者須在 008a 的交易鎖內載入並追蹤實體、按序 Apply／Add、與表頭同交易保存；離線計畫不聲稱 SQL 競態已驗。 | REQ_F4113.8.2～3 |
| BR-PUR-036r | `PlanDraftEntities` 以同一已重驗意圖和指派發票 ID 同時組裝 Draft EF 實體圖及持有列變更；在返回前核對表頭及持有列的公司、供應商、發票 ID 和正規鍵。修訂沿用保存版本，失效身份或持有列快照整單拒絕。這是離線組裝；SQL 鎖、同交易保存及競態仍屬 008a。 | REQ_F4113.8.2～3 |
| BR-PUR-036s | 共同 EF 計畫在持有列 `Apply` 與保存前執行 `ValidateBeforeSave`，按已驗行值檢查表頭、版本、Draft 狀態及所有行欄位；完整號碼持有列快照（含未變更的保留鍵）檢查身份、鍵、活動狀態與版本，新增列也檢查。漂移拒絕，不代表資料庫鎖或併發保存已驗。 | REQ_F4113.8.2～3 |
| BR-PUR-036t | 共同計畫的 `ApplyNumberClaims` 必須先完成整圖與完整持有列預檢，才依停用、回啟／新增的既定順序更改 EF 追蹤列；後段鍵、版本或歷史列失效時，任何較早列不得先被改動。SQL 寫入者仍須在 008a 的同一交易內重驗並保存。 | REQ_F4113.8.2～3 |
| BR-PUR-036u | `ApplyNumberClaims` 在預檢及套用後交回三組唯讀集合：`ClaimsToInsert` 只含新的活動持有列；`TrackedClaims` 含完整鎖內既有快照（包含未變歷史列）；`ChangedTrackedClaims` 只含停用或回啟的既有列。集合保留實體參照供 008a 寫入者在同一交易追蹤及新增。新建為一新增、零既有；回用歷史鍵為零新增、兩既有變更；原號修訂為零新增、既有列零變更。 | REQ_F4113.8.2～3 |
| BR-PUR-036a | `PurchaseInvoiceNumber.Normalize` 對供應商發票號先去外圍空白、做 Unicode NFKC，再去外圍空白及 invariant 大寫；儲存去外圍空白的顯示值與正規化鍵。兩值各最多 80 個 UTF-16 字元；鍵至少 1 字元，原輸入不可有控制／格式字元或非法 UTF-16。這只決定唯一鍵，不查資料庫；008a 須在同公司＋供應商＋鍵上建立不過濾軟刪的唯一約束，並對衝突回 409。 | REQ_F4113.8.2, REQ_F4113.8.6 |
| BR-PUR-036b | `PurchaseInvoiceNumberConflict.EnsureAvailable` 只作離線決策：同公司、同供應商、同正規化鍵被其他發票佔用時回 `PUR.INVOICE.NUMBER_EXISTS`，軟刪不釋放；編輯只豁免本張發票 ID。其他公司／供應商可重用。權威快照有重複 ID、非法身份或非正規化鍵時失敗關閉。呼叫端不得以此取代 SQL 不過濾軟刪的唯一索引；資料庫比較定序必須與鍵的 ordinal 等值語義一致，並轉換唯一索引衝突為 409。 | REQ_F4113.8.2, REQ_F4113.8.6 |
| BR-PUR-036c | `PurchaseInvoiceDraftLines.Validate` 在任何來源查詢或寫入前驗整張 Draft 發票行：1～1000 行、每行正數且唯一的行號、正數收貨行 ID、正數六位小數且低於 DECIMAL(19,6) 上限的量。同一收貨行可多次引用，交 037b 聚合；任一行錯誤整單拒絕。純規則不代表已建 API、資料表或授權；008a 保存服務必須接入此驗證。 | REQ_F4113.8.2 |
| BR-PUR-036e | Draft 行同時帶原幣單價、稅率、未稅／稅額／含稅額；保存前驗非負、單價六位、稅率 0～100 四位、金額四位及各 SQL 數值上限，三種金額的整單和亦不可超限。此層只驗輸入形狀；是否符合訂單基準與價稅差異由 BR-PUR-038a 在鎖內權威來源下處理，008a 才接線保存。 | REQ_F4113.8.2～3 |
| BR-PUR-036f | Draft 保存前按發票自身數量、單價、稅率逐行重算：未稅＝四位 AwayFromZero(數量×單價)，稅額＝四位 AwayFromZero(已取整未稅×稅率÷100)，含稅＝未稅＋稅額。任一不一致或計算溢位整單拒絕；008a 仍須用訂單權威快照做 MATCH。 | REQ_F4113.8.2 |
| BR-PUR-036g | Draft 行全部通過形狀、價稅算術及整單 SQL 上限檢查後，驗證結果一併返回從同一批行累加的未稅、稅額、含稅原幣總額；錯誤行不回部分總額。保存服務應使用此結果與行快照，不另信客戶端總額。 | REQ_F4113.8.2 |
| BR-PUR-036h | `PurchaseInvoiceDraftAssembly.Create` 從原始 Draft 輸入重新驗證表頭、號碼、行與價稅總額，再以服務端公司 ID 建立身份，對照權威 Approved 訂單與逐來源 Posted 未刪收貨身份；成功返回已驗行快照及總額，任一來源不符整單拒絕。呼叫者仍須在 SQL 交易鎖內取得權威來源並完成版本、權限、唯一性及寫入；純組裝不可充當持久化。 | REQ_F4113.8.2 |
| BR-PUR-036i | Draft 組裝使用權威訂單行價格快照，按收貨行 ID 與已驗來源一對一對應，核對同公司、採購單、訂單行及物料；不得以另一收貨行或另一訂單行的價格代替。對每張已驗行使用 BR-PUR-038a 算出基準與五種差異，保留於 Draft 快照供 MATCH 重驗；合法差異不改請求價稅、不提前 MATCH。任一價格來源缺漏、重複、額外、錯置或非法，整單拒絕。真實 SQL 權威讀取仍須在交易鎖內完成。 | REQ_F4113.8.2～3 |
| BR-PUR-036j | `PurchaseInvoiceDraftRecheck.Check` 對待保存 Draft 快照，以鎖內重讀的訂單、收貨和一對一價稅來源重新組裝；逐一比對身份、日期、正規化號碼、行、總額、基準與每種差異及差額。缺失、失效或變動均回 `PUR.INVOICE.DRAFT_SNAPSHOT_CHANGED`，不回部分結果；合法差異保留並返回新驗快照。此純規則沒有 SQL 鎖、權限或寫入，008a 保存服務必須在交易內接入。 | REQ_F4113.8.2～3 |
| BR-PUR-036l | Draft 修訂意圖須先核對已保存表頭的正數 ID、公司、供應商、訂單及原幣，並確認未刪、仍為 Draft、期望版本等於保存版本；只有通過後才以保存 ID 作號碼持有者豁免。表頭身份不一致整單拒絕；非 Draft 回 422，版本衝突回 409，其他發票（包括軟刪）佔號仍回 409。意圖保留保存 ID 與版本供 008a 交易內寫入重驗；此純規則不代替 SQL 權限、鎖、唯一索引或交易。 | REQ_F4113.8.3 |
| BR-PUR-036m | 修訂意圖在保存表頭及舊鍵持有者已證明、新鍵預檢通過後，比較舊／新正規鍵；相同標記 Retained，不同標記 Changed，並同時輸出兩鍵，讓 008a 的 SQL 交易可明確決定鍵寫入與衝突驗證。新建意圖沒有修訂鍵資訊；顯示文字大小寫不影響鍵比較。 | REQ_F4113.8.3 |
| BR-PUR-036k | `PurchaseInvoiceDraftSaveIntent.Create` 先用 BR-PUR-036j 重驗，再按 BR-PUR-036b 預檢同公司／供應商永久號碼佔用；只有兩者成功才回傳單一新驗快照，待寫入身份、日期、號碼、行、總額和差異證據均由該快照取得。空或失效持有者清單拒絕；已軟刪的其他發票仍佔號，編輯本張可保留。呼叫者必須在 SQL 保存交易鎖內讀取權威，並以唯一索引封住併發；此純規則不作持久化。 | REQ_F4113.8.2～3 |
| BR-PUR-040b | `PurchaseInvoicePostAssembly.Build` 先核對請求公司／發票 ID 與保存快照，複製保存行和接受決定，再從同一快照產生 037h 整單預檢、040a 指紋及待送 FI 的來源欄位與逐行原幣價稅。任一規則失敗不返回部分 FI 資料。純組裝不呼叫 FI；呼叫端仍須在 SQL 鎖內載入同一保存快照及權威來源，按 040 在單一交易提交。 | REQ_F4113.8.5 |
| BR-PUR-037 | `可開票量 = Posted 收貨量 - Posted 退貨量 - PendingApproval 退貨預留量 - 已 Posted 發票量 - 其他 Matched/Disputed 發票預留量`；驗本單 POST 時先排除本單已有預留，再確認本單量可用。MATCH 依收貨行 ID 升冪鎖定，聚合同一發票的重複來源後驗餘量；MATCH 成功預留，拒絕／修訂／軟刪精確釋回。POST 把本單預留轉為已開票量，不二次扣除。 | REQ_F4113.8.2～5 |
| BR-PUR-037a | `PurchaseInvoiceAvailability` 對單一已鎖定收貨行的已提交數量快照計算 BR-PUR-037；總 Matched 預留包含本單時先扣本單預留，避免 POST 重驗二次扣除。六個數量均須非負、最多六位小數、低於 DECIMAL(19,6) 上限；本單預留不得大於總預留，任何負可用量表示來源不一致並拒絕。呼叫端須先聚合同一發票重複收貨行，並在 SQL 鎖內讀來源；此純規則不提供鎖或持久化。 | REQ_F4113.8.2～5 |
| BR-PUR-037b | `AggregateRequested` 在每張發票內以收貨行 ID 聚合請求量，依 ID 升冪回傳供固定 SQL 鎖序使用。每筆來源 ID 須正數、量須正數且最多六位小數，聚合總量須低於 DECIMAL(19,6) 上限；空請求拒絕。這是離線預檢，交易服務仍須在鎖內重讀已保存來源並以聚合量驗 `CanMatch`。 | REQ_F4113.8.2～5 |
| BR-PUR-037c | 整單離線餘量預檢先聚合發票行；已鎖定、已提交的來源快照須與請求來源 ID 一一對應，不容缺漏、重複或額外來源。逐來源檢查後只回全部不足來源及各自請求／可用量，不產生部分成功結果；非法快照整單拒絕。交易服務仍須在同一 SQL 交易內按 ID 鎖定、讀取並執行此預檢，不可用客戶端快照。 | REQ_F4113.8.2～5 |
| BR-PUR-037d | 來源身份離線預檢先按收貨行 ID 聚合請求；已保存發票身份、鎖內 Approved 未刪採購單、鎖內 Posted 未刪收貨行與其訂單行 join 結果須逐一對應。公司、供應商、採購單、原幣及收貨／訂單行物料必須一致；缺漏、重複、額外或非法來源整單拒絕。交易服務必須從 SQL 權威資料載入發票、訂單、收貨及訂單行，不得採信客戶端身份欄位；身份通過後仍須呼叫 `PurchaseInvoiceAvailability.CheckRequested` 驗餘量。 | REQ_F4113.8.2～3 |
| BR-PUR-037e | `PurchaseInvoiceMatch.Check` 組合保存行的收貨 ID、量與價稅資料，只接受 Draft／Rejected；依請求形狀 → 身份 → 聚合餘量 → 原幣價稅的次序失敗關閉。任一餘量不足回整單 Shortage、全部不足來源及量，不計算或暴露部分價稅結果；全部量足且零差異回 Matched，否則 Disputed 並保留完整差異。這是無 I/O 的決策；呼叫者必須在交易鎖內載入權威來源及保存結果。 | REQ_F4113.8.3 |
| BR-PUR-037f | `PurchaseInvoiceReservationPlan` 以已聚合保存行與鎖內來源快照產出按收貨 ID 排序的原預留、目標預留及差額。MATCH 的 Matched／Disputed 目標為本單請求量，重驗差額為零；RESOLVE 全接受先重驗可用量再保留預留，拒絕只在原預留精確等於保存量時釋回零。缺漏、重複、數量不足及原預留不符不輸出部分計畫。此純計畫不執行 SQL 更新；交易服務須在鎖內比對原值、版本並原子保存。 | REQ_F4113.8.3～4 |
| BR-PUR-037g | `PurchaseInvoicePostingPlan.Create` 以已聚合保存行與鎖內權威來源一一對應，Matched 僅在本單預留精確等於保存量且本單未過帳時輸出預留歸零、已開票增同量的排序計畫；Posted 重放須證明本單已過帳量精確等於保存量且預留為零，輸出零差額。來源總量、他單佔量、缺漏、重複、精度或舊值不符整單拒絕。純計畫不執行 FI、SQL 或寫入，呼叫者須在同一交易中鎖定及重驗，與 FI 應付、狀態、稽核原子提交。 | REQ_F4113.8.5 |
| BR-PUR-037h | `PurchaseInvoicePostPreflight.Check` 僅讀保存行與同交易鎖內權威快照：先驗 Matched／Posted 狀態及請求形狀，再重驗來源身份、當前訂單價稅，要求每個當前差異行恰有一個已保存 Accept 決定，差異種類／基準／發票值／差額完全相同且有原因；零差異不得有決定。最後呼叫 037g，任何一段失敗均不回部分計畫。Posted 零變更只是數量重放證據，FI 來源鍵冪等及快照衝突仍須在交易中另驗。 | REQ_F4113.8.5 |
| BR-PUR-038 | 三單逐行驗同供應商、同物料、同訂單、同原幣、同稅率來源及基本單位量。訂單保存單價／匯率／稅率是基準；發票原幣未稅額、稅額及含稅額各按保存行取整後加總，不能用當日 MD 匯率重估。價格與稅差額以原幣四位金額比較；預設允差 0，任何非零設定由未來版本化公司設定及獨立權限控制。 | REQ_F4113.8.3～4 |
| BR-PUR-038a | `PurchaseInvoiceAmountMatch.Check` 是離線價稅決策：每行取已保存訂單單價／稅率及發票數量，未稅額先按四位 AwayFromZero 取整，稅額以已取整未稅額計四位，含稅額為兩者之和；與發票保存單價、稅率、四位原幣未稅／稅額／含稅額逐項比對，差額為發票減基準。先逐行取整再加總，任何非零差異使整單不可直接 MATCH。非法精度、負數、重複行號與溢位整單拒絕。交易服務仍須於 SQL 鎖內提供權威訂單快照；本規則不處理允差、RESOLVE 或 FI。 | REQ_F4113.8.3～4 |
| BR-PUR-039a | `PurchaseInvoiceResolution.Check` 僅對已保存 Disputed 發票的權威價稅差異作離線逐行決定。每個有差異行恰有一筆決定；行號不可重複或憑空出現，決定須為 Accept／Reject、原因去空白後 1～500 字。全部接受才回 Matched；任一拒絕回 Draft，且由交易服務精確釋回整單預留；無差異／非 Disputed 不可 RESOLVE。回傳全部決定作歷史證據；Draft 狀態不可把已接受行視作可過帳授權。實際權限、版本、鎖內重驗、決定人／時間、審計與保存由 008a54 `PurchaseInvoiceResolveService` 落實（ADR-201：整單一次 RESOLVE、`pur_purchase_invoice_resolution` 按版本保存每行決定）。 | REQ_F4113.8.4 |
| BR-PUR-039 | 超淨實收量、錯公司／供應商／物料／貨幣、未過帳或失效來源為不可覆核 422；價稅差異為 Disputed，必須由 RESOLVE 受權者逐行附原因接受或拒絕。接受保留基準與差額，不改訂單／INV；拒絕釋回預留並回 Draft。中途收貨退貨、他單 MATCH 或來源狀態改變時 POST 重新比對，過期決定不得沿用。 | REQ_F4113.8.3～5 |
| BR-PUR-040 | FI 公開契約 `PostPurchasePayableAsync(companyId, purchaseInvoiceId, snapshotHash, supplierId, currency, businessDate, lines)` 在呼叫者既有交易內以 `(companyId,purchaseInvoiceId)` 冪等建應付；相同快照回原 FI ID，不同快照 409。FI 驗本位幣／原幣金額及來源唯一性，PUR 不查寫 `ap_`／`gl_` 表。FI、PUR 預留轉已開票量、狀態及稽核同交易提交；FI 失敗不留 Posted 或已開票量。FI 契約未實作前 POST 必須明確拒絕。 | REQ_F4113.8.5 |
| BR-PUR-040a | `PurchaseInvoiceSnapshotFingerprint.Create` 只接受有效的保存身份、1～1000 個有效且行號唯一的保存行，以及與當前差異完全一致的逐行 Accept 證據。按行號／決定行號／差異種類排序，所有欄位長度前綴化、數值以 invariant 固定精度格式表示，再以 UTF-8 SHA-256 產生 `PUR-INVOICE-POST-v1:` 加 64 位小寫十六進位指紋。內容涵蓋公司／發票／供應商／原幣／業務日、收貨行、行號、數量、訂單及發票單價／稅率／未稅／稅額／含稅額、Accept 原因與差異基準／發票值／差額。只作離線快照規則；真實交易必須在鎖內讀保存資料並交 FI 來源鍵驗同指紋或 409。 | REQ_F4113.8.5 |
| BR-PUR-041 | Posted 發票與 FI 應付、原收貨／退貨異動不可變。對已開票收貨的退貨，007c 最終核准須先查 PUR 公開可退未開票量，超過部分拒絕並提示先走 FI 信用票據流程；不得退貨後留下沒有對應應付調整的已開票數量。待審退貨量已在 MATCH 可用量中扣除。 | REQ_F4113.7.3, REQ_F4113.8.5 |
| BR-PUR-042 | VIEW／CREATE／EDIT／MATCH／RESOLVE／POST／DELETE 各自守衛目前公司、SYS 動作資料範圍及單獨權限；匿名 401、缺權 403、不可見 404、格式 400、舊版本或快照 409、業務差異 422。所有行整單原子；沒有部分成功、隱式縮量或略過。失敗列行號、來源號及差異原因；500 顯示 traceId。 | REQ_F4113.8.1～6 |
| BR-PUR-043 | 鎖序固定為採購單表頭、收貨行 ID 升冪、發票表頭、FI 來源鍵；不得在 FI 回呼時反向取得 PUR 鎖。MATCH 或 POST 的重複請求只允許一次狀態變更。多幣別發票只接受與採購單相同原幣；匯率採保存訂單快照，FI 取得確定的本位幣金額。 | REQ_F4113.8.2～5 |
| BR-PUR-043a | 交 FI 的發票快照（ADR-205、WU-PUR-008b1）：原幣表頭與行照保存值帶出、不重算；本位幣逐行以保存訂單匯率換算未稅與稅額（按本位幣小數位四捨五入），含稅＝兩者和，表頭＝行合計；原幣即本位幣時匯率必須為 1 且本位幣＝原幣；軟刪除報 Deleted，其餘狀態一對一，由 FI 只接受 Matched；任何無效輸入或超出 decimal(19,4) 整個拒絕（PUR.INVOICE.INVALID_POSTING_SNAPSHOT）。 | REQ_F4113.8.2～5 |
| BR-PUR-043b | 過帳匯率來源（ADR-206、WU-PUR-008b2）：只用採購單保存的 `base_currency_code`＋`exchange_rate` 快照，不以過帳日或發票日匯率代替；快照須整組存在（否則 422 PUR.INVOICE.RATE_SNAPSHOT_MISSING），公司本位幣經 MD `ICurrencyLookup` 讀取（未設定 422 PUR.INVOICE.BASE_CURRENCY_NOT_SET），快照本位幣與公司目前本位幣不同時 422 PUR.INVOICE.BASE_CURRENCY_CHANGED、不換算；發票與採購單原幣不同、半組快照、匯率 ≤0 或超過八位小數、同幣別匯率非 1 屬資料錯誤（PUR.INVOICE.INVALID_POSTING_SNAPSHOT）。 | REQ_F4113.8.2～5 |
| BR-PUR-043c | FI 應付來源埠（ADR-207、WU-PUR-008b3）：`IFinancePurchaseInvoiceSource` 只在呼叫端交易（共用 DbContext）內讀 PUR 自有表、不取鎖；非正 ID、公司不符目前公司、不存在回 null，軟刪除回 Deleted。只有 Matched 帶過帳證據：差異由保存行＋訂單行價格重算，接受決定取最新一輪 RESOLVE（最大發票版本），各列須對應目前有差異的行且未稅／稅額／含稅差額合計相符，否則 422 PUR.INVOICE.INVALID_POSTING_DIFFERENCE；無差異時不看舊輪次。再算 040a 指紋、讀 043b 匯率快照、以 MD 小數位按 043a 映射。其他狀態只報身份與狀態（無指紋、匯率、行），由 FI 回 422 SOURCE_NOT_POSTABLE。PUR 422 錯誤在 FI 寫入前拋出。 | REQ_F4113.8.2～5 |
| BR-PUR-043d | 發票過帳命令（ADR-208、WU-PUR-008b4）：`PUR.INVOICE.POST` 全公司範圍；只 Matched；一個 Serializable 交易內完成 PUR 預檢、匯率快照、FI 過帳、收據比對、預留轉已開票量與 Posted（含 FI 三個 ID、過帳時間、過帳版本）；FI 回 Posted 前不改任何 PUR 追蹤實體；FI 拒絕保留其錯誤碼，故障或收據不符 500；任何錯誤不留列；已 Posted 以過帳或結果版本重送回保存結果（replayed）不呼叫 FI。 | REQ_F4113.8.5 |
| BR-PUR-044 | 退貨對已開票量限制（ADR-209、WU-PUR-008b5）：`退貨可退未開票量 = Posted 收貨量 - Posted 退貨量 -（待審退貨預留 - 本單預留）- 已 Posted 發票量 - Matched／Disputed 發票預留量`；由 PUR 公開規則 `PurchaseReturnInvoicedLimit` 計算，007c 在 SUBMIT（本單預留 0）及最終核准（排除本單預留）於收貨行鎖內呼叫。同一收貨行多列先聚合；任一行超量整單 422 `PUR.RETURN.INVOICED_QUANTITY_EXCEEDED`，訊息列出收貨行、可退量、已開票或預留量並提示改走 FI 信用票據；快照違反「各消耗量合計 ≤ 收貨量」為 422 `PUR.RETURN.INVALID_SOURCE_QUANTITY`。資料庫 CHECK `ck_pur_receipt_line_quantities` 為最後防線。 | REQ_F4113.7.3, REQ_F4113.8.5 |

設計審查：特別避免兩張發票同時匹配同一收貨、退貨審批與匹配互相越量，以及 FI 成功但 PUR 狀態失敗的半提交。非零允差沒有設定基礎時維持零，不讓使用者自行填寫允差。

## WU-PUR-007d 收貨與退貨設計（尚未實作）

| ID | 規則 | 需求 |
|---|---|---|
| BR-PUR-028 | 只可引用同公司 Approved 採購單行。每行 `可收量 = 訂單核准量 - 已過帳收貨量 - 待審預留量`；草稿不佔量。SUBMIT 按訂單行 ID 升冪鎖定、聚合多個入庫行後整單驗量並預留，超額整單 422。 | REQ_F4113.2.2～4 |

WU-PUR-007a7（2026-11-28T13:01:04+08:00）：訂單行 `posted_received` 與 `pending_receipt_reserved` 預設零，SQL CHECK 防止負量及合計超訂單量；草稿行正數 `quantity` 與正數 `warehouse_id` 可保存而 `posted_received=0`。舊 Posted 來源行仍可用原欄讀取。此守衛不代替 007a8／a9 的鎖內權威重驗、動作授權及交易。
| BR-PUR-028h | 已過帳收貨行可只保存已入庫數量（`ck_pur_receipt_line_quantities`）。詳情、列表合計與 CSV 一律以 `quantity`，缺則以 `posted_received` 為收貨數量；倉庫與單位成本缺少時顯示未提供（CSV 空白），不得以 0 代替。任一行缺少時，詳情的庫存說明須指出資料不完整，不得寫已按保存的單位成本入庫。這類行沒有倉庫與成本，不可作採購退貨來源。 | REQ_F4113.2.1 |
| BR-PUR-028a | `PurchaseReceiptDraftInput.Validate` 在任何來源查詢或寫入前驗正數採購單 ID、有效業務日、1～1000 行、唯一正數行號、正數採購單行 ID 及正數六位量（低於 DECIMAL(19,6) 上限）。同來源可列多行供後續鎖內聚合。結果按行號排序並保存獨立唯讀快照；任一錯誤不回部分行。`EnsureEditable` 只允許 Draft／Rejected 修訂；純規則不證明來源已核准、公司授權或 SQL 持久化。 | REQ_F4113.2.2～3 |
| BR-PUR-028b | `PurchaseReceiptAvailability.Check` 對已驗草稿按採購單行 ID 升冪聚合同來源請求，要求 Approved、未刪、同公司同訂單表頭，且來源行與請求一一對應；缺漏、重複、額外、跨公司、失效或非法已提交數量整單拒絕。各行 `可收量 = 核准量 - 已過帳量 - 待審量`，本單聚合量超可收量整單拒絕；零變更或部分計畫不返回。這是離線預檢，007a 必須於 SQL 固定鎖序下重讀權威快照。 | REQ_F4113.2.2～4 |
| BR-PUR-028c | `PurchaseReceiptReservationPlan` 從已驗收貨行和同公司 Approved 來源快照產生按訂單行升冪排序的待審量原值、目標值與差額。提交 Draft／Rejected 時本單舊預留須為零；PendingApproval 相同保存量重驗差額為零。駁回只從 PendingApproval 且本單預留精確等於保存量時釋回；計算可用量時先排除本單原預留，其他單佔量仍保留。來源、精度、狀態或本單預留不一致即整單拒絕。純計畫不更新 SQL；交易服務須在固定鎖序下重讀、比對版本及原值，與 SYS 決定原子提交。 | REQ_F4113.2.3～4 |
| BR-PUR-028d | `PurchaseReceiptApprovalPlan` 只接受 PendingApproval 最終核准或 Posted 同快照重放。逐訂單行按 ID 升冪聚合保存收貨量；PendingApproval 本單待審預留必須精確等於合量、已過帳證據為零，轉移時待審減同量、已收加同量，其他單的待審量不動。Posted 重放要求本單待審為零、已過帳證據逐行精確等於保存量，兩欄均零變更。先排除本單已佔量驗來源身份及容量；缺漏、重複、跨公司、失效來源或證據不符整單拒絕。純計畫不更新 SQL，權威重讀、版本、INV movement 與 SYS 決定的同交易提交留 007a／007b。 | REQ_F4113.2.4 |
| BR-PUR-028e | 最終核准組裝只接收請求公司與收貨單 ID；收貨單身份、狀態、訂單 ID、業務日與明細須由保存快照提供。請求身份與保存身份、訂單身份不符即拒絕；先複製並重驗保存行，再將逐來源本單待審／已收證據交給 BR-PUR-028d。保存量與證據不符整單拒絕，不採信請求宣稱的狀態或數量。此離線組裝不代表已完成 SQL 權威讀取、鎖或 INV／SYS 同交易。 | REQ_F4113.2.4 |
| BR-PUR-028f | SUBMIT／駁回組裝只接收請求公司與收貨單 ID；保存狀態、訂單 ID、業務日與明細從鎖內保存快照取得。先比對收貨單與訂單身份，複製並重驗保存行，再以逐來源本單待審證據調用 BR-PUR-028c；缺漏、重複、過期或跨公司來源整單拒絕。純組裝不保證快照已在 SQL 鎖內取得、版本相符、SYS 決定與預留更新同交易。 | REQ_F4113.2.3～5 |
| BR-PUR-028g | （007a10、ADR-222）收貨 DELETE 須獨立 `PUR.RECEIPT.DELETE`（EDIT 不含），READ COMMITTED 先 UPDLOCK 收貨單；只可軟刪 Draft（Rejected 須先修訂回 Draft），其餘 422 `PUR.RECEIPT.NOT_DELETABLE`；舊版 409、範圍外／他公司／已刪 404。只設軟刪欄位，單號、保存行、批序號與 SYS 歷史保留且單號不重用；Draft 不佔量、無 INV 異動，故無其他變更。LIST 只讀 VIEW 範圍內有單號的保存單據；CSV 需 VIEW＋EXPORT 範圍交集、10000 行上限、整檔或不輸出。軟刪收貨以明確 `!IsDeleted` 排除（採購單號子查詢需 IgnoreQueryFilters，會關閉整個查詢的全域篩選；007a11、ADR-227）。 | REQ_F4113.2.1, REQ_F4113.2.6 |
| BR-PUR-029 | 入庫 Draft／Rejected 可修訂，PendingApproval 只能由 SYS 決定，Posted 不可修改或刪除。駁回同交易精確釋回預留量；修訂後重送另作一次預留。重複決定與過期版本不得再次改量。 | REQ_F4113.2.3～6 |
| BR-PUR-030 | 收貨量為基本單位正數且最多六位；倉儲、物料追蹤類型與批序號經 INV 公開契約驗證。批號各分量合計等於收貨量；序號逐件且同公司不可重複。成本按保存的採購單未稅本位幣行金額／基本單位量計算，DECIMAL(19,6) 溢位須拒絕，退貨沿用原入庫 movement 成本，不按今日匯率重算。 | REQ_F4113.2.2, REQ_F4113.7.2～3 |
| BR-PUR-031 | SYS 最終核准處理器在已有 SQL 交易中檢查 PendingApproval、版本及預留，從 PUR 已保存快照組成 `PurchaseInboundLine`，呼叫 INV `PostPurchaseInboundAsync(receiptId, businessDate, lines)`，再將 PUR 標為 Posted；SYS、PUR、INV 及稽核一起提交或回滾。相同快照重放由 INV 返回原 movement，差異回 409；不接受用戶端宣稱核准或提交任意成本。 | REQ_F4113.2.4 |
| BR-PUR-032 | 退貨僅可引用同公司 Posted 入庫行；`可退量 = 原入庫量 - 已過帳退貨量 - 待審退貨預留量`。按來源入庫行升冪鎖定及聚合，整單守住餘量。原入庫單與 INV 異動保持不可變；採購單已有 Posted 入庫即不可取消，即使全部退貨也不釋回請購已轉量。 | REQ_F4113.1.6, REQ_F4113.7.1～3 |
| BR-PUR-033 | 退貨最終核准需要 INV 新增 `PostPurchaseReturnAsync` 專用契約及固定 `PURCHASE_RETURN` 出庫來源；輸入包含保存的退貨行、原入庫 movement ID、倉儲與批序號，INV 按原來源成本及目前庫存檢查後追加反向異動。現有外部契約只有採購入庫與銷售出庫，實作前先擴充 INV；PUR 不可呼叫通用 `PostAsync` 或寫 INV 表。 2026-11-28 WU-PUR-007c1（ADR-223）已交付契約：出庫按移動平均離池、INV 回傳原入庫單位成本 `OriginalUnitCost`，PUR 退貨行（007c4）須保存此值作退貨成本；倉儲可與原入庫不同，批序號須來自原入庫（BR-INV-071）。 | REQ_F4113.7.3 |
| BR-PUR-034 | 收貨／退貨的公司、動作權限及 SYS 資料範圍分別守衛；匿名 401、缺權 403、跨公司或範圍外 404、舊版 409、狀態或餘量 422。任一行失敗整單零變更，不回部分成功；錯誤須指出行號、可用量與原因。 | REQ_F4113.2.1～6, REQ_F4113.7.1～3 |
WU-PUR-007c3（BR-PUR-032／034 草稿補充，ADR-224）：鎖序 採購單 → 退貨 → 收貨行（ID 升冪）；收貨行須屬同公司、未刪、同採購單的 Posted 收貨，同收貨行各草稿行合計 ≤ 已收 − 已退 − 待審預留（草稿本身不預留，Rejected 已釋回）；原入庫 movement 經 INV `IPurchaseInboundEvidenceQuery` 以（收貨 ID、行號）取得，須唯一且物料、數量與收貨行相符並有成本；批號／序號須在該收貨行擷取中且每號合計不超擷取量（不分大小寫）。倉庫預設收貨行倉庫，可改為其他有效倉庫；儲位暫不擷取。`OriginalUnitCost` 至過帳才寫入。
WU-PUR-007c4（BR-PUR-031～034／044 退貨補充，ADR-225）：SUBMIT 以「採購單 → 退貨 → 收貨行升冪」鎖內按收貨行聚合重驗：仍屬同採購單 Posted 收貨、`已收 − 已退 − 待審預留 ≥ 本單量`、`PurchaseReturnInvoicedLimit`（本單預留 0）；批號／序號物料擷取合計須等於行量（PUR.RETURN.TRACKING_REQUIRED）；通過後加待審預留並送 SYS（金額＝Σ 行量 × 收貨單位成本，四位）。最終核准（含零步驟）排除本單預留再驗一次，預留轉已退，以保存的原入庫 movement、倉庫與批序號呼叫 INV `PostPurchaseReturnAsync`，回傳 `OriginalUnitCost` 寫入退貨行後才把表頭標 Posted（不可變 trigger 要求先行後頭）；INV 拒絕或重放（409 PUR.RETURN.POSTING_CONFLICT）整筆回滾。駁回只釋回本單預留。
WU-PUR-007c5（REQ_F4113.7.1 退貨列表／CSV，ADR-226）：只讀已保存、未軟刪退貨（明確 `!IsDeleted`，因連採購單／收貨需 IgnoreQueryFilters 會關閉全域篩選）；LIST 套 VIEW 範圍、CSV 再交集 EXPORT 範圍並以 Snapshot 一致讀取。退貨金額＝Σ 逐行 round(退貨量 × 成本, 4, AwayFromZero)，成本 Posted 取 INV 原入庫成本 `OriginalUnitCost`，未過帳取收貨行本位幣單位成本並標示暫估；不重估、不寫任何資料。
| BR-PUR-035 | 採購入庫與退貨只處理庫存；FI 應付和三單比對由 WU-PUR-008 以其公開契約處理，不在收貨核准時隱含產生應付。 | REQ_F4113.2.4, REQ_F4113.7.3 |

現有 INV `PurchaseInboundLine.UnitCost` 是 `decimal`；本設計的本位幣未稅單位成本須在 PUR 保存，應用層在送 INV 前驗精度、幣別與溢位。退貨契約的型別和冪等實作由 007 後續子單元以真實 SQL 驗收。設計審查避免「草稿先佔量」、「駁回後遺留預留」及「全退後錯誤取消採購單」三種競態／狀態缺口。

006a 金額純邏輯切片：人工行以保存時 MD 有效匯率／進項稅率快照計算；原幣與本位幣各自在明細行呼叫 `Money.Round`，本位幣表頭只加總已取整明細，超出 `DECIMAL(19,4)` 的行或表頭整單拒絕。此邏輯尚待交易服務接入及真實 SQL 驗收。

## WU-PUR-006d 採購單生命週期設計（尚未實作）

| ID | 規則 | 需求 |
|---|---|---|
| BR-PUR-022 | 人工草稿與決標轉單草稿共用訂單生命週期。後者沿用不可變決標價格、稅率、匯率、數量和供應商快照；不因今日 MD 值變動而重估，不允許以 EDIT 改寫或刪除決標來源行。（006a3 實作）EDIT 以行號比對：決標行的物料、數量、單價、稅率 ID、請購來源須與保存值相同，否則整單 422 `PUR.ORDER.AWARD_LINE_LOCKED`；其稅率百分比與保存金額不重算；含決標行訂單的供應商與幣別不可改，匯率／本位幣沿用保存快照，不重驗供應商與匯率。同訂單新增人工行按該快照匯率與業務日 MD 稅率計價。草稿與詢價都不消耗請購量，也不寫 INV。（006a4）表頭合計為決標行保存值加人工行重算值，任一合計達 DECIMAL(19,4) 上限整單 422 `PUR.ORDER.AMOUNT_OVERFLOW`，零變更。 | REQ_F4113.1.2, REQ_F4113.1.3, REQ_F4113.6.3 |
| BR-PUR-023 | SUBMIT 先按請購行 ID 固定順序鎖定、聚合本單來源量，再驗同公司已核准且物料相符的請購行及 `已轉量 + 本單量 <= 核准量`。同一交易增加已轉量、更新訂單狀態／版本並建立 SYS 審批實例；一行不足整單失敗，無縮量或部分成功。零步驟立即核准仍只消耗一次。（006b1、ADR-214）READ COMMITTED＋UPDLOCK／HOLDLOCK：先鎖訂單，再按請購行 ID 升冪逐行鎖定；只認已保存行，不接受請求行。來源缺失／未核准／軟刪／物料不符整單 422 `PUR.ORDER.INVALID_REQUISITION_SOURCE`（`lineNos`），不足整單 422 `PUR.ORDER.REQUISITION_INSUFFICIENT`（`shortages`：請購行、訂單行號、本單量、可用量）；非 Draft（含 Rejected 未修訂）422 `PUR.ORDER.NOT_SUBMITTABLE`。送審前經 MD 重驗供應商已核准與物料（含決標轉單），價稅快照不重估；SYS 金額取保存 `base_gross`。 | REQ_F4113.1.4, REQ_F4113.3.1 |
| BR-PUR-024 | SYS 最終決定須在同一交易改 PUR 訂單狀態；中間核准不再次消耗。駁回同交易釋回本訂單消耗的全部請購量，保留決定與意見。駁回單須先修訂回草稿才可再次提交；重複或過時決定回 409，不做第二次釋回。（006b2）`PurchaseOrderApprovalResultHandler` 於 SYS 決策交易內先 UPDLOCK 訂單、再按請購行 ID 升冪逐行鎖定（與 SUBMIT 同鎖序）；須 PendingApproval 且消耗旗標 true，否則 409 `PUR.ORDER.APPROVAL_STATE_CHANGED`；駁回按已保存行聚合一次扣回並清旗標，任何一行已轉量不足扣回則整筆 409 `PUR.ORDER.REQUISITION_RELEASE_INVALID`（不低於 0、無部分釋回）。 | REQ_F4113.1.4, REQ_F4113.1.5 |
| BR-PUR-025 | （006c1／c2、ADR-215）DELETE 須獨立 `PUR.ORDER.DELETE`（EDIT 不含），READ COMMITTED 先 UPDLOCK 訂單；只可刪未消耗的 Draft 或 Rejected（駁回已釋回），其餘 422 `PUR.ORDER.NOT_DELETABLE`；只設軟刪欄位，請購已轉量不變。CANCEL 須獨立 `PUR.ORDER.CANCEL`，body 帶目前版本與去空白後 1～500 字原因；同樣先鎖訂單，僅 `Approved` 且消耗旗標 true、無未軟刪 `pur_purchase_receipt` 引用時可取消，否則 422 `PUR.ORDER.NOT_CANCELLABLE`／`PUR.ORDER.HAS_RECEIPTS`。按保存行聚合、按請購行 ID 升冪逐行鎖定；不足扣回 409 `PUR.ORDER.REQUISITION_RELEASE_INVALID`，整筆回滾；成功原子釋回一次、清旗標、狀態改 Cancelled、保存原因。兩動作舊版本 409、他公司／範圍外／已刪 404。審批、單號、保存行及決標來源連結永久保留，單號與決標來源不重用；已收貨須走退貨。 | REQ_F4113.1.6 |
| BR-PUR-026 | 所有訂單動作按目前公司、獨立權限及 SYS 動作資料範圍守衛；列表只返回可見資料，單筆範圍外／他公司 404。詳情先驗訂單 VIEW 範圍，才查同公司 PUR 請購／詢價來源及 SYS 公開歷史契約；請購量顯示目前保存的原量、已轉量與差額，無來源為 null；軟刪來源的歷史單號仍可讀。保存前經 MD 公開契約重驗人工行有效引用；保存的已停用歷史仍可讀。狀態、版本及交易失敗不顯示成功，按行列出來源不足或失效原因。 | REQ_F4113.1.1～6 |

WU-PUR-006e3（2026-11-28T08:33:59+08:00）：採購單 CSV 要求 `PUR.ORDER.VIEW` 和獨立 `PUR.ORDER.EXPORT`，結果取兩個動作資料範圍的交集；按列表白名單篩選、排序讀完整保存行，在一個 SQL SNAPSHOT 交易內先計數（上限 10000）再讀行與同公司歷史來源，全部產生成功後才寫出 BOM＋CSV；0 行只有表頭。文字 RFC 4180 與公式轉義，數值 invariant；列印畫面必須重新 GET `/{id}`（只需 VIEW），失敗不得列印。沒有新增寫入或資料表。

WU-PUR-006e1（2026-11-28T07:58:46+08:00）：VIEW 列表沿用 EF 公司／軟刪過濾與 SYS 的 `PUR.ORDER.VIEW` 動作資料範圍；按已保存單號、業務日、供應商、狀態、請購來源過濾，請購來源採 `EXISTS`，避免同一訂單多行來源導致重複列。單號或業務日排序一律追加 ID 作穩定次序；行數只計同公司保存行。查詢不重估 MD 快照，不寫入。
| BR-PUR-027 | 採購單核准不過帳庫存；WU-PUR-007 的採購入庫需保存明細與 SYS 最終核准，在同一交易呼叫 INV `IExternalInventoryPostingService.PostPurchaseInboundAsync`，只用固定 `PURCHASE_INBOUND` 來源，重放由 INV 保證冪等。訂單是否已有入庫由 PUR 自身入庫單據或其公開契約檢查，不跨模組查表。 | REQ_F4113.1.4, REQ_F4113.1.6, REQ_F4113.2.4 |

當前 `BR-PUR-005` 的「取消轉單才可釋回」在 006d 具體化為駁回或合格訂單取消；草稿轉單本身尚未消耗，故無量可釋回。這是設計基線，測試與產品程式分別由 006 子單元實作。

WU-PUR-005f3b 前端沿用 BR-PUR-016 的不可變報價：首版只使用已發送詢價的保存行及受邀供應商，修訂以目前版為起點且明確傳保存版本。每次成功只依 API 已保存結果更新畫面；撤回不刪修訂。409 保留未存值並要求確認重載；422／404 不沿用可能失效的舊詳情。逐行價格以字串發送以避免瀏覽器浮點轉換。

WU-PUR-005f3e：報價表單上下文只以 QUOTE 動作的目前公司及資料範圍查已保存詢價；不借 RFQ.VIEW 或 MD.VIEW。可選幣別限目前公司啟用項，可選稅率限報價日有效且可作進項的稅率；畫面換報價日重新讀選項，保存端仍重驗引用，避免過時選項構成授權或有效性保證。上下文錯誤或換公司清舊資料。

| ID | 規則 | 需求 |
|---|---|---|
| BR-PUR-001 | 請購是需求提議；建立、編輯、送審、核准均不改庫存。只有後續採購入庫經 INV 公開 Application 契約寫異動。 | REQ_F4113.3.2, REQ_F4113.3.4 |
| BR-PUR-002 | SYS 單號在建立交易內分配；同公司永久唯一，即使軟刪也不重用。 | REQ_F4113.3.2, REQ_F4113.3.6 |
| BR-PUR-003 | 僅草稿或修訂後的駁回單可編輯；保存時重新驗 MD 引用的公司、啟用和軟刪狀態。舊版本回 409。 | REQ_F4113.3.3 |
| BR-PUR-004 | SYS 最終核准與請購狀態轉換同交易；駁回保存意見及歷史，不建立下游單據。 | REQ_F4113.3.4, REQ_F4113.3.5 |
| BR-PUR-005 | 後續採購單只可引用同公司已核准請購行；多張採購單累計不得超過請購量，取消轉單才可釋回。此切片先定上限，轉單細節由 WU-PUR-006 實作。 | REQ_F4113.3.1, REQ_F4113.3.4 |
| BR-PUR-006 | 無權限回 403、他公司單回 404；列表按公司先過濾。成功提示只在真實建立／更新／刪除後顯示。 | REQ_F4113.3.1, REQ_F4113.3.6 |
| BR-PUR-007 | 請購 Application 進入點必須有正數目前公司；缺公司或無效 ID 回 403。載入指定請購後再核對表頭公司，不同公司只回 404。002 實體查詢仍須受 EF Global Query Filter 限制。 | REQ_F4113.3.1～6 |
| BR-PUR-008 | VIEW 查詢先套用 SYS 有效授權資料範圍；本人以請購人判斷，部門／分店以保存時歸屬判斷，無相應組織歸屬時降為本人。範圍外詳情回 404；建立時歸屬須取 SYS 當前授權。 | REQ_F4113.3.1～3 |
| BR-PUR-009 | 建立草稿時忽略請求內的請購人、分店及部門值，只接受 SYS 目前公司授權的用戶與組織歸屬；驗證輸入與 MD 物料後，在同一交易取 SYS 單號並保存整單，失敗則整單及流水號回滾。 | REQ_F4113.3.2 |
| BR-PUR-010 | 修改與刪除按各自 EDIT／DELETE 資料範圍定位；範圍外一律 404，版本不符 409。修改在單一交易中先驗新行與 MD 物料再整組替換，駁回修訂回草稿；僅草稿可軟刪，兩者均不寫 INV。 | REQ_F4113.3.3, REQ_F4113.3.6 |
| BR-PUR-011 | 送審只接受目前公司、SUBMIT 資料範圍內的草稿及目前版本。重驗所有已保存物料後，在同一交易設待審並建立 SYS 審批實例；SYS 若立即核准則同交易設已核准。失敗一律回滾，且不寫 INV 異動。 | REQ_F4113.3.4 |
| BR-PUR-012 | SYS 人工最終核准／駁回只接受同公司且仍待審的請購；SYS 實例、逐步意見與 PUR 狀態在同一交易保存。單據狀態已變時回 409 並回滾決定，修訂後新送審建立新輪次，舊意見保留。 | REQ_F4113.3.1, REQ_F4113.3.4, REQ_F4113.3.5 |
| BR-PUR-013 | CSV 僅對同時具有 VIEW 與 EXPORT 的目前公司用戶顯示；列表與每張詳情仍由伺服器依 VIEW 資料範圍查詢。客戶端逐頁讀取並檢查總筆數與唯一 ID，完整讀取每張已保存明細後才下載；最多 10000 明細行。公式前導字元需轉義；取消、篩選／公司改變、資料變動或任一讀取失敗不輸出部分檔。 | REQ_F4113.3.1 |
| BR-PUR-014 | 詢價只向 1～50 個不同有效供應商邀請，發送時凍結行與名單；不寄外部 email、不改庫存、不消耗請購餘量。SYS 單號與整單保存同交易，草稿軟刪不重用號碼。 | REQ_F4113.4.2～6 |
| BR-PUR-015 | 詢價來源只能是同公司已核准請購行；詢價量可重複比較，但單次不得超過目前未轉採購量。詢價沒有預留權，採購單提交時才再次驗剩餘量。 | REQ_F4113.4.2, REQ_F4113.6.3 |
| BR-PUR-016 | 報價只屬於發送時受邀供應商；詢價關閉後不收新報價。報價修訂以不可變版本保存，撤回或過期版不可決標；引用後的歷史永不覆寫。 | REQ_F4113.5.1～4 |

| BR-PUR-017 | 比價以同一詢價、同一基本單位數量和報價有效期為前提。原幣單價與依 MD 有效匯率換算的本位幣含稅總成本分欄展示；缺匯率或稅率時該報價不可排序或決標，不暗用 1:1。展示匯率日期與來源。 | REQ_F4113.6.1～2 |
| BR-PUR-018 | 決標逐行選一個有效報價並保存理由、原幣單價、稅率、匯率與本位幣比較值快照；更新以版本與唯一約束守衛，重複選同一詢價行不得覆寫。 | REQ_F4113.6.2 |
| BR-PUR-019 | 轉單只組合同一供應商已決標未轉的行，在單一 SQL 交易建立採購單草稿、來源連結及永久唯一單號；任一行衝突整批回滾，不顯示部分成功。每個已轉決標須能從保存來源讀到原採購單號，即使該單後來軟刪；成功畫面須以重讀來源核對回傳行數與單號。訂單後續提交時才按 BR-PUR-005 消耗請購量，採購入庫才經 INV 契約寫庫存。 | REQ_F4113.6.3 |
| BR-PUR-020 | VIEW／CREATE／EDIT／DELETE／SEND／CLOSE／QUOTE／COMPARE／AWARD／CONVERT 各自按 SYS 目前公司授權及資料範圍檢查；範圍外單據 404。0 筆、全部拒絕或無資料變更時不得顯示成功訊息，失敗需列明行及原因。 | REQ_F4113.4.1～6, REQ_F4113.5.1～4, REQ_F4113.6.1～3 |
| BR-PUR-021 | 詢價 CSV 按 VIEW + EXPORT 顯示；按已套用條件讀完所有分頁及每張保存詳情才下載，核對總筆數、唯一 ID、版本，最多 10000 明細行，UTF-8 BOM 並防公式執行。取消、離頁、換公司／條件、0 行、超上限、重複或任何讀取錯誤均不下載部分檔；超限及早停止後續詳情讀取。列印每次重新 GET 保存詳情，不使用舊畫面快照，列印媒體白底黑字；紙本不印受邀供應商及請購來源。 | REQ_F4113.4.1 |

  WU-PUR-005e4 契約細化：轉單只接受明確列出的 1～1000 個不同決標 ID，全部須屬同公司、同詢價、同供應商、同原幣／本位幣、相同保存匯率且未轉；不得將無效行靜默略過。訂單行複製決標的數量、原幣單價、稅率、匯率與本位幣金額快照，不以轉單日 MD 主檔重估。來源唯一連結、SYS 單號、訂單行及詢價版本在一個交易內原子提交；取消後來源證據仍保留，重轉規則待 006 決定。轉單階段不改請購已轉量或庫存。CONVERT 服務與端點已有可編譯實作；真實 SYS 發號、雙連線、回滾及 Release 全量驗收仍待補。

WU-PUR-005f1 呈現 BR-PUR-014／020 的唯讀保存資料。所有列表／詳情由後端授權與資料範圍決定；前端換公司後不可留著上一公司的詳情。空資料、無搜尋結果、載入失敗各用獨立文案，不顯示寫入成功訊息。

WU-PUR-005f3a 呈現 BR-PUR-016／020 的報價唯讀歷史：報價是否過期由 GET 回應即時計算；Withdrawn 與 Awarded 仍列入列表，全部修訂都保留原本日期、行價、幣別及稅率 ID。畫面不得把歷史價重新取整，且切換公司、篩選、頁碼時不得留下舊詳情。

WU-PUR-005e3 落地 BR-PUR-018：決標先鎖詢價表頭並確認 AWARD 動作範圍、詢價版本及 Sent 狀態，再依當日 MD 公開匯率／進項稅率快照重算選中報價行。已決標行不能覆寫，詢價表頭每次決標遞增版本；報價標記 Awarded，歷史修訂仍不可變。決標與報價狀態同一交易保存，任何不可比原因或故障不留下部分資料。轉單及請購餘量仍由 005e4／006 處理。

WU-PUR-005f3c2 展示 BR-PUR-018：畫面以 `award-context` 讀保存的理由、原幣價格、匯率有效期與本位幣含稅值；即時比價可因 MD 變動而不同，保存快照不重估。送決標時仍由後端按當日資料重驗，畫面選擇不能繞過伺服器版本／權限／不可比守衛。

WU-PUR-005d3 落地：報價首版與修訂要求與詢價完全相同的行集合；寫入時透過 MD 公開契約重驗啟用幣別與報價日有效進項稅率，舊修訂僅新增歷史、不更新。修訂須持有目前表頭版本且當前修訂未過期；整單交易失敗時不保留部分行。

WU-PUR-005d4 落地：撤回須持有目前表頭版本，僅已發送詢價的 Active、未過期報價可撤回；只改表頭為 Withdrawn，歷史修訂及行保持不變。Awarded 為決標流程後續寫入的持久狀態，修訂與撤回均拒絕；過期由 `IClock` 與目前修訂有效日計算，查詢以 `isExpired` 呈現，不新增持久狀態或背景寫入。
WU-PUR-008a25（BR-PUR-036b 修訂補充）：修訂號碼豁免前，已保存 Draft 的正規化號碼鍵必須有同公司、同供應商、同發票 ID 且未刪除的持有者紀錄。保留原號與改號均檢查此一致性；改號再對新鍵檢查其他持有者，軟刪他張仍佔號。失效持有者快照回 `PUR.INVOICE.INVALID_NUMBER_SNAPSHOT`，不產生保存意圖。SQL 鎖與唯一索引仍由 008a 落地。

WU-PUR-008a27（BR-PUR-036b 修訂補充）：保存意圖的 `NumberPersistence.ActiveKey` 是新建／修訂後必須佔用的正規鍵；`RetainedOldKey` 僅在改號時為原鍵，須作永久歷史佔用，不能因目前表頭改號或軟刪而釋放。原號修訂（含只改顯示大小寫）與新建為 null。008a 須以交易及未過濾軟刪的唯一索引保存和驗證這些鍵；此離線計畫不證明資料庫已保留。
WU-PUR-008a28（BR-PUR-036b 修訂補充）：`PurchaseInvoiceNumberConflict` 接受同一發票在同一公司／供應商下的不同正規鍵（活動鍵及歷史鍵）；本張可使用其任一鍵，其他發票對兩者均衝突。相同發票重複鍵、跨範圍持有者或非正規鍵是失效快照。此規則仍需 008a 由交易鎖內完整讀取持有者並以 SQL 唯一約束封住競態。
WU-PUR-008a29（BR-PUR-036b 持久化補充）：`pur_purchase_invoice_number_claim` 每個正規鍵一列；不過濾軟刪的 `(company_id,supplier_id,number_key)` 唯一索引永久保留活動與歷史鍵，二進位定序與離線 ordinal 鍵比較一致。改號時舊列改為非活動並新增活動列，軟刪發票不刪持有列；兩動作須在 008a 發票交易內完成。目前僅建模型與可逆 migration，未套用 SQL 或建立 HTTP 保存服務。

WU-PUR-008a30（BR-PUR-036b 寫入順序補充）：Draft 修訂的鎖內持有列須有且僅有一個與表頭舊鍵相同的活動列，且同張歷史列完整可見；不符即拒絕。改號依序停用舊鍵、啟用本張既有歷史鍵或插入新活動鍵；原號修訂零持有列變更，所有歷史鍵永久保留。只將 SQL 2601／2627 且指向公司＋供應商＋號碼鍵唯一索引的錯誤轉為 `PUR.INVOICE.NUMBER_EXISTS` 409，其餘錯誤保持原樣。此為離線計畫與分類，008a 實際寫入者須在同一交易、固定鎖序內執行並處理回滾。

WU-PUR-008a49（BR-PUR-036b 交易鎖補充）：Draft SQL session 以公司＋供應商取得交易擁有的獨佔應用鎖；15 秒未取得由 SQL 51001 轉為 `PUR.INVOICE.DRAFT_LOCK_UNAVAILABLE` 409，先回滾並釋放交易。不將 SQL 1205 或 2601 誤分類；尚無 HTTP 端點，需在 008a51 真實驗收。
WU-PUR-008a49b（BR-PUR-036d HTTP 命令補充）：`PurchaseInvoiceDraftHttpIntent` 只能由 Create／Edit 工廠形成；公司 ID 由伺服器授權上下文提供，修訂的發票 ID 由路由提供，期望版本須為正數。請求本體經 `PurchaseInvoiceDraftInput.Validate` 一次驗證後才帶入命令，避免後續端點重複組合未驗輸入。此物件不執行權限、來源、SQL 或 HTTP 驗收，008a51 必須接入並另驗這些行為。
WU-PUR-008a49c（BR-PUR-036h HTTP 組裝補充）：`PurchaseInvoiceDraftAssembly.Create(command, …)` 只使用已驗命令的服務端公司與請求副本，然後以鎖內訂單、收貨及價格來源執行既有身份／金額檢查；原始客戶端行清單後續變動不能改變快照。修訂 ID／版本由 008a51 在 SQL 保存時使用，本函式不作權威保存。
WU-PUR-008a49d（BR-PUR-036d HTTP 來源範圍補充）：命令建立時從已驗唯讀行副本產生 `ReceiptLineIds`，去重升冪且唯讀，供 008a51 的交易內來源查詢使用。原請求清單後續增刪與呼叫者嘗試修改查詢清單均不改變範圍；SQL 權威查詢尚未驗收。
WU-PUR-008a31（BR-PUR-036b 意圖接線補充）：已驗 Draft 保存意圖直接以自身公司、供應商與正規鍵產生持有列寫入計畫；新建由寫入者提供正數新發票 ID，若該 ID 已有任何持有列或本範圍鍵已被他張活動／歷史列佔用則拒絕。修訂須使用意圖保存的原發票 ID，並由 008a30 的完整持有列計畫核對唯一活動舊鍵與全部歷史鍵。離線計畫不證明 SQL 讀取完整或持久化成功。
| BR-PUR-036d | `PurchaseInvoiceDraftInput.Validate` 在來源查詢或寫入前檢查正數供應商／採購單 ID、非空業務日及三字母 ASCII 原幣代碼；原幣轉 invariant 大寫，並以 036a／036c 驗供應商發票號和整張行清單。回傳獨立、唯讀的行快照，呼叫者修改原始清單或轉型修改驗證結果均不可改變快照；任何輸入錯誤不回部分結果。這是語法邊界，不證明貨幣存在、來源已過帳、公司權限或 SQL 持久化；008a 須以權威資料重驗。 | REQ_F4113.8.2 |
| BR-PUR-036v | `PurchaseInvoiceDraftClaimTracking.Prepare` 先驗共同計畫與 DbContext 中既有持有列的追蹤身份及狀態；既有列在旗標變更前 `Attach` 以保留 EF 原始值，新增列 `Add`，偵測後改號／回用歷史鍵為 Modified、零變更歷史列為 Unchanged。若同 ID 已追蹤不同實體或列已有待處理變更，套用前拒絕。這是離線狀態準備，008a 仍須在 SQL 鎖內同交易保存。 | REQ_F4113.8.2～3 |
| BR-PUR-036w | `PurchaseInvoiceDraftTracking.Prepare` 在持有列變更前預檢共同計畫及 DbContext：新建以完整表頭和行圖標 Added；修訂只使用同參照、Unchanged、同公司與同版本的已追蹤 Draft 表頭，完整既有行須同參照且 Unchanged。修訂把保存值寫回原表頭、舊行標 Deleted、新行標 Added，避免追蹤兩個同鍵表頭；失效輸入在任何追蹤變更前拒絕。這仍非 SQL 已保存證據，008a 要處理 identity、交易與回滾。 | REQ_F4113.8.2～3 |
| BR-PUR-036x | `PurchaseInvoiceDraftSaveCoordinator` 要求保存 session 先開始交易，再於同一鎖內讀取權威來源、保存表頭和完整號碼持有列；重驗後只準備一次 EF 圖並呼叫一次 SaveChanges，確認新建 SQL IDENTITY 回填及至少一列變更才提交。任一錯誤回滾；僅永久號碼唯一索引 2601／2627 轉 409。此為離線協調契約，實際 SQL 隔離級別、鎖序、HTTP 與競態由 008a 驗收。 | REQ_F4113.8.2～3 |
WU-PUR-008a46（BR-PUR-036j 來源補充）：`pur_purchase_order`、`pur_purchase_order_line`、`pur_purchase_receipt`、`pur_purchase_receipt_line` 首次提供同模組持久化來源。讀取器只在 Draft 交易內讀同公司、同供應商訂單，依來源行 ID 升冪讀收貨身份與訂單行保存單價／稅率；沒有權威行則返回缺漏，由整單身份／價稅預檢拒絕。`Serializable` 交易及 008a44 的供應商應用鎖包住這些讀取。此時沒有建立訂單／收貨寫入端點，也沒有真實 SQL Up／Down 或競態驗收。
WU-PUR-008a47（BR-PUR-036x 接線補充）：`PurchaseInvoiceDraftSaveService` 只從服務端已驗快照傳遞公司、供應商、採購單及去重排序收貨行 ID；無效範圍不建立 session。工廠在同一 DbContext 上建立 `PurchaseInvoiceDraftLockedReader` 與 `PurchaseInvoiceDraftSqlSession`，再由協調器執行重驗、保存、提交或回滾。離線測試證明接線及次序，尚未證明 SQL 隔離、HTTP 權限或競態。
WU-PUR-008a52（BR-PUR-036x 實測補充）：新建發票的 SQL IDENTITY 尚未知，離線圖的正數預檢 ID 必須從交易鎖內已讀的持有者中選未占用值；固定常數會與舊發票 ID 相撞，把合法全新號碼錯判為失效持有者快照。SQL 保存仍由資料庫分配最終 ID；同供應商交易鎖與永久唯一索引共同保護競態及歷史鍵。
