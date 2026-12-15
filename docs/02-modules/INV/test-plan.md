# INV 測試計畫

## WU-INV-020d 已過帳異動快照 reader：WU-INV-020a 的紅燈清單

依 `myerp-test-scenarios` 按正常、邊界、重複／衝突、部分結果、權限、狀態、關聯、錯誤與檔案逐類檢查。U＝單元，I＝真實 SQL／Application／必要時 HTTP，E＝未來如有 UI 的 Playwright。本輪只有需求與測試設計，以下均 **TODO，未執行**；020a 先寫會失敗的真實 SQL 測試，再建持久化及 reader。每個 E2E 如日後建立畫面，須同時核對畫面筆數／原因與固定 cursor 來源行及資料庫異動；目前沒有 UI，故本輪無 E2E。

| Test Case ID | Related REQ_F | Category / layer | Expected | Status |
|---|---|---|---|---|
| INV-MOV-SNAP-001 | REQ_F4115.28.1, REQ_F4115.28.2 | 正常 I | 同公司兩倉、入出庫跨兩頁，`totalRows`、摘要、行內容與 SQL 已提交異動一致；重讀每頁完全相同。 | TODO |
| INV-MOV-SNAP-002 | REQ_F4115.28.1, REQ_F4115.28.2 | 正常／空集合 I | 有權且範圍內無異動時回 `Complete`、0、可驗空摘要，SCM 才可解讀為零；查詢失敗不可回同形狀。 | TODO |
| INV-MOV-SNAP-003 | REQ_F4115.28.1, REQ_F4115.28.2 | 邊界 U,I | `pageSize` 1、500 可用，0／501、空日期、倒置日期、367 日、重複／非正物料或倉庫 ID 拒絕或按契約 canonical 化；月末、跨年、閏日含兩端；六位小數與 signed direction 精確。 | TODO |
| INV-MOV-SNAP-004 | REQ_F4115.28.2 | 競態 I | 兩連線：A 讀首頁前 B 分配較小 identity 但不提交，C 提交較大 ID；A 固化後 B 才提交，舊 cursor 不含 B，新 cursor 含 B；不能用最大 ID 當提交截止。 | TODO |
| INV-MOV-SNAP-005 | REQ_F4115.28.2, REQ_F4115.28.3 | 競態／倒填 I | 兩頁之間新增、倒填日期或提交沖回，舊 cursor 各頁、count、digest 不變，下一 cursor 才含新行，且按 `(businessDate,movementId)` 重新排序。 | TODO |
| INV-MOV-SNAP-006 | REQ_F4115.28.2 | 重複／衝突 U,I | 同 cursor 同頁 token 重送冪等；跨 cursor token、改 filter 或改 pageSize 回 409，不能混頁；異動來源重放相同快照只一行，改內容仍按既有 409。 | TODO |
| INV-MOV-SNAP-007 | REQ_F4115.28.3 | 沖回／關聯 I | 有效全部及部分沖回以反方向新 Posted 行連明確原 movement ID；正負同量但非沖回不可誤判；超額、重複、他公司或不存在原行整筆回滾，原行不可改寫。 | TODO |
| INV-MOV-SNAP-008 | REQ_F4115.28.2 | 保存與到期 U,I | cursor 發出前 manifest 已提交；用 fake IClock 驗發出後 90 日邊界仍可重放、到期後回明確過期；清理不能刪有效行，SCM 已保存 manifest 不受影響。 | TODO |
| INV-MOV-SNAP-009 | REQ_F4115.28.1, REQ_F4115.28.2 | 權限 I | 匿名拒絕、缺 `INV.MOVEMENT_SNAPSHOT.VIEW` 拒絕；他公司／超物料或倉庫資料範圍在首頁及後續頁均不洩漏 count、digest、cursor 是否存在；中途撤權後禁止重放。 | TODO |
| INV-MOV-SNAP-010 | REQ_F4115.28.1, REQ_F4115.28.2, REQ_F4115.28.3 | 狀態 I | 草稿、待審、駁回、未提交、作廢但無過帳異動都不出現；已 Posted 即使 MD 引用後停用仍保留舊 cursor 與新授權查詢可見。 | TODO |
| INV-MOV-SNAP-011 | REQ_F4115.28.2 | 部分結果／全部失敗 I | 固化中斷、第二頁證據損壞、摘要不符、取消或逾時都不回 `Complete` 的部分行；若未發 cursor 無殘留可用 manifest，已發 cursor 損壞回 `ReplayUnavailable`。 | TODO |
| INV-MOV-SNAP-012 | REQ_F4115.28.2 | 錯誤 I | 400 無效篩選、409 token/filter 混用、410 過期、503 replay 缺損、500 traceId、連線逾時均有明確 errorCode；失敗不轉空結果，重試不暗中取得最新 cursor。 | TODO |
| INV-MOV-SNAP-013 | REQ_F4115.28.1, REQ_F4115.28.2, REQ_F4115.28.3 | 稽核 I | 發出、重放、拒絕及到期記 actor／公司／篩選摘要／cursor 識別／結果與 traceId，不記隱藏行值；唯讀操作不更改異動帳。 | TODO |
| INV-MOV-SNAP-014 | REQ_F4115.28.1, REQ_F4115.28.2 | 大量與上限 I | 500 行頁與多頁總數、digest 一致，10 萬異動測索引／IO 與固化記憶體上限；超服務容量明確拒絕，不可截斷並宣稱 Complete。 | TODO |

重複代碼與已軟刪代碼不適用：reader 沒有用戶輸入代碼，仍以 006 驗證來源永久鍵及 token 衝突。部分成功／全部略過不適用：純讀固定集合，011 驗不完整必須失敗。檔案空檔、格式、編碼及匯入不適用：沒有檔案輸入或匯出；批序號匯出另由 INV-RPT 案例驗收。UI 400／409／422／500／逾時提示不適用於本內部 reader；如日後公開 HTTP 與頁面，須先增加 E2E 雙斷言和三語錯誤案例。

## WU-INV-012 拆卸入庫（ADR-069；012a 草稿、012b 過帳、012c 三語頁）

依 `myerp-test-scenarios` 將正常、邊界、重複衝突、部分結果、權限、狀態、關聯、錯誤及檔案逐類列出。U＝單元，I＝真實 SQL／HTTP，E＝Playwright。012a／012b 的真實 SQL／HTTP 與 012c 的前端測試均先紅後綠；模擬 E2E 同時核對畫面與請求／回應資料。真實 SQL 過帳、成本與結存由 012b 專項驗證；真實瀏覽器與 SQL 同資料聯查仍依賴 WU-P0-015／016。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-DIS-001 | REQ_F4115.5.2, REQ_F4115.5.4 | 正常拆卸（I,E） | 一成品來源、多組件目的草稿無異動；SYS 即時與多級最終核准同交易來源 Out、組件 In、Posted，追溯行及畫面與 SQL 結存一致 | 012b 真實 SQL／HTTP 即時及 SYS 最終核准通過；012c 模擬 E2E 已驗草稿保存與刷新後 Posted；真實瀏覽器／SQL 同資料聯查仍待 P0-015／016 |
| INV-DIS-002 | REQ_F4115.5.2, REQ_F4115.5.3 | 空值、容量與日期（U,I） | 缺成品／零組件、行號重複、零或負數量／權重、超六位小數、1001 行、備註超 1000 回 400；1000 行、六位數、月底／跨年／閏日可存 | 012a 空行、零權重／數量、重複行號、超六位、1001 行、長備註及閏日已驗；012e 真實 SQL 驗負來源／組件數量與權重，最小六位及 2027-12-31／2028-01-01 保存，拒絕與草稿均零異動 |
| INV-DIS-003 | REQ_F4115.5.2, REQ_F4115.5.4 | MD 引用與關聯（I） | 他公司、已刪／停用物料或倉庫、錯倉儲位、成品同時作組件均拒絕且無異動；保存後停用引用在送審及核准重驗；已保存停用名稱仍可查看 | 012a 缺失 MD 引用與同物料拒絕；012e 真實 SQL 錯倉儲位建單拒絕、已保存組件停用／軟刪後送審拒絕且草稿及異動不變；012f 真實 HTTP 驗 SYS 核准前倉庫停用 422、決定／單據／異動維持 Pending／零寫入，恢復後同版本核准成功 |
| INV-DIS-004 | REQ_F4115.5.4 | 成本守恆（U,I） | 鎖定成品平均成本，依權重分攤四位行值且末行吸收尾差；每個六位入庫單價可重算四位行值、總入等於出；明確零成本可用，未知／未定價、精度不可表示與溢位回明確錯誤且全單回滾 | 012b 真實 SQL 權重守恆、零／未知、精度與極值溢位全單回滾通過 |
| INV-DIS-005 | REQ_F4115.5.4 | 庫存不足與整單回滾（I） | 成品量／來源批號不足、序號不存在、第二組件入庫序號衝突或寫入失敗時，SYS 決定、單據狀態、全部異動與追蹤均回滾 | 012b 成品倉不足、來源批號不足、產出序號衝突與零異動通過；012f 真實 SQL 驗不存在來源序號及第二組件 INSERT 注入故障均全單回滾、成品與組件結存不變；真實 HTTP 驗 SYS 決定回滾並可同版本重試 |
| INV-DIS-006 | REQ_F4115.5.4 | 競態與重放（I） | 雙連線爭同一來源只一張能過帳；相同來源快照重放零新增、不同快照 409，重複 SYS 核准狀態衝突；成本快照不得與並發過帳交錯 | 012b 雙連線、同／異快照、重複決定通過；012f 雙連線驗成品成本快照持鎖時外部入庫等待，拆卸先按舊平均成本過帳並提交，入庫隨後完成 |
| INV-DIS-007 | REQ_F4115.5.2, REQ_F4115.5.4 | 批號／序號（I） | 草稿可暫缺；送審缺號、模式錯或合計不符 422；成品按來源位置消耗、組件目的入庫；同單序號重複、在庫序號衝突拒絕，追溯與結存一致 | 012b 缺號、來源批號不足、在庫序號衝突與有效批序號通過；模式錯／合計不符沿用共用追蹤測試 |
| INV-DIS-008 | REQ_F4115.5.3, REQ_F4115.5.5, REQ_F4115.5.6 | 狀態與版本（I） | 舊版本 409；駁回保存意見且無異動，修訂回草稿可再送；只可軟刪草稿，待審／駁回未修訂／已過帳不可改刪 | 012b SYS 駁回、修訂回草稿、重複決定通過；012e 真實 HTTP 用唯讀者 GET 驗駁回意見、狀態及零異動 |
| INV-DIS-009 | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.4 | 權限與公司（I,E） | 匿名 401、缺動作權 403、他公司 404；列表依公司／資料範圍隔離；唯讀不能取建立選項或提交，直達路由顯示無權 | 012b HTTP 提交唯讀 403、公司與草稿既有 401／404 通過；012c 唯讀隱藏動作及直達建立 403 E2E 通過 |
| INV-DIS-010 | REQ_F4115.5.1 | 查詢、列印與 CSV（I,E） | 日期／狀態／成品篩選穩定分頁；空列表與無結果分開提示；列印及跨頁 CSV 只用已保存資料，UTF-8 且防公式字首 | 012a API 篩選／分頁通過；012c 已保存詳情列印、201 筆跨頁 CSV、亮暗空列表／無結果 E2E 通過 |
| INV-DIS-011 | REQ_F4115.5.2, REQ_F4115.5.3 | 三語介面與取消（U,E） | 亮暗建立／編輯，選項取消不改草稿、換倉清儲位、停用引用標示；禁用動作說明原因；未存離開提示，失敗不顯示成功 | 012c 建立／編輯亮暗、選項取消／換倉清儲位、停用引用標示與未存離開 E2E 通過 |
| INV-DIS-012 | REQ_F4115.5.2, REQ_F4115.5.4 | API／網絡錯誤（I,E） | 400 逐欄／行、409 版本、422 庫存／成本／追蹤、500 traceId、逾時／斷線均顯示三語可理解原因；畫面及已保存資料保持一致 | 012b HTTP 422／409／回滾通過；012c 400 逐行、409、422、500 traceId、逾時／斷線及編輯衝突保留輸入的模擬 E2E 通過 |
| INV-DIS-013 | REQ_F4115.5.2, REQ_F4115.5.4 | 零行與部分結果（U,I,E） | 零組件拒絕；拆卸整單原子，沒有部分成功／全部略過；E2E 比對全成功或全失敗訊息、單據狀態與 SQL 結存，不可對 0 筆顯示成功 | 012b 真實 SQL／HTTP 成功整單及失敗零異動通過；012c 模擬 E2E 驗草稿成功後 Posted 與拒絕後仍 Draft |
| INV-DIS-014 | REQ_F4115.5.1 | 檔案與編碼（U,E） | 此單元無匯入／附件，上傳空檔、大小、欄位不適用；CSV 匯出測逗號、換行、中文與 `=,+,-,@` 公式字首，不生成截斷檔 | 012c 201 筆跨頁 UTF-8 BOM CSV，逗號、換行、中文及四種公式字首、詳情失敗時零下載 E2E 通過 |
| INV-DIS-015 | REQ_F4115.5.1, REQ_F4115.5.5 | 審批及唯讀畫面（E） | 唯讀不見寫入動作；駁回意見及歷次審批與 API 相同；成功提示只對已保存／Posted 真實資料顯示，亮暗三語截圖檢查 | 012c 唯讀路由／按鈕、駁回意見、Posted 列表與 5.12–14 亮暗／三語截圖通過 |
| INV-DIS-016 | REQ_F4115.5.4 | 人手路徑 smoke（E） | 模組打 tag 前走 README 的預設埠 `npm start` 與 `dotnet run --launch-profile` 驗證登入；不以模擬 API 代替真實 SQL／HTTP 核准 | 待測；依賴 WU-P0-015／016 |

