# 一致性檢查報告

> 由 `tools/docgen` 自動產生（MASTER_PROMPT 15.8），不得手動修改。產生日期：2026-12-24；資料庫：localhost\MSSQLSERVER2022/myerp。

## 摘要

| 項目 | 數量 |
|---|---|
| 功能需求 REQ_F | 615 |
| 非功能需求 REQ_NF | 34 |
| 資料結構 REQ_DS43 | 164 |
| 介面 | 369 |
| 介面欄位 REQ_IO_A | 1884 |
| 測試案例 | 2682 |
| BlueWhale 對照項目 | 460 |
| Error | 0 |
| Warning | 247 |
| Info | 0 |

**結果：通過（沒有 Error）。**

## Error（0）

無。

## Warning（247）

| 代碼 | 說明 | 位置 |
|---|---|---|
| PARITY_OPEN | BlueWhale parity (Function): 34 of 222 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Interface): 21 of 150 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Table): 56 of 88 entries are not done yet. | - |
| TRACE_GAP | 'REQ_F4117.6.4' has no interface. | docs/02-modules/BI/requirements.md:101 |
| TRACE_GAP | 'REQ_F4117.7.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:113 |
| TRACE_GAP | 'REQ_F4117.7.2' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:114 |
| TRACE_GAP | 'REQ_F4117.7.3' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:115 |
| TRACE_GAP | 'REQ_F4117.7.4' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:116 |
| TRACE_GAP | 'REQ_F4117.7.5' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:117 |
| TRACE_GAP | 'REQ_F4117.5.1' has no data structure, test case. | docs/02-modules/BI/requirements.md:49 |
| TRACE_GAP | 'REQ_F4117.5.2' has no test case. | docs/02-modules/BI/requirements.md:50 |
| TRACE_GAP | 'REQ_F4117.5.3' has no test case. | docs/02-modules/BI/requirements.md:51 |
| TRACE_GAP | 'REQ_F4117.5.6' has no test case. | docs/02-modules/BI/requirements.md:54 |
| TRACE_GAP | 'REQ_F4117.5.7' has no test case. | docs/02-modules/BI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4117.1.5' has no test case. | docs/02-modules/BI/requirements.md:71 |
| TRACE_GAP | 'REQ_F4117.2.5' has no test case. | docs/02-modules/BI/requirements.md:76 |
| TRACE_GAP | 'REQ_F4117.3.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:77 |
| TRACE_GAP | 'REQ_F4117.3.2' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:78 |
| TRACE_GAP | 'REQ_F4117.3.3' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:79 |
| TRACE_GAP | 'REQ_F4117.3.4' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:80 |
| TRACE_GAP | 'REQ_F4117.3.5' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:81 |
| TRACE_GAP | 'REQ_F4117.6.2' has no interface. | docs/02-modules/BI/requirements.md:99 |
| TRACE_GAP | 'REQ_F4119.1.1' has no data structure, test case. | docs/02-modules/CO/requirements.md:16 |
| TRACE_GAP | 'REQ_F4119.1.2' has no data structure, test case. | docs/02-modules/CO/requirements.md:17 |
| TRACE_GAP | 'REQ_F4119.1.3' has no data structure, test case. | docs/02-modules/CO/requirements.md:18 |
| TRACE_GAP | 'REQ_F4119.2.1' has no data structure, test case. | docs/02-modules/CO/requirements.md:19 |
| TRACE_GAP | 'REQ_F4119.2.2' has no data structure, test case. | docs/02-modules/CO/requirements.md:20 |
| TRACE_GAP | 'REQ_F4119.2.3' has no data structure, test case. | docs/02-modules/CO/requirements.md:21 |
| TRACE_GAP | 'REQ_F4119.3.1' has no data structure, test case. | docs/02-modules/CO/requirements.md:22 |
| TRACE_GAP | 'REQ_F4119.3.2' has no data structure, test case. | docs/02-modules/CO/requirements.md:23 |
| TRACE_GAP | 'REQ_F4119.3.3' has no data structure, test case. | docs/02-modules/CO/requirements.md:24 |
| TRACE_GAP | 'REQ_F4119.4.1' has no data structure, test case. | docs/02-modules/CO/requirements.md:25 |
| TRACE_GAP | 'REQ_F4119.4.2' has no data structure, test case. | docs/02-modules/CO/requirements.md:26 |
| TRACE_GAP | 'REQ_F4119.4.3' has no data structure, test case. | docs/02-modules/CO/requirements.md:27 |
| TRACE_GAP | 'REQ_F4119.4.4' has no data structure, test case. | docs/02-modules/CO/requirements.md:28 |
| TRACE_GAP | 'REQ_F41112.1.1' has no data structure, test case. | docs/02-modules/CRM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41112.1.2' has no data structure, test case. | docs/02-modules/CRM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41112.1.3' has no data structure, test case. | docs/02-modules/CRM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41112.2.1' has no data structure, test case. | docs/02-modules/CRM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41112.2.2' has no data structure, test case. | docs/02-modules/CRM/requirements.md:21 |
| TRACE_GAP | 'REQ_F41112.2.3' has no data structure, test case. | docs/02-modules/CRM/requirements.md:22 |
| TRACE_GAP | 'REQ_F41112.3.1' has no data structure, test case. | docs/02-modules/CRM/requirements.md:23 |
| TRACE_GAP | 'REQ_F41112.3.2' has no data structure, test case. | docs/02-modules/CRM/requirements.md:24 |
| TRACE_GAP | 'REQ_F41112.4.1' has no data structure, test case. | docs/02-modules/CRM/requirements.md:25 |
| TRACE_GAP | 'REQ_F41112.4.2' has no data structure, test case. | docs/02-modules/CRM/requirements.md:26 |
| TRACE_GAP | 'REQ_F41112.4.3' has no data structure, test case. | docs/02-modules/CRM/requirements.md:27 |
| TRACE_GAP | 'REQ_F41112.5.1' has no data structure, test case. | docs/02-modules/CRM/requirements.md:28 |
| TRACE_GAP | 'REQ_F41112.5.2' has no data structure, test case. | docs/02-modules/CRM/requirements.md:29 |
| TRACE_GAP | 'REQ_F41112.5.3' has no data structure, test case. | docs/02-modules/CRM/requirements.md:30 |
| TRACE_GAP | 'REQ_F4116.1.9' has no interface. | docs/02-modules/FI/requirements.md:189 |
| TRACE_GAP | 'REQ_F4116.1.14' has no interface. | docs/02-modules/FI/requirements.md:194 |
| TRACE_GAP | 'REQ_F4116.2.5' has no interface. | docs/02-modules/FI/requirements.md:246 |
| TRACE_GAP | 'REQ_F4116.4.5' has no interface. | docs/02-modules/FI/requirements.md:268 |
| TRACE_GAP | 'REQ_F4116.12.1' has no interface. | docs/02-modules/FI/requirements.md:335 |
| TRACE_GAP | 'REQ_F4116.12.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:337 |
| TRACE_GAP | 'REQ_F4116.13.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:369 |
| TRACE_GAP | 'REQ_F4116.13.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:370 |
| TRACE_GAP | 'REQ_F4116.13.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:371 |
| TRACE_GAP | 'REQ_F4116.13.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:372 |
| TRACE_GAP | 'REQ_F4116.13.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:373 |
| TRACE_GAP | 'REQ_F4116.13.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:374 |
| TRACE_GAP | 'REQ_F4116.14.1' has no interface. | docs/02-modules/FI/requirements.md:385 |
| TRACE_GAP | 'REQ_F4116.14.2' has no interface. | docs/02-modules/FI/requirements.md:386 |
| TRACE_GAP | 'REQ_F4116.14.3' has no interface. | docs/02-modules/FI/requirements.md:387 |
| TRACE_GAP | 'REQ_F4116.15.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:388 |
| TRACE_GAP | 'REQ_F4116.15.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:389 |
| TRACE_GAP | 'REQ_F4116.15.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:390 |
| TRACE_GAP | 'REQ_F4116.16.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:391 |
| TRACE_GAP | 'REQ_F4116.16.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:392 |
| TRACE_GAP | 'REQ_F4116.16.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:393 |
| TRACE_GAP | 'REQ_F4116.17.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:405 |
| TRACE_GAP | 'REQ_F4116.17.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:406 |
| TRACE_GAP | 'REQ_F4116.17.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:407 |
| TRACE_GAP | 'REQ_F4116.17.4' has no data structure, interface. | docs/02-modules/FI/requirements.md:408 |
| TRACE_GAP | 'REQ_F4116.17.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:409 |
| TRACE_GAP | 'REQ_F4116.17.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:410 |
| TRACE_GAP | 'REQ_F4116.18.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:422 |
| TRACE_GAP | 'REQ_F4116.18.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:423 |
| TRACE_GAP | 'REQ_F4116.18.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:424 |
| TRACE_GAP | 'REQ_F4116.18.4' has no data structure, interface. | docs/02-modules/FI/requirements.md:425 |
| TRACE_GAP | 'REQ_F4116.18.5' has no data structure, interface. | docs/02-modules/FI/requirements.md:426 |
| TRACE_GAP | 'REQ_F4116.18.6' has no data structure, interface. | docs/02-modules/FI/requirements.md:427 |
| TRACE_GAP | 'REQ_F4116.7.2' has no interface. | docs/02-modules/FI/requirements.md:43 |
| TRACE_GAP | 'REQ_F4116.19.3' has no test case. | docs/02-modules/FI/requirements.md:439 |
| TRACE_GAP | 'REQ_F4116.7.3' has no interface. | docs/02-modules/FI/requirements.md:44 |
| TRACE_GAP | 'REQ_F4116.9.7' has no interface. | docs/02-modules/FI/requirements.md:449 |
| TRACE_GAP | 'REQ_F4116.20.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:465 |
| TRACE_GAP | 'REQ_F4116.20.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:466 |
| TRACE_GAP | 'REQ_F4116.20.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:467 |
| TRACE_GAP | 'REQ_F4116.20.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:468 |
| TRACE_GAP | 'REQ_F4116.20.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:469 |
| TRACE_GAP | 'REQ_F4116.20.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:470 |
| TRACE_GAP | 'REQ_F4116.8.1' has no interface. | docs/02-modules/FI/requirements.md:54 |
| TRACE_GAP | 'REQ_F4116.8.2' has no interface. | docs/02-modules/FI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4116.9.1' has no interface. | docs/02-modules/FI/requirements.md:84 |
| TRACE_GAP | 'REQ_F4116.9.2' has no interface. | docs/02-modules/FI/requirements.md:85 |
| TRACE_GAP | 'REQ_F4116.10.2' has no interface. | docs/02-modules/FI/requirements.md:96 |
| TRACE_GAP | 'REQ_F41113.1.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:20 |
| TRACE_GAP | 'REQ_F41113.1.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:21 |
| TRACE_GAP | 'REQ_F41113.2.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:22 |
| TRACE_GAP | 'REQ_F41113.2.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:23 |
| TRACE_GAP | 'REQ_F41113.3.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:24 |
| TRACE_GAP | 'REQ_F41113.3.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:25 |
| TRACE_GAP | 'REQ_F41113.4.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:26 |
| TRACE_GAP | 'REQ_F41113.4.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:27 |
| TRACE_GAP | 'REQ_F41113.5.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:28 |
| TRACE_GAP | 'REQ_F41113.5.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:29 |
| TRACE_GAP | 'REQ_F41113.6.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:30 |
| TRACE_GAP | 'REQ_F41113.6.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:31 |
| TRACE_GAP | 'REQ_F41113.7.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:32 |
| TRACE_GAP | 'REQ_F41113.7.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:33 |
| TRACE_GAP | 'REQ_F41113.8.1' has no data structure, test case. | docs/02-modules/HR/requirements.md:34 |
| TRACE_GAP | 'REQ_F41113.8.2' has no data structure, test case. | docs/02-modules/HR/requirements.md:35 |
| TRACE_GAP | 'REQ_F4115.16.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:11 |
| TRACE_GAP | 'REQ_F4115.16.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:12 |
| TRACE_GAP | 'REQ_F4115.16.3' has no data structure, interface. | docs/02-modules/INV/requirements.md:13 |
| TRACE_GAP | 'REQ_F4115.9.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:190 |
| TRACE_GAP | 'REQ_F4115.9.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:191 |
| TRACE_GAP | 'REQ_F4115.9.3' has no interface. | docs/02-modules/INV/requirements.md:192 |
| TRACE_GAP | 'REQ_F4115.10.1' has no interface. | docs/02-modules/INV/requirements.md:206 |
| TRACE_GAP | 'REQ_F4115.10.2' has no interface. | docs/02-modules/INV/requirements.md:207 |
| TRACE_GAP | 'REQ_F4115.8.1' has no data structure. | docs/02-modules/INV/requirements.md:251 |
| TRACE_GAP | 'REQ_F4115.8.2' has no data structure. | docs/02-modules/INV/requirements.md:252 |
| TRACE_GAP | 'REQ_F4115.8.3' has no data structure. | docs/02-modules/INV/requirements.md:253 |
| TRACE_GAP | 'REQ_F4115.10.6' has no interface. | docs/02-modules/INV/requirements.md:261 |
| TRACE_GAP | 'REQ_F4115.10.7' has no interface. | docs/02-modules/INV/requirements.md:269 |
| TRACE_GAP | 'REQ_F4115.10.4' has no interface. | docs/02-modules/INV/requirements.md:83 |
| TRACE_GAP | 'REQ_F4115.10.5' has no interface. | docs/02-modules/INV/requirements.md:84 |
| TRACE_GAP | 'REQ_F4118.31.1' has no data structure, interface. | docs/02-modules/MD/requirements.md:13 |
| TRACE_GAP | 'REQ_F4118.3.8' has no data structure, interface, test case. | docs/02-modules/MD/requirements.md:184 |
| TRACE_GAP | 'REQ_F4118.33.5' has no interface. | docs/02-modules/MD/requirements.md:227 |
| TRACE_GAP | 'REQ_F4118.36.5' has no interface. | docs/02-modules/MD/requirements.md:265 |
| TRACE_GAP | 'REQ_F4118.13.5' has no interface. | docs/02-modules/MD/requirements.md:282 |
| TRACE_GAP | 'REQ_F4118.5.5' has no interface. | docs/02-modules/MD/requirements.md:304 |
| TRACE_GAP | 'REQ_F4118.11.5' has no interface. | docs/02-modules/MD/requirements.md:309 |
| TRACE_GAP | 'REQ_F4118.6.5' has no interface. | docs/02-modules/MD/requirements.md:332 |
| TRACE_GAP | 'REQ_F41111.1.1' has no data structure, test case. | docs/02-modules/PM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41111.1.2' has no data structure, test case. | docs/02-modules/PM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41111.1.3' has no data structure, test case. | docs/02-modules/PM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41111.2.1' has no data structure, test case. | docs/02-modules/PM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41111.2.2' has no data structure, test case. | docs/02-modules/PM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41111.2.3' has no data structure, test case. | docs/02-modules/PM/requirements.md:21 |
| TRACE_GAP | 'REQ_F41111.3.1' has no data structure, test case. | docs/02-modules/PM/requirements.md:22 |
| TRACE_GAP | 'REQ_F41111.3.2' has no data structure, test case. | docs/02-modules/PM/requirements.md:23 |
| TRACE_GAP | 'REQ_F41111.3.3' has no data structure, test case. | docs/02-modules/PM/requirements.md:24 |
| TRACE_GAP | 'REQ_F41111.4.1' has no data structure, test case. | docs/02-modules/PM/requirements.md:25 |
| TRACE_GAP | 'REQ_F41111.4.2' has no data structure, test case. | docs/02-modules/PM/requirements.md:26 |
| TRACE_GAP | 'REQ_F41111.4.3' has no data structure, test case. | docs/02-modules/PM/requirements.md:27 |
| TRACE_GAP | 'REQ_F4113.1.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:21 |
| TRACE_GAP | 'REQ_F4113.1.2' has no data structure, test case. | docs/02-modules/PP/requirements.md:22 |
| TRACE_GAP | 'REQ_F4113.1.3' has no data structure, test case. | docs/02-modules/PP/requirements.md:23 |
| TRACE_GAP | 'REQ_F4113.1.4' has no data structure, test case. | docs/02-modules/PP/requirements.md:24 |
| TRACE_GAP | 'REQ_F4113.1.5' has no data structure, test case. | docs/02-modules/PP/requirements.md:25 |
| TRACE_GAP | 'REQ_F4113.1.6' has no data structure, test case. | docs/02-modules/PP/requirements.md:26 |
| TRACE_GAP | 'REQ_F4113.1.7' has no data structure, test case. | docs/02-modules/PP/requirements.md:27 |
| TRACE_GAP | 'REQ_F4113.1.8' has no data structure, test case. | docs/02-modules/PP/requirements.md:28 |
| TRACE_GAP | 'REQ_F4113.1.9' has no data structure, test case. | docs/02-modules/PP/requirements.md:29 |
| TRACE_GAP | 'REQ_F4113.1.10' has no data structure, test case. | docs/02-modules/PP/requirements.md:30 |
| TRACE_GAP | 'REQ_F4113.2.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:31 |
| TRACE_GAP | 'REQ_F4113.2.2' has no data structure, test case. | docs/02-modules/PP/requirements.md:32 |
| TRACE_GAP | 'REQ_F4113.2.3' has no data structure, test case. | docs/02-modules/PP/requirements.md:33 |
| TRACE_GAP | 'REQ_F4113.2.4' has no data structure, test case. | docs/02-modules/PP/requirements.md:34 |
| TRACE_GAP | 'REQ_F4113.2.5' has no data structure, test case. | docs/02-modules/PP/requirements.md:35 |
| TRACE_GAP | 'REQ_F4113.2.6' has no data structure, test case. | docs/02-modules/PP/requirements.md:36 |
| TRACE_GAP | 'REQ_F4113.3.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:37 |
| TRACE_GAP | 'REQ_F4113.3.2' has no data structure, test case. | docs/02-modules/PP/requirements.md:38 |
| TRACE_GAP | 'REQ_F4113.3.3' has no data structure, test case. | docs/02-modules/PP/requirements.md:39 |
| TRACE_GAP | 'REQ_F4113.3.4' has no data structure, test case. | docs/02-modules/PP/requirements.md:40 |
| TRACE_GAP | 'REQ_F4113.3.5' has no data structure, test case. | docs/02-modules/PP/requirements.md:41 |
| TRACE_GAP | 'REQ_F4113.3.6' has no data structure, test case. | docs/02-modules/PP/requirements.md:42 |
| TRACE_GAP | 'REQ_F4113.4.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:43 |
| TRACE_GAP | 'REQ_F4113.4.2' has no data structure, test case. | docs/02-modules/PP/requirements.md:44 |
| TRACE_GAP | 'REQ_F4113.4.3' has no data structure, test case. | docs/02-modules/PP/requirements.md:45 |
| TRACE_GAP | 'REQ_F4113.4.4' has no data structure, test case. | docs/02-modules/PP/requirements.md:46 |
| TRACE_GAP | 'REQ_F4113.4.5' has no data structure, test case. | docs/02-modules/PP/requirements.md:47 |
| TRACE_GAP | 'REQ_F4113.4.6' has no data structure, test case. | docs/02-modules/PP/requirements.md:48 |
| TRACE_GAP | 'REQ_F4113.5.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:49 |
| TRACE_GAP | 'REQ_F4113.6.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:50 |
| TRACE_GAP | 'REQ_F4113.7.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:51 |
| TRACE_GAP | 'REQ_F4113.8.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:52 |
| TRACE_GAP | 'REQ_F4113.9.1' has no data structure, test case. | docs/02-modules/PP/requirements.md:53 |
| TRACE_GAP | 'REQ_F4113.2.7' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:54 |
| TRACE_GAP | 'REQ_F41114.1.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:18 |
| TRACE_GAP | 'REQ_F41114.1.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:19 |
| TRACE_GAP | 'REQ_F41114.2.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:20 |
| TRACE_GAP | 'REQ_F41114.2.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:21 |
| TRACE_GAP | 'REQ_F41114.3.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:22 |
| TRACE_GAP | 'REQ_F41114.3.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:23 |
| TRACE_GAP | 'REQ_F41114.4.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:24 |
| TRACE_GAP | 'REQ_F41114.4.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:25 |
| TRACE_GAP | 'REQ_F41114.5.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:26 |
| TRACE_GAP | 'REQ_F41114.5.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:27 |
| TRACE_GAP | 'REQ_F41114.6.1' has no data structure, test case. | docs/02-modules/PS/requirements.md:28 |
| TRACE_GAP | 'REQ_F41114.6.2' has no data structure, test case. | docs/02-modules/PS/requirements.md:29 |
| TRACE_GAP | 'REQ_F41110.1.1' has no data structure, test case. | docs/02-modules/QM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41110.1.2' has no data structure, test case. | docs/02-modules/QM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41110.1.3' has no data structure, test case. | docs/02-modules/QM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41110.1.4' has no data structure, test case. | docs/02-modules/QM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41110.2.1' has no data structure, test case. | docs/02-modules/QM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41110.2.2' has no data structure, test case. | docs/02-modules/QM/requirements.md:21 |
| TRACE_GAP | 'REQ_F41110.2.3' has no data structure, test case. | docs/02-modules/QM/requirements.md:22 |
| TRACE_GAP | 'REQ_F41110.3.1' has no data structure, test case. | docs/02-modules/QM/requirements.md:23 |
| TRACE_GAP | 'REQ_F41110.3.2' has no data structure, test case. | docs/02-modules/QM/requirements.md:24 |
| TRACE_GAP | 'REQ_F41110.3.3' has no data structure, test case. | docs/02-modules/QM/requirements.md:25 |
| TRACE_GAP | 'REQ_F41110.4.1' has no data structure, test case. | docs/02-modules/QM/requirements.md:26 |
| TRACE_GAP | 'REQ_F41110.4.2' has no data structure, test case. | docs/02-modules/QM/requirements.md:27 |
| TRACE_GAP | 'REQ_F41115.1.1' has no data structure, test case. | docs/02-modules/SCM/requirements.md:15 |
| TRACE_GAP | 'REQ_F41115.1.2' has no data structure, test case. | docs/02-modules/SCM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41115.1.3' has no data structure, test case. | docs/02-modules/SCM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41115.2.1' has no data structure, test case. | docs/02-modules/SCM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41115.2.2' has no data structure, test case. | docs/02-modules/SCM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41115.2.3' has no data structure, test case. | docs/02-modules/SCM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41115.3.1' has no data structure, test case. | docs/02-modules/SCM/requirements.md:21 |
| TRACE_GAP | 'REQ_F41115.3.2' has no data structure, test case. | docs/02-modules/SCM/requirements.md:22 |
| TRACE_GAP | 'REQ_F41115.3.3' has no data structure, test case. | docs/02-modules/SCM/requirements.md:23 |
| TRACE_GAP | 'REQ_F4118.24.1' has no data structure, interface. | docs/02-modules/SYS/requirements.md:116 |
| TRACE_GAP | 'REQ_F4118.24.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:117 |
| TRACE_GAP | 'REQ_F4118.24.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:118 |
| TRACE_GAP | 'REQ_F4118.24.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:119 |
| TRACE_GAP | 'REQ_F4118.24.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:120 |
| TRACE_GAP | 'REQ_F4118.24.6' has no data structure, interface. | docs/02-modules/SYS/requirements.md:121 |
| TRACE_GAP | 'REQ_F4118.24.7' has no data structure. | docs/02-modules/SYS/requirements.md:122 |
| TRACE_GAP | 'REQ_F4118.25.1' has no interface. | docs/02-modules/SYS/requirements.md:134 |
| TRACE_GAP | 'REQ_F4118.25.3' has no interface. | docs/02-modules/SYS/requirements.md:136 |
| TRACE_GAP | 'REQ_F4118.25.5' has no interface. | docs/02-modules/SYS/requirements.md:138 |
| TRACE_GAP | 'REQ_F4118.27.4' has no interface. | docs/02-modules/SYS/requirements.md:155 |
| TRACE_GAP | 'REQ_F4118.26.5' has no interface. | docs/02-modules/SYS/requirements.md:179 |
| TRACE_GAP | 'REQ_F4118.28.1' has no data structure. | docs/02-modules/SYS/requirements.md:210 |
| TRACE_GAP | 'REQ_F4118.28.2' has no data structure. | docs/02-modules/SYS/requirements.md:211 |
| TRACE_GAP | 'REQ_F4118.28.3' has no data structure. | docs/02-modules/SYS/requirements.md:212 |
| TRACE_GAP | 'REQ_F4118.28.4' has no data structure. | docs/02-modules/SYS/requirements.md:213 |
| TRACE_GAP | 'REQ_F4118.28.5' has no data structure. | docs/02-modules/SYS/requirements.md:214 |
| TRACE_GAP | 'REQ_F4118.28.6' has no data structure. | docs/02-modules/SYS/requirements.md:215 |
| TRACE_GAP | 'REQ_F4118.29.4' has no interface. | docs/02-modules/SYS/requirements.md:230 |
| TRACE_GAP | 'REQ_F4118.29.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:231 |
| TRACE_GAP | 'REQ_F4118.29.6' has no data structure. | docs/02-modules/SYS/requirements.md:232 |
| TRACE_GAP | 'REQ_F4118.15.3' has no interface. | docs/02-modules/SYS/requirements.md:246 |
| TRACE_GAP | 'REQ_F4118.16.3' has no interface. | docs/02-modules/SYS/requirements.md:262 |
| TRACE_GAP | 'REQ_F4118.17.3' has no interface. | docs/02-modules/SYS/requirements.md:276 |
| TRACE_GAP | 'REQ_F4118.30.1' has no interface. | docs/02-modules/SYS/requirements.md:288 |
| TRACE_GAP | 'REQ_F4111.1.3' has no data structure. | docs/02-modules/SYS/requirements.md:44 |
| TRACE_GAP | 'REQ_F4118.22.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:78 |
| TRACE_GAP | 'REQ_F4118.22.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:79 |
| TRACE_GAP | 'REQ_F4118.22.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:80 |
| TRACE_GAP | 'REQ_F4118.22.5' has no data structure. | docs/02-modules/SYS/requirements.md:81 |
| TRACE_GAP | 'REQ_F4118.23.5' has no interface. | docs/02-modules/SYS/requirements.md:97 |
| TRACE_GAP | 'REQ_F4118.23.7' has no interface. | docs/02-modules/SYS/requirements.md:99 |

## Info（0）

無。
