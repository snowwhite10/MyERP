# SYS 優化記錄

| 日期 | 問題 | 原因 | 改進 | 效果 |
|---|---|---|---|---|
| 2026-12-07 | 同步 EF 開啟與 ambient Serializable 尚未有定向回歸 | 原測試只覆蓋非同步池化重用與明確 EF 交易；同步路徑及外層環境交易也會經過同一攔截器 | 補 SYS-PERM-035 同一 session 池化重用及 SYS-PERM-036 環境交易隔離斷言；無需改產品碼 | 授權類別 18/18、同步定向 1/1；全量仍受既有 BI／SD GROUP BY 失敗阻擋 |
| 2026-12-07 | 一般授權查詢偶發 SQL 1205 死鎖 | 池化連線重用已提交 Serializable 交易後，session 隔離仍為 4；授權 SELECT 對角色權限索引取範圍鎖，與角色權限 MERGE 成環 | 共用 EF SQL 連線在無環境交易的開啟邊界重設 READ COMMITTED；保留明確 Serializable 業務交易 | 定向真實 SQL 原測試先紅（實際 4／預期 2），加入攔截器後綠；原全量偶發死鎖須在正常全量回歸再觀察 |
| 2026-12-07 | 並行角色權限更新可能令一般授權讀取回 500 | 使用已指派的非全權角色反覆增減附加權限，與受保護列表讀取同時執行，直接驗原 400／403 契約 | 新增 SYS-PERM-034 真實 SQL／HTTP 回歸；未改授權產品碼 | 定向 1/1、授權類別 16/16；並行樣本未見 1205，全量回歸仍受既有 BI／SD GROUP BY 問題阻礙 |
| 2026-12-03 | 768 px 英文平板頂列橫向溢出 | 公司、語言、帳號及兩個長文字入口在同一行佔滿可用寬度 | 900 px 以下隱藏非必要文字，保留具翻譯名稱及提示的圖示連結；公司欄允許收縮 | E2E 768 px 先紅後綠，所有入口在視口內且無橫向捲動；五張三語亮暗截圖無新 P1／P2 問題 |
| 2026-12-03 | 首次回應的時間戳可能與 `DATETIME2(6)` 重讀不同 | `IClock.LocalNow` 原有 100ns 精度，SQL 只保存整微秒；PUR 過帳曾局部取整 | 在正式 `SystemClock.LocalNow` 統一向下取整，PUR 局部取整保留為冪等保障；測試 0／1／9／10／19 ticks 邊界 | Shared 單元 398/398 通過；真實 SQL 回應對照延後 |
| 2026-10-10 | 組織資料跨公司參照風險 | 單欄 ID 無法防止跨公司指向 | 在 `(company_id, id)` 上加複合鍵與外鍵 | 資料庫阻止跨公司分店與上級參照；違規寫入整合測試通過 |
| 2026-10-10 | 軟刪除代碼可能被重用 | 一般查詢受軟刪除篩選 | 重複代碼檢查明確忽略篩選並以公司 ID 限定 | 已刪除分店代碼重用回 409；有整合測試 |
| 2026-10-10 | 組織代碼可能因空白與大小寫產生歧義 | 資料庫使用不區分大小寫的唯一索引，原服務只檢查長度 | 輸入去空白、轉大寫並限定 ASCII 字元 | 代碼儲存一致；不合法字元在寫入前回驗證錯誤 |
| 2026-10-10 | 組織資料庫約束及實際並發缺少驗證 | 既有測試只覆蓋部分資料表，版本衝突多由同一 DbContext 預檢產生 | 補三表 JSON、分店／部門唯一索引、部門雙 DbContext 並發與公司停用歷史測試 | 13 個組織整合測試通過；未發現需修改服務的缺口 |
| 2026-10-10 | 組織列表翻頁結果可能不穩定 | 相同名稱排序缺乏固定次序，且排序欄位可能未驗證 | 以代碼預設排序，名稱排序加 ID 次序，只接受單一白名單欄位；列表使用無追蹤查詢 | 分頁、關鍵字、隔離及錯誤參數由 SQL Server 整合測試覆蓋 |
| 2026-10-10 | 公司表不受目前公司查詢篩選，直接列舉會洩露其他公司 | 公司是隔離根，不能使用分店／部門的 `CompanyId` 全域篩選 | 內部列表要求授權層傳入可見公司 ID，排除停用及軟刪除公司，排序僅允許 `code`、`name` | SQL Server 整合測試涵蓋未授權公司、停用與軟刪除、空授權、分頁及非法排序；後端 361/361 通過，HTTP 授權待接 |
| 2026-10-10 | 前端骨架可能在無授權時暴露組織入口，且空白名稱可能通過必填檢查 | SYS 權限尚未實作；一般 required 只檢查空字串 | 元件只由輸入資料渲染，不加路由或選單；表單增加非空白名稱校驗，補隔離與校驗測試 | 組織骨架的可見範圍與驗證邊界有元件測試；正式 API 授權仍待 WU-SYS-004 |
| 2026-10-10 | 並發登入錯誤會遺失失敗次數，讓帳號鎖定失效 | 兩個 DbContext 先讀後寫同一計數，最後寫入覆蓋前次 | 改用資料庫原子 `ExecuteUpdate`，條件同時核對雜湊及鎖定狀態，並遞增版本 | 兩個 DbContext 同時錯誤可累計 2 次；四個用戶整合測試通過 |
| 2026-10-10 | 多個 API 同時 401 時，各自刷新會讓後端輪替後的第二個 refresh 失敗並把用戶登出 | Refresh Token 一次即作廢；每個請求獨立呼叫 refresh 會重放舊 Token | `AuthService.refresh()` 以 `shareReplay` 共用進行中的請求，完成後清空；重送失敗直接回錯，不再刷新 | 並發 401 只發 1 個 refresh，兩個請求都以新 Token 重送成功；有單元測試 |
| 2026-10-10 | 登入後 `returnUrl` 可被用作開放重新導向 | 查詢字串可帶 `https://…`、`//host` 或 `/\host` | `safeReturnUrl` 只接受站內 `/` 路徑，排除 `//`、`/\`、`/login` | 9 種輸入有單元測試；登入頁測試確認外部網址登入後回首頁 |
| 2026-10-10 | 攔截器原以 HttpContext 旗標防止重複刷新，多餘且會修改原請求的 context | 重送的請求在 `switchMap` 內，錯誤不會再進入外層 `catchError` | 移除旗標，以結構保證最多刷新一次 | 「重送仍 401 不再刷新」測試通過，程式較簡單 |
| 2026-10-10 | 已登入用戶可偽造 `X-Company-Id` 讀取其他公司資料 | 公司篩選只看標頭，`/me` 這類只需登入的端點不經權限處理器 | 新增 `CompanyAccessMiddleware`，已登入請求的公司必須可存取，否則整個請求 403 | 整合測試確認 `/auth/me` 帶他公司 403；日誌測試以替身授權放行 |
| 2026-10-10 | 同一請求的權限處理器與中介層各自查詢授權 | 兩處都需要用戶在公司的授權 | `ICurrentAuthorization` 以 scoped 快取同一個 Task | 單元測試確認同請求只呼叫 1 次授權來源 |
| 2026-10-10 | 修改角色時版本衝突可能只回滾角色、權限集合已寫入 | 角色列與權限列分兩批 SaveChanges | 改為同一交易內一次 SaveChanges | 舊版本更新回 409 後重新讀取權限不變（整合測試） |
| 2026-10-10 | 持有 `SYS.COMPANY.EDIT` 的用戶可修改任意公司 ID | 公司是隔離根，查詢篩選不適用；權限只看 `X-Company-Id` 的公司 | 修改前檢查目標公司在用戶獲授權的公司內，否則 404（ADR-015） | 整合測試確認改他公司 404，不洩露是否存在 |
| 2026-10-10 | 新公司建立後，建立者切換不到，停用公司也無法重新啟用 | 新公司沒有用戶關聯；授權清單只列啟用公司 | 同一交易建立公司並複製建立者角色；公司列表加 `includeInactive`，範圍取自關聯但不要求公司啟用 | 整合測試覆蓋建立後立即可存取、停用後隱藏、勾選後列出及重新啟用 |
| 2026-10-10 | 控制器直接回傳實體會外露審計欄位（created_by 等） | 服務回傳 EF 實體 | 加入回應 DTO 與 `PagedResultMapping.Map` 擴充方法 | Swagger 只描述 id、code、name、isActive、version（部門另有參照） |
| 2026-10-10 | 重新載入權限時列表多查一次 | `setCompanies` 換掉公司物件，effect 追蹤物件參照 | 改為追蹤公司 ID 的 computed | 單元測試以 `controller.verify()` 確認沒有多餘請求 |
| 2026-10-10 | 骨架列表以本地資料篩選，無法支援大量資料與伺服器端授權 | WU-SYS-001 第一段在授權前只做本地元件 | 改為 nz-table 伺服器端分頁／排序；骨架的「本地篩選、未授權前不開路由」測試改為「伺服器端查詢、路由有 VIEW 守衛」 | 測試範圍沒有縮小：公司隔離改由後端整合測試與 E2E（切換公司）驗證 |
| 2026-10-11 | 用戶 API 關鍵字比對可能受定序影響大小寫 | `username` 欄位定序未保證不分大小寫 | 列表改以 `normalized_username` 比對大寫關鍵字並以其排序（有唯一索引），同值以 ID 穩定排序 | 小寫帳號以大寫關鍵字可查到；排序與分頁由 SYS-USER-011、SYS-USER-015 覆蓋 |
| 2026-10-11 | 管理員可能停用自己或以重複帳號接管他公司用戶 | 用戶為全系統身分，公司範圍只靠用戶公司關聯 | 不可停用自己（422）；重複帳號一律 409、不自動加入本公司；範圍外 404（ADR-016） | SYS-USER-011、SYS-USER-012、SYS-USER-015 覆蓋；後端 420/420 |
| 2026-10-11 | 新增用戶時帳號前後有空白會被前端格式檢查擋下，與後端「去除空白後檢查」不一致 | 表單用 `Validators.pattern` 檢查原始值 | 改用自訂驗證器，先去除前後空白再比對 `USERNAME_PATTERN`，送出時同樣去除空白 | 單元測試以 ` Alice ` 送出得到 `Alice`；E2E 以 ` mary.chan ` 建立成功 |
| 2026-10-11 | 新增或重設密碼失敗後，密碼仍留在對話框欄位 | 失敗時只顯示錯誤，沒有處理表單 | API 失敗後清空密碼與確認密碼並取消 touched 狀態；關閉對話框時重設整個表單 | 單元與 E2E 測試確認 409 後密碼欄位為空 |
| 2026-10-11 | 連按列上操作會重複送出停用或解鎖 | 按鈕沒有進行中狀態 | `busyId` 記錄進行中的用戶，期間其他列操作直接忽略、按鈕停用；對話框保存中亦忽略重複送出 | 單元測試確認進行中再按解鎖不送出、重設密碼連按只送 1 次 |
| 2026-10-11 | 用戶 API 的 REQ_F4117.21.5–8 在一致性報告中沒有資料結構追溯 | WU-SYS-002 第二段只更新 requirements.md 與 api.md | `sys_user` 補上 23.5–8，`sys_user_company` 補上 23.5、23.6（列表範圍與建立時加入公司） | docgen Warning 由 23 降回 19，0 Error |
| 2026-10-11 | 第一個渲染 nz-table 的用戶頁測試在整體並行執行時曾超過 5 秒逾時，單獨執行約 1 秒 | 冷啟動時 transform 與其他測試檔競爭 CPU | 只把該測試的逾時放寬為 15 秒，斷言不變 | 前端全部測試兩次執行均通過 |
| 2026-10-11 | 用戶公司授權 PUT 可指定任何用戶與任何公司（ADR-016 待辦），公司管理員可以接管他公司帳號，或在未獲授權的公司授予全權角色 | 端點只檢查目前公司內的 `SYS.USER.EDIT` | 新增 `AssignInScopeAsync`，要求用戶屬於目前公司、目標公司在操作者授權清單內，否則 404；也不可停用自己的授權（ADR-017） | 整合測試 SYS-PERM-017：越權請求 404／422，且授權沒有改變 |
| 2026-10-11 | 用戶權限頁需要讀取現有指派，逐公司查角色會產生 N+1 | 新查詢端點 | `ListAssignmentsInScopeAsync` 固定用 3 次查詢（範圍、關聯＋公司 join、角色），在記憶體分組 | SYS-PERM-018 通過；查詢次數與公司數無關 |
| 2026-10-11 | 角色頁的 i18n key 原本用 `scope.Self` 等 PascalCase，違反 key 一律 camelCase 的檢查 | 直接拿後端列舉值當 key | 新增 `dataScopeKey()`，把列舉值轉成 `sys.role.scope.self` 等 key | i18n-keys 測試通過 |
| 2026-10-11 | E2E 中第二次刪除時找到 2 個 popconfirm 確認按鈕（strict mode） | 已關閉的 popconfirm 仍留在 CDK overlay | E2E 只點可見按鈕中最後一個（`visible=true` + `last()`；第一個 popconfirm 淡出期間仍算可見，曾偶發失敗） | 角色 E2E 5 個通過，全套 E2E 連續兩次通過 |
| 2026-10-11 | 登入、組織、用戶、角色四個頁面各有一份幾乎相同的錯誤代碼對應函式，新增 429 要改四處 | 每個工作單元複製前一頁的寫法 | 抽出共用 `core/http/api-error.ts` 的 `apiErrorKey(error, knownCodes, validationKey)`，429 一律對應 `errors.COMMON.REQUEST.RATE_LIMITED`；四個函式改為一行呼叫 | 既有錯誤對應測試不變且通過，新增 10 個共用函式測試（WU-SYS-005） |
| 2026-10-11 | 在嚴格 CSP（`script-src 'self'`）下 production 前端整頁沒有樣式，37 個 E2E 失敗 | Angular critical CSS 內嵌（beasties）產生一段內嵌腳本，把樣式表從 `media="print"` 切回 `all`，被 CSP 擋下 | production 設定 `optimization.styles.inlineCritical: false`（ADR-018） | 全部 41 個 E2E 在 CSP 下通過，瀏覽器主控台沒有 CSP 違規 |
| 2026-10-11 | 如果 ForwardedHeaders 沒有設定 Proxy 仍然註冊，任何人都能以 X-Forwarded-For 偽造 IP，繞過按 IP 的限流 | 框架在 KnownProxies 與 KnownNetworks 都空時不檢查來源 | 沒有設定 Proxy 時不呼叫 `UseForwardedHeaders`；有設定時先清空預設的 loopback | SYS-SEC-008、009：偽造的 X-Forwarded-For 不影響計數 |
| 2026-10-11 | 限流若放在公司存取檢查之後，被拒絕的請求仍會先查一次資料庫 | 中介層順序 | 限流放在 JWT 驗證之後、公司檢查之前；CORS 放在限流之前，預檢不計數 | SYS-SEC-006：10 次預檢後仍可登入 5 次 |
| 2026-10-11 | 樂觀鎖衝突後重試 SaveChanges，稽核寫出 3 筆 UPDATE（應為 1 筆），衝突那次的業務 UPDATE 雖然失敗，稽核卻被提交 | EF 遇到 `DbUpdateConcurrencyException` 時不呼叫 `SaveChangesFailed`，所以殘留的稽核實體與自開的交易都沒有清理 | `AuditTrailInterceptor` 改為同時覆寫 `ThrowingConcurrencyException(Async)`，用與失敗時相同的方式清理並回滾（ADR-019） | SYS-AUDIT-006 通過，後端 453 / 453 |
| 2026-10-11 | `SecurityAuditEvent` 的說明寫「CompanyId 為 null 時使用目前公司」，實作卻直接寫 null，已登入用戶的登出記錄因此沒有公司 | 文件與實作不一致 | 安全事件未指定公司時，歸入已登入用戶的目前公司 | 稽核 API 測試仍全部通過 |
| 2026-10-11 | 稽核頁展開列的欄位差異表沒有表頭（「修改前／修改後」不顯示） | nz-table 的 `thead` 元件會接管展開列內巢狀 `<table>` 的 `<thead>` | 差異表改用 `div` grid（`role="table"`）（ADR-020） | 單元測試確認表頭與差異值都顯示 |
| 2026-10-11 | 由網址開啟單據歷史後按「重設」，結果已不再篩選，但「修改歷史」提示仍在 | 重設只清除頁面上的篩選，網址的 `tableName`／`recordId` 還在 | 有網址參數時，重設改為清除 query string，由輸入改變觸發重新查詢（不重複查詢） | 單元測試與 E2E 都確認網址、提示與列表一致 |
| 2026-10-11 | 前端單元測試整體執行時，每次都有一個檔案的第一個測試逾時，同 worker 之後的測試檔連帶失敗（17–21 個） | Vitest 預設 5 秒，冷啟動渲染 ng-zorro 元件超過；逾時後 TestBed 未重設 | `vitest-base.config.mts` 設 `testTimeout: 15_000`，由 `runnerConfig` 載入（ADR-020），斷言不變 | 前端 335 / 335 連續通過 |
| 2026-10-11 | 流水號上限原以 `Math.Pow(10, 長度)` 計算 | `Math.Pow` 回傳 `double`，違反「業務數值不用浮點」規定，長度 10 以上亦有精度風險 | 改為整數迴圈累乘（`long`） | SYS-NUM-005：長度 3 的第 999 號可取、第 1000 號拒絕 |
| 2026-10-11 | 取號 SQL 的字串參數若以 EF 插值傳入，會成為 `NVARCHAR`，與 `VARCHAR(8)` 的 `period_key` 比較時需要隱含轉換 | EF 對 `string` 參數預設 Unicode | 改用明確型別的 `SqlParameter`（`VarChar(8)`、`BigInt`、`DateTime2(6)`），MERGE 可直接以唯一索引定位 | SYS-NUM-001 並行 100 次取號約 2 秒完成 |
| 2026-10-11 | 同一交易內先後向兩條規則取號，若另一交易以相反次序取號，可能互相等待而死結 | MERGE HOLDLOCK 的鎖持有至交易結束 | 寫入 ADR-021：同一交易需取多個單號時，按單據類型代碼排序後取號；單據交易保持短小 | 設計限制，已記錄 |
| 2026-10-11 | 單號規則對話框的流水號長度可輸入小數（如 4.5），前端驗證通過，後端以 400 通用訊息拒絕 | 原生數字欄位允許小數，`Validators.min/max` 只檢查範圍 | 抽出 `sequenceLengthValidators(min)`，加上整數 `pattern`，欄位加 `step="1"`；建立與「已發號時提高下限」共用同一組驗證器 | SYS-NUM-010：4.5 顯示格式錯誤且不送出 |
| 2026-10-11 | 稽核頁與單號規則頁都需要「本地日期 → `yyyy-MM-dd`」 | `isoDate` 原寫在稽核頁元件檔，其他頁引用會把元件一併打包 | 移到 `shared/date.ts`，稽核頁轉出原名稱（既有測試不變） | 單號規則頁 lazy chunk 不含稽核頁元件 |
| 2026-10-11 | 待辦只回傳被代理人 Id，頁面無法顯示「代 某人」 | `ApprovalTask` 原只有 `OnBehalfOfUserId` | 後端加入 `OnBehalfOfUsername`（與送審人帳號同一次查詢取得），前端直接顯示 | SYS-APR-005 斷言代理待辦的被代理人帳號 |
| 2026-10-11 | 金額門檻若容許 15 位整數＋4 位小數，經 JSON 數值（double）傳送可能失真 | 超過 15 位有效數字時 double 無法精確來回轉換 | 前端門檻限 11 位整數、4 位小數（共 15 位），後端上限不變 | 單元測試：12 位整數、5 位小數、負數、科學記號皆拒絕 |
| 2026-10-11 | 審批待辦需同時開放給只能處理（PROCESS）與只能查歷史（VIEW）的用戶，選單項目原只接受單一權限 | `MenuItem.permission` 為單一字串 | 改為 `string \| readonly string[]`（任一即顯示），路由用既有的 `permissionGuard(...codes)` | menu.spec 新增任一權限測試；E2E 只有 PROCESS 時仍見選單 |
| 2026-10-11 | 審批明細對話框標題缺少單據類型與單號（只顯示「的審批記錄」） | 標題參數取自明細回應，但 nz-modal 開啟後不再更新標題 | 開啟明細前由列資料設定標題參數（`detailParams` 改為 signal） | E2E 發現；單元測試斷言開啟時的標題參數，E2E 檢查標題 |
| 2026-10-11 | 連真實 API 的 E2E 發現：在分店頁登出時，瀏覽器送出一個沒有 Token 的 `GET /api/v1/sys/branches`，得到 401 | 登出後先清除公司上下文才導向登入頁；列表頁的 effect 依公司重新查詢，在頁面銷毀前就以空 Session 送出請求。模擬 API 的 E2E 不會回 401，所以沒有發現 | `MainLayout.logout` 改為先導向 `/login`，導向完成後才清除權限與公司 | 新增前端單元測試（導向時公司仍在、之後清除）；真實 API E2E 連續兩次 3 / 3 通過，沒有 console error |
| 2026-10-11 | 種子程序註解寫「不移除管理員後來加減的授權」 | 實際上重新執行會補回符合規則但被移除的權限，註解與行為不符 | 修正註解，並在 ADR-023、business-rules 寫明「會補回、不移除額外權限」 | 文件與行為一致（SYS-SEED-004 驗證額外權限保留） |
| 2026-10-11 | SYS 六個列表頁各自重寫標題列、篩選列，以及「nz-table 排序 → API sort」與「相同分頁不重查」的邏輯 | 沒有共用範本與輔助函式 | 抽出 `erp-list-page` 與 `table-query.ts`（`tableSort`、`sortOrderOf`、`nextTableState`），角色頁先改用；其他頁之後修改時遷移（ADR-024） | 角色頁既有 17 個單元測試、7 個 E2E 不變而通過 |
| 2026-10-11 | 角色刪除用 `nz-popconfirm`，與 ui-conventions「危險動作用 erp-confirm」不符；E2E 需要以 `.ant-popover-buttons` 與 `visible=true` 找按鈕 | 尚無共用確認框 | 改用 `ErpDialogService.confirm()`（紅色「刪除」按鈕、「此操作無法復原」），E2E 改用 `erp-message-ok`／`erp-message-cancel` | E2E 新增「取消不送出 DELETE」；不再依賴 ng-zorro class |
| 2026-10-11 | 列表範本的輸出原名 `search`、`reset`，投影的 `<input type="search">` 冒泡的原生 `search` 事件也會觸發查詢 | Angular 對元素同時註冊元件輸出與同名原生事件 | 輸出改名為 `querySubmit`、`filterReset`、`retryLoad`、`selectionClear` | 單元測試派發原生 search 事件，不觸發查詢 |
| 2026-10-11 | 選擇視窗快速連按查詢或換頁時，較早送出的回應晚到會覆蓋新結果 | 每次查詢各自訂閱 | 新查詢前取消上一個訂閱 | 單元測試確認舊查詢已取消（`observed` 為 false） |
| 2026-10-11 | CIDR 解析會把 `10.1.2.3/8` 自動改成網段，和管理員輸入的位址含義不同 | `IPNetwork.TryParse` 會自動遮掉主機位元 | 對比輸入位址與解析出的網段基址，不同即拒絕 | SYS-IPW-001 驗證 IPv4／IPv6 邊界 |
| 2026-10-11 | 原資料模型的一個複合唯一索引有 nullable 角色／用戶欄位，EF 會自動加 NULL 篩選使全系統規則不受唯一保護 | SQL Server 提供者對 nullable 唯一索引加篩選 | 改為全系統、角色、用戶三個明確篩選唯一索引 | migration 檢查篩選條件；SYS-IPW-004 驗證重複規則 409 |
| 2026-10-11 | 健康檢查／未載入 SYS 模組的整合測試在白名單中介層回 500 | `InvokeAsync` 強制注入 `ICurrentUser`，即使該端點跳過白名單 | 只有實際需要檢查時才解析用戶 | 全套後端測試 516 個通過 |
| 2026-10-11 | 快取載入期間修改規則可能使舊快照回傳，甚至在失效後寫回快取 | 載入完成後檢查 `generation` 與寫入快照之間沒有同步；變更時仍回傳剛載入的舊資料 | 失效與發布快照共用鎖；若載入期間世代改變，重新載入後才回傳；快照時間改為載入完成時記錄 | SYS-IPW-006 新增 30 秒到期、立即失效與載入中失效測試 |
| 2026-10-11 | 參數頁會把整個表單一次送出，未改動的參數也會遞增版本並產生稽核記錄，掩蓋真正的修改 | 批次保存逐項寫入，不比較目前值 | 正規化後與目前值（或未保存時的預設值）相同就跳過；從未修改過的參數設為預設值不建立資料列 | SYS-PARAM-002 確認版本不變、稽核只有 1 筆；SYS-PARAM-003 確認不建立資料列 |
| 2026-10-11 | 參數規則收窄（例如範圍由 0–6 改為 0–4）後，舊值仍會被業務模組讀到 | 讀取時直接回傳已保存的字串 | 列表與 `ISystemParameters` 讀取時以目前宣告再驗證，不合規則即用預設值 | SYS-PARAM-004 以超出範圍的資料列驗證 |
| 2026-10-11 | 參數頁在文字前後多打空白就顯示「已修改」並送出，文字型參數長度也和伺服器判斷不一致 | 草稿直接與目前值比較；長度用未去空白的字串計算，伺服器卻先去除前後空白 | 「已修改」與送出清單以去除前後空白後的值比較（草稿保留原字，避免輸入中游標後空白被吃掉）；長度改用去空白後的字串 | SYS-PARAM-007 新增只差空白不算修改、送出前去空白、長度邊界測試 |
| 2026-10-11 | 列印設定若另開頁面與 API，會重複保存、版本、批次驗證、稽核與離開確認的邏輯；頁尾備註 500 字在單行輸入框中難以編輯 | 參數頁只支援單行文字，且會顯示所有分組 | 列印設定改為 `print` 分組參數（ADR-027），同一元件以路由資料 `view` 切換顯示分組；長度超過 100 的文字參數改用多行輸入框；參數頁排除 `print` 分組避免重複 | SYS-PRINT-004／005：只送出列印分組的修改、頁尾為 textarea、參數頁不顯示列印分組 |
| 2026-10-11 | 瀏覽器以 `If-None-Match` 重新驗證 Logo／印章時，伺服器仍從資料庫讀出整張圖片（最多 1 MB）才回 304 | 內容端點先取內容，再由 `FileContentResult` 比對 ETag | 有 `If-None-Match` 時先以 `GetVersionAsync` 只查版本，相符即回 304（附 ETag），不讀 `content` 欄位；不相符才讀內容 | SYS-IMG-003 驗證相符回 304 並帶 ETag、舊 ETag 回 200 與完整內容 |
| 2026-10-11 | 第一版把 `Contracts.CompanyImageKind` 用在 Domain 實體，ArchitectureTests 的 Domain 依賴檢查失敗 | Domain 只可依賴 Shared 與自身 | Domain 改用自己的 `CompanyImageType`，Application 以 `ToType`／`ToKind` 對應；資料庫值不變（`Logo`／`Stamp`），migration 無變更 | 架構測試通過；`has-pending-model-changes` 無差異 |
| 2026-10-11 | 修改密碼後若逐一刪除 Redis 工作階段，必須掃描所有 Refresh Token，且無法保證並發安全 | 原 Token 值只存用戶 Id，沒有發出時間 | Redis 值加入簽發時間，刷新時與用戶 `password_changed_at` 比較；本人當前 Token 另以原值原子比較刪除 | SYS-AUTH-018、022 驗證本人與管理員重設後舊 Token 失效；不需掃描 Redis |
| 2026-10-11 | 到期密碼頁若沿用已登入修改端點，匿名用戶會被攔截器當作失效 Session 處理 | 原匿名端點清單只有 Captcha、登入、刷新 | 將 `change-expired-password` 加入匿名清單，登入收到 `PASSWORD_EXPIRED` 才提供入口；一般修改路由仍要求 Session | SYS-AUTH-023 單元與 E2E 通過 |
| 2026-10-11 | 兩個請求同時發布同一來源鍵時，都可能先查到沒有通知；後寫入者會收到唯一索引例外 | 去重查詢與插入之間有競爭窗口 | 只在 `ux_sys_notification_company_recipient_source` 衝突時卸載失敗實體並讀回勝者 Id；保留唯一索引作最終保護 | SYS-NOTIFY-003 並發測試只存一列，兩方收到相同 Id |
| 2026-10-11 | 示範角色沒有 `SYS.NOTIFICATION.*`，非管理員看不到本人通知；審批代理 E2E 連續選同名用戶時偶發 strict mode 失敗 | 種子規則只把審批待辦當作本人權限；前一個下拉選單關閉動畫期間同名選項出現兩次 | 種子每個業務角色加入通知 VIEW／READ（VIEWER 另加 READ）；E2E `choose` 先等沒有可見選項才開下一個選單 | SYS-SEED-002 通過；approvals.spec 重複 3 次 18/18 通過 |
| 2026-10-11 | 收件箱已讀後的未讀數請求可能被較早的慢回應覆蓋；頂列鈴鐺未註冊圖示會向不存在的資源發請求 | 未讀數每次請求沒有序號；新增 nz-icon 後未加入 `APP_ICONS` | 未讀數只接受最後一次請求且公司仍相同的回應；註冊 `BellOutline` | 通知 E2E 的徽章、單筆／全部已讀與公司切換通過，瀏覽器無 console error |
| 2026-10-11 | 模組審查（WU-SYS-016a）：跨公司動作只檢查目前公司權限，`SYS.USER.EDIT` 可指派全權角色或接管同屬他公司的用戶 | `RequirePermission` 只看 `X-Company-Id`；指派與用戶管理沒有角色上限 | 新增 `AuthorityGuard`：目標公司權限、角色上限（新增與移除）、不可改自己角色、多公司用戶須在各公司有權限（ADR-032） | SYS-PERM-028～030 整合測試通過；既有授權測試不變 |
| 2026-10-11 | 角色建立兩次儲存沒有交易；停用／鎖定帳號驗證密碼不做雜湊；改密碼目前密碼錯誤沒有安全稽核；通知清理首次要等 24 小時；收件人無效回 403 | 審查發現（code-review-log SYS-B05、B07、B08、B12、B13） | 建立角色包在交易內；停用／鎖定也做雜湊；寫 `LOGIN_FAILED`（`CURRENT_PASSWORD_INVALID`）；啟動 5 分鐘後先清理；改回 422 | SYS-AUTH-020、SYS-NOTIFY-001／002 調整後通過；後端全部測試通過 |
| 2026-10-11 | 模組審查 SYS-B03（WU-SYS-016b）：角色與 IP 白名單是全系統資源，任何公司的管理員都能修改；非全權的角色編輯者可替自己的角色加權限；新增系統層級白名單會鎖住其他公司 | `RequirePermission` 只看目前公司，沒有考慮全系統資源的影響範圍 | `AuthorityGuard.EnsureFullAccessAsync`：修改角色、新增／修改白名單時，操作者在受影響的每間公司都必須全權（ADR-033），403 `SYS.AUTHORITY.FULL_ACCESS_REQUIRED` 加入三語訊息 | SYS-PERM-031～032、SYS-IPW-008 整合測試通過；既有白名單 API 測試改用角色層級規則並補上系統層級 403 |
| 2026-10-11 | 模組審查 SYS-F02／F03／F05／F12（WU-SYS-016b）：列表頁快速翻頁或切換公司時，較慢的舊回應會覆蓋新資料；部門頁每次翻頁重新載入兩個 200 筆選項；IP 白名單頁錯誤不清除、停用可重複送出 | 各頁直接 `subscribe` 沒有取消上一個請求；選項載入寫在 `reload()` 內 | 新增 `latestRequest()`（新請求取消舊請求並中止 HTTP，元件銷毀時取消），套用到 8 個列表頁；選項改在 effect 及儲存後載入；白名單頁加 `disabling` 狀態並拆開一行多語句 | 前端 426 → 430（新增 latest-request、白名單競態／停用、部門選項測試），E2E 不變 |
| 2026-11-14 | WU-UI-ERRCOLOR2：MD 18 頁／對話框、SYS 10 頁、登入、改密碼、驗證碼的錯誤文字用狀態標籤底色 `--erp-status-error`（實測亮 1.71:1、暗 2.45:1）；INV／PUR 9 頁與共用 `api-error-display` 用不存在的 `--erp-color-error`（退回 `#ff4d4f`／`#cf1322` 或繼承色）；無效輸入框沒有紅框；驗證碼載入失敗文字在白底上用淺粉色 | 標籤底色被當文字色複製；token 名稱打錯沒有建置檢查；紅框只在 FI 逐欄加 `nzStatus` | 41 個元件一律改 `--erp-color-error-text`；`styles.scss` 加全域紅框規則（已觸碰無效的 nz-input／input-number／select／affix wrapper／erp-captcha 與 `aria-invalid=true`），請購單元件內補 `aria-invalid` 邊框；驗證碼按鈕底色跟隨主題、只有圖片固定白底 | 新 E2E `ui-error-contrast.spec` 修正前 6/7 失敗、修正後 8/8；`contrast.ts` 新增 `expectErrorBorder()`；web-design-guidelines：MD／SYS 表單送出時未聚焦第一個錯誤欄位 → backlog WU-UI-ERRFOCUS（P3） |
| 2026-11-14 | WU-UI-ERRFOCUS：MD 18、SYS 7 個表單送出驗證失敗時焦點停在儲存鈕（多數經 nz-modal 頁尾 `nzOnOk` 呼叫儲存，不經 `ngSubmit`），錯誤 `<p role="alert">` 未以 `aria-describedby` 關聯欄位，欄位亦無 `aria-invalid`（只靠 `.ng-invalid` 紅框） | 各頁只做 `markAllAsTouched()` 後 `return`；只有 MD 科目表單手寫焦點邏輯 | 新增共用指令 `ErpFormErrors`（以 `contentChildren(NgControl)` 取得欄位，`afterEveryRender` 同步 aria-invalid／aria-describedby，錯誤訊息依「欄位之後、下一欄位或 label 之前」慣例找出）＋模組函式 `focusFirstInvalid(form)`（WeakMap 依 FormGroup 找到指令，`afterNextRender` 後聚焦；nzOnOk 與 ngSubmit 路徑都適用）；25 個元件各改三處（import、`erpFormErrors` 屬性、儲存函式一行），付款條件規則錯誤亦聚焦 | 前端單元 832/832（新增 8）；E2E `ui-error-focus.spec` 3/3，移除聚焦與同步後 3/3 失敗；MD 科目頁保留原手寫邏輯（已符合），FI 頁不在範圍 |
| 2026-11-25 | WU-P0-E2E-FLAKE-MENU：歷史全量曾在 `pickDropdownItem` 點選後 `toBeHidden()` 逾時；選單項目仍可見，單檔重跑無法重現 | 原因未確定；ng-zorro 開關事件經 150 ms 合併，但動畫中滑鼠點擊 8/8 均關閉，不能據此判定動畫為根因 | 新增連續切換與動畫邊界 E2E；fixture 僅在關閉斷言失敗時附上 HTML 語言、暗色狀態、選項／下拉層 class 與動畫狀態，原點擊與斷言保持不變；待下次失敗 trace 分辨點擊未生效或關閉未完成 | 原情境 24/24、快速切換專項 4/4、動畫邊界 8/8；完整 4 workers 兩輪各 679 通過／40 略過；第三輪無選單失敗，但 SD-ORDER-EXPORT-UI-007 超過 30 秒總時限（另列 backlog）而提早停止。選單修復尚未完成 |
| 2026-11-25 | WU-P0-E2E-FLAKE-MENU 第 2 次診斷：上一輪遺留 481 個未提交檔，多數為 E2E 重寫截圖；未提交 fixture 曾試用等動畫及座標點擊 | 尚無可重現紅燈，故沒有證據支持座標點擊或等待動畫是修復 | 還原所有重寫截圖及未證實的點擊改法；增加 QA 形態的回捲頂端／主題／三語／整頁截圖 E2E，關閉斷言不放寬；失敗快照多收錄項目選中、觸發器 class／aria-expanded、下拉層數量 | 專項 4 workers × 8 次：24/24；全量 4 workers：680 通過／40 略過（`logs/e2e-menu-full5.txt`），原 `SD-ORDER-EDIT-010/011` 通過；仍未重現原故障，根因及修復待續。下一輪需取得同一症狀的紅燈 trace，先分辨點擊事件未生效或選單關閉失效 |
| 2026-11-25 | WU-P0-E2E-FLAKE-MENU 第 3 次診斷：`SD-ORDER-EDIT-010/011` 單獨 20/20 通過；與頂列選單測試混合 4 workers × 10 次時 1/40 重現 `layout-language-en` 點後仍可見（`logs/e2e-menu-third-mixed.txt`） | Playwright trace 顯示 `item.click()` 在 `scrolling into view` 階段將長表單捲動 116px；送出滑鼠點擊時選單項目已移出原座標，`html lang` 仍是 `zh-Hant`、`optionSelected=false`、選單無動畫且 10 秒未關，證實點擊未觸發語言變更 | 共用 `pickDropdownItem` 等項目可見後直接以 `boundingBox()` 的視窗座標送出原生滑鼠點擊，避免 Locator 的自動捲動；保留 `toBeHidden()` 與失敗快照。曾加等進場動畫，但匯出案例 30 秒總時限更容易逾時，故移除額外等待；此修改只作用於模擬 E2E fixture | 原混合負載 39/40、最終修正 40/40（`logs/e2e-menu-third-fast-mixed.txt`）；匯出翻譯情境 2 workers 重複 4/4（25–26 秒）。全量結果見本輪 progress。截圖與 trace 在 ignored `tests/e2e/test-results/`、`logs/`，含測試 session 不提交 |
# 2026-12-03 WU-SYS-NUMSEQ-LOCK — 計數鍵鎖範圍檢查

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| 公司 A 首次取號的未提交交易阻擋公司 B 首次取號，跨公司 SQL 連線出現 1222。 | `MERGE WITH (HOLDLOCK)` 在計數列尚不存在時持有缺列鍵範圍鎖，實測跨公司不能並行。 | 以公司／規則／週期為完整資源鍵取得交易級 `sp_getapplock`，再 UPDATE 或 INSERT；無外層交易時開短交易，保留唯一索引。 | 跨公司首次取號測試先紅後綠；同鍵逾時仍被拒絕且提交後續號，回滾取回原號。SYS 9/9、SD 原競爭 1/1。 |