重複代碼／已軟刪代碼的輸入不適用：拆卸單號由 SYS 唯一產生，草稿軟刪後不重用；仍以 INV-DIS-006 驗證重放與唯一來源。批次部分成功／全部略過不適用：每張拆卸單是單一原子交易，INV-DIS-013 驗證拒絕時零異動。檔案上傳情境不適用：沒有上傳端點；CSV 匯出按 INV-DIS-010／014 驗證。資料範圍須沿用目前 INV 單據的公司與授權規則。

## WU-INV-017d 庫存報表設計（ADR-068；017a／017b／017c 已實作）

依 `myerp-test-scenarios` 分類，先固定以下案例；U＝單元、I＝真實 SQL／HTTP、E＝Playwright。017a～017c 測試先紅再實作；E2E 核對畫面筆數與模擬 API／下載檔實際列數，真實瀏覽器與 SQL 同資料聯查仍依賴 WU-P0-015／016／WU-INV-011c。唯讀報表沒有版本修改、代碼重複／已軟刪除、部分提交、檔案上傳，故 409、重複碼、匯入空檔／編碼限制不適用；已停用引用仍可查已過帳歷史。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-RPT-001 | REQ_F4115.27.1 | 正常進出存（I,E） | 開始日前入 10、期間入 3 出 4，期初 10、期間入 3、出 4、期末 9；畫面與 SQL 同公司同鍵數量一致 | 真實 SQL 與模擬 Playwright 分別通過；同資料聯查待 011c 前置環境 |
| INV-RPT-002 | REQ_F4115.27.1 | 日期邊界與精度（I） | 月底／跨年／閏日皆含頭尾；開始日以前只算期初；六位小數不丟精度，`from > to`、空日期回 400 | 六位精度、含尾日、閏日、跨年及非閏年月末 1/31→2/1 通過；日期倒置及缺任一日期 400 |
| INV-RPT-003 | REQ_F4115.27.1 | 空值、負結存與分頁（I,E） | 無異動回 0 行且不報成功；負期末照實並標異常；多頁按三鍵穩定，總數為同快照結果 | 真實 SQL 負期末／分頁、HTTP 0 行；模擬 E2E 空結果停用匯出、負期末數量與異常標籤，亮暗截圖通過 |
| INV-RPT-004 | REQ_F4115.27.1, REQ_F4115.27.2 | 併發提交及跨頁衝突（I） | 同一次報表或匯出取一致快照，提交中的異動不半途進入；不同請求重新顯示查詢時間；不可僅以 ID 高水位充當快照 | 真實雙連線驗證查詢與匯出：匯出計數後另一連線過帳，CSV 保留原快照 1，下一查詢顯示 3 |
| INV-RPT-005 | REQ_F4115.27.1 | 公司、資料範圍與權限（I,E） | 其他公司異動不進總數；缺 VIEW 回 403 並顯示無權限；適用目前公司資料範圍，不洩漏他公司鍵 | 017a 真實 SQL 公司隔離與 HTTP 401／403；017b HTTP 缺 EXPORT 403、完整 VIEW＋EXPORT 200；Playwright VIEW 無 EXPORT 隱藏動作與缺 VIEW 路由 403 |
| INV-RPT-006 | REQ_F4115.27.2 | 正常完整 CSV（I,E） | 匯出所有篩選列而非畫面一頁，UTF-8 BOM、六位數量、公式字首安全；下載列數與同快照總數一致 | 真實 SQL 2 個鍵而畫面每頁 1，CSV 2 列、BOM、六位數量；Playwright 畫面 1 列、下載檔 1 列與提示相符，缺列數標頭拒絕下載；此報表目前沒有用戶文字欄 |
| INV-RPT-007 | REQ_F4115.27.2, REQ_F4115.27.3 | 大檔、取消與全部拒絕（I,E） | 達列數上限可下載；超上限 422 且未開始輸出檔案；中斷取消 SQL 讀取，畫面顯示原因而非成功 | 通過：進出存上限 2 接受、上限 1 拒絕且 0 位元組；批號 1001 列、上限 1000 拒絕且 0 位元組；序號已取消令牌 0 位元組；兩頁 E2E 取消皆沒有下載 |
| INV-RPT-008 | REQ_F4115.27.2 | 部分結果／全部略過（U） | 不適用：此匯出為唯讀整份成功或拒絕，沒有逐行寫入、略過或部分提交；超限不得截斷 | 不適用 |
| INV-RPT-009 | REQ_F4115.27.1, REQ_F4115.27.2 | 狀態與關聯（I） | 草稿／待審不計；已過帳列即使來源主檔停用仍可由快照查出，讀取不改異動帳 | 報表只讀異動帳；過帳前 0 列、過帳後即使 MD 物料停用仍見原 2 單位、查詢前後異動列數不變；草稿／待審不寫異動帳由既有過帳測試保護 |
| INV-RPT-010 | REQ_F4115.27.1, REQ_F4115.27.2 | 400／409／422／500／逾時（I,E） | 400 欄位原因、422 超限原因、500 含 traceId、逾時可重試；409 不適用：唯讀報表沒有版本寫入衝突 | 日期 400、超限 422、缺權 403 真實 HTTP／SQL；模擬 E2E 驗日期、超限、500 traceId、斷線及逾時亮暗提示，保留重試按鈕；409 不適用 |
| INV-RPT-011 | REQ_F4115.27.3 | 批序號完整追溯（I,E） | 詳情預覽最多 1000，但完整 CSV 含第 1001 筆；順序穩定且公司與指定號碼一致，畫面顯示實際列數 | 通過：真實 SQL 詳情 1000／匯出 1001；Playwright 下載檔 1001 資料列、畫面提示 1001，序號真實匯出 1 列；排序按過帳時間／異動／追蹤 ID |
| INV-RPT-012 | REQ_F4115.27.3 | 追溯不存在、跨公司及權限（I,E） | 其他公司或不存在回 404；缺任一 VIEW／EXPORT 權限回 403，VIEW 無 EXPORT 時隱藏動作；僅 TRACKING.VIEW 可讀物料／倉庫／儲位選項 | 通過：真實 SQL 批號／序號跨公司 404；HTTP 批號缺 VIEW／EXPORT 403、全權 200、跨公司 404；TRACKING.VIEW 唯一權限下選項 200、無關庫存權限下 403；E2E 唯讀隱藏動作、缺 VIEW 路由 403，亮暗截圖已檢 |
| INV-RPT-013 | REQ_F4115.27.1, REQ_F4115.27.3 | 大量資料 SQL 計畫與 IO（I） | 10 萬異動與高頻單一批號樣本量測耗時、邏輯讀取、計畫及配置；必要索引有 migration 和回退，仍以異動帳為來源 | 通過：017a 等價聚合 SQL 10 萬筆 IO 2052→986；017c 測試批號 10,000 列追蹤表暖快取邏輯讀取 20,059→71，新覆蓋索引 migration 已在 myerp 套用；1001 列真實 EF 匯出單次 52 ms／約 1.7 MB 程序配置差值，分布與限制見 optimization-log |
| INV-RPT-014 | REQ_F4115.27.2, REQ_F4115.27.3 | 檔案格式與編碼（U,I,E） | CSV 欄位含逗號／換行／中文／`=,+,-,@` 可安全開啟且不執行公式；無上傳輸入，空檔／超大小匯入情境不適用 | 通過：進出存 BOM／欄名／六位數量；真實 SQL 批號四個公式字首、逗號／換行／雙引號及中文，序號 `@`，Playwright 下載檔列數與畫面一致；無上傳情境不適用 |
| INV-RPT-015 | REQ_F4115.27.2 | 匯出按鈕停用原因（E） | 尚未查詢或零列時明示先查詢有資料；匯出中明示先取消目前匯出，取消後回到可用狀態且沒有下載檔案；畫面提示與實際下載數一致 | 2026-12-16T00:02:21+08:00：title 與可見提示各先紅後綠，亮暗取消 2/2、進出存全檔 14/14；畫面數量 1 與模擬 API 一致、取消時下載 0；兩張匯出中截圖已檢 |


## WU-INV-013 安全庫存（ADR-067；013d／013a／013b 完成）

