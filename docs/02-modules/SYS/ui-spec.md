# SYS 組織介面規格

WU-SYS-DIALOG-TITLES（2026-12-29）：公司／分店／部門對話框依狀態顯示「New company／Edit company」等不同標題（i18n `sys.organization.<kind>.createTitle`／`editTitle`）。審批流程維護（7.63）步驟列的金額欄佔較寬欄位，提示文字改為較短的「Min. amount (optional)」（`sys.approvalFlow.minAmountPlaceholder`），完整名稱仍作為 aria-label。

WU-UI-ENTERSUBMIT（2026-12-19T04:08:46+08:00）：本模組有 `(ngSubmit)` 的 nz-modal 主檔／系統設定表單，單行文字欄按 Enter 與頁尾保存鈕走相同驗證及保存流程；多行文字欄按 Enter 保留換行。無障礙隱藏原生 `submit` 鈕不改可見版面、權限與 API。保存中或對話框正在關閉時再按 Enter，不會重複寫入（2026-12-25）。

## User Portal（WU-SYS-011b）

介面為 4.4.1.1.1 Homepage Interface 與 4.4.1.1.2 Change Password Interface，個人設定頁追加為 1.4。首頁 `/` 維持現有圖表元件，但所有指標都標示示範，並顯示登入帳號、目前公司、修改密碼及個人設定入口。修改密碼 `/change-password` 在主框架外；一般路徑須登入，到期路徑 `?expired=1&username=…` 容許匿名並顯示 Captcha。個人設定 `/personal-settings` 須登入，語言及主題即時儲存於本機瀏覽器。

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 1.1 | Homepage Interface | REQ_F4111.1.2 |
| 1.2 | Change Password Interface | REQ_F4111.1.1 |
| 1.3 | Personal Settings Interface | REQ_F4111.1.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A1.1.1 | User and Company (Label) | Signed-in account and current company. | Enable the user to confirm the working context. | Text | Current session and company access | None | Developer | REQ_F4111.1.2 |
| REQ_IO_A1.1.2 | Change Password (Link) | Entry to change the password. | Enable the user to open the own change-password form. | Link | `/change-password` | REQ_IO_A1.2.1 | Developer | REQ_F4111.1.2, REQ_F4111.1.1 |
| REQ_IO_A1.1.3 | Personal Settings (Link) | Entry to personal settings. | Enable the user to open the preference page. | Link | `/personal-settings` | REQ_IO_A1.3.1 | Developer | REQ_F4111.1.2, REQ_F4111.1.3 |
| REQ_IO_A1.1.4 | Company Selector (Dropdown) | Dropdown in the top bar listing the companies the user may access. | Enable the user to switch the current company. | Dropdown | Companies granted to the user | REQ_IO_A1.1.1 | Developer | REQ_F4117.23.7 |
| REQ_IO_A1.1.5 | Sign Out (Button) | Button in the user menu to end the session. | Enable the user to sign out. | Button | Signed-in user | None | Developer | REQ_F4117.22.3 |
| REQ_IO_A1.2.1 | Current Password (Input) | Input box for the current password. | Enable the system to verify the user. | Password | Required, at most 128 characters | None | Developer | REQ_F4111.1.1 |
| REQ_IO_A1.2.2 | New Password (Input) | Input boxes for the new password and its confirmation. | Enable the user to set a password that meets the password policy without typing errors. | Password | Required; both entries identical; different from the old password | None | Developer | REQ_F4111.1.1 |
| REQ_IO_A1.2.3 | Expired Password Recovery (Form) | Input boxes for the account and captcha. | Enable a user with an expired password to change it without signing in. | Text + SVG Captcha | Account required; captcha of 4–6 digits | None | Developer | REQ_F4111.1.1 |
| REQ_IO_A1.2.4 | Submit (Button) | Button to submit the password change. | Enable the user to obtain new tokens and replace the session. | Button | Cannot be submitted again while submitting | None | Developer | REQ_F4111.1.1 |
| REQ_IO_A1.3.1 | Language (Dropdown) | Dropdown for the interface language. | Enable the user to save the language preference. | Option | Traditional Chinese, Simplified Chinese, English | None | Developer | REQ_F4111.1.3 |
| REQ_IO_A1.3.2 | Theme (Dropdown) | Dropdown for the theme. | Enable the user to save the theme preference. | Option | Light, dark, follow system | None | Developer | REQ_F4111.1.3 |

> 已完成：組織（WU-SYS-001）、登入（WU-SYS-003）、用戶（WU-SYS-002）、角色與用戶權限（WU-SYS-015）、稽核查詢（WU-SYS-007）、單號規則（WU-SYS-008）、審批流程（WU-SYS-009）、共用對話框與頁面範本（WU-SYS-014）、IP 白名單（WU-SYS-006）、系統參數（WU-SYS-010b）。三語、明暗主題沿用共用設定；按鈕依權限顯示（`*erpHasPermission`），後端仍為準。

元件位於 `src/frontend/src/app/modules/sys/organization/`：`organization-list.ts`（`OrganizationList` 頁面）、`organization-form.ts`（表單）、`organization.service.ts`（API）。路由 `src/frontend/src/app/modules/sys/sys.routes.ts`（lazy，`i18nScopeGuard('sys')`）：

| 路由 | 介面 | 路由守衛 | 選單（系統管理） |
|---|---|---|---|
| `/sys/companies` | 8.58 | `permissionGuard('SYS.COMPANY.VIEW')` | `layout-menu-sys-companies` |
| `/sys/branches` | 8.59 | `permissionGuard('SYS.BRANCH.VIEW')` | `layout-menu-sys-branches` |
| `/sys/departments` | 8.60 | `permissionGuard('SYS.DEPARTMENT.VIEW')` | `layout-menu-sys-departments` |
| `/sys/users` | 8.61、8.63 | `permissionGuard('SYS.USER.VIEW')` | `layout-menu-sys-users` |
| `/sys/roles` | 8.64 | `permissionGuard('SYS.ROLE.VIEW')` | `layout-menu-sys-roles` |
| `/sys/number-rules` | 8.67 | `permissionGuard('SYS.NUMBER_RULE.VIEW')` | `layout-menu-sys-number-rules` |
| `/sys/approvals` | 8.70 | `permissionGuard('SYS.APPROVAL.PROCESS', 'SYS.APPROVAL.VIEW')`（任一） | `layout-menu-sys-approvals` |
| `/sys/approval-flows` | 8.68 | `permissionGuard('SYS.APPROVAL_FLOW.VIEW')` | `layout-menu-sys-approval-flows` |
| `/sys/approval-delegations` | 8.69 | `permissionGuard('SYS.APPROVAL_DELEGATION.VIEW')` | `layout-menu-sys-approval-delegations` |
| `/sys/audit-logs` | 8.66 | `permissionGuard('SYS.AUDIT.VIEW')` | `layout-menu-sys-audit-logs` |