審查：SQL 鎖跟隨呼叫者交易提交／回滾，沒有外層交易時在語句內提交；本單元沒有資料表、HTTP、前端或稽核契約變動。後端全量因既有 BI-SD-PERF-019／021 匯總 SQL GROUP BY 錯誤未通過，並於可用記憶體 2.508 GiB 停止；不以此單元修復 BI owner 程式碼。

# 2026-12-19 WU-SYS-CONFLICT-MSG — 已重讀畫面的並行衝突字句

| 問題 | 原因 | 修改 | 效果 |
|---|---|---|---|
| PUR 採購單／收貨／退貨詳情的送審、刪除、作廢遇 409 時已自動重新讀取保存資料並同步列表列，但仍顯示「請重新載入後再試」。 | 三個 ActionFailure 函式直接沿用共用 `errors.COMMON.CONCURRENCY.CONFLICT`，字句假設畫面未重讀。 | `core/http/api-error.ts` 新增 `CONFLICT_RELOADED_ERROR_KEY`；`purchaseOrder／Receipt／ReturnActionFailure` 在 `reload === 'detail'` 且代碼為 CONFLICT 時改用此鍵；三語 errors.json 新增「已重新載入最新資料，請檢查後再試」。保留輸入的修訂表單（確認後才重載）仍用原字句。 | 訊息如實描述畫面狀態，不再要求多餘動作。前端建置成功；PUR 三個 actions spec 與 core spec 20 檔 242 測試通過（3 個鍵斷言改為新鍵，嚴格度不變）。 |