以下案例在 013d 固定驗收契約；013a 先寫會失敗的真實 SQL／HTTP 測試再實作，013b 先寫失敗的前端單元測試再完成頁面與 E2E。U＝單元，I＝真實 SQL／HTTP，E＝模擬 API 的 Playwright。E2E 同時斷言畫面訊息／筆數及其模擬 API 資料；真實瀏覽器與 SQL 同資料聯查仍依賴 WU-P0-015／016、WU-INV-011c，不能以模擬案例替代。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-SAF-001 | REQ_F4115.26.1, REQ_F4115.26.2 | 正常建立與低量（I,E） | 建門檻後無異動；現存 3、門檻 5，低量與建議補足 2；畫面數字、API、SQL 結存相同 | 後端真實 SQL 與模擬 E2E 分別通過；同資料聯查待 011c／P0-015／016 |
| INV-SAF-002 | REQ_F4115.26.2, REQ_F4115.26.3 | 相等、零與儲位聚合（I,E） | 兩儲位合計與門檻相等不警示；無異動現存 0 仍列低量，建議量等於門檻；批序號不重複加總 | 真實 SQL 儲位聚合／相等／零通過；模擬 E2E 核對零與相等兩列及提示 |
| INV-SAF-003 | REQ_F4115.26.1 | 數值邊界（U,I,E） | 空、0、負數、超六位小數、超 decimal(19,6) 回 400 且指出欄位；最小 0.000001 與最大可表示值可保存，無異動 | 後端上下界／前端數值單元與 0 值 E2E 通過 |
| INV-SAF-004 | REQ_F4115.26.1 | 重複與軟刪恢復（I,E） | 同公司同鍵重複有效門檻回 409；刪後再建恢復原 ID 且版本遞增，舊版本 409；畫面提示與實際筆數一致 | 真實 SQL 重複／恢復通過，模擬 E2E 版本衝突及刪除通過 |
| INV-SAF-005 | REQ_F4115.26.1 | 並發修改（I） | 兩連線以相同版本修改僅一方成功；另一方 409，最後門檻只採已提交版本 | 真實 SQL 通過 |
| INV-SAF-006 | REQ_F4115.26.1, REQ_F4115.26.2 | 權限、公司、資料範圍（I,E） | 匿名 401、缺 VIEW／EDIT 403、他公司 ID 404；列表與選項不洩漏其他公司或範圍外資料，唯讀頁無編輯入口 | 真實 HTTP、唯讀角色及無 VIEW 亮暗 E2E 通過；403 頁未送門檻 API；安全庫存 VIEW 可選倉庫但不可列全部物料／儲位 |
| INV-SAF-007 | REQ_F4115.26.1, REQ_F4115.26.3 | MD 引用與停用（I,E） | 他公司、已刪或停用物料／倉庫不能新建；保存後停用仍顯示代碼名稱及停用原因，修改被拒絕，刪門檻可操作 | 真實 HTTP 停用規則通過；模擬 E2E 顯示歷史停用名稱／原因、拒絕修改 422、容許移除 |
| INV-SAF-008 | REQ_F4115.26.2 | 篩選、排序與分頁（I,E） | 關鍵字、倉庫、低量篩選在分頁前；代碼同值依 ID 穩定排序，跨頁無重漏，`totalCount` 與實際符合筆數一致 | 真實 SQL 篩選／排序／穩定分頁通過；模擬 E2E 核對關鍵字無結果、排序／低量／倉庫參數及第 2 頁請求與畫面 |
| INV-SAF-009 | REQ_F4115.26.2, REQ_F4115.26.3 | 過帳後刷新（I,E） | 草稿／待審不影響低量；過帳出入後重新查詢顯示新現存與時間，無門檻物料不列出，查詢本身不寫異動 | 真實 SQL 已驗；過帳後真實瀏覽器刷新待 011c／P0-015／016 |
| INV-SAF-010 | REQ_F4115.26.1 | 狀態限制（I） | 門檻無審批／過帳狀態；已軟刪 ID 的修改與再次刪除回 404，重建同鍵走恢復；舊版本 409 | 真實 SQL／HTTP 通過 |
| INV-SAF-011 | REQ_F4115.26.1, REQ_F4115.26.2 | 錯誤顯示（I,E） | 400 指出數量欄、409 提示重新整理、422 說明停用引用、500 顯示 traceId、逾時／斷線可重試；失敗不顯示成功且資料未變 | 真實 HTTP 400／409／422／500、模擬 E2E 400／409／422／500／斷線／15 秒逾時通過 |
| INV-SAF-012 | REQ_F4115.26.2 | 空與無結果（E） | 未設定門檻與篩選無結果用不同三語空狀態；API 都回 0 筆，頁面不聲稱庫存安全 | 模擬 E2E 亮暗各通過；500／斷線時改顯示載入失敗 |
| INV-SAF-013 | REQ_F4115.26.1, REQ_F4115.26.3 | 部分結果與 0 筆（U,E） | 單筆寫入為全成或全敗，無部分成功；零筆變更不顯示成功；列表只讀，0 筆低量以正常空狀態呈現 | 模擬 E2E 422 前後寫入數 0、成功後 1、刪除取消後仍 1；無批次結果 |
| INV-SAF-014 | REQ_F4115.26.1 | 檔案（U） | 不適用：本單元沒有匯入、上傳或匯出檔案 API，故無檔案大小、格式及編碼路徑 | 不適用 |
| INV-SAF-015 | REQ_F4115.26.2 | 大量門檻與分批排序（I） | 超過單批 512 筆門檻時，升降冪首末頁及關鍵字無重漏，單次 MD 引用請求不超過 512 筆；查詢計畫使用公司／ID 索引，量測萬筆延遲、配置量與 SQL IO | 通過：520 筆及 10,000 筆升降冪首末頁、稀疏引用跨 MD 三頁、同物料跨倉排序、萬筆關鍵字與低量篩選；空門檻不呼叫 MD 排序。首頁最多 8 條 SQL 讀取守衛及兩表 IO 可重跑；深頁成本已量測，後續按實際負載再優化。 |

2026-10-16T11:05:40+08:00：013a 已先跑真實 SQL 紅燈（模型變更缺 migration），再新增 migration、門檻服務與受權 API。INV-SAF-001／002 的零結存、004 的軟刪恢復同 ID、005 的舊版本拒絕、006 的公司隔離及 009 的純讀無異動，已由 `SafetyStockTests` 專項 2/2 驗證部分後端路徑。上述案例其餘分支與 003／007／008／010／011 的真實 SQL／HTTP 情境仍待補測，故案例總狀態維持待測。013b 的 E2E 亦未開始。缺口明列於 `state.json.nextAction`。

2026-10-16T11:28:30+08:00：013a 續輪先以真實 SQL 紅燈確認關鍵字與排序回 400，補入 MD Contracts 已保存引用查詢後，`SafetyStockTests` 驗證物料名稱關鍵字、缺量及代碼排序在分頁前、跨頁總數、雙連線唯一鍵及版本拒絕；HTTP 驗證 401／403／404／400／409／422 與停用物料更新拒絕、刪除可行。後續補真實同時建立唯一鍵、兩儲位已過帳合計、等於門檻不警示、查詢不寫異動、數值上下界與已刪主檔拒絕。後端全量 947／947。INV-SAF-001～011 多個後端分支已通過；索引執行計畫及大量門檻代碼排序尚未量測，整體案例不宣稱完成。013b 的 E2E 尚未開始。

2026-10-16T15:41:42+08:00：接手 013a 未提交變更，新增公司／ID INCLUDE 索引與 512 筆分批代碼排序。`SafetyStockTests` 9/9，含 520 筆首末頁、低量排序及每批 MD 引用上限；SQL `SHOWPLAN_TEXT` 確認門檻分頁走 `ix_inv_safety_stock_threshold_company_id_id` Index Seek，庫存異動結存索引為 `(company_id,item_id,warehouse_id,location_id)`。此測試只證明跨批正確性，未代表大量門檻的延遲與記憶體驗收。HTTP 新增具體 400／409／422 `errorCode` 斷言；最初把 400 的常數拼錯，已依 `CommonErrorCodes.ValidationFailed` 改正後重跑。

2026-10-16T16:13:22+08:00：INV-SAF-015 關鍵字路徑先以 520 筆真實 SQL 紅燈確認單次 MD 引用達 520，分批後同案轉綠並驗證跨批 21 筆匹配及總數。另以暫時萬筆 SQL 測試量到三條查詢耗時約 0.95～1.53 秒、程序配置約 25～29 MB；詳細樣本與 SQL IO 擷取限制見 optimization-log。Release 後端全量 949/949；未新增前端功能。015 尚缺可信 SQL IO，其餘 INV-SAF-001～011 分支也待續核，不宣稱 013a 完成。

2026-10-16T16:23:20+08:00：補 INV-SAF-006／010 的真實 SQL 後端案例：已刪 ID 的再次修改／刪除均為 404，同鍵重建恢復原 ID，恢復前後他公司列表均為空；倉庫及低量篩選、建議補足、查詢不寫異動同案驗證。Release 專項 1/1、後端全量 950/950。`sqlcmd` 可輸出 `STATISTICS IO`，但本輪只在空的正式庫確認擷取方法，沒有把該 0 reads 當作萬筆 IO；仍須在具代表性資料量對實際查詢擷取 IO。013a 後端剩餘分支與查詢成本未結案。

2026-10-16T16:31:11+08:00：INV-SAF-007 補停用倉庫後歷史門檻仍可讀、修改 422、刪除可行；INV-SAF-008 補非法倉庫 ID／排序先回 400；INV-SAF-006 補 HTTP 唯讀 PUT／DELETE 403 與刪後列表 0 筆。真實 SQL 專項 12/12。`SqlConnection.InfoMessage` 在同連線直接命令可收到中文 `STATISTICS IO`，但 EF 查詢未透過該事件回報；臨時擷取程式已移除，不能聲稱代表性 SQL IO 已量測。INV-SAF-015 仍須以真實列表 SQL 取得 IO，後端 500 traceId／其餘錯誤分支仍待補；013a 不結案。

2026-10-16T16:37:50+08:00：INV-SAF-015 的 520 筆 SQL IO 擷取測試先以 EF 命令攔截器抓實際 SQL／參數，再在同資料庫新連線重放；專項 1/1，15 條門檻命令的門檻表單條邏輯讀取 3–10、物理讀取 0。這只覆蓋門檻表與暖快取 520 筆，未覆蓋 MD 引用查詢及萬筆資料；保留部分通過。正常／邊界／衝突／權限／狀態／引用／錯誤情境沿 INV-SAF-001～013；批次部分結果與檔案不適用，理由見 INV-SAF-013／014。後端 500 traceId 與其餘錯誤分支仍待補；013a 不結案。

2026-10-16T16:45:10+08:00：INV-SAF-015 新增獨立萬筆真實 SQL 量測，攔截門檻與 MD 物料引用 SQL，於同庫重放並讀取兩表 `STATISTICS IO`。代碼排序首頁 2 筆、總數 10,000，MD 每批不超過 512，專項 1/1。單次暖快取觀察值為 1,455 ms、程序累計配置 30,756,896 bytes、攔截 42 條 SQL、門檻表 197／MD 物料表 20,885 邏輯讀取；數值只作診斷樣本。正常／邊界／重複與衝突／權限／狀態／關聯／錯誤分類沿 INV-SAF-001～013，部分結果與檔案不適用的理由沿 013／014。排序仍逐批讀取 MD，關鍵字仍全候選 ID，500 traceId 待測，故 013a 不結案。

2026-10-16T17:09:32+08:00：013a 續輪先以 10,000 筆首頁 SQL 命令數 42 > 8 紅燈固定成本退化，再以 MD 受權契約伺服器端排序及搜尋改寫。重跑單次暖快取首頁 4 條命令、約 243–349 ms、配置約 1.66–2.23 MB、門檻表 140／MD 物料表 416 邏輯讀取（僅樣本，不設耗時閾值）。10,000 筆升降冪首末頁、選擇性關鍵字及低量在分頁前、520 筆關鍵字跨 200 筆 MD 頁、稀疏門檻與同物料跨倉同碼次序均過。HTTP 400 無效篩選／數量、409 過期版本、500 注入 MD 故障時含 traceId 且不洩漏例外與不改門檻亦過；首次 500 測試因第二測試 host 臨時 JWT 金鑰不同回 401，改在該 host 重新登入後通過。專項 15/15；013b 的三語畫面／逾時斷線訊息尚未開始。深頁效能仍須記錄評估。

