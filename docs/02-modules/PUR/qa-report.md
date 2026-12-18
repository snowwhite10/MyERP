# PUR QA 報告（2026-12-17T19:29:51+08:00，WU-PUR-009）

## 範圍與證據

- `ui-spec.md` 的 4.1～4.21 共 21 個介面；原有 579 張截圖沿用本輪人手限縮指示，不重拍、不重審。位置：`tests/qa/PUR/screenshots/`。
- 原缺圖的 4.7 Select Supplier Interface 由採購單 4.2 的共用選擇視窗承載。補 `4.7-normal-{light,dark}-en.png`、`4.7-error-{light,dark}-en.png` 四張，逐張打開檢視。正常結果可選且取消不改草稿；500 顯示重試指引與 `pur-supplier-500` traceId，亮暗文字均可讀。
- 既有 `purchasing-order-form.spec.ts` 截圖流程執行：E09、E13、E17 通過；E10 在補上刻意 500 的 API 守衛標記後定向通過。前端 production 建置由 Playwright webServer 完成。
- SQL 記憶體守衛 PASS（13.206／13.205／13.205 GiB）。真實 API 採購規格一次執行 18/18（發票、收貨、退貨及審批，含管理員、建立者與唯讀者；畫面與 SQL 雙斷言）。舊 BLOCKED `WU-PUR-005e4` 的 RfqConversionTransactionTests 7/7、`WU-PUR-006a` 的 PurchaseOrderDraft 類別 14/14 各重試一次並通過。
- README 預設埠真實 smoke 一次執行 1/1；後端 Debug build 0 警告、0 錯誤。帶 DB DocGen 一次隔離產出：33 Error、627 Warning；33 Error 全在 FI／BI 介面來源，PUR 無 Error。因一致性檢查未通過，沒有打 PUR tag。

## 發現與處理

| # | 截圖／位置 | 清單 | 問題與程度 | 處理 |
|---|---|---|---|---|
| 1 | 原缺 `4.7-*` | D3 | PUR 介面規格遺漏 BlueWhale 4.7 Select Supplier，P2 | 在 `ui-spec.md` 補 4.7、REQ_IO_A4.7.1～3，並補正常／錯誤英文亮暗四圖。 |
| 2 | `select-dialog.ts` 搜尋欄 | B／表單 | 共用選擇框缺 `name`／`autocomplete`，placeholder 未以省略號結尾，P3 | 既有 backlog `WU-INV-SELECT-ATTR` 已涵蓋，第二期處理。 |
| 3 | DocGen consistency-report | D3 | FI／BI 既有 33 個介面來源 Error 阻止全域一致性與打 tag | 記 `blocked.md`，按第一期次序 8–9 處理；本輪不跨模組改來源。 |

## 未完成與結論

原有 579 張圖依人手指示只沿用，不聲稱本輪逐張重審。真實 API 18 案涵蓋上述單據主流程，但不等同 21 個介面的完整三角色逐頁人工流程或後端全量回歸；這兩項未宣稱通過。DocGen 33 Error 尚在，且既有 deferred `FI_STMT_024` 令後端全量未結清，因此 `WU-PUR-009` 維持 BLOCKED，不打 tag、不合併 main；下一工作單元為 `WU-SD-QA`。