審查（2026-12-19T01:26:36+08:00）：只改前端字句選擇，無後端、資料表、權限或稽核變動。其他模組（FI／INV／MD）409 多為保留輸入或確認重載，沿用原字句適當；若日後發現其他自動重讀畫面，可直接改用同一鍵。UX：字句變更只影響錯誤橫幅文字，版面不變，第一期衝刺不重拍截圖（既有 E2E 斷言只檢查錯誤橫幅可見與狀態同步）。

- 2026-12-19T04:11:47+08:00 WU-UI-ENTERSUBMIT：第一期 §14 暫停代碼檢查與優化；發現 nz-modal 頁尾保存鈕不屬於 form，雙文字欄位按 Enter 無原生提交。已依既有角色表單慣例在缺失表單加入隱藏原生 submit 鈕；下一階段可集中檢查可見按鈕與 form 的關聯及各表單 Enter 回歸。

## 2026-12-21T18:59:49+08:00 文件截圖示範資料（WU-DOC-P1-UI-SHOTS，第二期處理）

- 問題：Development 種子只有 SYS／MD／GL 基本資料，SD 交易表全空；PUR／INV／MD 列表的資料多為真實 API E2E 留下的 E2E 代碼與「changed」名稱，種子角色名稱為華語。截圖可用（真實資料、無個人資料），但不像正式示範資料，SD 2.x 介面無法擷取。
- 原因：`--seed` 只負責基礎主檔與科目；交易示範資料從未納入種子範圍。
- 建議：第二期新增 Development 專用、冪等的英文示範交易種子（報價、訂單、出貨、發票、退貨、採購與庫存單據），重拍 UI-SHOTS；本輪衝刺不改種子範圍。
- 效果：未修改（衝刺模式第 4 點，只記錄）。