頁面配置：標題＋「新增」（CREATE 權限）；篩選列（關鍵字，Enter 或「搜尋」按鈕送出；公司頁另有「顯示已停用」）；nz-table 伺服器端分頁（每頁 20，可調）、代碼／名稱排序；欄位為代碼、名稱、（部門：分店、上級部門）、狀態標籤（啟用／停用）、操作（編輯，EDIT 權限）。新增／編輯以對話框呈現，編輯時代碼唯讀，可切換啟用。API 錯誤在對話框內以三語訊息顯示（重複代碼、版本衝突、權限、驗證、網絡）。切換公司後自動重新查詢。部門頁的分店與上級部門選項取目前公司的啟用資料（各最多 200 筆），上級部門排除部門本身，循環由後端檢查。

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.53 | Company View Interface | REQ_F4117.18.1, REQ_F4117.18.2, REQ_F4117.18.3, REQ_F4117.18.4 |
| 7.54 | Branch View Interface | REQ_F4117.19.1, REQ_F4117.19.2, REQ_F4117.19.3 |
| 7.55 | Department View Interface | REQ_F4117.20.1, REQ_F4117.20.2, REQ_F4117.20.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.53.1 | Company Code (Input) | Input box for the company code. | Enable the user to identify the company uniquely. | VARCHAR(30) | 1–30 characters; ASCII letters, digits, `-`, `_` | None | Developer | REQ_F4117.18.2 |
| REQ_IO_A7.53.2 | Company Name (Input) | Input box for the company name. | Enable the user to set the displayed company name. | NVARCHAR(200) | 1–200 characters | None | Developer | REQ_F4117.18.2 |
| REQ_IO_A7.53.3 | Search (Input, Button) | Searches companies by code or name. | Enable the user to narrow the list. | Text | Any text | None | Developer | REQ_F4117.18.1 |
| REQ_IO_A7.53.4 | Include Inactive (Checkbox) | Shows inactive companies in the list. | Enable the user to find deactivated records. | Boolean | Default No | None | Developer | REQ_F4117.18.1 |
| REQ_IO_A7.53.5 | Active (Checkbox) | Checkbox to activate or deactivate the record; shown only when editing. | Enable the user to stop using a record while keeping its history. | Boolean | true / false | None | Developer | REQ_F4117.18.3 |
| REQ_IO_A7.54.1 | Branch Code (Input) | Input box for the branch code. | Enable the user to identify the branch uniquely within the company. | VARCHAR(30) | 1–30 characters; ASCII letters, digits, `-`, `_` | None | Developer | REQ_F4117.19.2 |
| REQ_IO_A7.54.2 | Branch Name (Input) | Input box for the branch name. | Enable the user to set the displayed branch name. | NVARCHAR(200) | 1–200 characters | None | Developer | REQ_F4117.19.2 |
| REQ_IO_A7.54.3 | Search (Input, Button) | Searches branches by code or name. | Enable the user to narrow the list. | Text | Any text | None | Developer | REQ_F4117.19.1 |
| REQ_IO_A7.54.4 | Active (Checkbox) | Checkbox to activate or deactivate the record; shown only when editing. | Enable the user to stop using a record while keeping its history. | Boolean | true / false | None | Developer | REQ_F4117.19.3 |
| REQ_IO_A7.55.1 | Department Code (Input) | Input box for the department code. | Enable the user to identify the department uniquely within the company. | VARCHAR(30) | 1–30 characters; ASCII letters, digits, `-`, `_` | None | Developer | REQ_F4117.20.2 |
| REQ_IO_A7.55.2 | Parent Department (Dropdown) | Dropdown for the parent department. | Enable the user to build the department hierarchy. | bigint ID | Active departments of the same company | None | Developer | REQ_F4117.20.2 |
| REQ_IO_A7.55.3 | Department Name (Input) | Input box for the department name. | Enable the user to set the displayed department name. | NVARCHAR(200) | 1–200 characters | None | Developer | REQ_F4117.20.2 |
| REQ_IO_A7.55.4 | Branch (Dropdown) | Dropdown for the branch of the department. | Enable the user to assign the department to a branch. | bigint ID | Active branches of the same company | None | Developer | REQ_F4117.20.2 |
| REQ_IO_A7.55.5 | Search (Input, Button) | Searches departments by code or name. | Enable the user to narrow the list. | Text | Any text | None | Developer | REQ_F4117.20.1 |
| REQ_IO_A7.55.6 | Active (Checkbox) | Checkbox to activate or deactivate the record; shown only when editing. | Enable the user to stop using a record while keeping its history. | Boolean | true / false | None | Developer | REQ_F4117.20.3 |

## Login Interface（WU-SYS-003）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.57 | Login Interface | REQ_F4117.22.1, REQ_F4117.22.5 |

路由 `/login`（主框架外，`guestGuard` + `i18nScopeGuard('sys')`），元件 `src/frontend/src/app/pages/login/login.page.ts`；共用 Captcha 元件 `src/frontend/src/app/shared/captcha/captcha.ts`（`erp-captcha`，ControlValueAccessor，值 `{ captchaId, code }`）。卡片置中，使用設計 token，亮／暗主題一致；頁底可切換三種語言。頂列顯示帳號與登出按鈕（`layout-username`、`layout-logout`）。768–900 px 時文字操作改顯示具翻譯名稱與提示的圖示，保留公司、語言、主題及本人操作；頂列不得造成橫向捲動（WU-P0-HEADER-EN-768）。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.57.1 | Username (Input) | Input box for the user account. | Enable the user to identify the sign-in account. | Text, `autocomplete=username` | Required, not blank, at most 100 characters; leading and trailing spaces removed before submission | None | Developer | REQ_F4117.22.1 |
| REQ_IO_A7.57.2 | Password (Input) | Input box for the password. | Enable the system to authenticate the user. | Password, `autocomplete=current-password` | Required, at most 128 characters; cleared after a failed attempt | None | Developer | REQ_F4117.22.1 |
| REQ_IO_A7.57.3 | Captcha Code (Input) | Input box for the captcha code. | Enable the system to prevent automated sign-in. | Digits, `inputmode=numeric` | 4–6 digits (non-digit characters removed automatically) | REQ_IO_A7.57.4 | Developer | REQ_F4117.22.1 |
| REQ_IO_A7.57.4 | Captcha Image (Button) | Captcha image button. | Enable the user to view the challenge and click to load a new image. | SVG data URI | Refreshed automatically after each failed submission | None | Developer | REQ_F4117.22.1 |
| REQ_IO_A7.57.5 | Sign In (Button) | Button to sign in. | Enable the user to submit the sign-in request. | Button | Shows a loading state while submitting; cannot be submitted twice | None | Developer | REQ_F4117.22.5 |
| REQ_IO_A7.57.6 | Error Message (Alert) | Alert showing the sign-in error. | Enable the user to see `errors.<errorCode>`. | Text | INVALID_CREDENTIALS / CAPTCHA_INVALID / PASSWORD_EXPIRED / VALIDATION_FAILED / RATE_LIMITED / network / unknown | None | Developer | REQ_F4117.22.5, REQ_F4117.24.7 |

## User Interfaces（WU-SYS-002）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.56 | User Identity Create Interface | REQ_F4117.21.1, REQ_F4117.21.2, REQ_F4117.21.6 |
| 7.58 | User Maintenance Interface | REQ_F4117.21.5, REQ_F4117.21.7, REQ_F4117.21.8 |

路由 `/sys/users`（`permissionGuard('SYS.USER.VIEW')`，選單 `layout-menu-sys-users`），元件 `src/frontend/src/app/modules/sys/users/user-list.ts`（`UserList`）、`user.service.ts`（API 與錯誤代碼對應）。頁面配置：標題＋「新增」（`SYS.USER.CREATE`）；關鍵字搜尋帳號；nz-table 伺服器端分頁（每頁 20，可調）、帳號排序；欄位為帳號、狀態（啟用／停用標籤，另有「已鎖定」「密碼已過期」標籤）、密碼修改時間（顯示伺服器 UTC+8 時間 `yyyy-MM-dd HH:mm`）、操作。操作按鈕：停用／啟用與解鎖（`SYS.USER.EDIT`，解鎖只在已鎖定的列出現）、重設密碼（`SYS.USER.RESET_PASSWORD`）；同一時間只處理一個列操作。成功時頁面上方顯示三語提示並重新查詢；失敗（不可停用自己、版本衝突、找不到、權限、網絡）顯示可關閉的錯誤提示。新增（8.61）與重設密碼共用對話框：新增有帳號欄位，重設時標題顯示帳號、無帳號欄位；密碼與確認密碼須相同；API 失敗後清空兩個密碼欄位；Enter 可送出。切換公司後重新查詢（只列目前公司的用戶，ADR-016）。前端不顯示、也不會收到雜湊、失敗次數或鎖定期限。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.56.1 | Username (Input) | Input box for the user account. | Enable the user to create the sign-in identity. | ASCII text | 3–100 characters after trimming; letters / digits / dot / underscore / hyphen; unique, case-insensitive | None | Developer | REQ_F4117.21.1 |
| REQ_IO_A7.56.2 | Password (Input) | Input box for the initial password. | Enable the system to validate the password against the current policy; cleared after submission. | Password, `autocomplete=new-password` | Required, at most 128 characters; otherwise per policy (default 12 or more characters with upper case, lower case, digits and symbols); the policy is shown when not met | REQ_IO_A7.56.3 | Developer | REQ_F4117.21.2 |
| REQ_IO_A7.56.3 | Confirm Password (Input) | Input box to confirm the password. | Enable the system to prevent typing errors. | Password | Must match the password | REQ_IO_A7.56.2 | Developer | REQ_F4117.21.2 |
| REQ_IO_A7.58.1 | Keyword (Input) | Input box to search accounts. | Enable the user to filter the list. | Text | Trimmed; case-insensitive | None | Developer | REQ_F4117.21.5 |
| REQ_IO_A7.58.2 | Status (Tag) | Tags showing the account status. | Enable the user to see active, locked and password-expired states. | Tag | Active / Inactive; Locked; Password expired | None | Developer | REQ_F4117.21.3, REQ_F4117.21.4, REQ_F4117.21.5 |
| REQ_IO_A7.58.3 | Activate / Deactivate (Button) | Button to activate or deactivate the account. | Enable the user to switch the account status. | Button | Sends the `version` read earlier; the user cannot deactivate the own account | None | Developer | REQ_F4117.21.7 |
| REQ_IO_A7.58.4 | Unlock (Button) | Button to unlock the account. | Enable the user to clear the lockout. | Button | Shown only when the account is locked | None | Developer | REQ_F4117.21.8 |
| REQ_IO_A7.58.5 | Reset Password (Button) | Button to reset the password. | Enable the user to open the reset password dialog. | Button | New password validated per policy; on success the lockout is cleared and the expiry period restarts | REQ_IO_A7.56.2 | Developer | REQ_F4117.21.8 |