2026-10-16T20:43:13+08:00：013a 後端驗收結案。空門檻代碼排序真實 SQL 測試先紅（多呼叫 3 頁 MD），零筆直接返回後轉綠；安全庫存專項 15/15、Release 後端全量 954/954。INV-SAF-001～011 的後端 SQL／HTTP 分支與 INV-SAF-015 已驗；涉及畫面訊息、三語、逾時／斷線及 E2E 的部分留待 013b，不把整體 INV-SAF-001～013 標為全通過。日期、批次與檔案不適用理由維持如下。

日期邊界不適用：門檻與查詢無使用者輸入業務日期；查詢時間由 IClock 產生。最大筆數由既有分頁上限約束，INV-SAF-008 驗證。沒有批次寫入 API，因此「全部略過／部分成功」不適用，INV-SAF-013 驗證原子回饋。

## WU-INV-011 組裝入庫（ADR-066；011a 草稿、011b1 估值鎖、011b2 審批過帳已驗收）

測試層級：U 單元、I 真實 SQL／HTTP、E Playwright。011d 的 DocGen.Tests 驗證來源契約；011a 的 `AssemblyDraftTests` 與 `AssemblyDraftHttpEnforcesPermissionsAndCompanyScope` 驗證草稿持久化、版本、公司隔離、主檔引用、批序號保存及基本 HTTP 權限。011b1 的 `AssemblyCostSnapshotTests` 驗證成本快照與過帳共用交易鎖。011b2 的 `AssemblyDraftTests` 擴充案例驗證即時／待審核准、成本守恆、未知／零成本、精度拒絕、批序號衝突及整單回滾；HTTP 案例驗證 SUBMIT 權限、422 與補價後成功。011c 先紅後綠：前端客戶端、建立／編輯表單、列表搜尋及安全 CSV；真實 SQL／HTTP 覆蓋單號、備註搜尋及列表成品名稱；模擬 E2E 覆蓋建立後送審、唯讀角色、三語亮暗、400／422／500 回饋；逐狀態 QA 截圖見 `tests/qa/INV/screenshots/5.9–5.11-*`。未測項保持部分通過，尤其真實多級 SYS HTTP 與人手啟動冒煙。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-ASM-001 | REQ_F4115.4.2, REQ_F4115.4.4 | 正常組裝（I） | 手動建一成品、多耗料草稿無異動；SYS 最終核准同交易各耗料 Out、成品 In，數量與來源行一致，Posted；PP BOM 不必存在 | 通過：真實 SQL 即時核准與待審 handler；HTTP 即時核准；真實多級 SYS HTTP 待模組收尾 |
| INV-ASM-002 | REQ_F4115.4.2, REQ_F4115.4.3 | 空值與容量邊界（U,I） | 缺成品、零耗料、重複行號、零／負數量、超六位小數、1001 行、備註超 1000 字回 400；合法 1000 行、六位小數及月底／跨年日期可保存 | 通過：真實 SQL／HTTP 驗證上述草稿邊界，含合法 1000 行與閏日 |
| INV-ASM-003 | REQ_F4115.4.2, REQ_F4115.4.4 | 主檔引用（I） | 其他公司、已刪、停用物料／倉庫、儲位不屬倉庫、同物料作成品及耗料，拒絕且無單據或異動；已保存後停用在送審／核准再檢查 | 部分通過：無效倉庫、同物料及回滾；其他引用與送審再檢查待補 |
| INV-ASM-004 | REQ_F4115.4.4 | 不足及整單回滾（I） | 第二個耗料不足、來源批號不足、序號不存在、成品序號已在庫，SYS 決定、單據狀態及所有異動一起回滾；沒有部分成功或全部略過提示 | 部分通過：第二耗料不足、批號不足、成品序號在庫回滾；不存在序號與 SYS 決定回滾待補 |
| INV-ASM-005 | REQ_F4115.4.4 | 並發與冪等（I） | 兩連線爭同一耗料只一方可過帳；相同來源快照重放不增異動，差異快照回 409；重複 SYS 核准回狀態衝突 | 通過：雙連線兩張組裝單爭同耗料僅一張 Posted；同來源相同快照重放不增異動，差異快照及重複 SYS handler 核准 409 |
| INV-ASM-006 | REQ_F4115.4.4 | 成本守恆（I） | 依核准時鎖定的各耗料移動平均取四位出庫行值，成品行值等於總耗料值；零成本有明確零值，未知成本拒絕，尾差與溢位不生虛構成本 | 部分通過：四位值守恆、六位單價、明確零／未知、不可表示尾差拒絕；溢位專項待補 |
| INV-ASM-017 | REQ_F4115.4.4 | 估值快照與過帳同鎖（I） | 未入庫物料快照為未知；交易持有快照鎖時，另一連線同物料過帳須等待提交；提交後可讀到明確零成本，未知與零不混同 | 通過：真實 SQL 雙連線驗證；011b2 尚須驗收消耗成本、尾差及整單回滾 |
| INV-ASM-007 | REQ_F4115.4.2, REQ_F4115.4.4 | 批序號（I） | 草稿可暫缺；送審缺少、種類不符、合計不符時 422；成品新批號與序號入庫、耗料按來源位置出庫，追溯與實際結存一致 | 部分通過：草稿保存、批號不足／成品序號衝突、改正後過帳；缺少／種類／合計及追溯查詢專項待補 |
| INV-ASM-008 | REQ_F4115.4.3, REQ_F4115.4.5, REQ_F4115.4.6 | 狀態與版本（I） | 舊版本 409；駁回無異動，修訂回草稿可再送；只有草稿可軟刪，待審／已過帳不可修改、刪除 | 通過：真實 SQL 待審／駁回／修訂／核准、舊版本、重複核准及刪除限制 |
| INV-ASM-009 | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3 | 權限／資料範圍（I,E） | 匿名 401、缺動作權限 403、他公司 404；列表按公司及資料範圍隔離；只持 VIEW 不能取得建立選項或提交 | 通過：真實 HTTP 401／403／404、公司隔離，唯讀選項端點 403、組裝 CREATE 選項端點 200；模擬 E2E 唯讀無建立／送審／刪除、路由 403 且不請求建立選項 |
| INV-ASM-010 | REQ_F4115.4.1 | 查詢與列印（U,I,E） | 日期／狀態／成品篩選與穩定分頁正確，空列表和無結果分別提示；列印及 CSV 只用已保存資料，跨頁完整且防公式注入 | 通過：真實 SQL 日期／狀態／成品／單號／備註及分頁，HTTP 批次成品名稱；模擬 E2E 空與無結果、單號／成品篩選、201 筆跨頁 CSV 逐單讀已保存明細、防公式注入，列印呼叫時包含已保存成品及耗料 |
| INV-ASM-011 | REQ_F4115.4.2, REQ_F4115.4.3 | 介面與取消（E） | 三語亮暗建立／編輯；選項取消不改草稿、換倉清儲位、已保存停用引用有標記；禁用按鈕可見原因 | 通過：建立／送審、已存停用引用、三語亮暗截圖、未儲存離開守衛；E2E 驗證取消選項不改已存倉儲、換倉清儲位且 PUT 只送新倉與 null 儲位 |
| INV-ASM-012 | REQ_F4115.4.2, REQ_F4115.4.4 | API／網絡錯誤（I,E） | 400 欄位、409 版本、422 行原因、500 traceId、逾時／斷線均顯示易懂三語訊息；失敗時畫面不顯示成功，資料無變動 | 通過：400／422 逐行欄位路徑轉三語可讀文案，常見驗證原因亦翻譯；未知伺服器原因原文可見；409、500 traceId、斷線／逾時的單元及 E2E 均核對草稿不變與亮暗截圖 |
| INV-ASM-013 | REQ_F4115.4.2, REQ_F4115.4.4 | 0 筆與部分結果（U,E） | 組裝是整單原子操作，0 行拒絕；不存在部分成功／略過路徑，畫面只報全成功或明確全失敗原因；E2E 比對訊息與列表及結存 | 部分通過：零耗料前端拒絕、建立／送審模擬 E2E 比對列表；真實 SQL／HTTP 同案例核對單據 Posted、耗料結存 0、成品結存 1；真實畫面與結存同資料聯查待 015／016 人手啟動路徑 |
| INV-ASM-014 | REQ_F4115.4.2 | 檔案（U） | 不適用：此單元沒有匯入或附件 API；CSV 僅匯出，見 INV-ASM-010 | 不適用 |
| INV-ASM-015 | REQ_F4115.4.1, REQ_F4115.4.4 | 無權與審批畫面（E） | 唯讀角色不可見提交／刪除，直接路由與 API 均拒絕；駁回理由及最新審批狀態與實際單據一致 | 通過：唯讀按鈕隱藏、建立直達路由與 API 403；真實 SYS HTTP 駁回與再送審歷史可供單據 VIEW 讀取；模擬 E2E 斷言駁回意見、歷次審批及三語亮暗畫面 |
| INV-ASM-016 | REQ_F4115.4.4 | 真實啟動冒煙（E） | 模組打 tag 前按 README 路徑啟動並驗證登入，無測試專用埠或設定；審批過帳另用真實 SQL／HTTP 測試 | 待測 |

## WU-INV-015d 跨模組過帳設計（ADR-064）

| Test Case ID | Related REQ_F | Description | Expected Result | Status |
|---|---|---|---|---|
| INV-XMOD-001 | REQ_F4115.22.4 | PUR 已核准單據多行入庫，含批號、序號與單價 | 真實 SQL 同交易寫全部 In 異動及追蹤；物料基本單位與成本快照一致 | 通過（015b：PUR 收貨 PurchaseReceiptPostingTests／PurchaseReceiptTrackingTests 真實 SQL＋SYS＋INV，多行、批號、序號與保存成本） |
| INV-XMOD-002 | REQ_F4115.22.5 | SD 已核准單據多行出庫；兩條連線爭同一結存鍵 | 真實 SQL 只容許可用量內的交易提交，Out 成本 null，無負庫存／負批序號結存 | 通過（015b：SD 出貨 SalesDeliveryCreateTransactionTests.Posting 真實 INV 出庫與庫存不足零異動；同結存鍵雙連線見 015a INV 契約 SQL） |
| INV-XMOD-003 | REQ_F4115.22.4, REQ_F4115.22.5 | 同公司同來源 ID 相同／不同內容重送，另一公司使用相同來源 ID | 相同快照 `Replayed=true` 且原異動 ID 不變；不同快照 409；公司之間隔離 | INV 契約 SQL 通過 |
| INV-XMOD-004 | REQ_F4115.22.4, REQ_F4115.22.5 | 呼叫端交易在 INV 成功後回滾，或 MD／INV 驗證失敗 | SYS 決定、來源 Posted、引用與異動全部不提交；回滾後可用同來源重試 | 通過（015b：PUR 收貨／退貨與 SD 出貨核准時 INV 故障整筆回滾後重試只過帳一次） |
| INV-XMOD-005 | REQ_F4115.22.4, REQ_F4115.22.5 | 真實 HTTP 無權、他公司、駁回、重複核准與待審明細被竄改 | 無權拒絕、他公司 404／403、駁回零異動、重複核准不新增異動；過帳只用已保存明細 | 通過（015b：PurchaseReceiptApprovalHttpTests PUR-RECV-HTTP-001／002、SalesDeliveryAuthorizedHttpTests SD-DEL-HTTP-006） |
| INV-XMOD-006 | REQ_F4115.22.4, REQ_F4115.22.5 | 收貨或出貨缺批序號、序號不在指定位置、物料停用 | 原交易拒絕且無部分過帳；問題代碼沿用 INV／MD 契約 | 通過（015b：收貨缺批序號 SUBMIT 拒絕、序號已在庫 INV 拒絕整筆回滾；物料停用後核准經真實 HTTP 422 `MD.ITEM.INACTIVE`、SYS 仍 Pending） |