## 2026-12-21T19:07:27+08:00 截圖資料列判斷誤認表頭（WU-DOC-P1-UI-SHOTS）

- 問題：`capture-doc-ui.mjs` 以 `tr.ant-table-row` 判斷列表有資料；md 批首次執行時 6 個無資料頁（工序、供應商分類、物料分類、品牌、工序類別、通知）都被擷取為空表圖。
- 原因：ng-zorro `NzTrDirective` 對 `<thead><tr>` 也加上 `ant-table-row` 類別，表頭存在即符合條件；lists 批頁面恰好都有資料，未暴露問題。
- 修改：資料列標記改為 `tbody > tr.ant-table-row`；刪除 6 張空表圖並重拍，無資料頁回到 SKIPPED／MISSING。已核對 lists 與 fi 批既有圖片皆含資料列。
- 效果：空表不再進入文件截圖；E2E 規格如以 `tr.ant-table-row` 計算筆數，可能同樣多算表頭，第二期可檢查。

## 2026-12-24T03:15:28+08:00 首頁 KPI 卡片長金額撐出版面（WU-DOC-P1-ACCEPT3-MERGE）

- 問題：示範 KPI 幣別改為 MYR 後，768px 寬度下「MYR 2,450,000.00」超出卡片，頁面出現 19px 橫向捲動；合併前全量 E2E 的 SYS-LAYOUT-768-001 失敗。
- 原因：共用 KPI 卡片的數值字級固定 28px；原 TWD 顯示為 NT$ 且無小數，長度較短，沒有觸發。HKD、USD 等 2 位小數幣別同樣受影響。
- 修改：`kpi-card.ts` 數值字級改為按卡片寬度縮放（16～28px），極長數值可換行；未改測試斷言。
- 效果：SYS-LAYOUT-768-001 通過；768px 三語亮暗截圖 5 張已目視，金額完整顯示。卡片寬度 311px 以上仍為 28px，桌面版面不變。