## Role Interfaces（WU-SYS-015）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.59 | Role Maintenance Interface | REQ_F4117.23.1, REQ_F4117.23.2, REQ_F4117.23.3, REQ_F4117.23.4 |

路由 `/sys/roles`（`permissionGuard('SYS.ROLE.VIEW')`，選單 `layout-menu-sys-roles`）。元件是 `src/frontend/src/app/modules/sys/roles/role-list.ts`（`RoleList`），API、權限分組與錯誤代碼對應在 `role.service.ts`。

頁面配置：
- 標題和「新增」按鈕（`SYS.ROLE.CREATE`）。
- 關鍵字搜尋代碼或名稱。
- nz-table 伺服器端分頁（每頁 20，可調），可依代碼或名稱排序（預設代碼）。
- 欄位：代碼、名稱、資料範圍（本人／本部門／本分店／全公司）、權限（全權角色顯示「全權」標籤，其他顯示項數）、狀態、操作。
- 操作：編輯（`SYS.ROLE.EDIT`）；刪除（`SYS.ROLE.DELETE`，以 popconfirm 確認，帶讀取時的 `version`）。刪除使用中角色時，在頁面上方顯示 `SYS.ROLE.IN_USE`。

新增與編輯共用一個對話框（寬 720px）：
- 代碼只在新增時出現，送出時去除空白並轉大寫。
- 編輯時可切換啟用。
- 權限目錄在第一次開啟時載入一次，依模組分組顯示勾選框。模組勾選框可全選或全不選，部分勾選時呈半選。
- 勾選全權時權限勾選停用，並提示全權自動擁有全部權限。已勾選的權限仍保留，取消全權後恢復。
- API 錯誤（重複代碼、版本衝突、找不到、驗證、權限、網絡）在對話框內以三語顯示。

角色不分公司，但權限在目前公司檢查，所以切換公司後會重新查詢。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.59.1 | Role Code (Input) | Input box for the role code. | Enable the user to identify the role uniquely across the system. | VARCHAR(50) | 1–50 characters; ASCII letters, digits, `-`, `_`; saved in upper case; cannot be changed after creation | None | Developer | REQ_F4117.23.2 |
| REQ_IO_A7.59.2 | Role Name (Input) | Input box for the role name. | Enable the user to set the displayed role name. | NVARCHAR(200) | 1–200 characters after trimming | None | Developer | REQ_F4117.23.2, REQ_F4117.23.3 |
| REQ_IO_A7.59.3 | Data Scope (Dropdown) | Dropdown for the data scope. | Enable the user to decide which documents the role can see. | Self / Department / Branch / Company | Required; default Self | None | Developer | REQ_F4117.23.2 |
| REQ_IO_A7.59.4 | Full Access (Checkbox) | Checkbox for full access. | Enable the user to grant all permissions. | Boolean | When checked, the permission list is disabled | REQ_IO_A7.59.5 | Developer | REQ_F4117.23.2 |
| REQ_IO_A7.59.5 | Permissions (Checkbox group) | Checkbox group of permissions. | Enable the user to select permission codes by module. | `Module.Resource.Action` | Only codes in the permission catalog; a whole module can be selected | REQ_IO_A7.59.4 | Developer | REQ_F4117.23.2, REQ_F4117.23.3 |
| REQ_IO_A7.59.6 | Delete (Button) | Button to delete the role. | Enable the user to soft-delete an unused role. | Button + popconfirm | Sends `version`; a role in use returns `SYS.ROLE.IN_USE` | None | Developer | REQ_F4117.23.4 |

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.60 | User Permission Edit Interface | REQ_F4117.23.6, REQ_F4117.23.8 |

用戶列表每列有「權限」按鈕（`SYS.USER.EDIT`），點擊後開啟對話框（寬 640px）。元件是 `src/frontend/src/app/modules/sys/users/user-permission-dialog.ts`（`UserPermissionDialog`），API 在 `user.service.ts` 的 `assignments`、`assign`、`organizationOptions`。

開啟時同時載入兩項資料：
- 用戶在操作者可管理公司的指派（`GET /users/{id}/companies`）。
- 啟用中的角色（`GET /roles`，最多 200 筆）。

兩者都載入後，預設選目前公司並帶出現有設定。

公司下拉只列操作者可切換的公司（ADR-017）。所選公司已授權時顯示啟用／停用標籤和「預設公司」標籤，尚未授權時顯示「尚未授權此公司，保存後新增」。

分店與部門下拉以所選公司的 `X-Company-Id` 查詢該公司的啟用資料（各最多 200 筆）：
- 操作者沒有該公司的 VIEW 權限（403）時顯示提示，欄位可留空。
- 切換公司後，舊的回應不套用。

其他欄位：角色多選、預設公司、啟用此公司的存取。

保存以 PUT 整組取代角色：
- 成功後關閉對話框，列表上方顯示「已更新 {username} 的權限」。
- 失敗（停用自己 422、用戶或公司 404、驗證 400、權限、網絡）在對話框內以三語顯示。
- 保存中不重複送出。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.60.1 | Company (Dropdown) | Dropdown for the company. | Enable the user to select the company to configure. | bigint ID | Companies the operator can switch to | REQ_IO_A7.60.2 | Developer | REQ_F4117.23.6, REQ_F4117.23.8 |
| REQ_IO_A7.60.2 | Branch / Department (Dropdown) | Dropdowns for the branch and department. | Enable the user to set the organizational assignment used by the data scope. | bigint ID, clearable | Active branches / departments of the selected company | REQ_IO_A7.60.1 | Developer | REQ_F4117.23.6 |
| REQ_IO_A7.60.3 | Roles (Multi-select) | Multi-select for roles. | Enable the user to replace the whole set of roles for the company. | bigint ID array | Active roles; may be empty (no permissions) | None | Developer | REQ_F4117.23.6 |
| REQ_IO_A7.60.4 | Default Company (Checkbox) | Checkbox for the default company. | Enable the user to set the default working company after sign-in. | Boolean | Setting it clears any other default | None | Developer | REQ_F4117.23.6 |
| REQ_IO_A7.60.5 | Access Active (Checkbox) | Checkbox to activate company access. | Enable the user to revoke authorization for the company by deactivating it. | Boolean | The user cannot deactivate the own access | None | Developer | REQ_F4117.23.6 |

## Audit Log Interface（WU-SYS-007）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.61 | Audit Log Query Interface | REQ_F4117.25.4, REQ_F4117.25.6 |