015a 先寫編譯失敗的契約測試，再以真實 SQL 測試受限入口、重放、隔離、交易回滾、批序號與並發。015b（2026-11-30）已以實際 PUR／SD 單據、真實 SYS 工作流與受權 HTTP 驗收：新增 `PurchaseReceiptApprovalHttpTests`（PUR-RECV-HTTP-001 匿名 401／缺 SUBMIT 403／他公司 404 零變更；PUR-RECV-HTTP-002 提交人自批 403、駁回零異動、重複駁回 422、核准按保存成本入庫且重複核准不新增異動、待審明細被竄改與物料停用整筆回滾），其餘情境沿用 PUR 007b1／007b2／007c4 與 SD 004b1／004b2 已通過的真實 SQL／HTTP 測試。

## WU-INV-014d 估值驗收案例（014a／014b 執行）

| Test Case ID | Related REQ_F | Description | Acceptance Criteria | Status |
|---|---|---|---|---|
| INV-VAL-001 | REQ_F4115.25.1, REQ_F4115.25.3 | 期初、入庫、出庫混合 | 10 @ 2.555555 加 5 @ 4.000000 後出 3，期末 12.000000、36.4445；不改異動成本；按行四位取整，完全出庫帶走尾差 | 通過，`WeightedAverageRoundsLinesAndDrainsResidualValue` |
| INV-VAL-002 | REQ_F4115.25.1, REQ_F4115.25.3 | 跨倉調撥與盤點 | 調撥配對使公司物料總量及價值不變；有已知池值的盤盈沿用入庫前均價，盤虧按均價扣除 | 通過，`TransferIsValueNeutralAndUnknownCostIsDistinguishedFromZero` |
| INV-VAL-003 | REQ_F4115.25.2 | 無成本盤盈及零價入庫 | 無已知池值時盤盈標 `Unpriced`、金額為 NULL；明確零單價入庫仍為 `Valued`；池歸零後可由已知入庫重新估值 | 通過，`TransferIsValueNeutralAndUnknownCostIsDistinguishedFromZero` |
| INV-VAL-004 | REQ_F4115.25.1, REQ_F4115.25.2 | 公司隔離、截止與異常 | 相同物料跨公司互不影響，晚於截止時間的異動不計；負池量、調撥不配對、溢位報錯 | 通過，`CutoffAndCompanyScopeExcludeOtherMovements`、`UnpairedTransferReturnsBusinessError`、`NegativePoolAndOverflowReturnBusinessErrors` |
| INV-VAL-005 | REQ_F4115.25.1 | SQL 效能 | 100,000 筆同物料異動的實際執行計畫使用公司物料時間索引，不全表掃描；記錄 CPU、邏輯讀取與耗時 | 通過，`HundredThousandMovementsUseValuationIndex`；Index Seek；實測 4,316 ms／CPU 2,295 ms／106,274 logical reads |
| INV-VAL-006 | REQ_F4115.25.1, REQ_F4115.25.2 | HTTP 與三語介面 | 匿名／無權拒絕；他公司物料 404；僅估值權限可列物料；截止篩選、未定價空金額與零價區分、錯誤提示；三語暗色，標明暫估而非已過帳財務值 | 014b：`ValuationEndpointEnforcesPermissionCompanyAndPostingCutoff`、`ValuationService` Vitest、`inventory-valuation.spec.ts`；全量結果見 progress.md |

## WU-INV-019 介面編號一致性

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-DOC-001 | REQ_F4115.23.1, REQ_F4115.23.2, REQ_F4115.24.5 | BlueWhale 保留介面號 | 尚未完成的 5.8 Sales Outbound、5.9／5.10 Product Assembly 若被期初或追溯占用，docgen 報 `PARITY_INTERFACE_CONFLICT`；期初 View／Create 固定 5.21／5.22，追溯固定 5.23 | 通過（DocGen.Tests 保留號失敗案例先紅後綠；帶 DB docgen 0 Error，019） |
| INV-DOC-002 | REQ_F4115.23.1, REQ_F4115.24.5 | 重號與三份文件次序 | 同一介面號重複報 `DUPLICATE_ID`；SRS 4.4／4.5 與 SDS 4.2 次序不同報 `INTERFACE_ORDER` | 通過（DocGen.Tests，019） |

## WU-INV-010 盤點（ADR-062）

010d 只固定案例；010a 先把真實 SQL／HTTP 測試寫成失敗案例，再實作；010b 補前端單元測試與 Playwright。通過欄必須依實際執行結果更新。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-STK-001 | REQ_F4115.7.1 | 快照範圍與粒度 | 多倉、類別含下層、指定物料的交集正確；只收結存大於 0 的鍵，有儲位與無儲位分開；批序號按號碼記帳面；保存快照時間與最大異動 ID；建立不寫異動 | 通過（StocktakeTests，010a1） |
| INV-STK-002 | REQ_F4115.7.1, REQ_F4115.7.4 | MD、上限與範圍互斥 | 他公司或停用的倉庫／類別／物料拒絕；超過 5,000 行或 20,000 個批序號回 422 且不取號；同物料＋倉庫在另一張未結單回 `SCOPE_IN_USE`，刪除或過帳後可再建；兩條連線同時建立只有一方成功 | 通過（StocktakeTests，含雙連線，010a1） |
| INV-STK-003 | REQ_F4115.7.4 | 實盤保存 | 六位小數、0 值、序號 0／1、批序號合計等於行實盤；新增行倉庫須在範圍內，否則 `LINE_OUT_OF_SCOPE`；舊版本 409；未盤送審回 `COUNT_MISSING` | 通過（StocktakeTests 保存、驗證、版本，010a1；`SubmitRequiresDraftVersionEveryCountAndPostableVariance` 行與批序號未盤 `COUNT_MISSING`、盈虧異動上限 `TOO_MANY_LINES`，010a2） |
| INV-STK-004 | REQ_F4115.7.4, REQ_F4115.7.5 | 快照過期與重新快照 | 快照後範圍內有入庫、出庫、調撥或進出淨額為 0，送審都回 `SNAPSHOT_STALE` 並列出鍵；範圍外異動不影響；重新快照更新帳面、保留實盤、標記重盤、加入新鍵、移除帳面 0 且未盤的鍵 | 通過（StocktakeTests 重新快照，010a1；`SubmitRejectsSnapshotChangedByLaterMovementsInScopeOnly` 入、出、儲位轉移、淨額 0 皆過期並回 changedKeys，範圍外物料與倉庫不影響；HTTP 回 `changedKeys`，010a2） |
| INV-STK-005 | REQ_F4115.7.5 | 核准盈虧過帳 | 盤盈寫 In、盤虧寫 Out、差異 0 不寫；同一行可同時盤盈批號 A、盤虧批號 B；成本空；送審後才發生的異動會疊加，最終結存 = 實盤 + 送審後淨異動；全部無差異仍轉 Posted | 通過（StocktakeTests `ApprovalPostsGainAndLossPerLineOnTopOfLaterMovementsAndCannotRepeat`、過期測試末段全無差異 Posted；HTTP 真實 SYS 核准過帳，010a2） |
| INV-STK-006 | REQ_F4115.7.5 | 核准回滾 | 送審後被出庫令盤虧不足、序號已不在該位置、盤盈序號已在他處現存時回 409 `INV.SERIAL.IN_STOCK`（過帳服務既有錯誤碼）；SYS 決定、狀態與全部異動回滾 | 通過（StocktakeTests `ApprovalRollsBackWhenLaterMovementsMakeVarianceUnpostable`，010a2） |
| INV-STK-007 | REQ_F4115.7.4, REQ_F4115.7.6, REQ_F4115.7.7 | 狀態與版本 | 駁回無異動，修訂後回草稿可再送審；只有草稿可軟刪除並釋放範圍；待審及過帳不能編輯、刷新或刪除 | 通過（StocktakeTests 狀態限制、駁回修訂回草稿、刪除釋放範圍，010a1；`RejectionWritesNothingAndRevisedStocktakeCanBeResubmitted`，010a2） |
| INV-STK-008 | REQ_F4115.7.5 | 冪等與重複審批 | 相同來源與內容重放只回原異動，內容不同 409；重複 SYS 決定不再寫異動 | 通過（StocktakeTests 過帳後重複核准 409 `APPROVAL_STATE_CHANGED`、同來源不同內容 `INV.POSTING.CONFLICT`、異動數不變；過帳服務相同內容重放見 TransferTests，010a2） |
| INV-STK-009 | REQ_F4115.7.1, REQ_F4115.7.3 | HTTP 權限、分頁與公司隔離 | 無權限 403；列表與詳情只見目前公司；別公司 ID 404；欄位與排序錯誤 400 | 通過（OtherReceiptApiTests 盤點 API，010a1；`StocktakeSubmitReportsStaleKeysAndSysApprovalPostsVariance` submit 403、variance 401／VIEW 200，010a2） |
| INV-STK-010 | REQ_F4115.7.2 | 盈虧差異報告 | 類型 Gain／Loss／Match／Uncounted 判定正確，總盤盈、總盤虧數量與行數正確，`differenceOnly` 篩選正確，報告只讀已保存資料 | 通過（StocktakeTests 未盤／同行盤盈盤虧／合計與篩選，HTTP `differenceOnly`，010a2） |
| INV-STK-011 | REQ_F4115.7.1, REQ_F4115.7.2, REQ_F4115.7.3, REQ_F4115.7.4, REQ_F4115.7.5, REQ_F4115.7.7 | 三語頁與 E2E | 範圍查詢、實盤輸入與即時差異、新增行、過期時重新快照、送審、列表與差異報告、權限、暗色、列印、安全 CSV；真實 API 冒煙依第 19 節門檻 | 通過：服務 Vitest 4；模擬 E2E 7（零實盤、過期異動鍵、重新快照、實地行、批序號、報告／跨頁安全 CSV／暗色、唯讀權限）。後端 SQL／HTTP 案例 INV-STK-001～010 另列；模組結案前跑第 19 節真實 API 冒煙。 |

## WU-INV-009 庫存調撥（ADR-061）