- 2026-12-25T18:00:21+08:00 WU-UI-ENTERSUBMIT-T（SYS 組織頁）：問題：公司／分店／部門保存中再按 Enter 會重複送出（三次按鍵送出三筆），關閉動畫期間亦然。原因：頁尾保存鈕載入中時不可點擊，但 Enter 直接走表單提交，`persist` 沒有任何防護。修改：`persist` 檢查保存中及對話框是否開啟。效果：每次只寫入一次；其他 SYS 對話框原本已有防護，不需修改。

## 2026-12-29 真實 API E2E「不存在的帳號顯示帳號或密碼錯誤」偶發顯示限流訊息

- 問題：接在其他 real-api 規格後執行時，登入頁顯示「操作過於頻繁，請等候一分鐘後再試。」而不是帳號或密碼錯誤；單獨執行通過。
- 原因：登入限流每 IP 每分鐘 5 次、驗證碼 10 次，所有規格共用額度。API 登入經 `realApiLogin` 遇 429 會等 Retry-After，但 `real-api-login.spec.ts` 的畫面登入直接送出、直接斷言；額度用完時拿到 429。重現：同一 API 連跑本規格 3 次（9 次畫面登入），修改前 9 個測試 5 個失敗（登入 429），修改後先只處理登入 429 時，第 3 輪又因驗證碼 429（登入頁顯示「載入失敗，點擊重試」）失敗。
- 修改：只改測試。`openLogin` 開啟登入頁時等驗證碼回應、`fillLogin` 送出時等登入回應，遇 429 依 Retry-After 等待（共用 `support/real-api.ts` 匯出的 `waitRetryAfter`）後重新開啟登入頁再送，最多 4 次；逾時 240 秒；主控台只忽略驗證碼／登入兩個端點的 429。限流設定與斷言不變，其他狀態（含 401）照實斷言。
- 效果：連跑 3 次 9 個全過（驗證碼 429 後等待通過）；先以 API 用完 5 次登入額度再跑，admin 登入收到 429、等待後通過，3 個全過。

## 2026-12-30 列印抬頭 UX 審查（WU-SYS-PRINT-SETTINGS-USE，ADR-310）

截圖：`tests/qa/SYS/screenshots/print-*.png`（出貨單三語、深色主題列印、採購單、抬頭讀取失敗）。

- P1（已修正）：採購單紙本印出內部審批意見與請購數量；改為只在畫面顯示，SYS-PRINT-009 防退步。
- P2（已修正）：紙本沒有單據名稱；抬頭下方加單據名稱，SYS-PRINT-008／009 斷言。
- 無其他 P1／P2。