路由 `/sys/audit-logs`（`permissionGuard('SYS.AUDIT.VIEW')`，選單 `layout-menu-sys-audit-logs`）。元件是 `src/frontend/src/app/modules/sys/audit/audit-log-list.ts`（`AuditLogList`），API、欄位差異轉換和操作／類別標籤在 `audit-log.service.ts`。頁面只能查詢，沒有修改或刪除。

頁面配置：
- 篩選列一：開始日期、結束日期（原生日期欄位，`yyyy-MM-dd`）和快選按鈕「今天」「近 7 天」「近 30 天」。快選會填入日期並立即查詢；結束日早於開始日時顯示提示，不送出查詢。
- 篩選列二：類別（資料變更／安全事件）、操作（已知操作類型，可搜尋）、資料表、記錄 ID、「查詢」與「重設」。從網址帶入用戶時，顯示可關閉的「用戶 #id」標籤。
- nz-table 伺服器端分頁（每頁 20，可調），依時間排序（預設新到舊）。欄位：展開、時間（伺服器 UTC+8 時間 `yyyy-MM-dd HH:mm:ss`）、類別標籤、操作標籤（登入失敗和萬用碼登入用警示色；未知操作顯示原代碼）、資料表／記錄、用戶（沒有帳號時顯示 `#userId`，沒有用戶時顯示「（無）」）、IP。
- 展開列：資料變更顯示「欄位／修改前／修改後」，安全事件顯示明細值。空值顯示「（空）」，`***` 照原樣顯示，另顯示 TraceId。沒有明細的列不顯示展開按鈕。
- 資料表／記錄是連結，點擊後把 `tableName`、`recordId` 寫入網址，開啟該記錄的完整修改歷史。

單據修改歷史：`/sys/audit-logs?tableName=<表名>&recordId=<Id>`（可加 `userId`）。由 `withComponentInputBinding` 帶入 query string。頁面上方顯示「<表名> #<Id> 的修改歷史」；日後單據頁的稽核頁籤用這個網址連結。按「重設」會清除網址參數，回到全部記錄。

報表快照表（`*_manifest`、`*_report_*_row`，執行報表時寫入的分頁／匯出清單）不是用戶資料變更：後端不再記錄，查詢也不顯示既有記錄（WU-SYS-AUDIT-NOISE）。

切換公司後重新查詢（只看到目前公司的記錄，ADR-019）。錯誤（權限 403、驗證 400、網絡、未知）以三語提示顯示。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.61.1 | Date Range (Date inputs + quick buttons) | Inputs for the start and end dates. | Enable the user to limit the query period. | `yyyy-MM-dd` | Inclusive; end date not earlier than start date; quick buttons for today, last 7 and 30 days | None | Developer | REQ_F4117.25.4, REQ_F4117.25.6 |
| REQ_IO_A7.61.2 | Category (Dropdown) | Dropdown for the category. | Enable the user to distinguish data changes from security events. | `DATA` / `SECURITY` | Clearable | None | Developer | REQ_F4117.25.6 |
| REQ_IO_A7.61.3 | Action (Dropdown) | Dropdown for the action. | Enable the user to filter by action type. | CREATE, UPDATE, DELETE, VOID, APPROVE, POST, LOGIN, LOGIN_FAILED, MASTER_CODE_LOGIN, LOGOUT, PERMISSION_CHANGE, EXPORT | Clearable | None | Developer | REQ_F4117.25.6 |
| REQ_IO_A7.61.4 | Table / Record ID (Input) | Input boxes for the table name and record ID. | Enable the user to view the change history of a document. | Text | Table name at most 128 characters, record ID at most 100 characters; trimmed | REQ_IO_A7.61.6 | Developer | REQ_F4117.25.6 |
| REQ_IO_A7.61.5 | Changes (Expandable row) | Expandable row of field differences. | Enable the user to see the values before and after the change. | Field / Before / After | Sensitive fields shown as `***`; empty values shown as "(empty)" | None | Developer | REQ_F4117.25.2, REQ_F4117.25.6 |
| REQ_IO_A7.61.6 | Record History (Link / query string) | Link to the change history. | Enable the user to open the history of a single record from a document or row. | `?tableName=&recordId=` | Not available for security events, which have no record ID | REQ_IO_A7.61.4 | Developer | REQ_F4117.25.6 |
| REQ_IO_A7.61.7 | User Filter (Tag) | Tag showing the user whose records are listed; closing it removes the filter. | Enable the user to review the actions of one user. | Tag | Shown when the log is opened for a user | None | Developer | REQ_F4117.25.6 |

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.62 | Document Number Rule Interface | REQ_F4117.26.1, REQ_F4117.26.2, REQ_F4117.26.3, REQ_F4117.26.4, REQ_F4117.26.6 |

路由 `/sys/number-rules`（`permissionGuard('SYS.NUMBER_RULE.VIEW')`，選單「單號規則」`layout-menu-sys-number-rules`）。元件是 `src/frontend/src/app/modules/sys/number-rules/number-rule-list.ts`（`NumberRuleList`），API、列舉、樣式組合（`formatNumber`，與後端 `NumberRule.Format` 相同）和週期檢查（`periodCovered`）在 `number-rule.service.ts`。規則不可刪除，以停用代替。

頁面配置：
- 標題＋「新增」（`SYS.NUMBER_RULE.CREATE`）；關鍵字（單據類型／名稱）搜尋。
- nz-table 伺服器端分頁（每頁 20，可調），單據類型（預設）／名稱排序。欄位：單據類型、名稱、樣式（後端回傳的今天第 1 號）、日期格式、重設週期、狀態（啟用／停用；已發出單號另顯示「已發號」標籤）、操作（「預覽」所有可檢視者可用；「編輯」需 `SYS.NUMBER_RULE.EDIT`）。
- 新增／編輯對話框：單據類型（新增時輸入，編輯時唯讀）、名稱、前綴、日期格式、流水號長度、重設週期、啟用（只在編輯時顯示）。對話框底部即時顯示「樣式（今天第 1 號）」，不呼叫 API。重設週期不在日期格式內時立即顯示提示，不可保存。已發號的規則在上方提示鎖定原因，日期格式與重設週期停用，流水號長度下限改為原長度。
- 預覽對話框：單據日期（原生日期欄位，預設今天）＋「預覽」，顯示該日期的下一個單號；提示預覽不佔號。清空日期時由後端使用今天；較早送出的回應晚到時不覆蓋結果，關閉後遲到的回應不套用。

切換公司後回到第一頁重新查詢並關閉預覽（規則屬於目前公司）。錯誤（重複類型、找不到、已發號、流水號用盡、版本衝突、權限、驗證、網絡）以三語提示顯示。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.62.1 | Document Type (Input) | Input box for the document type. | Enable the user to identify the document the rule belongs to. | `{PREFIX}.{DOCUMENT}`, e.g. `SD.ORDER` | Letters, digits and underscores, at most 50 characters; saved in upper case; unique within the company; cannot be changed after creation | None | Developer | REQ_F4117.26.2, REQ_F4117.26.6 |
| REQ_IO_A7.62.2 | Name (Input) | Input box for the rule name. | Enable the user to describe the rule. | Text | 1–100 characters, trimmed | None | Developer | REQ_F4117.26.2, REQ_F4117.26.3 |
| REQ_IO_A7.62.3 | Prefix (Input) | Input box for the prefix. | Enable the user to set the beginning of the document number. | Text | 0–10 letters, digits, `-`, `_`; saved in upper case | REQ_IO_A7.62.7 | Developer | REQ_F4117.26.2, REQ_F4117.26.3 |
| REQ_IO_A7.62.4 | Date Format (Dropdown) | Dropdown for the date format. | Enable the user to set the date part of the document number. | None / yyyy / yyyyMM / yyyyMMdd / yyMM / yyMMdd | Cannot be changed once numbers have been issued | REQ_IO_A7.62.6 | Developer | REQ_F4117.26.2, REQ_F4117.26.3 |
| REQ_IO_A7.62.5 | Sequence Length (Number) | Input box for the sequence length. | Enable the user to set the number of zero-padded digits. | Integer | 3–10; once numbers have been issued, cannot be less than the original length | REQ_IO_A7.62.7 | Developer | REQ_F4117.26.2, REQ_F4117.26.3 |
| REQ_IO_A7.62.6 | Reset Period (Dropdown) | Dropdown for the reset period. | Enable the user to set when the sequence restarts at 1. | No reset / Yearly / Monthly / Daily | Must be contained in the date format; cannot be changed once numbers have been issued | REQ_IO_A7.62.4 | Developer | REQ_F4117.26.2, REQ_F4117.26.3 |
| REQ_IO_A7.62.7 | Sample (Text) | Text showing a sample number. | Enable the user to see today's first number in real time. | Prefix + date + zero-padded sequence | Read-only | REQ_IO_A7.62.3 | Developer | REQ_F4117.26.6 |
| REQ_IO_A7.62.8 | Active (Checkbox) | Checkbox to activate the rule. | Enable the user to stop modules from taking new numbers by deactivating it. | Boolean | Shown only when editing | None | Developer | REQ_F4117.26.3 |
| REQ_IO_A7.62.9 | Preview Date (Date input) | Input for the document date. | Enable the user to preview the next document number for that date. | `yyyy-MM-dd` | Default today; clearable (the server uses today); does not consume a number | None | Developer | REQ_F4117.26.4 |

