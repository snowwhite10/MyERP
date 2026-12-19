# DocGen 警告審計（WU-DOC-P1-WARN-AUDIT）

審計時間：2026-12-19T09:16:57+08:00。來源為最新 Markdown 的隔離輸出 `.tools/docgen-warn-audit/consistency-report.md`；指令 `dotnet tools/docgen/MyERP.DocGen/bin/Debug/net10.0/MyERP.DocGen.dll --root . --output .tools/docgen-warn-audit`。結果 0 Error、616 Warning，未連 SQL，正式 `docs/99-output/` 未改。這是警告分類，不表示需求已驗收或測試已通過。

| 類型 | 數量 | 審計結論與處理 |
|---|---:|---|
| TRACE_GAP | 375 | 第一階段已交付模組 SYS 39、MD 10、INV 17、PUR 21、SD 18、BI 34，共 139；FI 114 含已交付與未交付需求，須逐需求核實；第二階段模組 CO 13、CRM 14、HR 16、PM 12、PP 34、PS 12、QM 12、SCM 9，共 122。缺資料結構／介面／測試是不同缺口，不能一律補虛構引用。 |
| MISSING_SUBFUNCTION | 237 | FI 114（既有 6.1～6.20 需求的名稱表缺口，含未交付範圍）、INV 1（5.29）、第二階段八模組 122。僅按既有需求表補真實子功能名稱，不改需求完成狀態。 |
| PARITY_OPEN | 3 | 這是三條彙總警告，並非三個未完成項。DocGen 現顯示 Function 170/222、Interface 108/150、Table 62/88；`ConsistencyChecker.DoneStatuses` 只比對精確「完成」，把來源的「完成（工作單元說明）」誤判為 open。來源表第 5 節實際為完成 187、未開始 33、第二期 1、WONT_DO 1；第 6 節為完成 129、未開始 20、第二期 1；第 7 節為完成 28、未開始 53、WONT_DO 4、設計完成但待 migration 3。須修判讀並核對第 7 節三條狀態，保留真正未交付項。 |
| SCHEMA_NOT_CHECKED | 1 | 本次離線產出沒有 `--connection`，屬驗證方式標記；12 月 18 日正式帶 DB 報告為 0 Error／626 Warning。日後重產時依資源守衛帶真實 SQL 連線核對，不將此警告當成 schema 已驗。 |

## 第一階段文件缺口

- SYS／MD／INV／PUR／SD／BI 的 139 條 TRACE_GAP 是候選修補清單。先按報告定位每條 REQ_F，再核對對應功能是否已交付、是否本來只依其他模組 Application 契約、是否已有可引用的資料表／介面／測試。只有找到實際證據才加入追溯；缺測試須依第二期測試工作單元補測，不填不存在的案例。
- FI 的 114 條 TRACE_GAP 與 114 條 MISSING_SUBFUNCTION 有相同的 6.1～6.20 舊需求群，跨第一階段與第二階段。FI 仍 IN_PROGRESS，應先以 backlog 和實作逐條劃界，再處理已交付部分。FI 6.8 銷售應收來源等已有實作的需求仍可能因追溯表缺連結而警告；不能把整個 FI 群判為第二期。
- BI 警告內仍有 7.5 現金銀行報表（已明確移第二期）及 7.3／7.7 等報表舊需求；新介面項目已補齊，但要求 ID 與現行交付的對應仍須核實。不可只靠模組狀態把 BI 34 條全判為已交付。
- INV 5.29 的子功能名稱缺口屬既有文件；INV 5.20～5.22、5.28～5.29 的 17 條 TRACE_GAP 含設計中的歷史 reader，需逐項核對後修。

## 第二階段未交付需求

CO、CRM、HR、PM、PP、PS、QM、SCM 各 122 條 TRACE_GAP 及 122 條 MISSING_SUBFUNCTION 對應同一批規劃需求；它們不是 244 個已交付功能的遺漏。保留 warning 與 TODO 狀態，待對應模組實作時按需求、設計、測試循環補足。BlueWhale 對照的未開始與第二期項同理，不能為清零警告改成完成。

## 後續小單元

下一輪先做 `WU-DOC-P1-PARITY-STATUS`（P2）：修 DocGen 對「完成（說明）」的判讀，測試正確完成／未開始／第二期／WONT_DO 邊界，重產隔離報告，比對第 5～7 節實際計數；不改來源狀態。其後按 backlog 的 SYS、MD、INV、PUR、SD、BI 單模組小單元與 FI 6.1～6.10／6.11～6.20 兩組核實追溯及子功能，保留第二階段警告。
