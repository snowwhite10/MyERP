# 一致性檢查報告

> 由 `tools/docgen` 自動產生（MASTER_PROMPT 15.8），不得手動修改。產生日期：2026-12-28；資料庫：localhost\MSSQLSERVER2022/myerp。

## 摘要

| 項目 | 數量 |
|---|---|
| 功能需求 REQ_F | 449 |
| 非功能需求 REQ_NF | 34 |
| 資料結構 REQ_DS43 | 164 |
| 介面 | 199 |
| 介面欄位 REQ_IO_A | 1011 |
| 測試案例 | 2585 |
| BlueWhale 對照項目 | 460 |
| Error | 0 |
| Warning | 81 |
| Info | 0 |

**結果：通過（沒有 Error）。**

## Error（0）

無。

## Warning（81）

| 代碼 | 說明 | 位置 |
|---|---|---|
| PARITY_OPEN | BlueWhale parity (Function): 34 of 222 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Interface): 21 of 150 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Table): 56 of 88 entries are not done yet. | - |
| TRACE_GAP | 'REQ_F4116.5.4' has no interface. | docs/02-modules/BI/requirements.md:101 |
| TRACE_GAP | 'REQ_F4116.4.1' has no data structure, test case. | docs/02-modules/BI/requirements.md:49 |
| TRACE_GAP | 'REQ_F4116.4.2' has no test case. | docs/02-modules/BI/requirements.md:50 |
| TRACE_GAP | 'REQ_F4116.4.3' has no test case. | docs/02-modules/BI/requirements.md:51 |
| TRACE_GAP | 'REQ_F4116.4.6' has no test case. | docs/02-modules/BI/requirements.md:54 |
| TRACE_GAP | 'REQ_F4116.4.7' has no test case. | docs/02-modules/BI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4116.1.5' has no test case. | docs/02-modules/BI/requirements.md:71 |
| TRACE_GAP | 'REQ_F4116.2.5' has no test case. | docs/02-modules/BI/requirements.md:76 |
| TRACE_GAP | 'REQ_F4116.5.2' has no interface. | docs/02-modules/BI/requirements.md:99 |
| TRACE_GAP | 'REQ_F4115.1.9' has no interface. | docs/02-modules/FI/requirements.md:189 |
| TRACE_GAP | 'REQ_F4115.1.14' has no interface. | docs/02-modules/FI/requirements.md:194 |
| TRACE_GAP | 'REQ_F4115.2.5' has no interface. | docs/02-modules/FI/requirements.md:246 |
| TRACE_GAP | 'REQ_F4115.4.5' has no interface. | docs/02-modules/FI/requirements.md:268 |
| TRACE_GAP | 'REQ_F4115.12.1' has no interface. | docs/02-modules/FI/requirements.md:335 |
| TRACE_GAP | 'REQ_F4115.12.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:337 |
| TRACE_GAP | 'REQ_F4115.7.2' has no interface. | docs/02-modules/FI/requirements.md:43 |
| TRACE_GAP | 'REQ_F4115.13.3' has no test case. | docs/02-modules/FI/requirements.md:439 |
| TRACE_GAP | 'REQ_F4115.7.3' has no interface. | docs/02-modules/FI/requirements.md:44 |
| TRACE_GAP | 'REQ_F4115.9.7' has no interface. | docs/02-modules/FI/requirements.md:449 |
| TRACE_GAP | 'REQ_F4115.8.1' has no interface. | docs/02-modules/FI/requirements.md:54 |
| TRACE_GAP | 'REQ_F4115.8.2' has no interface. | docs/02-modules/FI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4115.9.1' has no interface. | docs/02-modules/FI/requirements.md:84 |
| TRACE_GAP | 'REQ_F4115.9.2' has no interface. | docs/02-modules/FI/requirements.md:85 |
| TRACE_GAP | 'REQ_F4115.10.2' has no interface. | docs/02-modules/FI/requirements.md:96 |
| TRACE_GAP | 'REQ_F4114.16.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:11 |
| TRACE_GAP | 'REQ_F4114.16.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:12 |
| TRACE_GAP | 'REQ_F4114.16.3' has no data structure, interface. | docs/02-modules/INV/requirements.md:13 |
| TRACE_GAP | 'REQ_F4114.9.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:190 |
| TRACE_GAP | 'REQ_F4114.9.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:191 |
| TRACE_GAP | 'REQ_F4114.9.3' has no interface. | docs/02-modules/INV/requirements.md:192 |
| TRACE_GAP | 'REQ_F4114.10.1' has no interface. | docs/02-modules/INV/requirements.md:206 |
| TRACE_GAP | 'REQ_F4114.10.2' has no interface. | docs/02-modules/INV/requirements.md:207 |
| TRACE_GAP | 'REQ_F4114.8.1' has no data structure. | docs/02-modules/INV/requirements.md:251 |
| TRACE_GAP | 'REQ_F4114.8.2' has no data structure. | docs/02-modules/INV/requirements.md:252 |
| TRACE_GAP | 'REQ_F4114.8.3' has no data structure. | docs/02-modules/INV/requirements.md:253 |
| TRACE_GAP | 'REQ_F4114.10.6' has no interface. | docs/02-modules/INV/requirements.md:261 |
| TRACE_GAP | 'REQ_F4114.10.7' has no interface. | docs/02-modules/INV/requirements.md:269 |
| TRACE_GAP | 'REQ_F4114.10.4' has no interface. | docs/02-modules/INV/requirements.md:83 |
| TRACE_GAP | 'REQ_F4114.10.5' has no interface. | docs/02-modules/INV/requirements.md:84 |
| TRACE_GAP | 'REQ_F4117.31.1' has no data structure, interface. | docs/02-modules/MD/requirements.md:13 |
| TRACE_GAP | 'REQ_F4117.33.5' has no interface. | docs/02-modules/MD/requirements.md:227 |
| TRACE_GAP | 'REQ_F4117.36.5' has no interface. | docs/02-modules/MD/requirements.md:265 |
| TRACE_GAP | 'REQ_F4117.13.5' has no interface. | docs/02-modules/MD/requirements.md:282 |
| TRACE_GAP | 'REQ_F4117.5.5' has no interface. | docs/02-modules/MD/requirements.md:304 |
| TRACE_GAP | 'REQ_F4117.11.5' has no interface. | docs/02-modules/MD/requirements.md:309 |
| TRACE_GAP | 'REQ_F4117.6.5' has no interface. | docs/02-modules/MD/requirements.md:332 |
| TRACE_GAP | 'REQ_F4117.24.1' has no data structure, interface. | docs/02-modules/SYS/requirements.md:116 |
| TRACE_GAP | 'REQ_F4117.24.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:117 |
| TRACE_GAP | 'REQ_F4117.24.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:118 |
| TRACE_GAP | 'REQ_F4117.24.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:119 |
| TRACE_GAP | 'REQ_F4117.24.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:120 |
| TRACE_GAP | 'REQ_F4117.24.6' has no data structure, interface. | docs/02-modules/SYS/requirements.md:121 |
| TRACE_GAP | 'REQ_F4117.24.7' has no data structure. | docs/02-modules/SYS/requirements.md:122 |
| TRACE_GAP | 'REQ_F4117.25.1' has no interface. | docs/02-modules/SYS/requirements.md:134 |
| TRACE_GAP | 'REQ_F4117.25.3' has no interface. | docs/02-modules/SYS/requirements.md:136 |
| TRACE_GAP | 'REQ_F4117.25.5' has no interface. | docs/02-modules/SYS/requirements.md:138 |
| TRACE_GAP | 'REQ_F4117.27.4' has no interface. | docs/02-modules/SYS/requirements.md:155 |
| TRACE_GAP | 'REQ_F4117.26.5' has no interface. | docs/02-modules/SYS/requirements.md:179 |
| TRACE_GAP | 'REQ_F4117.28.1' has no data structure. | docs/02-modules/SYS/requirements.md:210 |
| TRACE_GAP | 'REQ_F4117.28.2' has no data structure. | docs/02-modules/SYS/requirements.md:211 |
| TRACE_GAP | 'REQ_F4117.28.3' has no data structure. | docs/02-modules/SYS/requirements.md:212 |
| TRACE_GAP | 'REQ_F4117.28.4' has no data structure. | docs/02-modules/SYS/requirements.md:213 |
| TRACE_GAP | 'REQ_F4117.28.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:214 |
| TRACE_GAP | 'REQ_F4117.28.6' has no data structure. | docs/02-modules/SYS/requirements.md:215 |
| TRACE_GAP | 'REQ_F4117.29.4' has no interface. | docs/02-modules/SYS/requirements.md:230 |
| TRACE_GAP | 'REQ_F4117.29.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:231 |
| TRACE_GAP | 'REQ_F4117.29.6' has no data structure. | docs/02-modules/SYS/requirements.md:232 |
| TRACE_GAP | 'REQ_F4117.15.3' has no interface. | docs/02-modules/SYS/requirements.md:246 |
| TRACE_GAP | 'REQ_F4117.16.3' has no interface. | docs/02-modules/SYS/requirements.md:262 |
| TRACE_GAP | 'REQ_F4117.17.3' has no interface. | docs/02-modules/SYS/requirements.md:276 |
| TRACE_GAP | 'REQ_F4117.30.1' has no interface. | docs/02-modules/SYS/requirements.md:288 |
| TRACE_GAP | 'REQ_F4111.1.3' has no data structure. | docs/02-modules/SYS/requirements.md:44 |
| TRACE_GAP | 'REQ_F4117.22.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:78 |
| TRACE_GAP | 'REQ_F4117.22.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:79 |
| TRACE_GAP | 'REQ_F4117.22.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:80 |
| TRACE_GAP | 'REQ_F4117.22.5' has no data structure. | docs/02-modules/SYS/requirements.md:81 |
| TRACE_GAP | 'REQ_F4117.23.5' has no interface. | docs/02-modules/SYS/requirements.md:97 |
| TRACE_GAP | 'REQ_F4117.23.7' has no interface. | docs/02-modules/SYS/requirements.md:99 |

## Info（0）

無。