## Approval Interfaces（WU-SYS-009）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.63 | Approval Flow Maintenance Interface | REQ_F4117.27.1, REQ_F4117.27.2, REQ_F4117.27.8 |
| 7.64 | Approval Delegation Interface | REQ_F4117.27.3, REQ_F4117.27.8 |
| 7.65 | Approval Inbox Interface | REQ_F4117.27.5, REQ_F4117.27.6, REQ_F4117.27.7, REQ_F4117.27.9 |

元件位於 `src/frontend/src/app/modules/sys/approvals/`：`approval-flow-list.ts`（`ApprovalFlowList`，8.68）、`approval-delegation-list.ts`（`ApprovalDelegationList`，8.69）、`approval-inbox.ts`（`ApprovalInbox`，8.70）；API、列舉、錯誤代碼與審批人選項在 `approval.service.ts`。選單項目可設多個權限代碼（任一即顯示），審批待辦用 `['SYS.APPROVAL.PROCESS', 'SYS.APPROVAL.VIEW']`。三頁的資料都屬於目前公司，切換公司後回到第一頁重新查詢並關閉對話框。

**8.68 審批流程**：
- 標題＋「新增」（`SYS.APPROVAL_FLOW.CREATE`）；關鍵字（單據類型／名稱）搜尋；伺服器端分頁，單據類型（預設）／名稱排序。欄位：單據類型、名稱、步驟（依次序列出「名稱（角色／用戶：審批人）≥ 門檻」）、狀態（啟用／停用、「允許自審」標籤）、操作（編輯，`SYS.APPROVAL_FLOW.EDIT`）。流程不可刪除。
- 對話框：單據類型（新增時輸入、編輯時唯讀）、名稱、允許自審、啟用（只在編輯時），以及步驟清單（1–10 步）：每步名稱、審批人類型（角色／用戶）、角色或用戶下拉（可搜尋）、最低金額（選填），可上移、下移、移除（至少保留 1 步）、新增步驟。只送出所選類型的審批人 Id。編輯時提示修改只影響之後的送審。
- 審批人選項：啟用角色（`GET /sys/roles`，需 `SYS.ROLE.VIEW`）與目前公司的啟用用戶（`GET /sys/users`，需 `SYS.USER.VIEW`），各最多 200 筆。載入失敗時顯示提示，列表以 `#Id` 顯示審批人；步驟原有的審批人不在選項內（例如已停用）時補上 `#Id` 選項。

**8.69 審批代理**：
- 標題＋「新增」（`SYS.APPROVAL_DELEGATION.CREATE`）；篩選：用戶（被代理人或代理人，可清除）、有效日期（原生日期欄位）；開始日期排序（預設新到舊）。欄位：被代理人、代理人、期間、備註、狀態（啟用／停用；今天在期間內且啟用時另顯示「生效中」）、操作（編輯，`SYS.APPROVAL_DELEGATION.EDIT`）。
- 對話框：新增時選擇被代理人與代理人（不可同一人），編輯時兩者唯讀；開始與結束日期（預設今天，結束不可早於開始）、備註（≤ 200）、啟用（只在編輯時）。重疊期間由後端回 409 並以三語顯示。

