# ADR-292：用例圖由 DocGen 產生 UML 樣式 SVG

日期：2026-12-23T19:36:45+08:00
狀態：Accepted
工作單元：WU-DOC-P1-USECASE-UML

## 背景

SRS 4.1 的 Use Case 圖以 Mermaid flowchart 代替：參與者是方框、沒有系統邊界，總圖由七個參與者連到 15 個模組，線條交錯難讀，且混入第二期模組（2026-12-21 人手驗收）。圖形必須離線產生、工具版本固定。

## 決定

1. 來源改用 `usecase` 程式碼區塊（system／actor／case／link／extend 五種行，格式見 tools/docgen/README.md），仍由 `New-UseCaseSources.ps1` 從需求表產生。
2. DocGen 的 `UseCaseDiagram` 以固定規則排版為 SVG：系統邊界方框、人形參與者、橢圓用例、實線關聯、«extend» 虛線箭頭；`UseCaseRenderer` 用 repo 內 Playwright Chromium（版本由 tests/e2e 的 lockfile 固定）轉 PNG，並重用現有圖片快取。
3. 避免交錯：主要參與者在左，每張圖只有一個（總圖除外）；審批畫成右側獨立用例並對齊其基本用例；唯讀用戶只連到「View permitted records」，可檢視的子功能在圖前以文字列出。
4. 總圖只含第一期模組 User、Sales、Purchase、Inventory、Accounting、Report、Settings；第二期模組以一句文字說明，其模組圖保留在 4.1.1。
5. 每張圖最多 10 個用例；Settings 先按主要參與者（主檔管理員、系統管理員）分組再分頁。只有一個子功能的 User 模組改列個別需求。
6. 審批用例只在需求描述含動詞 approve 時畫出；以前連驗收條件也搜尋，令 Inventory Foundation 等子功能誤標審批。

## 不採用

- PlantUML：需要 Java 與 Graphviz，新增執行環境相依，而版面仍由佈局引擎決定，不能保證不交錯。
- 繼續用 Mermaid flowchart 加樣式：沒有人形參與者，節點次序與連線由佈局引擎決定。

## 影響

- 用例圖由 21 張變為 22 張（Settings 由 4 部分變為 5 部分），圖號規則不變。
- Mermaid 仍用於架構圖、ER 圖與時程圖。
