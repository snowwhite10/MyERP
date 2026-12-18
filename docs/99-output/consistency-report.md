# 一致性檢查報告

> 由 `tools/docgen` 自動產生（MASTER_PROMPT 15.8），不得手動修改。產生日期：2026-12-18；資料庫：localhost\MSSQLSERVER2022/myerp。

## 摘要

| 項目 | 數量 |
|---|---|
| 功能需求 REQ_F | 617 |
| 非功能需求 REQ_NF | 33 |
| 資料結構 REQ_DS43 | 163 |
| 介面 | 196 |
| 介面欄位 REQ_IO_A | 896 |
| 測試案例 | 690 |
| BlueWhale 對照項目 | 460 |
| Error | 0 |
| Warning | 626 |
| Info | 0 |

**結果：通過（沒有 Error）。**

## Error（0）

無。

## Warning（626）

| 代碼 | 說明 | 位置 |
|---|---|---|
| INTERFACE_WITHOUT_ITEMS | Interface 7.3 'Purchase Summary Report (By Product) Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:114 |
| INTERFACE_WITHOUT_ITEMS | Interface 7.4 'Purchase Summary Report (By Supplier) Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:115 |
| INTERFACE_WITHOUT_ITEMS | Interface 7.7 'Sales Summary Report (By Product) Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:135 |
| INTERFACE_WITHOUT_ITEMS | Interface 7.8 'Sales Summary Report (By Client) Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:136 |
| INTERFACE_WITHOUT_ITEMS | Interface 7.15 'Product Inbound & Outbound Detail Report Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:156 |
| INTERFACE_WITHOUT_ITEMS | Interface 7.16 'Product Inbound & Outbound Summary Report Interface' has no REQ_IO items. | docs/02-modules/BI/ui-spec.md:157 |
| INTERFACE_WITHOUT_ITEMS | Interface 4.19 'Purchase Invoice View Interface' has no REQ_IO items. | docs/02-modules/PUR/ui-spec.md:52 |
| INTERFACE_WITHOUT_ITEMS | Interface 4.20 'Purchase Invoice Create Interface' has no REQ_IO items. | docs/02-modules/PUR/ui-spec.md:53 |
| INTERFACE_WITHOUT_ITEMS | Interface 4.21 'Purchase Invoice Edit Interface' has no REQ_IO items. | docs/02-modules/PUR/ui-spec.md:54 |
| INTERFACE_WITHOUT_ITEMS | Interface 4.17 'Purchase Return Create Interface' has no REQ_IO items. | docs/02-modules/PUR/ui-spec.md:68 |
| INTERFACE_WITHOUT_ITEMS | Interface 4.18 'Purchase Return Edit Interface' has no REQ_IO items. | docs/02-modules/PUR/ui-spec.md:69 |
| INTERFACE_WITHOUT_ITEMS | Interface 2.8 'Sales Outbound Create Interface' has no REQ_IO items. | docs/02-modules/SD/ui-spec.md:93 |
| INTERFACE_WITHOUT_ITEMS | Interface 2.9 'Sales Outbound Edit Interface' has no REQ_IO items. | docs/02-modules/SD/ui-spec.md:94 |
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
| MISSING_SUBFUNCTION | 'REQ_F4116.7.1' has no sub-function name for 6.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:13 |
| MISSING_SUBFUNCTION | 'REQ_F4116.7.2' has no sub-function name for 6.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:14 |
| MISSING_SUBFUNCTION | 'REQ_F4116.7.3' has no sub-function name for 6.7 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:15 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.1' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:152 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.2' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:153 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.3' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:154 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.4' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:155 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.5' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:156 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.6' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:157 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.7' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:158 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.8' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:159 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.9' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:160 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.10' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:161 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.11' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:162 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.12' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:163 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.13' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:164 |
| MISSING_SUBFUNCTION | 'REQ_F4116.1.14' has no sub-function name for 6.1 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:165 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.1' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:166 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.2' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:167 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.3' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:168 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.4' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:169 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.5' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:170 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.6' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:171 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.7' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:172 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.8' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:173 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.9' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:174 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.10' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:175 |
| MISSING_SUBFUNCTION | 'REQ_F4116.5.11' has no sub-function name for 6.5 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:176 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.1' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:188 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.2' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:189 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.3' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:190 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.4' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:191 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.5' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:192 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.6' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:193 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.7' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:194 |
| MISSING_SUBFUNCTION | 'REQ_F4116.3.8' has no sub-function name for 6.3 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:195 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.1' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:196 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.2' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:197 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.3' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:198 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.4' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:199 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.5' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:200 |
| MISSING_SUBFUNCTION | 'REQ_F4116.6.6' has no sub-function name for 6.6 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:201 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.1' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:213 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.2' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:214 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.3' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:215 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.4' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:216 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.5' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:217 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.6' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:218 |
| MISSING_SUBFUNCTION | 'REQ_F4116.2.7' has no sub-function name for 6.2 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:219 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.1' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:235 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.2' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:236 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.3' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:237 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.4' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:238 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.5' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:239 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.6' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:240 |
| MISSING_SUBFUNCTION | 'REQ_F4116.4.7' has no sub-function name for 6.4 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:241 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.1' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:25 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.2' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:26 |
| MISSING_SUBFUNCTION | 'REQ_F4116.11.1' has no sub-function name for 6.11 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:264 |
| MISSING_SUBFUNCTION | 'REQ_F4116.11.2' has no sub-function name for 6.11 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:265 |
| MISSING_SUBFUNCTION | 'REQ_F4116.11.3' has no sub-function name for 6.11 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:266 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.3' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:27 |
| MISSING_SUBFUNCTION | 'REQ_F4116.12.1' has no sub-function name for 6.12 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:306 |
| MISSING_SUBFUNCTION | 'REQ_F4116.12.2' has no sub-function name for 6.12 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:307 |
| MISSING_SUBFUNCTION | 'REQ_F4116.12.3' has no sub-function name for 6.12 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:308 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.1' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:328 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.2' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:329 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.3' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:330 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.4' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:331 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.5' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:332 |
| MISSING_SUBFUNCTION | 'REQ_F4116.13.6' has no sub-function name for 6.13 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:333 |
| MISSING_SUBFUNCTION | 'REQ_F4116.14.1' has no sub-function name for 6.14 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:344 |
| MISSING_SUBFUNCTION | 'REQ_F4116.14.2' has no sub-function name for 6.14 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:345 |
| MISSING_SUBFUNCTION | 'REQ_F4116.14.3' has no sub-function name for 6.14 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:346 |
| MISSING_SUBFUNCTION | 'REQ_F4116.15.1' has no sub-function name for 6.15 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:347 |
| MISSING_SUBFUNCTION | 'REQ_F4116.15.2' has no sub-function name for 6.15 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:348 |
| MISSING_SUBFUNCTION | 'REQ_F4116.15.3' has no sub-function name for 6.15 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:349 |
| MISSING_SUBFUNCTION | 'REQ_F4116.16.1' has no sub-function name for 6.16 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:350 |
| MISSING_SUBFUNCTION | 'REQ_F4116.16.2' has no sub-function name for 6.16 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:351 |
| MISSING_SUBFUNCTION | 'REQ_F4116.16.3' has no sub-function name for 6.16 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:352 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.1' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:364 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.2' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:365 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.3' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:366 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.4' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:367 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.5' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:368 |
| MISSING_SUBFUNCTION | 'REQ_F4116.17.6' has no sub-function name for 6.17 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:369 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.1' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:381 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.2' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:382 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.3' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:383 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.4' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:384 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.5' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:385 |
| MISSING_SUBFUNCTION | 'REQ_F4116.18.6' has no sub-function name for 6.18 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:386 |
| MISSING_SUBFUNCTION | 'REQ_F4116.19.1' has no sub-function name for 6.19 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:396 |
| MISSING_SUBFUNCTION | 'REQ_F4116.19.2' has no sub-function name for 6.19 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:397 |
| MISSING_SUBFUNCTION | 'REQ_F4116.19.3' has no sub-function name for 6.19 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:398 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.7' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:408 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.1' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:424 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.2' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:425 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.3' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:426 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.4' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:427 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.5' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:428 |
| MISSING_SUBFUNCTION | 'REQ_F4116.20.6' has no sub-function name for 6.20 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:429 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.4' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:43 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.5' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:44 |
| MISSING_SUBFUNCTION | 'REQ_F4116.8.6' has no sub-function name for 6.8 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:45 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.1' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:55 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.2' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:56 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.3' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:57 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.4' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:58 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.5' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:59 |
| MISSING_SUBFUNCTION | 'REQ_F4116.9.6' has no sub-function name for 6.9 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:60 |
| MISSING_SUBFUNCTION | 'REQ_F4116.10.1' has no sub-function name for 6.10 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:66 |
| MISSING_SUBFUNCTION | 'REQ_F4116.10.2' has no sub-function name for 6.10 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:67 |
| MISSING_SUBFUNCTION | 'REQ_F4116.10.3' has no sub-function name for 6.10 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/FI/requirements.md:68 |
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
| MISSING_SUBFUNCTION | 'REQ_F4115.29.1' has no sub-function name for 5.29 (add a 'Sub-function No. \| Sub-function' table). | docs/02-modules/INV/requirements.md:277 |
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
| PARITY_OPEN | BlueWhale parity (Function): 170 of 222 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Interface): 108 of 150 entries are not done yet. | - |
| PARITY_OPEN | BlueWhale parity (Table): 62 of 88 entries are not done yet. | - |
| TRACE_GAP | 'REQ_F4117.7.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:109 |
| TRACE_GAP | 'REQ_F4117.7.2' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:110 |
| TRACE_GAP | 'REQ_F4117.7.3' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:111 |
| TRACE_GAP | 'REQ_F4117.7.4' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:112 |
| TRACE_GAP | 'REQ_F4117.7.5' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:113 |
| TRACE_GAP | 'REQ_F4117.5.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:47 |
| TRACE_GAP | 'REQ_F4117.5.2' has no data structure, test case. | docs/02-modules/BI/requirements.md:48 |
| TRACE_GAP | 'REQ_F4117.5.3' has no data structure, test case. | docs/02-modules/BI/requirements.md:49 |
| TRACE_GAP | 'REQ_F4117.5.4' has no data structure, test case. | docs/02-modules/BI/requirements.md:50 |
| TRACE_GAP | 'REQ_F4117.5.5' has no data structure, test case. | docs/02-modules/BI/requirements.md:51 |
| TRACE_GAP | 'REQ_F4117.5.6' has no data structure, test case. | docs/02-modules/BI/requirements.md:52 |
| TRACE_GAP | 'REQ_F4117.5.7' has no data structure, test case. | docs/02-modules/BI/requirements.md:53 |
| TRACE_GAP | 'REQ_F4117.1.1' has no test case. | docs/02-modules/BI/requirements.md:65 |
| TRACE_GAP | 'REQ_F4117.1.2' has no test case. | docs/02-modules/BI/requirements.md:66 |
| TRACE_GAP | 'REQ_F4117.1.3' has no test case. | docs/02-modules/BI/requirements.md:67 |
| TRACE_GAP | 'REQ_F4117.1.4' has no test case. | docs/02-modules/BI/requirements.md:68 |
| TRACE_GAP | 'REQ_F4117.2.1' has no test case. | docs/02-modules/BI/requirements.md:69 |
| TRACE_GAP | 'REQ_F4117.2.2' has no test case. | docs/02-modules/BI/requirements.md:70 |
| TRACE_GAP | 'REQ_F4117.2.3' has no test case. | docs/02-modules/BI/requirements.md:71 |
| TRACE_GAP | 'REQ_F4117.2.4' has no test case. | docs/02-modules/BI/requirements.md:72 |
| TRACE_GAP | 'REQ_F4117.3.1' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:73 |
| TRACE_GAP | 'REQ_F4117.3.2' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:74 |
| TRACE_GAP | 'REQ_F4117.3.3' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:75 |
| TRACE_GAP | 'REQ_F4117.3.4' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:76 |
| TRACE_GAP | 'REQ_F4117.3.5' has no data structure, interface, test case. | docs/02-modules/BI/requirements.md:77 |
| TRACE_GAP | 'REQ_F4117.4.1' has no data structure, test case. | docs/02-modules/BI/requirements.md:78 |
| TRACE_GAP | 'REQ_F4117.4.2' has no data structure, test case. | docs/02-modules/BI/requirements.md:79 |
| TRACE_GAP | 'REQ_F4117.4.3' has no data structure, test case. | docs/02-modules/BI/requirements.md:80 |
| TRACE_GAP | 'REQ_F4117.6.1' has no test case. | docs/02-modules/BI/requirements.md:94 |
| TRACE_GAP | 'REQ_F4117.6.2' has no interface, test case. | docs/02-modules/BI/requirements.md:95 |
| TRACE_GAP | 'REQ_F4117.6.3' has no test case. | docs/02-modules/BI/requirements.md:96 |
| TRACE_GAP | 'REQ_F4117.6.4' has no interface, test case. | docs/02-modules/BI/requirements.md:97 |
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
| TRACE_GAP | 'REQ_F4116.7.1' has no test case. | docs/02-modules/FI/requirements.md:13 |
| TRACE_GAP | 'REQ_F4116.7.2' has no interface, test case. | docs/02-modules/FI/requirements.md:14 |
| TRACE_GAP | 'REQ_F4116.7.3' has no interface, test case. | docs/02-modules/FI/requirements.md:15 |
| TRACE_GAP | 'REQ_F4116.1.1' has no test case. | docs/02-modules/FI/requirements.md:152 |
| TRACE_GAP | 'REQ_F4116.1.2' has no test case. | docs/02-modules/FI/requirements.md:153 |
| TRACE_GAP | 'REQ_F4116.1.3' has no test case. | docs/02-modules/FI/requirements.md:154 |
| TRACE_GAP | 'REQ_F4116.1.4' has no test case. | docs/02-modules/FI/requirements.md:155 |
| TRACE_GAP | 'REQ_F4116.1.5' has no data structure, test case. | docs/02-modules/FI/requirements.md:156 |
| TRACE_GAP | 'REQ_F4116.1.6' has no data structure, test case. | docs/02-modules/FI/requirements.md:157 |
| TRACE_GAP | 'REQ_F4116.1.7' has no interface, test case. | docs/02-modules/FI/requirements.md:158 |
| TRACE_GAP | 'REQ_F4116.1.8' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:159 |
| TRACE_GAP | 'REQ_F4116.1.9' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:160 |
| TRACE_GAP | 'REQ_F4116.1.10' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:161 |
| TRACE_GAP | 'REQ_F4116.1.11' has no data structure, test case. | docs/02-modules/FI/requirements.md:162 |
| TRACE_GAP | 'REQ_F4116.1.12' has no data structure, test case. | docs/02-modules/FI/requirements.md:163 |
| TRACE_GAP | 'REQ_F4116.1.13' has no data structure. | docs/02-modules/FI/requirements.md:164 |
| TRACE_GAP | 'REQ_F4116.1.14' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:165 |
| TRACE_GAP | 'REQ_F4116.5.1' has no interface, test case. | docs/02-modules/FI/requirements.md:166 |
| TRACE_GAP | 'REQ_F4116.5.2' has no test case. | docs/02-modules/FI/requirements.md:167 |
| TRACE_GAP | 'REQ_F4116.5.3' has no test case. | docs/02-modules/FI/requirements.md:168 |
| TRACE_GAP | 'REQ_F4116.5.4' has no test case. | docs/02-modules/FI/requirements.md:169 |
| TRACE_GAP | 'REQ_F4116.5.5' has no data structure, test case. | docs/02-modules/FI/requirements.md:170 |
| TRACE_GAP | 'REQ_F4116.5.6' has no test case. | docs/02-modules/FI/requirements.md:171 |
| TRACE_GAP | 'REQ_F4116.5.7' has no data structure, test case. | docs/02-modules/FI/requirements.md:172 |
| TRACE_GAP | 'REQ_F4116.5.8' has no data structure, test case. | docs/02-modules/FI/requirements.md:173 |
| TRACE_GAP | 'REQ_F4116.5.9' has no data structure, test case. | docs/02-modules/FI/requirements.md:174 |
| TRACE_GAP | 'REQ_F4116.5.10' has no data structure. | docs/02-modules/FI/requirements.md:175 |
| TRACE_GAP | 'REQ_F4116.5.11' has no data structure. | docs/02-modules/FI/requirements.md:176 |
| TRACE_GAP | 'REQ_F4116.3.1' has no test case. | docs/02-modules/FI/requirements.md:188 |
| TRACE_GAP | 'REQ_F4116.3.2' has no test case. | docs/02-modules/FI/requirements.md:189 |
| TRACE_GAP | 'REQ_F4116.3.3' has no test case. | docs/02-modules/FI/requirements.md:190 |
| TRACE_GAP | 'REQ_F4116.3.4' has no test case. | docs/02-modules/FI/requirements.md:191 |
| TRACE_GAP | 'REQ_F4116.3.5' has no data structure, test case. | docs/02-modules/FI/requirements.md:192 |
| TRACE_GAP | 'REQ_F4116.3.6' has no test case. | docs/02-modules/FI/requirements.md:193 |
| TRACE_GAP | 'REQ_F4116.3.7' has no interface, test case. | docs/02-modules/FI/requirements.md:194 |
| TRACE_GAP | 'REQ_F4116.3.8' has no data structure, test case. | docs/02-modules/FI/requirements.md:195 |
| TRACE_GAP | 'REQ_F4116.6.1' has no test case. | docs/02-modules/FI/requirements.md:196 |
| TRACE_GAP | 'REQ_F4116.6.2' has no test case. | docs/02-modules/FI/requirements.md:197 |
| TRACE_GAP | 'REQ_F4116.6.3' has no interface, test case. | docs/02-modules/FI/requirements.md:198 |
| TRACE_GAP | 'REQ_F4116.6.4' has no interface, test case. | docs/02-modules/FI/requirements.md:199 |
| TRACE_GAP | 'REQ_F4116.6.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:200 |
| TRACE_GAP | 'REQ_F4116.6.6' has no interface, test case. | docs/02-modules/FI/requirements.md:201 |
| TRACE_GAP | 'REQ_F4116.2.1' has no test case. | docs/02-modules/FI/requirements.md:213 |
| TRACE_GAP | 'REQ_F4116.2.2' has no test case. | docs/02-modules/FI/requirements.md:214 |
| TRACE_GAP | 'REQ_F4116.2.3' has no test case. | docs/02-modules/FI/requirements.md:215 |
| TRACE_GAP | 'REQ_F4116.2.4' has no test case. | docs/02-modules/FI/requirements.md:216 |
| TRACE_GAP | 'REQ_F4116.2.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:217 |
| TRACE_GAP | 'REQ_F4116.2.6' has no test case. | docs/02-modules/FI/requirements.md:218 |
| TRACE_GAP | 'REQ_F4116.2.7' has no data structure, test case. | docs/02-modules/FI/requirements.md:219 |
| TRACE_GAP | 'REQ_F4116.4.1' has no test case. | docs/02-modules/FI/requirements.md:235 |
| TRACE_GAP | 'REQ_F4116.4.2' has no test case. | docs/02-modules/FI/requirements.md:236 |
| TRACE_GAP | 'REQ_F4116.4.3' has no test case. | docs/02-modules/FI/requirements.md:237 |
| TRACE_GAP | 'REQ_F4116.4.4' has no test case. | docs/02-modules/FI/requirements.md:238 |
| TRACE_GAP | 'REQ_F4116.4.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:239 |
| TRACE_GAP | 'REQ_F4116.4.6' has no test case. | docs/02-modules/FI/requirements.md:240 |
| TRACE_GAP | 'REQ_F4116.4.7' has no data structure, test case. | docs/02-modules/FI/requirements.md:241 |
| TRACE_GAP | 'REQ_F4116.8.1' has no interface. | docs/02-modules/FI/requirements.md:25 |
| TRACE_GAP | 'REQ_F4116.8.2' has no interface, test case. | docs/02-modules/FI/requirements.md:26 |
| TRACE_GAP | 'REQ_F4116.11.1' has no interface, test case. | docs/02-modules/FI/requirements.md:264 |
| TRACE_GAP | 'REQ_F4116.11.2' has no interface, test case. | docs/02-modules/FI/requirements.md:265 |
| TRACE_GAP | 'REQ_F4116.11.3' has no interface, test case. | docs/02-modules/FI/requirements.md:266 |
| TRACE_GAP | 'REQ_F4116.8.3' has no test case. | docs/02-modules/FI/requirements.md:27 |
| TRACE_GAP | 'REQ_F4116.12.1' has no interface, test case. | docs/02-modules/FI/requirements.md:306 |
| TRACE_GAP | 'REQ_F4116.12.2' has no interface, test case. | docs/02-modules/FI/requirements.md:307 |
| TRACE_GAP | 'REQ_F4116.12.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:308 |
| TRACE_GAP | 'REQ_F4116.13.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:328 |
| TRACE_GAP | 'REQ_F4116.13.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:329 |
| TRACE_GAP | 'REQ_F4116.13.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:330 |
| TRACE_GAP | 'REQ_F4116.13.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:331 |
| TRACE_GAP | 'REQ_F4116.13.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:332 |
| TRACE_GAP | 'REQ_F4116.13.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:333 |
| TRACE_GAP | 'REQ_F4116.14.1' has no interface, test case. | docs/02-modules/FI/requirements.md:344 |
| TRACE_GAP | 'REQ_F4116.14.2' has no interface, test case. | docs/02-modules/FI/requirements.md:345 |
| TRACE_GAP | 'REQ_F4116.14.3' has no interface, test case. | docs/02-modules/FI/requirements.md:346 |
| TRACE_GAP | 'REQ_F4116.15.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:347 |
| TRACE_GAP | 'REQ_F4116.15.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:348 |
| TRACE_GAP | 'REQ_F4116.15.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:349 |
| TRACE_GAP | 'REQ_F4116.16.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:350 |
| TRACE_GAP | 'REQ_F4116.16.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:351 |
| TRACE_GAP | 'REQ_F4116.16.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:352 |
| TRACE_GAP | 'REQ_F4116.17.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:364 |
| TRACE_GAP | 'REQ_F4116.17.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:365 |
| TRACE_GAP | 'REQ_F4116.17.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:366 |
| TRACE_GAP | 'REQ_F4116.17.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:367 |
| TRACE_GAP | 'REQ_F4116.17.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:368 |
| TRACE_GAP | 'REQ_F4116.17.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:369 |
| TRACE_GAP | 'REQ_F4116.18.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:381 |
| TRACE_GAP | 'REQ_F4116.18.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:382 |
| TRACE_GAP | 'REQ_F4116.18.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:383 |
| TRACE_GAP | 'REQ_F4116.18.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:384 |
| TRACE_GAP | 'REQ_F4116.18.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:385 |
| TRACE_GAP | 'REQ_F4116.18.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:386 |
| TRACE_GAP | 'REQ_F4116.19.1' has no interface, test case. | docs/02-modules/FI/requirements.md:396 |
| TRACE_GAP | 'REQ_F4116.19.2' has no interface, test case. | docs/02-modules/FI/requirements.md:397 |
| TRACE_GAP | 'REQ_F4116.19.3' has no interface, test case. | docs/02-modules/FI/requirements.md:398 |
| TRACE_GAP | 'REQ_F4116.9.7' has no interface, test case. | docs/02-modules/FI/requirements.md:408 |
| TRACE_GAP | 'REQ_F4116.20.1' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:424 |
| TRACE_GAP | 'REQ_F4116.20.2' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:425 |
| TRACE_GAP | 'REQ_F4116.20.3' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:426 |
| TRACE_GAP | 'REQ_F4116.20.4' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:427 |
| TRACE_GAP | 'REQ_F4116.20.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:428 |
| TRACE_GAP | 'REQ_F4116.20.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:429 |
| TRACE_GAP | 'REQ_F4116.8.4' has no interface, test case. | docs/02-modules/FI/requirements.md:43 |
| TRACE_GAP | 'REQ_F4116.8.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:44 |
| TRACE_GAP | 'REQ_F4116.8.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:45 |
| TRACE_GAP | 'REQ_F4116.9.1' has no interface, test case. | docs/02-modules/FI/requirements.md:55 |
| TRACE_GAP | 'REQ_F4116.9.2' has no interface, test case. | docs/02-modules/FI/requirements.md:56 |
| TRACE_GAP | 'REQ_F4116.9.3' has no test case. | docs/02-modules/FI/requirements.md:57 |
| TRACE_GAP | 'REQ_F4116.9.4' has no interface, test case. | docs/02-modules/FI/requirements.md:58 |
| TRACE_GAP | 'REQ_F4116.9.5' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:59 |
| TRACE_GAP | 'REQ_F4116.9.6' has no data structure, interface, test case. | docs/02-modules/FI/requirements.md:60 |
| TRACE_GAP | 'REQ_F4116.10.1' has no test case. | docs/02-modules/FI/requirements.md:66 |
| TRACE_GAP | 'REQ_F4116.10.2' has no interface, test case. | docs/02-modules/FI/requirements.md:67 |
| TRACE_GAP | 'REQ_F4116.10.3' has no test case. | docs/02-modules/FI/requirements.md:68 |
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
| TRACE_GAP | 'REQ_F4115.22.3' has no interface. | docs/02-modules/INV/requirements.md:208 |
| TRACE_GAP | 'REQ_F4115.20.1' has no data structure. | docs/02-modules/INV/requirements.md:251 |
| TRACE_GAP | 'REQ_F4115.20.2' has no data structure. | docs/02-modules/INV/requirements.md:252 |
| TRACE_GAP | 'REQ_F4115.20.3' has no data structure. | docs/02-modules/INV/requirements.md:253 |
| TRACE_GAP | 'REQ_F4115.22.6' has no data structure, interface. | docs/02-modules/INV/requirements.md:261 |
| TRACE_GAP | 'REQ_F4115.22.7' has no data structure, interface. | docs/02-modules/INV/requirements.md:269 |
| TRACE_GAP | 'REQ_F4115.29.1' has no data structure, interface, test case. | docs/02-modules/INV/requirements.md:277 |
| TRACE_GAP | 'REQ_F4115.22.4' has no interface. | docs/02-modules/INV/requirements.md:83 |
| TRACE_GAP | 'REQ_F4115.22.5' has no interface. | docs/02-modules/INV/requirements.md:84 |
| TRACE_GAP | 'REQ_F4118.34.1' has no data structure, interface. | docs/02-modules/MD/requirements.md:11 |
| TRACE_GAP | 'REQ_F4118.3.8' has no data structure, interface, test case. | docs/02-modules/MD/requirements.md:182 |
| TRACE_GAP | 'REQ_F4118.36.5' has no interface. | docs/02-modules/MD/requirements.md:225 |
| TRACE_GAP | 'REQ_F4118.39.5' has no interface. | docs/02-modules/MD/requirements.md:263 |
| TRACE_GAP | 'REQ_F4118.14.5' has no interface. | docs/02-modules/MD/requirements.md:280 |
| TRACE_GAP | 'REQ_F4118.5.5' has no interface. | docs/02-modules/MD/requirements.md:302 |
| TRACE_GAP | 'REQ_F4118.12.5' has no interface. | docs/02-modules/MD/requirements.md:307 |
| TRACE_GAP | 'REQ_F4118.7.5' has no interface. | docs/02-modules/MD/requirements.md:330 |
| TRACE_GAP | 'REQ_F4118.2.7' has no data structure. | docs/02-modules/MD/requirements.md:379 |
| TRACE_GAP | 'REQ_F4118.1.7' has no data structure. | docs/02-modules/MD/requirements.md:68 |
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
| TRACE_GAP | 'REQ_F4114.8.1' has no data structure, test case. | docs/02-modules/PUR/requirements.md:104 |
| TRACE_GAP | 'REQ_F4114.8.2' has no test case. | docs/02-modules/PUR/requirements.md:105 |
| TRACE_GAP | 'REQ_F4114.8.3' has no test case. | docs/02-modules/PUR/requirements.md:106 |
| TRACE_GAP | 'REQ_F4114.8.4' has no test case. | docs/02-modules/PUR/requirements.md:107 |
| TRACE_GAP | 'REQ_F4114.8.5' has no data structure, test case. | docs/02-modules/PUR/requirements.md:108 |
| TRACE_GAP | 'REQ_F4114.8.6' has no test case. | docs/02-modules/PUR/requirements.md:109 |
| TRACE_GAP | 'REQ_F4114.2.1' has no data structure, test case. | docs/02-modules/PUR/requirements.md:138 |
| TRACE_GAP | 'REQ_F4114.2.3' has no data structure, test case. | docs/02-modules/PUR/requirements.md:140 |
| TRACE_GAP | 'REQ_F4114.2.4' has no test case. | docs/02-modules/PUR/requirements.md:141 |
| TRACE_GAP | 'REQ_F4114.2.5' has no test case. | docs/02-modules/PUR/requirements.md:142 |
| TRACE_GAP | 'REQ_F4114.2.6' has no data structure, test case. | docs/02-modules/PUR/requirements.md:143 |
| TRACE_GAP | 'REQ_F4114.7.1' has no data structure, test case. | docs/02-modules/PUR/requirements.md:144 |
| TRACE_GAP | 'REQ_F4114.7.2' has no data structure, test case. | docs/02-modules/PUR/requirements.md:145 |
| TRACE_GAP | 'REQ_F4114.7.3' has no data structure, test case. | docs/02-modules/PUR/requirements.md:146 |
| TRACE_GAP | 'REQ_F4114.1.1' has no data structure, test case. | docs/02-modules/PUR/requirements.md:165 |
| TRACE_GAP | 'REQ_F4114.1.2' has no test case. | docs/02-modules/PUR/requirements.md:166 |
| TRACE_GAP | 'REQ_F4114.1.3' has no data structure, test case. | docs/02-modules/PUR/requirements.md:167 |
| TRACE_GAP | 'REQ_F4114.1.4' has no data structure, test case. | docs/02-modules/PUR/requirements.md:168 |
| TRACE_GAP | 'REQ_F4114.1.5' has no data structure, test case. | docs/02-modules/PUR/requirements.md:169 |
| TRACE_GAP | 'REQ_F4114.1.6' has no test case. | docs/02-modules/PUR/requirements.md:170 |
| TRACE_GAP | 'REQ_F4114.6.1' has no data structure. | docs/02-modules/PUR/requirements.md:215 |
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
| TRACE_GAP | 'REQ_F4112.1.1' has no test case. | docs/02-modules/SD/requirements.md:72 |
| TRACE_GAP | 'REQ_F4112.1.2' has no test case. | docs/02-modules/SD/requirements.md:73 |
| TRACE_GAP | 'REQ_F4112.1.3' has no test case. | docs/02-modules/SD/requirements.md:74 |
| TRACE_GAP | 'REQ_F4112.2.1' has no test case. | docs/02-modules/SD/requirements.md:75 |
| TRACE_GAP | 'REQ_F4112.2.2' has no test case. | docs/02-modules/SD/requirements.md:76 |
| TRACE_GAP | 'REQ_F4112.2.3' has no test case. | docs/02-modules/SD/requirements.md:77 |
| TRACE_GAP | 'REQ_F4112.2.4' has no test case. | docs/02-modules/SD/requirements.md:78 |
| TRACE_GAP | 'REQ_F4112.2.5' has no data structure, interface, test case. | docs/02-modules/SD/requirements.md:79 |
| TRACE_GAP | 'REQ_F4112.2.6' has no data structure, test case. | docs/02-modules/SD/requirements.md:80 |
| TRACE_GAP | 'REQ_F4112.3.1' has no test case. | docs/02-modules/SD/requirements.md:81 |
| TRACE_GAP | 'REQ_F4112.3.2' has no test case. | docs/02-modules/SD/requirements.md:82 |
| TRACE_GAP | 'REQ_F4112.3.3' has no test case. | docs/02-modules/SD/requirements.md:83 |
| TRACE_GAP | 'REQ_F4112.3.5' has no interface, test case. | docs/02-modules/SD/requirements.md:85 |
| TRACE_GAP | 'REQ_F4112.3.6' has no test case. | docs/02-modules/SD/requirements.md:86 |
| TRACE_GAP | 'REQ_F4112.4.1' has no test case. | docs/02-modules/SD/requirements.md:87 |
| TRACE_GAP | 'REQ_F4112.5.1' has no test case. | docs/02-modules/SD/requirements.md:88 |
| TRACE_GAP | 'REQ_F4112.6.1' has no test case. | docs/02-modules/SD/requirements.md:89 |
| TRACE_GAP | 'REQ_F4112.7.1' has no test case. | docs/02-modules/SD/requirements.md:90 |
| TRACE_GAP | 'REQ_F4118.26.1' has no data structure, interface. | docs/02-modules/SYS/requirements.md:114 |
| TRACE_GAP | 'REQ_F4118.26.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:115 |
| TRACE_GAP | 'REQ_F4118.26.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:116 |
| TRACE_GAP | 'REQ_F4118.26.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:117 |
| TRACE_GAP | 'REQ_F4118.26.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:118 |
| TRACE_GAP | 'REQ_F4118.26.6' has no data structure, interface. | docs/02-modules/SYS/requirements.md:119 |
| TRACE_GAP | 'REQ_F4118.26.7' has no data structure, interface. | docs/02-modules/SYS/requirements.md:120 |
| TRACE_GAP | 'REQ_F4118.27.1' has no interface. | docs/02-modules/SYS/requirements.md:132 |
| TRACE_GAP | 'REQ_F4118.27.3' has no interface. | docs/02-modules/SYS/requirements.md:134 |
| TRACE_GAP | 'REQ_F4118.27.5' has no interface. | docs/02-modules/SYS/requirements.md:136 |
| TRACE_GAP | 'REQ_F4118.29.4' has no interface. | docs/02-modules/SYS/requirements.md:153 |
| TRACE_GAP | 'REQ_F4118.28.5' has no interface. | docs/02-modules/SYS/requirements.md:177 |
| TRACE_GAP | 'REQ_F4118.30.1' has no interface. | docs/02-modules/SYS/requirements.md:192 |
| TRACE_GAP | 'REQ_F4118.30.2' has no interface. | docs/02-modules/SYS/requirements.md:193 |
| TRACE_GAP | 'REQ_F4118.30.3' has no interface. | docs/02-modules/SYS/requirements.md:194 |
| TRACE_GAP | 'REQ_F4118.31.1' has no data structure. | docs/02-modules/SYS/requirements.md:206 |
| TRACE_GAP | 'REQ_F4118.31.2' has no data structure. | docs/02-modules/SYS/requirements.md:207 |
| TRACE_GAP | 'REQ_F4118.31.3' has no data structure. | docs/02-modules/SYS/requirements.md:208 |
| TRACE_GAP | 'REQ_F4118.31.4' has no data structure. | docs/02-modules/SYS/requirements.md:209 |
| TRACE_GAP | 'REQ_F4118.31.5' has no data structure. | docs/02-modules/SYS/requirements.md:210 |
| TRACE_GAP | 'REQ_F4118.31.6' has no data structure. | docs/02-modules/SYS/requirements.md:211 |
| TRACE_GAP | 'REQ_F4118.32.4' has no interface. | docs/02-modules/SYS/requirements.md:226 |
| TRACE_GAP | 'REQ_F4118.32.5' has no data structure, interface. | docs/02-modules/SYS/requirements.md:227 |
| TRACE_GAP | 'REQ_F4118.32.6' has no data structure. | docs/02-modules/SYS/requirements.md:228 |
| TRACE_GAP | 'REQ_F4118.17.3' has no interface. | docs/02-modules/SYS/requirements.md:242 |
| TRACE_GAP | 'REQ_F4118.18.3' has no interface. | docs/02-modules/SYS/requirements.md:258 |
| TRACE_GAP | 'REQ_F4118.19.3' has no interface. | docs/02-modules/SYS/requirements.md:272 |
| TRACE_GAP | 'REQ_F4118.33.1' has no interface. | docs/02-modules/SYS/requirements.md:284 |
| TRACE_GAP | 'REQ_F4111.1.4' has no data structure. | docs/02-modules/SYS/requirements.md:41 |
| TRACE_GAP | 'REQ_F4111.1.5' has no data structure. | docs/02-modules/SYS/requirements.md:42 |
| TRACE_GAP | 'REQ_F4118.23.3' has no interface. | docs/02-modules/SYS/requirements.md:58 |
| TRACE_GAP | 'REQ_F4118.23.4' has no interface. | docs/02-modules/SYS/requirements.md:59 |
| TRACE_GAP | 'REQ_F4118.24.1' has no data structure. | docs/02-modules/SYS/requirements.md:75 |
| TRACE_GAP | 'REQ_F4118.24.2' has no data structure, interface. | docs/02-modules/SYS/requirements.md:76 |
| TRACE_GAP | 'REQ_F4118.24.3' has no data structure, interface. | docs/02-modules/SYS/requirements.md:77 |
| TRACE_GAP | 'REQ_F4118.24.4' has no data structure, interface. | docs/02-modules/SYS/requirements.md:78 |
| TRACE_GAP | 'REQ_F4118.24.5' has no data structure. | docs/02-modules/SYS/requirements.md:79 |
| TRACE_GAP | 'REQ_F4118.25.5' has no interface. | docs/02-modules/SYS/requirements.md:95 |
| TRACE_GAP | 'REQ_F4118.25.7' has no interface. | docs/02-modules/SYS/requirements.md:97 |

## Info（0）

無。