**8.70 審批待辦**：
- 頁籤「我的待辦」（`SYS.APPROVAL.PROCESS`）與「審批歷史」（`SYS.APPROVAL.VIEW`）只顯示有權限者；預設待辦，只有 VIEW 時預設歷史。篩選：單據類型（轉大寫）、關鍵字（單號／摘要），歷史另有狀態；送審時間排序（待辦預設舊到新，歷史預設新到舊）。
- 待辦欄位：單據（類型顯示三語名稱如「銷售訂單」，滑鼠停留顯示代碼；未知類型顯示代碼＋單號）、摘要、金額（千分位，至少 2 位、最多 4 位小數）、送審人、送審時間、步驟（「第 n / m 步」＋步驟名稱，代理時顯示「代 被代理人」標籤）、操作（核准、駁回；有 VIEW 時另有明細）。
- 核准／駁回對話框：顯示單據類型名稱與單號、金額（千分位兩位小數，例如 1,250.00）與步驟；意見（≤ 500，駁回必填，未填時前端提示且不送出），帶待辦的 `version`。成功後提示「已核准」「已核准並送往下一步」或「已駁回」並重新查詢；錯誤（自審、非審批人、已完成、版本衝突、驗證、網絡）在對話框內三語顯示，5xx 另顯示 Trace ID。
- 信用覆核（WU-SD-006c2，ADR-171／ADR-173）：最終核准被拒 422 `SAL.CREDIT.LIMIT_EXCEEDED` 時，對話框顯示超額（千分位兩位小數，例如 180.00 TWD，與 SD 畫面一致）與本位幣（「核准尚未保存」）及必填「信用覆核理由」（去空白 1–200 字、字數、出現時取得焦點）；再次核准時才在本文加 `overrideReason`。沒有 `SAL.CREDIT.OVERRIDE` 時不顯示理由欄、停用核准並說明可駁回或交由有權限者。理由空白／過長不送出；400 `overrideReason` 標在欄位下；403 OVERRIDE_FORBIDDEN、受阻信用（移除理由欄）、FI 信用鎖忙碌三語顯示；5xx／逾時／網絡後不再說「尚未保存」，提示先重新查詢待辦。成功提示「已核准並以理由覆核超出信用額度 金額 幣別」。重新開啟對話框清除覆核狀態。
- 歷史欄位：單據、摘要、金額、狀態（審批中另顯示第幾步）、送審人、送審時間、完成時間、明細。明細對話框標題為「單據類型名稱 單號 的審批記錄」，顯示狀態、金額、摘要、送審人與各步驟（審批人、門檻、狀態、處理人與被代理人、處理時間、意見）；較早送出的明細請求晚到時不覆蓋。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.63.1 | Document Type (Input) | Input box for the document type. | Enable the user to identify the document the flow belongs to. | `{PREFIX}.{DOCUMENT}`, e.g. `PUR.ORDER` | Letters, digits and underscores, at most 50 characters; saved in upper case; unique within the company; cannot be changed after creation | None | Developer | REQ_F4117.27.1, REQ_F4117.27.8 |
| REQ_IO_A7.63.2 | Flow Name (Input) | Input box for the flow name. | Enable the user to describe the flow. | Text | 1–100 characters, trimmed | None | Developer | REQ_F4117.27.1, REQ_F4117.27.2 |
| REQ_IO_A7.63.3 | Allow Self-approval (Checkbox) | Checkbox to allow self-approval. | Enable the user to decide whether the submitter may approve the own document. | Boolean | Default No | None | Developer | REQ_F4117.27.1, REQ_F4117.27.2 |
| REQ_IO_A7.63.4 | Step Name (Input) | Input box for the step name. | Enable the user to name the step shown in to-do items and history. | Text | 1–100 characters | None | Developer | REQ_F4117.27.1, REQ_F4117.27.8 |
| REQ_IO_A7.63.5 | Approver Type (Dropdown) | Dropdown for the approver type. | Enable the user to choose a role or a specific user. | Role / User | Required | REQ_IO_A7.63.6 | Developer | REQ_F4117.27.1, REQ_F4117.27.8 |
| REQ_IO_A7.63.6 | Approver (Dropdown) | Dropdown for the approver. | Enable the user to select the role or user who handles the step. | bigint ID | Active roles or active users of the current company | REQ_IO_A7.63.5 | Developer | REQ_F4117.27.1, REQ_F4117.27.8 |
| REQ_IO_A7.63.7 | Minimum Amount (Input) | Input box for the minimum amount. | Enable the user to set the amount threshold (base currency). | Number | Optional; ≥ 0, at most 11 integer digits and 4 decimal places | None | Developer | REQ_F4117.27.1, REQ_F4117.27.8 |
| REQ_IO_A7.63.8 | Active (Checkbox) | Checkbox to activate the flow. | Enable the user to make submissions approve automatically by deactivating it. | Boolean | Shown only when editing | None | Developer | REQ_F4117.27.2 |
| REQ_IO_A7.63.9 | Add / Move / Remove Step (Button) | Buttons to add an approval step, move it up or down, or remove it. | Enable the user to arrange the approval steps. | Button | At least one step remains; the maximum number of steps is shown on the button | REQ_IO_A7.63.4 | Developer | REQ_F4117.27.1, REQ_F4117.27.2 |
| REQ_IO_A7.64.1 | Delegator (Dropdown) | Dropdown for the delegator. | Enable the user to select the user handing over approval work. | bigint ID | Active users of the current company; cannot be changed after creation | REQ_IO_A7.64.2 | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.64.2 | Delegate (Dropdown) | Dropdown for the delegate. | Enable the user to select the user who approves on behalf of the delegator. | bigint ID | Active users of the current company, different from the delegator; cannot be changed after creation | REQ_IO_A7.64.1 | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.64.3 | Start / End Date (Date input) | Inputs for the start and end dates. | Enable the user to set the delegation period (inclusive). | `yyyy-MM-dd` | End not earlier than start; active periods of the same delegator cannot overlap | None | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.64.4 | Remark (Textarea) | Text area for the remark. | Enable the user to record the reason for the delegation. | Text | 0–200 characters | None | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.64.5 | Active (Checkbox) | Checkbox to activate or deactivate a saved delegation. | Enable the user to stop a delegation early. | Boolean | Shown only when editing | None | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.64.6 | User and Effective Date Filter (Dropdown, Date input) | Filters delegations by user and by the date on which they are effective. | Enable the user to find a delegation. | bigint ID / `yyyy-MM-dd` | Clearable | None | Developer | REQ_F4117.27.3 |
| REQ_IO_A7.65.1 | Comment (Textarea) | Text area for the comment. | Enable the user to explain the approval or rejection. | Text | 0–500 characters; required for rejection | None | Developer | REQ_F4117.27.5, REQ_F4117.27.9 |
| REQ_IO_A7.65.2 | Status (Dropdown) | Dropdown for the status. | Enable the user to filter the approval history. | Pending / Approved / Rejected / Withdrawn | Clearable | None | Developer | REQ_F4117.27.7, REQ_F4117.27.9 |
| REQ_IO_A7.65.3 | Credit Override Reason (Textarea) | Required reason shown only after the final approval was refused as over the credit limit and the approver holds SAL.CREDIT.OVERRIDE; sent as overrideReason. | Enable the approver to approve an over-limit order with a recorded reason. | Text | 1–200 characters after trimming | REQ_IO_A7.65.4 | Developer | REQ_F4112.6.1, REQ_F4117.27.5 |
| REQ_IO_A7.65.4 | Credit Excess (Alert) | Warning with the excess and base currency measured by the server; says the approval was not saved, or that the last result is uncertain after a server or network error; explains why Approve is disabled without override permission. | Show why the approval was refused and what the approver can do. | Alert | One per refusal | REQ_IO_A7.65.3 | Developer | REQ_F4112.6.1, REQ_F4117.27.5 |
| REQ_IO_A7.65.5 | To-do List (Table) | Table of the documents waiting for the current user, marking those handled on behalf of another user. | Enable the user to see pending approval work. | Table | Current company | REQ_IO_A7.65.7 | Developer | REQ_F4117.27.9 |
| REQ_IO_A7.65.6 | Approval History (Table) | Table of submitted documents with their status. | Enable the user to follow submitted documents. | Table | Current company | REQ_IO_A7.65.2 | Developer | REQ_F4117.27.7, REQ_F4117.27.9 |
| REQ_IO_A7.65.7 | Approve / Reject (Button) | Buttons to approve or reject the current step; both open a dialog for the comment. | Enable the user to decide a pending document. | Button | Approver of the current step | REQ_IO_A7.65.1 | Developer | REQ_F4117.27.5, REQ_F4117.27.9 |
| REQ_IO_A7.65.8 | Detail (Dialog) | Dialog showing the document and every approval step with its approver, time and comment. | Enable the user to review the approval progress. | Dialog | VIEW or approver | REQ_IO_A7.65.5, REQ_IO_A7.65.6 | Developer | REQ_F4117.27.7, REQ_F4117.27.9 |
| REQ_IO_A7.65.9 | Document Type and Search (Input) | Filters the lists by document type and by document number. | Enable the user to find a document. | Text | Any text | REQ_IO_A7.65.5, REQ_IO_A7.65.6 | Developer | REQ_F4117.27.9 |

## Shared Dialogs and Page Templates（WU-SYS-014）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.66 | Confirmation Box Interface | REQ_F4117.28.1, REQ_F4117.28.2 |
| 7.67 | Select Dialog Interface | REQ_F4117.28.3 |
| 7.68 | Standard List Page Template | REQ_F4117.28.4, REQ_F4117.28.5 |
| 7.89 | Standard Document Page Template | REQ_F4117.28.6 |
| 7.69 | IP Whitelist Interface | REQ_F4117.29.1, REQ_F4117.29.2, REQ_F4117.29.3, REQ_F4117.29.6 |
| 7.70 | Notification View Interface | REQ_F4117.30.2, REQ_F4117.30.3, REQ_F4117.30.4 |

共用元件位於 `src/frontend/src/app/shared/`，用法見 ui-conventions 第 5–7 節，決策見 ADR-024：

| 元件 | 檔案 | 說明 |
|---|---|---|
| `ErpDialogService` | `dialogs/dialog.service.ts` | `confirm()`、`alert()`、`select()`、`success()`、`closeAll()`；各模組不直接用 NzModalService |
| `MessageDialog` | `dialogs/message-dialog.ts` | 8.71 確認框／提示框內容（`erp-message-*` testid） |
| `SelectDialog` | `dialogs/select-dialog.ts` | 8.72 選擇視窗內容（`erp-select-*` testid） |
| `ListPage` | `list-page/list-page.ts` | 8.73 `erp-list-page`；`table-query.ts` 排序與分頁輔助、`PagedResult`、每頁筆數 |
| `DocumentPage` | `document-page/document-page.ts` | 8.74 `erp-document-page`、`adjacentIds()`；`unsaved-changes.guard.ts` |
| `DateRangeFilter` | `date-range/date-range.ts` | `erp-date-range`、`quickRange()` |
| `StatusTag` | `status-tag/status-tag.ts` | `erp-status-tag` |

