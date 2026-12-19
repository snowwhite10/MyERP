# 一致性檢查報告

> 由 `tools/docgen` 自動產生（MASTER_PROMPT 15.8），不得手動修改。產生日期：2026-12-19；資料庫：localhost\MSSQLSERVER2022/myerp。

## 摘要

| 項目 | 數量 |
|---|---|
| 功能需求 REQ_F | 619 |
| 非功能需求 REQ_NF | 33 |
| 資料結構 REQ_DS43 | 163 |
| 介面 | 199 |
| 介面欄位 REQ_IO_A | 1001 |
| 測試案例 | 2682 |
| BlueWhale 對照項目 | 460 |
| Error | 0 |
| Warning | 374 |
| Info | 0 |

**結果：通過（沒有 Error）。**

## Error（0）

無。

## Warning（374）

| 代碼 | 說明 | 位置 |
|---|---|---|
| MISSING_SUBFUNCTION | 'REQ_F41110.1.2' has no sub-function name for 10.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41110.1.3' has no sub-function name for 10.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41110.2.1' has no sub-function name for 10.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41110.2.2' has no sub-function name for 10.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41110.2.3' has no sub-function name for 10.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41110.3.1' has no sub-function name for 10.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41110.3.2' has no sub-function name for 10.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41110.3.3' has no sub-function name for 10.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41110.4.1' has no sub-function name for 10.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41110.4.2' has no sub-function name for 10.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41110.4.3' has no sub-function name for 10.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41110.4.4' has no sub-function name for 10.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:21 |
| MISSING_SUBFUNCTION | 'REQ_F41110.1.1' has no sub-function name for 10.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CO/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41113.1.2' has no sub-function name for 13.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41113.1.3' has no sub-function name for 13.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41113.2.1' has no sub-function name for 13.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41113.2.2' has no sub-function name for 13.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41113.2.3' has no sub-function name for 13.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41113.3.1' has no sub-function name for 13.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41113.3.2' has no sub-function name for 13.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41113.4.1' has no sub-function name for 13.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41113.4.2' has no sub-function name for 13.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41113.4.3' has no sub-function name for 13.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41113.5.1' has no sub-function name for 13.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41113.5.2' has no sub-function name for 13.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:21 |
| MISSING_SUBFUNCTION | 'REQ_F41113.5.3' has no sub-function name for 13.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:22 |
| MISSING_SUBFUNCTION | 'REQ_F41113.1.1' has no sub-function name for 13.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/CRM/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41114.1.2' has no sub-function name for 14.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41114.2.1' has no sub-function name for 14.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41114.2.2' has no sub-function name for 14.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41114.3.1' has no sub-function name for 14.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41114.3.2' has no sub-function name for 14.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41114.4.1' has no sub-function name for 14.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41114.4.2' has no sub-function name for 14.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41114.5.1' has no sub-function name for 14.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41114.5.2' has no sub-function name for 14.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41114.6.1' has no sub-function name for 14.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41114.6.2' has no sub-function name for 14.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41114.7.1' has no sub-function name for 14.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:21 |
| MISSING_SUBFUNCTION | 'REQ_F41114.7.2' has no sub-function name for 14.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:22 |
| MISSING_SUBFUNCTION | 'REQ_F41114.8.1' has no sub-function name for 14.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:23 |
| MISSING_SUBFUNCTION | 'REQ_F41114.8.2' has no sub-function name for 14.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:24 |
| MISSING_SUBFUNCTION | 'REQ_F41114.1.1' has no sub-function name for 14.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/HR/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41112.1.2' has no sub-function name for 12.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41112.1.3' has no sub-function name for 12.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41112.2.1' has no sub-function name for 12.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41112.2.2' has no sub-function name for 12.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41112.2.3' has no sub-function name for 12.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41112.3.1' has no sub-function name for 12.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41112.3.2' has no sub-function name for 12.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41112.3.3' has no sub-function name for 12.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41112.4.1' has no sub-function name for 12.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41112.4.2' has no sub-function name for 12.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41112.4.3' has no sub-function name for 12.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41112.1.1' has no sub-function name for 12.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PM/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.2' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.3' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.4' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.5' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.6' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.7' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.8' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.9' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.10' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.1' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.2' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.3' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:21 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.4' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:22 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.5' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:23 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.6' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:24 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.1' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:25 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.2' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:26 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.3' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:27 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.4' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:28 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.5' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:29 |
| MISSING_SUBFUNCTION | 'REQ_F4113.3.6' has no sub-function name for 3.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:30 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.1' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:31 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.2' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:32 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.3' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:33 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.4' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:34 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.5' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:35 |
| MISSING_SUBFUNCTION | 'REQ_F4113.4.6' has no sub-function name for 3.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:36 |
| MISSING_SUBFUNCTION | 'REQ_F4113.5.1' has no sub-function name for 3.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:37 |
| MISSING_SUBFUNCTION | 'REQ_F4113.6.1' has no sub-function name for 3.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:38 |
| MISSING_SUBFUNCTION | 'REQ_F4113.7.1' has no sub-function name for 3.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:39 |
| MISSING_SUBFUNCTION | 'REQ_F4113.8.1' has no sub-function name for 3.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:40 |
| MISSING_SUBFUNCTION | 'REQ_F4113.9.1' has no sub-function name for 3.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:41 |
| MISSING_SUBFUNCTION | 'REQ_F4113.2.7' has no sub-function name for 3.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:42 |
| MISSING_SUBFUNCTION | 'REQ_F4113.1.1' has no sub-function name for 3.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PP/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41115.1.2' has no sub-function name for 15.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41115.2.1' has no sub-function name for 15.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41115.2.2' has no sub-function name for 15.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41115.3.1' has no sub-function name for 15.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41115.3.2' has no sub-function name for 15.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41115.4.1' has no sub-function name for 15.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41115.4.2' has no sub-function name for 15.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41115.5.1' has no sub-function name for 15.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41115.5.2' has no sub-function name for 15.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41115.6.1' has no sub-function name for 15.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41115.6.2' has no sub-function name for 15.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41115.1.1' has no sub-function name for 15.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/PS/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41111.1.2' has no sub-function name for 11.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41111.1.3' has no sub-function name for 11.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41111.1.4' has no sub-function name for 11.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41111.2.1' has no sub-function name for 11.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41111.2.2' has no sub-function name for 11.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41111.2.3' has no sub-function name for 11.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41111.3.1' has no sub-function name for 11.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41111.3.2' has no sub-function name for 11.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41111.3.3' has no sub-function name for 11.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:18 |
| MISSING_SUBFUNCTION | 'REQ_F41111.4.1' has no sub-function name for 11.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:19 |
| MISSING_SUBFUNCTION | 'REQ_F41111.4.2' has no sub-function name for 11.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:20 |
| MISSING_SUBFUNCTION | 'REQ_F41111.1.1' has no sub-function name for 11.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/QM/requirements.md:9 |
| MISSING_SUBFUNCTION | 'REQ_F41116.1.2' has no sub-function name for 16.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:10 |
| MISSING_SUBFUNCTION | 'REQ_F41116.1.3' has no sub-function name for 16.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:11 |
| MISSING_SUBFUNCTION | 'REQ_F41116.2.1' has no sub-function name for 16.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:12 |
| MISSING_SUBFUNCTION | 'REQ_F41116.2.2' has no sub-function name for 16.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F41116.2.3' has no sub-function name for 16.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F41116.3.1' has no sub-function name for 16.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F41116.3.2' has no sub-function name for 16.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:16 |
| MISSING_SUBFUNCTION | 'REQ_F41116.3.3' has no sub-function name for 16.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:17 |
| MISSING_SUBFUNCTION | 'REQ_F41116.1.1' has no sub-function name for 16.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/SCM/requirements.md:9 |
| PARITY_OPEN | BlueWhale parity (Function): 34 of 222 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Interface): 21 of 150 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Table): 56 of 88 entries are not done yet. | - |
| TRACE_GAP | 'REQ_F4117.6.4' has no interface. | docs/02-modules/BI/requirements.md:101 |
| TRACE_GAP | 'REQ_F4117.7.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:113 |
| TRACE_GAP | 'REQ_F4117.7.2' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:114 |
| TRACE_GAP | 'REQ_F4117.7.3' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:115 |
| TRACE_GAP | 'REQ_F4117.7.4' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:116 |
| TRACE_GAP | 'REQ_F4117.7.5' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:117 |
| TRACE_GAP | 'REQ_F4117.5.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:49 |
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
| TRACE_GAP | 'REQ_F41110.1.2' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:10 |
| TRACE_GAP | 'REQ_F41110.1.3' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:11 |
| TRACE_GAP | 'REQ_F41110.2.1' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:12 |
| TRACE_GAP | 'REQ_F41110.2.2' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:13 |
| TRACE_GAP | 'REQ_F41110.2.3' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:14 |
| TRACE_GAP | 'REQ_F41110.3.1' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:15 |
| TRACE_GAP | 'REQ_F41110.3.2' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:16 |
| TRACE_GAP | 'REQ_F41110.3.3' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:17 |
| TRACE_GAP | 'REQ_F41110.4.1' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:18 |
| TRACE_GAP | 'REQ_F41110.4.2' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:19 |
| TRACE_GAP | 'REQ_F41110.4.3' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:20 |
| TRACE_GAP | 'REQ_F41110.4.4' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:21 |
| TRACE_GAP | 'REQ_F41110.1.1' has no data structure, interface, test case. | docs/02-modules/CO/requirements.md:9 |
| TRACE_GAP | 'REQ_F41113.1.2' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:10 |
| TRACE_GAP | 'REQ_F41113.1.3' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:11 |
| TRACE_GAP | 'REQ_F41113.2.1' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:12 |
| TRACE_GAP | 'REQ_F41113.2.2' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:13 |
| TRACE_GAP | 'REQ_F41113.2.3' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:14 |
| TRACE_GAP | 'REQ_F41113.3.1' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:15 |
| TRACE_GAP | 'REQ_F41113.3.2' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41113.4.1' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41113.4.2' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41113.4.3' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41113.5.1' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41113.5.2' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:21 |
| TRACE_GAP | 'REQ_F41113.5.3' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:22 |
| TRACE_GAP | 'REQ_F41113.1.1' has no data structure, interface, test case. | docs/02-modules/CRM/requirements.md:9 |
| TRACE_GAP | 'REQ_F4116.1.9' has no interface. | docs/02-modules/FI/requirements.md:189 |
| TRACE_GAP | 'REQ_F4116.1.14' has no interface. | docs/02-modules/FI/requirements.md:194 |
| TRACE_GAP | 'REQ_F4116.2.5' has no interface. | docs/02-modules/FI/requirements.md:246 |
| TRACE_GAP | 'REQ_F4116.4.5' has no interface. | docs/02-modules/FI/requirements.md:268 |
| TRACE_GAP | 'REQ_F4116.12.1' has no interface. | docs/02-modules/FI/requirements.md:335 |
| TRACE_GAP | 'REQ_F4116.12.2' has no interface. | docs/02-modules/FI/requirements.md:336 |
| TRACE_GAP | 'REQ_F4116.12.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:337 |
| TRACE_GAP | 'REQ_F4116.13.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:357 |
| TRACE_GAP | 'REQ_F4116.13.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:358 |
| TRACE_GAP | 'REQ_F4116.13.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:359 |
| TRACE_GAP | 'REQ_F4116.13.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:360 |
| TRACE_GAP | 'REQ_F4116.13.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:361 |
| TRACE_GAP | 'REQ_F4116.13.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:362 |
| TRACE_GAP | 'REQ_F4116.14.1' has no interface. | docs/02-modules/FI/requirements.md:373 |
| TRACE_GAP | 'REQ_F4116.14.2' has no interface. | docs/02-modules/FI/requirements.md:374 |
| TRACE_GAP | 'REQ_F4116.14.3' has no interface. | docs/02-modules/FI/requirements.md:375 |
| TRACE_GAP | 'REQ_F4116.15.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:376 |
| TRACE_GAP | 'REQ_F4116.15.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:377 |
| TRACE_GAP | 'REQ_F4116.15.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:378 |
| TRACE_GAP | 'REQ_F4116.16.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:379 |
| TRACE_GAP | 'REQ_F4116.16.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:380 |
| TRACE_GAP | 'REQ_F4116.16.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:381 |
| TRACE_GAP | 'REQ_F4116.17.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:393 |
| TRACE_GAP | 'REQ_F4116.17.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:394 |
| TRACE_GAP | 'REQ_F4116.17.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:395 |
| TRACE_GAP | 'REQ_F4116.17.4' has no data structure, interface. | docs/02-modules/FI/requirements.md:396 |
| TRACE_GAP | 'REQ_F4116.17.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:397 |
| TRACE_GAP | 'REQ_F4116.17.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:398 |
| TRACE_GAP | 'REQ_F4116.18.1' has no data structure, interface. | docs/02-modules/FI/requirements.md:410 |
| TRACE_GAP | 'REQ_F4116.18.2' has no data structure, interface. | docs/02-modules/FI/requirements.md:411 |
| TRACE_GAP | 'REQ_F4116.18.3' has no data structure, interface. | docs/02-modules/FI/requirements.md:412 |
| TRACE_GAP | 'REQ_F4116.18.4' has no data structure, interface. | docs/02-modules/FI/requirements.md:413 |
| TRACE_GAP | 'REQ_F4116.18.5' has no data structure, interface. | docs/02-modules/FI/requirements.md:414 |
| TRACE_GAP | 'REQ_F4116.18.6' has no data structure, interface. | docs/02-modules/FI/requirements.md:415 |
| TRACE_GAP | 'REQ_F4116.19.3' has no test case. | docs/02-modules/FI/requirements.md:427 |
| TRACE_GAP | 'REQ_F4116.7.2' has no interface. | docs/02-modules/FI/requirements.md:43 |
| TRACE_GAP | 'REQ_F4116.9.7' has no interface. | docs/02-modules/FI/requirements.md:437 |
| TRACE_GAP | 'REQ_F4116.7.3' has no interface. | docs/02-modules/FI/requirements.md:44 |
| TRACE_GAP | 'REQ_F4116.20.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:453 |
| TRACE_GAP | 'REQ_F4116.20.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:454 |
| TRACE_GAP | 'REQ_F4116.20.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:455 |
| TRACE_GAP | 'REQ_F4116.20.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:456 |
| TRACE_GAP | 'REQ_F4116.20.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:457 |
| TRACE_GAP | 'REQ_F4116.20.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:458 |
| TRACE_GAP | 'REQ_F4116.8.1' has no interface. | docs/02-modules/FI/requirements.md:54 |
| TRACE_GAP | 'REQ_F4116.8.2' has no interface. | docs/02-modules/FI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4116.9.1' has no interface. | docs/02-modules/FI/requirements.md:84 |
| TRACE_GAP | 'REQ_F4116.9.2' has no interface. | docs/02-modules/FI/requirements.md:85 |
| TRACE_GAP | 'REQ_F4116.10.2' has no interface. | docs/02-modules/FI/requirements.md:96 |
| TRACE_GAP | 'REQ_F41114.1.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:10 |
| TRACE_GAP | 'REQ_F41114.2.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:11 |
| TRACE_GAP | 'REQ_F41114.2.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:12 |
| TRACE_GAP | 'REQ_F41114.3.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:13 |
| TRACE_GAP | 'REQ_F41114.3.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:14 |
| TRACE_GAP | 'REQ_F41114.4.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:15 |
| TRACE_GAP | 'REQ_F41114.4.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:16 |
| TRACE_GAP | 'REQ_F41114.5.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:17 |
| TRACE_GAP | 'REQ_F41114.5.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:18 |
| TRACE_GAP | 'REQ_F41114.6.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:19 |
| TRACE_GAP | 'REQ_F41114.6.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:20 |
| TRACE_GAP | 'REQ_F41114.7.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:21 |
| TRACE_GAP | 'REQ_F41114.7.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:22 |
| TRACE_GAP | 'REQ_F41114.8.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:23 |
| TRACE_GAP | 'REQ_F41114.8.2' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:24 |
| TRACE_GAP | 'REQ_F41114.1.1' has no data structure, interface, test case. | docs/02-modules/HR/requirements.md:9 |
| TRACE_GAP | 'REQ_F4115.28.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:11 |
| TRACE_GAP | 'REQ_F4115.28.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:12 |
| TRACE_GAP | 'REQ_F4115.28.3' has no data structure, interface. | docs/02-modules/INV/requirements.md:13 |
| TRACE_GAP | 'REQ_F4115.21.1' has no data structure, interface. | docs/02-modules/INV/requirements.md:190 |
| TRACE_GAP | 'REQ_F4115.21.2' has no data structure, interface. | docs/02-modules/INV/requirements.md:191 |
| TRACE_GAP | 'REQ_F4115.21.3' has no interface. | docs/02-modules/INV/requirements.md:192 |
| TRACE_GAP | 'REQ_F4115.22.1' has no interface. | docs/02-modules/INV/requirements.md:206 |
| TRACE_GAP | 'REQ_F4115.22.2' has no interface. | docs/02-modules/INV/requirements.md:207 |
| TRACE_GAP | 'REQ_F4115.20.1' has no data structure. | docs/02-modules/INV/requirements.md:251 |
| TRACE_GAP | 'REQ_F4115.20.2' has no data structure. | docs/02-modules/INV/requirements.md:252 |
| TRACE_GAP | 'REQ_F4115.20.3' has no data structure. | docs/02-modules/INV/requirements.md:253 |
| TRACE_GAP | 'REQ_F4115.22.6' has no interface. | docs/02-modules/INV/requirements.md:261 |
| TRACE_GAP | 'REQ_F4115.22.7' has no interface. | docs/02-modules/INV/requirements.md:269 |
| TRACE_GAP | 'REQ_F4115.29.1' has no interface. | docs/02-modules/INV/requirements.md:281 |
| TRACE_GAP | 'REQ_F4115.22.4' has no interface. | docs/02-modules/INV/requirements.md:83 |
| TRACE_GAP | 'REQ_F4115.22.5' has no interface. | docs/02-modules/INV/requirements.md:84 |
| TRACE_GAP | 'REQ_F4118.34.1' has no data structure, interface. | docs/02-modules/MD/requirements.md:13 |
| TRACE_GAP | 'REQ_F4118.3.8' has no data structure, interface, test case. | docs/02-modules/MD/requirements.md:184 |
| TRACE_GAP | 'REQ_F4118.36.5' has no interface. | docs/02-modules/MD/requirements.md:227 |
| TRACE_GAP | 'REQ_F4118.39.5' has no interface. | docs/02-modules/MD/requirements.md:265 |
| TRACE_GAP | 'REQ_F4118.14.5' has no interface. | docs/02-modules/MD/requirements.md:282 |
| TRACE_GAP | 'REQ_F4118.5.5' has no interface. | docs/02-modules/MD/requirements.md:304 |
| TRACE_GAP | 'REQ_F4118.12.5' has no interface. | docs/02-modules/MD/requirements.md:309 |
| TRACE_GAP | 'REQ_F4118.7.5' has no interface. | docs/02-modules/MD/requirements.md:332 |
| TRACE_GAP | 'REQ_F41112.1.2' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:10 |
| TRACE_GAP | 'REQ_F41112.1.3' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:11 |
| TRACE_GAP | 'REQ_F41112.2.1' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:12 |
| TRACE_GAP | 'REQ_F41112.2.2' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:13 |
| TRACE_GAP | 'REQ_F41112.2.3' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:14 |
| TRACE_GAP | 'REQ_F41112.3.1' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:15 |
| TRACE_GAP | 'REQ_F41112.3.2' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41112.3.3' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41112.4.1' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41112.4.2' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41112.4.3' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41112.1.1' has no data structure, interface, test case. | docs/02-modules/PM/requirements.md:9 |
| TRACE_GAP | 'REQ_F4113.1.2' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:10 |
| TRACE_GAP | 'REQ_F4113.1.3' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:11 |
| TRACE_GAP | 'REQ_F4113.1.4' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:12 |
| TRACE_GAP | 'REQ_F4113.1.5' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:13 |
| TRACE_GAP | 'REQ_F4113.1.6' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:14 |
| TRACE_GAP | 'REQ_F4113.1.7' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:15 |
| TRACE_GAP | 'REQ_F4113.1.8' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:16 |
| TRACE_GAP | 'REQ_F4113.1.9' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:17 |
| TRACE_GAP | 'REQ_F4113.1.10' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:18 |
| TRACE_GAP | 'REQ_F4113.2.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:19 |
| TRACE_GAP | 'REQ_F4113.2.2' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:20 |
| TRACE_GAP | 'REQ_F4113.2.3' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:21 |
| TRACE_GAP | 'REQ_F4113.2.4' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:22 |
| TRACE_GAP | 'REQ_F4113.2.5' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:23 |
| TRACE_GAP | 'REQ_F4113.2.6' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:24 |
| TRACE_GAP | 'REQ_F4113.3.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:25 |
| TRACE_GAP | 'REQ_F4113.3.2' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:26 |
| TRACE_GAP | 'REQ_F4113.3.3' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:27 |
| TRACE_GAP | 'REQ_F4113.3.4' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:28 |
| TRACE_GAP | 'REQ_F4113.3.5' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:29 |
| TRACE_GAP | 'REQ_F4113.3.6' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:30 |
| TRACE_GAP | 'REQ_F4113.4.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:31 |
| TRACE_GAP | 'REQ_F4113.4.2' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:32 |
| TRACE_GAP | 'REQ_F4113.4.3' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:33 |
| TRACE_GAP | 'REQ_F4113.4.4' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:34 |
| TRACE_GAP | 'REQ_F4113.4.5' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:35 |
| TRACE_GAP | 'REQ_F4113.4.6' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:36 |
| TRACE_GAP | 'REQ_F4113.5.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:37 |
| TRACE_GAP | 'REQ_F4113.6.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:38 |
| TRACE_GAP | 'REQ_F4113.7.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:39 |
| TRACE_GAP | 'REQ_F4113.8.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:40 |
| TRACE_GAP | 'REQ_F4113.9.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:41 |
| TRACE_GAP | 'REQ_F4113.2.7' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:42 |
| TRACE_GAP | 'REQ_F4113.1.1' has no data structure, interface, test case. | docs/02-modules/PP/requirements.md:9 |
| TRACE_GAP | 'REQ_F41115.1.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:10 |
| TRACE_GAP | 'REQ_F41115.2.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:11 |
| TRACE_GAP | 'REQ_F41115.2.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:12 |
| TRACE_GAP | 'REQ_F41115.3.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:13 |
| TRACE_GAP | 'REQ_F41115.3.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:14 |
| TRACE_GAP | 'REQ_F41115.4.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:15 |
| TRACE_GAP | 'REQ_F41115.4.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:16 |
| TRACE_GAP | 'REQ_F41115.5.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:17 |
| TRACE_GAP | 'REQ_F41115.5.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:18 |
| TRACE_GAP | 'REQ_F41115.6.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:19 |
| TRACE_GAP | 'REQ_F41115.6.2' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:20 |
| TRACE_GAP | 'REQ_F41115.1.1' has no data structure, interface, test case. | docs/02-modules/PS/requirements.md:9 |
| TRACE_GAP | 'REQ_F41111.1.2' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:10 |
| TRACE_GAP | 'REQ_F41111.1.3' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:11 |
| TRACE_GAP | 'REQ_F41111.1.4' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:12 |
| TRACE_GAP | 'REQ_F41111.2.1' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:13 |
| TRACE_GAP | 'REQ_F41111.2.2' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:14 |
| TRACE_GAP | 'REQ_F41111.2.3' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:15 |
| TRACE_GAP | 'REQ_F41111.3.1' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41111.3.2' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41111.3.3' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:18 |
| TRACE_GAP | 'REQ_F41111.4.1' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:19 |
| TRACE_GAP | 'REQ_F41111.4.2' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:20 |
| TRACE_GAP | 'REQ_F41111.1.1' has no data structure, interface, test case. | docs/02-modules/QM/requirements.md:9 |
| TRACE_GAP | 'REQ_F41116.1.2' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:10 |
| TRACE_GAP | 'REQ_F41116.1.3' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:11 |
| TRACE_GAP | 'REQ_F41116.2.1' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:12 |
| TRACE_GAP | 'REQ_F41116.2.2' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:13 |
| TRACE_GAP | 'REQ_F41116.2.3' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:14 |
| TRACE_GAP | 'REQ_F41116.3.1' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:15 |
| TRACE_GAP | 'REQ_F41116.3.2' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:16 |
| TRACE_GAP | 'REQ_F41116.3.3' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:17 |
| TRACE_GAP | 'REQ_F41116.1.1' has no data structure, interface, test case. | docs/02-modules/SCM/requirements.md:9 |
| TRACE_GAP | 'REQ_F4118.26.1' has no data structure, interface. | docs/02-modules/SYS/requirements.md:116 |
| TRACE_GAP | 'REQ_F4118.26.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:117 |
| TRACE_GAP | 'REQ_F4118.26.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:118 |
| TRACE_GAP | 'REQ_F4118.26.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:119 |
| TRACE_GAP | 'REQ_F4118.26.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:120 |
| TRACE_GAP | 'REQ_F4118.26.6' has no data structure, interface. | docs/02-modules/SYS/requirements.md:121 |
| TRACE_GAP | 'REQ_F4118.26.7' has no data structure. | docs/02-modules/SYS/requirements.md:122 |
| TRACE_GAP | 'REQ_F4118.27.1' has no interface. | docs/02-modules/SYS/requirements.md:134 |
| TRACE_GAP | 'REQ_F4118.27.3' has no interface. | docs/02-modules/SYS/requirements.md:136 |
| TRACE_GAP | 'REQ_F4118.27.5' has no interface. | docs/02-modules/SYS/requirements.md:138 |
| TRACE_GAP | 'REQ_F4118.29.4' has no interface. | docs/02-modules/SYS/requirements.md:155 |
| TRACE_GAP | 'REQ_F4118.28.5' has no interface. | docs/02-modules/SYS/requirements.md:179 |
| TRACE_GAP | 'REQ_F4118.30.1' has no interface. | docs/02-modules/SYS/requirements.md:194 |
| TRACE_GAP | 'REQ_F4118.30.2' has no interface. | docs/02-modules/SYS/requirements.md:195 |
| TRACE_GAP | 'REQ_F4118.30.3' has no interface. | docs/02-modules/SYS/requirements.md:196 |
| TRACE_GAP | 'REQ_F4118.31.1' has no data structure. | docs/02-modules/SYS/requirements.md:208 |
| TRACE_GAP | 'REQ_F4118.31.2' has no data structure. | docs/02-modules/SYS/requirements.md:209 |
| TRACE_GAP | 'REQ_F4118.31.3' has no data structure. | docs/02-modules/SYS/requirements.md:210 |
| TRACE_GAP | 'REQ_F4118.31.4' has no data structure. | docs/02-modules/SYS/requirements.md:211 |
| TRACE_GAP | 'REQ_F4118.31.5' has no data structure. | docs/02-modules/SYS/requirements.md:212 |
| TRACE_GAP | 'REQ_F4118.31.6' has no data structure. | docs/02-modules/SYS/requirements.md:213 |
| TRACE_GAP | 'REQ_F4118.32.4' has no interface. | docs/02-modules/SYS/requirements.md:228 |
| TRACE_GAP | 'REQ_F4118.32.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:229 |
| TRACE_GAP | 'REQ_F4118.32.6' has no data structure. | docs/02-modules/SYS/requirements.md:230 |
| TRACE_GAP | 'REQ_F4118.17.3' has no interface. | docs/02-modules/SYS/requirements.md:244 |
| TRACE_GAP | 'REQ_F4118.18.3' has no interface. | docs/02-modules/SYS/requirements.md:260 |
| TRACE_GAP | 'REQ_F4118.19.3' has no interface. | docs/02-modules/SYS/requirements.md:274 |
| TRACE_GAP | 'REQ_F4118.33.1' has no interface. | docs/02-modules/SYS/requirements.md:286 |
| TRACE_GAP | 'REQ_F4111.1.5' has no data structure. | docs/02-modules/SYS/requirements.md:44 |
| TRACE_GAP | 'REQ_F4118.24.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:78 |
| TRACE_GAP | 'REQ_F4118.24.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:79 |
| TRACE_GAP | 'REQ_F4118.24.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:80 |
| TRACE_GAP | 'REQ_F4118.24.5' has no data structure. | docs/02-modules/SYS/requirements.md:81 |
| TRACE_GAP | 'REQ_F4118.25.5' has no interface. | docs/02-modules/SYS/requirements.md:97 |
| TRACE_GAP | 'REQ_F4118.25.7' has no interface. | docs/02-modules/SYS/requirements.md:99 |

## Info（0）

無。