009d 固定案例；009a 已先寫真實 SQL／HTTP 失敗測試再實作，009b 補前端單元與 Playwright。後端案例由 `TransferTests` 與 `OtherReceiptApiTests.TransferApiEnforcesPermissionsAndCompanyScope` 驗證。

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-TRF-001 | REQ_F4115.6.2, REQ_F4115.6.4 | 跨倉及同倉不同儲位調撥 | 建草稿不改結存；最終核准後每行同來源產生一出一入，兩端數量相等、全公司總量不變 | 通過（TransferTests，009a） |
| INV-TRF-002 | REQ_F4115.6.2 | 兩側 MD 與相同結存鍵 | 他公司／停用／錯倉儲位拒絕，來源目的完全相同回 400；同倉不同儲位可建立，拒絕時無引用或單據 | 通過（TransferTests，含 SQL 約束，009a） |
| INV-TRF-003 | REQ_F4115.6.4 | 來源不足及雙連線爭用 | 單行不足與多行其中一行不足均回 422，SYS 決定與全部異動回滾；並發只一方可耗用同一份庫存 | 通過（TransferTests，009a） |
| INV-TRF-004 | REQ_F4115.6.4 | 批號與序號搬遷 | 批號可依數量搬遷，序號從來源變為目的；兩側 tracking 與數量完全配對，追溯只列目的為現存；來源無該批序號全退 | 通過（TransferTests，009a） |
| INV-TRF-005 | REQ_F4115.6.3, REQ_F4115.6.5, REQ_F4115.6.6 | 狀態／版本 | 駁回無異動且修訂可再送審；舊版本 409；僅草稿可軟刪，待審與過帳不可編輯或刪除 | 通過（TransferTests，009a） |
| INV-TRF-006 | REQ_F4115.6.1, REQ_F4115.6.2 | HTTP 權限、分頁與公司隔離 | 無權限 403；列表與詳情只見目前公司；別公司 ID 404；欄位及排序錯誤 400 | 通過（OtherReceiptApiTests，009a） |
| INV-TRF-007 | REQ_F4115.6.4 | 冪等重放與重複審批 | 相同過帳來源與內容重放只回原異動，不同內容 409；重複 SYS 決定不再寫異動 | 通過（TransferTests，009a） |
| INV-TRF-008 | REQ_F4115.6.2, REQ_F4115.6.4 | 批序號及數量邊界 | 六位精度、最多 1000 行、10,000 追蹤項、序號跨行重複、缺少或合計不等；錯誤不取號／不過帳 | 通過（TransferTests，009a） |
| INV-TRF-009 | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.4 | 三語頁與 E2E | 列表／建立／駁回編輯、權限、暗色、批序號欄、列印、篩選安全 CSV；真實 API 冒煙依第 19 節門檻 | 通過（009b：`transfer.service.spec`、`transfer-form.spec`、`transfer-page.spec` 共 11 個 Vitest；`inventory-transfer.spec.ts` 5 個 Playwright。未改啟動方式／proxy／路由前綴，19.5 不要求真實 API 冒煙，留待 INV 模組完成前執行） |


| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-LOT-001 | REQ_F4115.24.1, REQ_F4115.24.3 | 批號入庫與按儲位出庫 | 首次入庫建立批號與日期，大小寫／空白不同視為同批號；按儲位加總；他儲位無該批號、未知批號、超量都回 `INV.LOT.INSUFFICIENT` 且不寫異動 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-002 | REQ_F4115.24.1 | 批號日期一致 | 既有批號提供不同有效期限、同一來源兩行同批號日期不同都回 `INV.LOT.ATTRIBUTE_MISMATCH`；省略日期可沿用 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-003 | REQ_F4115.24.2, REQ_F4115.24.3 | 序號在庫唯一 | 在庫序號（不分大小寫）再入庫 409 `INV.SERIAL.IN_STOCK`；未知或不在該儲位的序號出庫 `INV.SERIAL.NOT_AVAILABLE`；同來源調撥可行；出庫後可再入庫 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-004 | REQ_F4115.24.4 | 追蹤方式檢查 | None 帶批號、批號／序號種類不符、序號物料小數數量回 400；缺少或合計不符回 422 `INV.TRACKING.REQUIRED`；無任何寫入；None 物料小數數量仍可過帳 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-005 | REQ_F4115.24.4 | 批序號格式 | 14 組：擇一、空白、長度、數量、精度、序號數量、行內重複、混用、日期用於出庫／序號、有效期限早於生產日期、跨行重複序號，都回 400 且無引用 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-006 | REQ_F4115.24.4 | 冪等重放含批序號 | 行序、批序號順序、大小寫、數量小數位不同仍重放原異動；改批號數量或序號回 `INV.POSTING.CONFLICT` | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-007 | REQ_F4115.24.2 | 並發序號入庫 | 雙連線入庫同一序號，第二方等待鎖後回 409，只有一筆序號與明細 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-008 | REQ_F4115.24.1 | 並發首次建立批號 | 雙連線首次入庫同批號，第二方等待後沿用同一批號，兩筆結存正確 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-009 | REQ_F4115.24.3 | 不可改寫與公司隔離 | 直接 UPDATE／DELETE 批序號明細被 trigger 拒絕；他公司看不到批號與明細 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-010 | REQ_F4115.24.4 | 不追蹤物料回歸 | 既有異動帳、其他入庫／出庫、期初、HTTP 測試（None 物料）行為不變，重放仍比較成功 | 通過（StockLedgerTests、OtherReceipt／OtherIssue／OpeningStock 既有測試，008b） |
| INV-LOT-011 | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.4 | 其他入庫採集 | None 物料帶批號 400；草稿缺序號可保存、送審 422 且未送 SYS；整組替換後送審、SYS 核准過帳建立批號／序號；詳情依輸入順序；在庫序號再入庫 409 並回滾 | 通過（OtherReceiptTests，008b） |
| INV-LOT-012 | REQ_F4115.24.5, REQ_F4115.24.6 | 追溯查詢 | 批號列表結存、在庫篩選、關鍵字；批號各儲位結存與歷史；序號在庫狀態與出入歷史；他公司 404；itemId=0 400 | 通過（LotSerialTrackingTests，008b） |
| INV-LOT-016 | REQ_F4115.24.1 | 拒絕帶來源行號（BR-INV-069） | 只有第 3 行不足 → lineNo 3；同鍵兩行合計不足 → lineNos 2,4（另一鍵的行不列）；不存在批號、同批號兩行合計不足（1,2）、序號不在庫、追蹤不完整、入庫序號已在庫（409，入庫行）；全部不寫異動 | 通過（LotSerialTrackingTests.RefusalsNameTheSourceLines，WU-SD-004c2b2d） |
| INV-LOT-013 | REQ_F4115.24.3, REQ_F4115.24.4 | 其他出庫核對 | 出庫批號帶日期 400；缺批號送審 422；批號不足 `INV.LOT.INSUFFICIENT`、未知序號 `INV.SERIAL.NOT_AVAILABLE`；成功過帳後批號結存與序號狀態正確 | 通過（OtherIssueTests，008b） |
| INV-LOT-014 | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.4 | 期初採集 | 預覽逐行 `INV.TRACKING.REQUIRED`／`INV.TRACKING.MODE_MISMATCH`；提交建立批號（含生產日期）與序號；相同請求重送；序號不同回 409 | 通過（OpeningStockTests，008b） |
| INV-LOT-015 | REQ_F4115.24.4, REQ_F4115.24.5, REQ_F4115.24.6 | HTTP 追溯與權限 | 期初經 HTTP 帶字串數量批號；只有 INV.INVENTORY.VIEW 不可查追溯（403）；列表、追溯、跨公司 404、400；缺批號期初 422 | 通過（OtherReceiptApiTests，008b） |
| INV-LOT-UI-001 | REQ_F4115.24.1, REQ_F4115.24.2, REQ_F4115.24.4 | 批序號表單 | 批號多列合計、序號多行貼上、精確六位小數與重複號碼檢查；三種單據送出 `tracking[]` 且數量保留字串 | 通過（Vitest tracking.spec、Playwright inventory-tracking.spec，008c） |
| INV-LOT-UI-002 | REQ_F4115.24.5, REQ_F4115.24.6 | 追溯介面 | 批／序號分頁、物料與在庫篩選、詳情位置與歷史截斷提示；三語與暗色可讀 | 通過（Playwright inventory-tracking.spec，008c） |
| INV-LOT-UI-003 | REQ_F4115.24.5 | 追溯權限 | 無 `INV.TRACKING.VIEW` 時選單不顯示、直接路由轉 403 | 通過（Playwright inventory-tracking.spec，008c） |
| INV-OPN-001 | REQ_F4115.23.2 | 預覽逐行錯誤 | 物料／倉庫不存在、物料停用、儲位不屬倉庫、批次內重複各回對應欄位與錯誤碼；合計含全部行；無批次、引用或異動 | 通過（OpeningStockTests，007a） |
| INV-OPN-002 | REQ_F4115.23.3, REQ_F4115.23.4 | 提交、重送、衝突與重複期初 | `OPENING_STOCK` 入庫含單價，結存正確；同鍵同內容回原批次不再入庫；內容不同 409；新鍵重複登記 422 不留資料 | 通過（OpeningStockTests，007a） |
| INV-OPN-003 | REQ_F4115.23.3 | 啟用日期規則 | 晚於今天回 400；晚於既有異動回 `AFTER_MOVEMENT`；等於最早異動日期可提交 | 通過（OpeningStockTests，007a） |
| INV-OPN-004 | REQ_F4115.23.2, REQ_F4115.23.3 | 格式錯誤 | 請求鍵、日期、備註、行數、行號、ID、數量／單價精度與千行金額上限，預覽與提交都回 400 且不寫資料 | 通過（17 組資料列，含結尾換行請求鍵，007a） |
| INV-OPN-005 | REQ_F4115.23.1, REQ_F4115.23.4 | 並發、公司隔離與資料庫防線 | 雙連線不同請求鍵登記同一結存鍵只一方成功；他公司看不到；直接插入重複結存鍵（含 NULL 儲位）被唯一索引拒絕 | 通過（OpeningStockTests，007a） |
| INV-OPN-006 | REQ_F4115.23.1, REQ_F4115.23.2, REQ_F4115.23.3, REQ_F4115.23.4 | HTTP 權限與流程 | 未登入 401、只有 VIEW 不可預覽／提交；預覽、201 提交、200 重送、409、422、列表篩選、詳情與跨公司 404 | 通過（OtherReceiptApiTests，007a） |
| INV-OPN-007 | REQ_F4115.23.1, REQ_F4115.23.2, REQ_F4115.23.3 | 三語介面與 E2E | 批次輸入、預覽錯誤顯示、提交／重送、列表、列印／匯出、暗色與權限 | 通過（Vitest opening-stock.service／form 8 個；Playwright opening-stock.spec 4 個，007b） |
| INV-QRY-001 | REQ_F4115.1.1 | 真實 SQL 多公司、多儲位、正負異動與分頁 | 只列目前公司非零結存；篩選與總數、分頁一致；數量保留六位 | 通過（StockLedgerTests，006a） |
| INV-QRY-002 | REQ_F4115.1.2 | 真實 SQL 日期、方向、儲位與公司篩選 | 明細按業務日期及 ID 穩定分頁，來源與代碼快照正確，跨公司不可見 | 通過（StockLedgerTests，006a） |
| INV-QRY-003 | REQ_F4115.1.1, REQ_F4115.1.2 | 非法參數與 API 權限 | 參數回 400；兩端點各只接受其 VIEW 權限 | 通過（OtherReceiptApiTests，006a） |
| INV-QRY-004 | REQ_F4115.1.1, REQ_F4115.1.2 | 三語頁、列印、CSV 匯出及權限 | 三語與暗色可用，CSV 依篩選且防公式注入 | 通過（stock-query.service.spec 2、stock-query.spec Playwright 6，006b） |


| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-BASE-001 | REQ_F4115.21.1 | 模組、Contracts 與權限目錄 | 組合根載入兩個組件，模組代碼 INV，所有權限只屬 INV | 通過（架構測試） |
| INV-BASE-002 | REQ_F4115.21.1, REQ_F4115.21.2 | 跨公司及非法單據狀態轉換 | 跨公司、重複核准拒絕；合法草稿送審及核准成功 | 通過（架構測試） |
| INV-BASE-003 | REQ_F4115.21.1, REQ_F4115.22.3 | SQL 公司隔離 | 異動與結存跨公司不可見；跨公司引用寫入拒絕 | 通過（StockLedgerTests） |
| INV-REF-001 | REQ_F4115.21.3 | MD 引用驗證及共享鎖 | 缺少物料／儲位回 404；保存交易期間排他鎖不可取得；提交後可取得 | 通過（SQL 整合） |
| INV-REF-002 | REQ_F4115.21.3 | 儲位刪除排他鎖 | 刪除交易持有 `md_warehouse` 排他鎖直到提交 | 通過（SQL 整合） |
| INV-REF-003 | REQ_F4115.21.3 | MD 刪除與 INV 實際寫入並發 | 寫入先提交則刪除 409；刪除先提交則寫入 404；無懸空引用 | 通過（SQL 整合，兩種重疊交易）；2026-10-13 全量後端 773/773 |
| INV-LED-001 | REQ_F4115.22.1, REQ_F4115.22.3 | 入庫、出庫與結存 | 來源快照、六位數量、分儲位結存正確 | 通過（SQL 整合） |
| INV-LED-002 | REQ_F4115.22.1 | 相同與不同內容重送 | 相同回既有 ID，不同回 409，未增加異動 | 通過（SQL 整合） |
| INV-LED-003 | REQ_F4115.22.2 | 不足庫存與部分寫入 | 全部回滾，引用及異動均無殘留 | 通過（SQL 整合） |
| INV-LED-004 | REQ_F4115.22.2 | 同交易轉倉 | 借出／借入同時成功，總量守恆 | 通過（SQL 整合） |
| INV-LED-005 | REQ_F4115.22.2 | 並發出庫 | 同一結存鍵不能超賣 | 通過（SQL 雙連線整合） |
| INV-LED-006 | REQ_F4115.22.2 | 呼叫端交易回滾 | 異動與引用均撤銷，來源可重新過帳 | 通過（SQL 整合） |
| INV-LED-007 | REQ_F4115.22.3 | 異動帳不可改寫 | 原生 SQL UPDATE／DELETE 被 trigger 拒絕 | 通過（SQL 整合） |
| INV-LED-008 | REQ_F4115.22.1, REQ_F4115.22.2 | 非法輸入 | 方向、數量精度、極小值、成本與來源行重複均拒絕 | 通過（14 組 SQL 整合資料） |
| INV-REC-001 | REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.6 | 草稿建立、編輯及刪除 | 單號唯一、明細整組替換、版本衝突 409；無庫存異動；只准草稿軟刪除 | 通過（OtherReceiptTests.DraftsAreNumbered…，2026-10-13 WU-INV-004a） |
| INV-REC-002 | REQ_F4115.2.2, REQ_F4115.2.3 | 非法明細與引用 | 空明細、重複行號、負數／超精度、超額、跨公司或不相符儲位拒絕，無部分保存且不取號 | 通過（13 組資料列 + 表頭／行數 + 引用案例） |
| INV-REC-003 | REQ_F4115.2.4, REQ_F4115.2.5 | 立即核准與多級審批 | SYS 結果與單據狀態、異動帳同交易；駁回不過帳，修訂後可重送 | 通過（服務層立即核准／處理器／駁回重送 + OtherReceiptApiTests 經真實 SYS 審批 API 核准後過帳） |
| INV-REC-004 | REQ_F4115.2.4 | 核准重送、失敗回滾與並發 | 重送只過帳一次；無效主檔或過帳失敗回滾 SYS 決定與單據；不能併發改寫已送審明細 | 通過（重複處理 409、停用物料回滾、雙連線編輯／送審只一方成功） |
| INV-REC-005 | REQ_F4115.2.1, REQ_F4115.2.6 | 公司隔離與權限 | 列表、詳情只見目前公司；無權限 403；非草稿刪除拒絕；缺單號規則 422 不留資料 | 通過（API）；列印／匯出待 004b 隨 INV-REC-006 驗證 |
| INV-REC-006 | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.4, REQ_F4115.2.5, REQ_F4115.2.6 | 三語介面與 E2E | 建立、查看、編輯、提交、列印／匯出，在亮暗主題與三語下可用；SYS 審批由 INV-REC-003 真實 API 驗證 | 通過：Vitest API 契約 2、Playwright 模擬 API 4（建立／送審、唯讀、駁回修訂／列印／匯出、三語／暗色）；後端 SYS 審批見 INV-REC-003；2026-10-13 |
| INV-ISS-001 | REQ_F4115.3.2, REQ_F4115.3.4 | 無庫存時送審立即核准 | 回 `INV.STOCK.INSUFFICIENT`，單據仍草稿，無出庫異動 | 通過（OtherIssueTests，真實 SQL） |
| INV-ISS-002 | REQ_F4115.3.4 | 入庫後核准出庫及重送 | 結存按出庫量減少，異動成本留空，重送不再扣庫存 | 通過（OtherIssueTests，真實 SQL） |
| INV-ISS-003 | REQ_F4115.3.4 | 同公司同結存鍵兩張單並發出庫 | 只有一張過帳，另一張不足庫存，最終結存非負 | 通過（OtherIssueTests，雙連線真實 SQL） |
| INV-ISS-005 | REQ_F4115.3.2 | 千行極大估算金額 | 回 `lines` 驗證錯誤，不發生 decimal 溢位、取號或資料寫入 | 通過（OtherIssueTests） |
| INV-ISS-004 | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.4, REQ_F4115.3.5, REQ_F4115.3.6 | 三語介面與 E2E | 建立／修訂／查看／送審、庫存不足提示、列印／匯出、暗色模式與權限 | 通過：Vitest 2、Playwright 5（含庫存不足保留草稿）；後端 SYS 審批見 INV-ISS-001～003；2026-10-13 |
# WU-INV-016d 選擇資料驗收（016a 後端、016b1 前端選項入口完成；016b2 表單接入待執行）

| Test Case ID | Related REQ_F | Case | Expected | Status |
|---|---|---|---|---|
| INV-SEL-001 | REQ_F4115.20.1, REQ_F4115.20.2 | 真實 SQL 搜尋與分頁 | 代碼／名稱搜尋、代碼加 ID 穩定分頁；物料回傳追蹤模式；停用、刪除與他公司主檔不列出 | 通過：InventorySelectionOptionsTests，2026-10-14T16:11:21+08:00 |
| INV-SEL-002 | REQ_F4115.20.2 | 儲位父倉庫 | 只列所選啟用倉庫的儲位；不存在、停用或他公司倉庫無資料且不洩漏 | 通過：InventorySelectionOptionsTests，2026-10-14T15:31:33+08:00 |
| INV-SEL-003 | REQ_F4115.20.1, REQ_F4115.20.2 | HTTP 權限 | 未登入 401；只有單據 CREATE／EDIT 可查；只有 INV VIEW 或 MD VIEW 不可查；持 INV 權限但無 MD VIEW 可查 | 通過：OtherReceiptApiTests.SelectionOptionsRequireDocumentEditPermissionWithoutMdView，2026-10-14T15:31:33+08:00 |
| INV-SEL-004 | REQ_F4115.20.3 | 選擇框狀態 | 搜尋重設頁碼、快速切換忽略舊結果、確認套用、取消／Esc 不改草稿；換倉庫清空儲位 | 通過：共用框、其他入庫／出庫、調撥／期初、盤點 Vitest／E2E |
| INV-SEL-005 | REQ_F4115.20.1, REQ_F4115.20.2, REQ_F4115.20.3 | 三語與暗色 E2E | 建立與編輯單據能以物料／倉庫／儲位選擇框完成選取；三語文字和暗色可讀；無權限者進不了表單 | 通過：b2 七張、b3 九張、盤點六張截圖與 E2E；唯讀路由保護 |
| INV-SEL-006 | REQ_F4115.20.1, REQ_F4115.20.2 | 選後停用及歷史顯示 | 選後 MD 停用，保存／送審仍由 MD guard 拒絕；既有已保存停用引用可辨識，但新選項不再列出 | 通過：b1 SQL／HTTP，其他入庫／出庫、調撥、盤點停用引用與保存拒絕 E2E |

016a 完成 INV-SEL-001～003；016b2b1 完成歷史資料的受權讀取契約。016b2b2 完成其他入庫／出庫，016b2b3 完成調撥／期初，016b2b4 完成盤點；INV-SEL-004～006 結案。

### WU-INV-016b2b4 盤點選擇情境（2026-10-15T14:51:27+08:00）

| ID | 類別 | 需求 | 層級 | 情境與預期 | 結果 |
|---|---|---|---|---|---|
| INV-SEL-B4-001 | 正常 | REQ_F4115.20.1–3 | U、E | 建立範圍跨頁多選倉庫／物料；實地新增行單選物料、範圍內倉庫及儲位，保存 ID 與畫面一致，無 MD 三類全量預載 | 通過：stocktake-selection、inventory-stocktake |
| INV-SEL-B4-002 | 邊界 | REQ_F4115.20.2–3 | U、E | 多選框可確認清空全部選擇；空範圍阻止建立；取消／Esc 不改草稿；無倉庫不能選儲位；換倉清儲位，追蹤模式由選中物料決定 | 通過：stocktake-selection、inventory-stocktake |
| INV-SEL-B4-003 | 重複與衝突 | REQ_F4115.20.3 | U、E | 快速搜尋忽略舊結果，公司或倉庫切換後舊選項結果不覆寫；版本 409 保留草稿 | 通過：共用框、stocktake-selection；版本由既有盤點測試覆蓋 |
| INV-SEL-B4-004 | 部分結果 | REQ_F4115.20.3 | U | 範圍多選只在確認後整批套用；取消／Esc 零筆變更。部分成功／全部略過／全部失敗不適用：選項操作未寫資料 | 通過：stocktake-selection、inventory-stocktake |
| INV-SEL-B4-005 | 權限 | REQ_F4115.20.1–2 | I、E | INV CREATE／EDIT 才可讀選項，唯讀不可進建立／實盤頁；無 MD.ITEM_CATEGORY.VIEW 時仍可用倉庫／物料建立，分類顯示權限提示 | 通過：016a HTTP、stocktake-selection、唯讀 E2E |
| INV-SEL-B4-006 | 狀態與關聯 | REQ_F4115.20.1–3 | U、E | 已存停用引用可識別，不出現在新選項；重新快照引入新行後補名稱；選後停用由 MD guard 在保存時拒絕，畫面顯示原因並保留輸入；非草稿仍由後端拒絕 | 通過：stocktake-selection、inventory-stocktake；狀態沿 INV-STK 測試 |
| INV-SEL-B4-007 | 錯誤 | REQ_F4115.20.1–3 | U、E | 400／409／422、500／逾時及網絡錯誤交共用錯誤處理；停用物料／分類顯示三語具體原因與可重試草稿 | 通過：stocktake.service、inventory-stocktake；通用錯誤沿共用 E2E |
| INV-SEL-B4-008 | 檔案 | REQ_F4115.20.1–3 | — | 不適用：選擇框與盤點表單不匯入檔案 | 不適用 |