**8.71 確認框／提示框**：置中、寬 416 px；圖示（確認／警告為驚嘆號、資訊、成功、錯誤）＋標題＋內容（可多行）。確認框按鈕「取消」在左、「確定」在右（危險動作為紅色）；提示框只有「確定」。確認框點遮罩不關閉，Esc 等同取消。
**8.72 選擇視窗**：寬 720 px；標題、關鍵字輸入＋「查詢」（Enter 亦可）、表格（勾選欄＋頁面指定的欄位，每頁 10 筆，伺服器端分頁）、底部「已選 n 筆」「取消」「確定」。
**8.73 標準列表頁**：標題列（標題、動作）、篩選區（欄位、日期範圍、查詢、重設）、批次操作列（已選 n 筆、批次按鈕、清除選取）、錯誤提示（重試）、表格。角色頁（8.64）已採用。
**8.74 標準單據頁**：表頭列（返回、標題＋單號、狀態標籤、尚未儲存、上一筆／下一筆、動作）、版本衝突提示（重新載入）、業務錯誤提示、內容卡片、頁籤區。第一個業務單據（MD／INV）採用時補 E2E。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.66.1 | OK / Cancel (Button) | OK and Cancel buttons. | Enable the user to confirm or abandon the action. | Button | Esc equals Cancel | None | Developer | REQ_F4117.28.1 |
| REQ_IO_A7.66.2 | Success Message (Toast) | Short message shown at the top of the page after an action succeeds. | Enable the user to see that the action is complete. | Text | Closes automatically | REQ_IO_A7.66.1 | Developer | REQ_F4117.28.2 |
| REQ_IO_A7.67.1 | Keyword (Input) | Input box for the keyword. | Enable the user to search master data. | Text | Trimmed; searching returns to page 1 | None | Developer | REQ_F4117.28.3 |
| REQ_IO_A7.67.2 | Selection (Checkbox / Row) | Row selection control. | Enable the user to select master data records. | Row key | Single mode selects 1 record, multiple mode accumulates across pages; at least 1 record required to confirm | REQ_IO_A7.67.1 | Developer | REQ_F4117.28.3 |
| REQ_IO_A7.68.1 | Page Size (Dropdown) | Dropdown for rows per page. | Enable the user to control paging. | Integer | 10 / 20 / 50 / 100 / 200 | None | Developer | REQ_F4117.28.4 |
| REQ_IO_A7.68.2 | Status Tag (Label) | Colored tag showing the saved status of a document. | Enable the user to recognize the document status. | Tag | One color for each status | None | Developer | REQ_F4117.28.5 |
| REQ_IO_A7.89.1 | Previous / Next (Button) | Previous and Next buttons. | Enable the user to switch documents in list order. | Button | Previous disabled on the first record, Next disabled on the last record | None | Developer | REQ_F4117.28.6 |

## 8.75 IP Whitelist Interface（WU-SYS-006）

`/sys/ip-whitelist` 使用共用 `erp-list-page`、伺服器端分頁與 `table-query`；`SYS.IP_WHITELIST.VIEW` 保護路由及選單。角色／用戶目標在列表中顯示 ID，因規則是全系統設定，不以目前公司查詢目標資料。新增時可選全系統／角色／用戶層級；編輯時層級、目標及 IP 網段唯讀。停用經共用確認框，帶 `version` 送出。總開關只在伺服器設定，不顯示於介面。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.69.1 | Keyword (Input) | Input box for an address range or description keyword. | Enable the user to filter the list. | Text | Trimmed; searching returns to page 1 | None | Developer | REQ_F4117.29.1, REQ_F4117.29.6 |
| REQ_IO_A7.69.2 | Scope (Dropdown) | Dropdown for System / Role / User scope. | Enable the user to set the matching level. | Enum | Selectable on creation; read-only when editing | REQ_IO_A7.69.3 | Developer | REQ_F4117.29.2, REQ_F4117.29.6 |
| REQ_IO_A7.69.3 | Target ID (Input) | Input box for the role or user ID. | Enable the user to specify the target. | Positive integer | Empty for System scope; required for Role / User | REQ_IO_A7.69.2 | Developer | REQ_F4117.29.2, REQ_F4117.29.6 |
| REQ_IO_A7.69.4 | IP Address / Range (Input) | Input box for the IP address or CIDR. | Enable the user to set the allowed source. | IPv4 / IPv6 / CIDR | Full address; a CIDR range starts at the network address; the server performs final validation | None | Developer | REQ_F4117.29.3, REQ_F4117.29.6 |
| REQ_IO_A7.69.5 | Valid From / To (Date Picker) | Date pickers for the validity period. | Enable the user to control when the rule takes effect. | yyyy-MM-dd | May be empty; end not earlier than start | None | Developer | REQ_F4117.29.2, REQ_F4117.29.6 |
| REQ_IO_A7.69.6 | Description (Input) | Input box for the description. | Enable the user to identify the purpose of the rule. | Text | At most 200 characters | None | Developer | REQ_F4117.29.2, REQ_F4117.29.6 |
| REQ_IO_A7.69.7 | Disable (Button) | Button to disable the rule. | Enable the user to stop the rule while keeping the audit history. | Button | EDIT permission required; sends the version after confirmation | REQ_IO_A7.69.4 | Developer | REQ_F4117.29.2, REQ_F4117.29.6 |

## 8.55 Parameter Edit Interface（WU-SYS-010b）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.50 | Parameter Edit Interface | REQ_F4117.15.1, REQ_F4117.15.2, REQ_F4117.15.4 |

路由 `/sys/parameters`（`permissionGuard('SYS.PARAMETER.VIEW')`、`canDeactivate: [unsavedChangesGuard]`，選單 `layout-menu-sys-parameters`）。元件 `src/frontend/src/app/modules/sys/parameters/parameter-settings.ts`（`ParameterSettings`），API、用戶端檢查與 400 欄位對應在 `parameter.service.ts`。

頁面配置：標題列有「重新載入」「放棄修改」「保存」（後兩者只在有 `SYS.PARAMETER.EDIT` 時顯示；沒有修改或有欄位錯誤時停用）。參數依模組、分組以卡片顯示，卡片標題為「模組 · 分組」。每列：三語名稱與參數鍵、依型別的輸入欄位與「已修改」標籤、預設值（布林顯示是／否）、範圍、「恢復預設」（值與預設值不同且有 EDIT 權限）。用戶端錯誤顯示在該列下方；伺服器 400 依 `items[i]` 對應到列；409 顯示錯誤並提供「重新載入」。沒有 EDIT 權限時顯示唯讀提示、欄位停用。切換公司重新查詢並丟棄草稿；有未保存修改時離開頁面以共用確認框詢問。i18n：`sys.parameters.modules.<模組>`、`sys.parameters.groups.<分組>`、`sys.parameters.keys.<參數鍵>`（鍵中的 `.` 形成巢狀），新增參數的模組須同時補三語名稱。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.50.1 | Boolean Parameter (Switch) | Switch for an on/off parameter. | Enable the user to enable or disable a feature. | `true` / `false` | — | None | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |
| REQ_IO_A7.50.2 | Whole Number Parameter (Input) | Input box for an integer parameter. | Enable the user to set values such as the number of decimal places. | Integer string | Declared minimum to maximum | None | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |
| REQ_IO_A7.50.3 | Number Parameter (Input) | Input box for a decimal parameter. | Enable the user to set numeric values. | Decimal string (no exponent) | Declared range; precision checked by the server | None | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |
| REQ_IO_A7.50.4 | Text Parameter (Input) | Input box for a text parameter. | Enable the user to set names, remarks and similar text. | Text | Declared maximum length | None | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |
| REQ_IO_A7.50.5 | Option Parameter (Dropdown) | Dropdown for an option parameter. | Enable the user to choose from fixed options. | Enum | Declared options | None | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |
| REQ_IO_A7.50.6 | Restore Default (Button) | Button to restore the default. | Enable the user to set the field back to its default value. | Button | EDIT required; takes effect only after saving | REQ_IO_A7.50.1, REQ_IO_A7.50.2, REQ_IO_A7.50.3, REQ_IO_A7.50.4, REQ_IO_A7.50.5 | Developer | REQ_F4117.15.4 |
| REQ_IO_A7.50.7 | Save (Button) | Button to save the parameters. | Enable the user to save all changed parameters in one batch. | Button | EDIT required; sends only changed items with `version` | REQ_IO_A7.50.1, REQ_IO_A7.50.2, REQ_IO_A7.50.3, REQ_IO_A7.50.4, REQ_IO_A7.50.5 | Developer | REQ_F4117.15.2, REQ_F4117.15.4 |

## 8.56 Print Settings Edit Interface（WU-SYS-010c）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.51 | Print Settings Edit Interface | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |

路由 `/sys/print-settings`（`data: { view: 'print' }`、`permissionGuard('SYS.PARAMETER.VIEW')`、`canDeactivate: [unsavedChangesGuard]`，選單 `layout-menu-sys-print-settings`）。重用 8.55 的 `ParameterSettings` 元件（ADR-027）：`view` 輸入（路由資料綁定）為 `print` 時標題為「列印設定」，只顯示 `print` 分組；8.55 則排除此分組。

頁面配置：標題列與 8.55 相同（重新載入、放棄修改、保存）。上方「抬頭預覽」卡片依草稿即時顯示：左側 Logo 標記（開啟時）、中間公司名稱（空白時為目前公司名稱）、郵遞區號與地址、電話與傳真，右側印章標記（開啟時），下方提示公司名稱留空的規則。下方為「系統管理 · 列印」卡片，欄位如下表；長度超過 100 的文字（頁尾備註）用 3 行的多行輸入框。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.51.1 | Company Name (Input) | Input box for the printed company name. | Enable the user to set the document header. | Text | At most 100 characters; when blank, the company master name is used | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.2 | Address (Input) | Input box for the address. | Enable the user to set the document header. | Text | At most 200 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.3 | Postal Code (Input) | Input box for the postal code. | Enable the user to set the document header. | Text | At most 10 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.4 | Phone (Input) | Input box for the phone number. | Enable the user to set the document header. | Text | At most 30 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.5 | Fax (Input) | Input box for the fax number. | Enable the user to set the document header. | Text | At most 30 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.6 | Purchase Order Footer (Textarea) | Text area for the purchase order footer remark. | Enable the user to save the purchase order footer remark. | Text (multi-line) | At most 500 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.7 | Sales Delivery Footer (Textarea) | Text area for the sales delivery footer remark. | Enable the user to save the delivery note footer remark. | Text (multi-line) | At most 500 characters | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.16.3 |
| REQ_IO_A7.51.8 | Print Logo (Switch) | Switch to print the logo. | Enable the user to save the choice for the logo. | `true` / `false` | Default No | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.17.3 |
| REQ_IO_A7.51.9 | Print Stamp (Switch) | Switch to print the stamp. | Enable the user to save the choice for the company stamp. | `true` / `false` | Default No | None | Developer | REQ_F4117.16.1, REQ_F4117.16.2, REQ_F4117.17.3 |
| REQ_IO_A7.51.10 | Header Preview (Panel) | Panel previewing the header. | Enable the user to check the layout before saving. | Read-only | Updated in real time from the draft | REQ_IO_A7.51.1, REQ_IO_A7.51.2, REQ_IO_A7.51.3, REQ_IO_A7.51.4, REQ_IO_A7.51.5, REQ_IO_A7.51.8, REQ_IO_A7.51.9 | Developer | REQ_F4117.16.1 |
| REQ_IO_A7.51.11 | Save (Button) | Button to save the print settings. | Enable the user to save all changed print settings in one batch. | Button | EDIT required; sends only changed items with `version` | REQ_IO_A7.51.1, REQ_IO_A7.51.2, REQ_IO_A7.51.3, REQ_IO_A7.51.4, REQ_IO_A7.51.5, REQ_IO_A7.51.6, REQ_IO_A7.51.7, REQ_IO_A7.51.8, REQ_IO_A7.51.9 | Developer | REQ_F4117.16.2 |

## 8.57 Logo & Stamp Edit Interface（WU-SYS-010d）

| Interface No. | Interface | Related REQ_F |
|---|---|---|
| 7.52 | Logo & Stamp Edit Interface | REQ_F4117.17.1, REQ_F4117.17.2, REQ_F4117.17.3 |

路由 `/sys/logo-stamp`（`permissionGuard('SYS.PARAMETER.VIEW')`，選單 `layout-menu-sys-logo-stamp`「Logo 與印章」），元件 `src/frontend/src/app/modules/sys/company-images/company-images.ts`。

頁面配置：標題列（重新載入）、說明（PNG／JPEG、1 MB、16–2048 像素，是否列印在列印設定設定）。下方兩張卡片「公司 Logo」「公司印章」：預覽區（虛線框，圖片等比縮小；印章最大 156 像素），沒有圖片時顯示「尚未上傳」；檔案、大小與寬高、上傳時間；訊息區（成功或錯誤；版本衝突或找不到時附「重新載入」）；按鈕「上傳」（已有圖片時為「替換」）與「刪除」（確認框）。沒有 `SYS.PARAMETER.EDIT` 時顯示唯讀提示並隱藏按鈕。圖片以 HttpClient 取得後轉成 `data:` URL 顯示（前端 CSP 的 `img-src` 為 `'self' data:`，ADR-028）。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.52.1 | Logo Preview (Image) | Image previewing the logo. | Enable the user to check the current logo. | Read-only image | PNG / JPEG | None | Developer | REQ_F4117.17.1, REQ_F4117.17.3 |
| REQ_IO_A7.52.2 | Stamp Preview (Image) | Image previewing the stamp. | Enable the user to check the current stamp. | Read-only image | PNG / JPEG | None | Developer | REQ_F4117.17.1, REQ_F4117.17.3 |
| REQ_IO_A7.52.3 | Image Details (Text) | Text showing the file details. | Enable the user to see the file name, size, width, height and upload time. | Read-only | - | REQ_IO_A7.52.1, REQ_IO_A7.52.2 | Developer | REQ_F4117.17.1 |
| REQ_IO_A7.52.4 | Upload / Replace (Button) | Button to upload or replace the image. | Enable the user to select an image file and upload it. | File (`accept="image/png,image/jpeg"`) | EDIT required; PNG / JPEG, 1 MB, width and height 16–2048 pixels | REQ_IO_A7.52.1, REQ_IO_A7.52.2 | Developer | REQ_F4117.17.2 |
| REQ_IO_A7.52.5 | Delete (Button) | Button to delete the image. | Enable the user to delete the image. | Button | EDIT required; deletes with `version` after confirmation | REQ_IO_A7.52.1, REQ_IO_A7.52.2 | Developer | REQ_F4117.17.2 |

## 8.76 Notification View Interface（WU-SYS-012b）

頂列未讀數與 `/sys/notifications` 收件箱使用目前公司的資料；切換公司重新載入。列表按建立時間新到舊，顯示類別、標題、內文、時間、已讀狀態與站內連結；三語與深色模式沿用共用版型。已讀操作限本人通知，過期資料不顯示（REQ_F4117.30.2–3）。 審批通知的標題訊息代碼以目前語言顯示（例如「請購單待你審批」），未知單據類型顯示代碼；內文保留換行（REQ_F4117.30.4）。

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A7.70.1 | Unread Badge (Label) | Unread count in the top bar. | Enable the user to notice new notifications quickly. | Integer | Hidden at 0; shown as 99+ above 99 | REQ_IO_A7.70.3 | Developer | REQ_F4117.30.2 |
| REQ_IO_A7.70.2 | Unread Only (Button) | Button for the unread filter. | Enable the user to switch between all and unread notifications. | Button | Returns to page 1 after switching | REQ_IO_A7.70.3 | Developer | REQ_F4117.30.2 |
| REQ_IO_A7.70.3 | Notification List (Table) | Table listing category, title, content, time and status with server-side paging; approval titles are shown in the user language with the document type name. | Enable the user to browse the own notifications. | Paged table | 20 rows per page, server-side paging | REQ_IO_A7.70.2 | Developer | REQ_F4117.30.2, REQ_F4117.30.4 |
| REQ_IO_A7.70.4 | Mark Read (Button) | Button to mark a single notification as read. | Enable the user to clear the unread state of that notification. | Button | Shown only when unread and the user has READ permission | REQ_IO_A7.70.3 | Developer | REQ_F4117.30.3 |
| REQ_IO_A7.70.5 | Mark All Read (Button) | Button to mark all notifications as read. | Enable the user to clear the unread state of the own notifications in the current company. | Button | Disabled when the unread count is 0 | REQ_IO_A7.70.3 | Developer | REQ_F4117.30.3 |
| REQ_IO_A7.70.6 | Open (Link) | Link to the in-app target. | Enable the user to go to the page related to the notification. | Internal route | Hidden when there is no route | REQ_IO_A7.70.3 | Developer | REQ_F4117.30.2 |
