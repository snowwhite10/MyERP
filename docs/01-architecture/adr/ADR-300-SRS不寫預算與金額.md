# ADR-300：SRS 不寫預算與金額

日期：2026-12-29
狀態：Accepted（人手授權寫入 MASTER_PROMPT 15.5／15.7／15.9 v1.19）
工作單元：人手指示（「不要有 budget allocation」「3.2.1 參考 BlueWhale SRS，不要有關於金錢」）

## 背景

SRS 沿用 BlueWhale 章節：4.6.4 Budget Allocation 寫合約總額、分期付款、逾期罰款與維護時薪；3.2.1 Economic and Financial Feasibility 也引用同一金額，並描述一次性及經常性成本、淨現值與回本期。人手指示：SRS 不要有 budget allocation，3.2.1 改成 BlueWhale 的寫法，並且不寫任何跟金錢有關的內容。

## 決定

1. SRS 4.6 不再輸出 4.6.4 Budget Allocation；原 4.6.5 Product Design Specification 改為 4.6.4。刪除 `ch4-6-4-budget.md`，產品設計來源改名為 `ch4-6-4-product-design.md`。
2. 需求總表移除 Budget 分頁。
3. 3.2.1 沿用 BlueWhale 的敘述方式，但只寫資源運用（沿用公司內網既有伺服器與 SQL Server、第一期分階段交付）與業務效益（減少重複輸入與錯誤、自動過帳與對帳、報表取自已過帳資料、模組化可擴充），不寫金額、價格、成本、預算或付款條款。
4. DocGen 的 BlueWhale 大綱（`ReferenceOutline`）同步刪除 4.6.4、改號 4.6.5；與 BlueWhale 原檔比對大綱時，`RemovedHeadings` 略過原文的 4.6.4 Budget Allocation，`KnownFixes` 把原文 4.6.5 對應到 4.6.4，所以刻意的偏離不會產生 REFERENCE_DRIFT 警告。

## 影響

- MASTER_PROMPT v1.19：15.5 的 4.6 不再列 Budget Allocation，3.2 加註不寫金額；15.7 移除 Budget 分頁；15.9「章節結構與 BlueWhale 一致」加註此例外。
- DocGen 測試的工作表清單改為不含 Budget（測試直接比對 `RequirementsWorkbook.SheetNames`）。
- 其他章節中的成本用語（例如庫存單位成本、成本類科目）屬業務功能描述，不在此限。