### WU-INV-016b2b3 調撥／期初表單選擇情境（2026-10-14T20:43:38+08:00）

| ID | 類別 | 需求 | 層級 | 情境與預期 | 結果 |
|---|---|---|---|---|---|
| INV-SEL-B3-001 | 正常 | REQ_F4115.20.1–3 | U、E | 調撥與期初用 INV 分頁框確認選物料／倉庫／儲位；實際保存／預覽 ID 與畫面一致，表單不預載 MD 主檔 | 通過：transfer-opening-selection、inventory-transfer／opening-stock E2E |
| INV-SEL-B3-002 | 邊界 | REQ_F4115.20.2–3 | U、E | 未選倉庫不能選儲位；取消／Esc 不改草稿；調撥來源與目的各自清對應儲位，另一側保持；換物料清批序號，同物料重選保留 | 通過：transfer-opening-selection；共用框取消／Esc 測試 |
| INV-SEL-B3-003 | 重複與衝突 | REQ_F4115.20.3 | U | 快速搜尋舊請求由共用框忽略；選儲位後換倉庫，舊選擇結果不覆寫；公司切換後舊單據與選項結果不覆寫 | 通過：共用框、transfer-opening-selection |
| INV-SEL-B3-004 | 部分結果 | REQ_F4115.20.3 | U | 單選框不批次修改；部分成功、全部略過不適用；取消是零筆草稿變更 | 通過：transfer-opening-selection；共用框取消測試 |
| INV-SEL-B3-005 | 權限 | REQ_F4115.20.1–2 | I、E | 只有單據 CREATE／EDIT 可讀選項，唯讀不能進建立頁；跨公司隔離；已存引用限單據 VIEW | 通過：016a／b1 HTTP；transfer／opening-stock 唯讀 E2E |
| INV-SEL-B3-006 | 狀態與關聯 | REQ_F4115.20.3 | U、E | 調撥已存停用引用有代碼、名稱與停用標記但不再列於新選項；編輯受 MD guard 拒絕並保留草稿；期初一經過帳無編輯頁 | 調撥顯示 U 通過；MD guard 共用後端及 b2 E2E 通過；期初不適用編輯 |
| INV-SEL-B3-007 | 錯誤 | REQ_F4115.20.3 | U、E | 400／409／422／500／逾時沿共用錯誤攔截與既有單據測試顯示；MD 停用拒絕顯示三語原因；選項查詢失敗留在彈窗重試 | 共用框、既有調撥／期初 E2E 及 b2 guard 測試通過 |
| INV-SEL-B3-008 | 檔案 | REQ_F4115.20.1–3 | — | 不適用：選擇框與兩張表單不接收檔案 | 不適用 |

### WU-INV-016b2b2 情境（2026-10-14T20:18:15+08:00）

| ID | 類別 | 對應需求 | 層級 | 情境與預期 | 結果 |
|---|---|---|---|---|---|
| INV-SEL-B2-001 | 正常 | REQ_F4115.20.1–3 | U、E | 其他入庫／出庫以受權分頁選項選物料、倉庫、儲位；確認後才寫入草稿，保存實際 ID 與畫面一致，沒有 MD 全量預載 | 通過：other-selection-form、other-receipt／other-issue E2E |
| INV-SEL-B2-002 | 邊界 | REQ_F4115.20.2–3 | U、E | 未選倉庫時儲位停用並說明；取消／Esc 保留空值；同物料重選保留批序號，換物料清空；換倉庫清儲位，舊儲位回應不覆寫 | 通過：other-selection-form、other-receipt E2E |
| INV-SEL-B2-003 | 重複與衝突 | REQ_F4115.20.3 | U | 搜尋／分頁的舊請求由共用選擇框取消；已存引用慢於新選項返回仍保留新值；公司切換後舊回應不覆寫 | 通過：shared-ui、other-selection-form（公司切換防護按 revision 審查） |
| INV-SEL-B2-004 | 部分結果 | REQ_F4115.20.3 | U | 單選框不批次修改；部分成功、全部略過不適用，取消等同零筆草稿變更 | 通過：取消／Esc E2E |
| INV-SEL-B2-005 | 權限 | REQ_F4115.20.1–2 | I、E | 未登入、單據無 CREATE／EDIT、跨公司選項受 016a API 保護；唯讀者無法進建立頁；已存引用限單據 VIEW／公司 | 通過：016a／b1 SQL／HTTP；other-receipt／issue 唯讀 E2E |
| INV-SEL-B2-006 | 狀態與關聯 | REQ_F4115.20.3 | U、E | 已存停用物料／倉庫／儲位保留代碼與名稱及停用標記，不可從啟用選項新選；保存由 MD guard 回 422 及具體原因，草稿不消失 | 通過：other-selection-form、other-receipt E2E |
| INV-SEL-B2-007 | 錯誤 | REQ_F4115.20.3 | U | 400／409／500／逾時沿用共用 API 提示；422 停用引用用 MD 錯誤碼三語提示；選項查詢失敗顯示共用對話框錯誤 | 通過：shared-ui、other-selection-form、other-receipt E2E；其他錯誤在既有單據案例 |
| INV-SEL-B2-008 | 檔案 | REQ_F4115.20.1–3 | — | 不適用：選擇介面與表單不接收檔案 | 不適用 |

## WU-SD-008a3 銷退入庫（ADR-188，真實 SQL `SalesReturnInventoryPostingTests`）

| Test Case ID | Related REQ_F | Description | Expected Result | Status |
|---|---|---|---|---|
| INV-SRET-001 | REQ_F4115.22.6 | 正常＋冪等：10@2、10@4、出 4、再 10@9 後退回兩行（2＋1） | 無交易 `TRANSACTION_REQUIRED`；成功 In 兩筆、單價 3、行號升冪；結存 29、估值 147.0000；相同快照重放 `Replayed` 且 ID 不變；不同數量 409 不新增 | 通過 |
| INV-SRET-002 | REQ_F4115.22.6 | 原出庫驗證：他公司、不存在、原為入庫、物料不同、同一原出庫兩行合計 4.5 > 4 | 依序 `ORIGINAL_NOT_FOUND`(2)／(3)、`ORIGINAL_NOT_ISSUE`(4)、`ITEM_MISMATCH`(5)、`QUANTITY_EXCEEDED`(6,7)，422 帶 lineNos，零異動與引用；恰好等於原數量成功 | 通過 |
| INV-SRET-003 | REQ_F4115.22.6 | 邊界：originalMovementId 0、null 行、數量 0、重複行號、空行、sourceId 0 | 400 指出 `lines[0].originalMovementId`、`lines[1]`、`lines[2].quantity`、`lines`、`sourceId`，SQL 前拒絕 | 通過 |
| INV-SRET-004 | REQ_F4115.22.6 | 原出庫成本不明（未定價盤盈後出貨）；呼叫端回滾後重試 | 回 `UnitCost = null`；回滾零異動；重試成功非重放，結存正確 | 通過 |
| INV-SRET-005 | REQ_F4115.22.6 | 同一時間戳的入庫、出庫、後續入庫 | 只計 id 較小的入庫：成本 3，不受同時間戳後續 100 元入庫影響 | 通過 |

權限、狀態、檔案：不適用（無 HTTP；SD 008a5／008a6 驗收 SYS 核准、權限與 HTTP）。並發：沿用 StockPostingService 來源鎖及物料鎖（INV-XMOD-002／003）。

## WU-PUR-007c1 採購退貨出庫（ADR-223，真實 SQL `PurchaseReturnInventoryPostingTests`）

| Test Case ID | Related REQ_F | Description | Expected Result | Status |
|---|---|---|---|---|
| INV-PRET-001 | REQ_F4115.22.7 | 正常＋冪等：10@2、10@4 後對第二張入庫退兩行（3＋1） | 無交易 `TRANSACTION_REQUIRED`；Out 兩筆、成本 null、行號升冪、`OriginalUnitCost` 4；結存 16、估值 48（按平均 3 離池）；相同快照重放 ID 不變；不同數量 409 不新增 | 通過 |
| INV-PRET-002 | REQ_F4115.22.7 | 原入庫驗證：他公司、不存在、原為銷售出庫、物料不同、同一原入庫兩行合計 10.5 > 10 | `ORIGINAL_NOT_FOUND`(2)／(3)、`ORIGINAL_NOT_RECEIPT`(4)、`ITEM_MISMATCH`(5)、`QUANTITY_EXCEEDED`(6,7，另一原入庫行 8 不列)，422 帶 lineNos，零異動與引用；兩張原入庫各恰好退足成功、成本 4／2 | 通過 |
| INV-PRET-003 | REQ_F4115.22.7 | 目前位置結存：原入庫在 A、退貨指定 B；銷售耗用後退量超過剩餘 | `INV.STOCK.INSUFFICIENT` 帶行號、零異動；剩餘量內成功 | 通過 |
| INV-PRET-004 | REQ_F4115.22.7 | 批序號來源：他單批號、兩行同批（大小寫不同）合計超原批量、他單序號、批號物料未給批號；成功退 L-1／L-2／s-2；已由銷售出庫的原序號 | `TRACKING_NOT_FROM_ORIGINAL`(1)／(2,3)／(4)、`INV.TRACKING.REQUIRED`；成功後追蹤明細正確；已出庫序號 `INV.SERIAL.NOT_AVAILABLE` | 通過 |
| INV-PRET-005 | REQ_F4115.22.7 | 邊界：originalMovementId 0、null 行、數量 0、物料／倉庫 0、重複行號、空行、null 清單、sourceId 0 | 400 指出各欄位，SQL 前拒絕 | 通過 |
| INV-PRET-006 | REQ_F4115.22.7 | 呼叫端回滾後重試 | 回滾零異動；重試非重放、成本 2、結存 18 | 通過 |
| INV-PRET-007 | REQ_F4115.22.7 | 變異：停用批序號來源檢查 | INV-PRET-004 失敗（1 紅），還原後 6/6 | 通過 |

權限、狀態、檔案：不適用（無 HTTP；007c4 驗收 SYS 核准、權限與 HTTP）。並發：沿用 StockPostingService 來源鎖、物料估值鎖與結存鍵鎖（INV-XMOD-002／003）；跨退貨累計量由 PUR 007c4 在來源鎖內驗收。

## WU-INV-NRSEED 示範單號規則（ADR-238）

| 測試 ID | 需求 | 情境 | 預期 | 狀態 |
|---|---|---|---|---|
| INV-NRSEED-001 | REQ_F4115.29.1 | 註冊提供者後執行 SYS 單號規則種子；讀回 TW01／HK01 的六條 INV 規則；TW01 交易內逐類取號後回滾 | 每公司六條（名稱、前綴、年月、4 位、每月重設、啟用）；單號符合 `^<前綴>202611\d{4}$` | 通過（未註冊時紅，含共用缺漏計數測試 2 紅；註冊後 7/7） |

冪等、不覆蓋用戶修改、無效定義不寫入、跨模組重複拒絕沿用 FI-COLL-NRSEED-001／004～006（共用種子程序與缺漏計數已納入 INV 類型）。Development `--seed` 新增 12 條並以 SQL 讀回確認。
