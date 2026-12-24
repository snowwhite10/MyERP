# HR — Planned interfaces

本檔列出 HR 第二期規劃介面。這些介面尚未實作，沒有前端畫面；SDS 4.2 以規劃介面線框圖（planned-interface wireframe）呈現。介面編號 13.1～13.27 依子功能順序連續編排，欄位編號 REQ_IO_A13.x.k 在實作畫面時沿用。

設計要點（實作時仍須遵守）：

- 三語與亮暗模式。
- 身分、薪資、銀行與考核等敏感欄位預設遮罩，並以獨立權限及資料範圍控制；自助服務永不顯示同事資料。
- 薪資預覽區分已計算、已核准、已發放、付款已送達與 FI 已確認狀態。
- 假期餘額標示截止日期，待審申請另列。
- 排班與出勤顯示時區及跨夜班次。
- 批次培訓／薪資動作顯示變更／略過／失敗／待定數與逐行原因；零變更以警告顯示。
- 停用的動作說明狀態、權限或 SYS／FI 不可用的原因；正常、空白、無權、驗證、伺服器錯誤、部分成功與成功狀態必須與已保存結果一致；逾時顯示結果未知並可按指令鍵查詢。
- 匯出凍結來源成員並在下載時重新檢查權限；錯誤訊息不含個人、薪資或銀行原始資料。

## 介面總表

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 13.1 | Employee View Interface | `/hr/employees` | REQ_F41113.1.1, REQ_F41113.1.2 | `HR.EMPLOYEE.VIEW` |
| 13.2 | Employee Create Interface | `/hr/employees/new` | REQ_F41113.1.1 | `HR.EMPLOYEE.CREATE` |
| 13.3 | Employee Edit Interface | `/hr/employees/:id/edit` | REQ_F41113.1.1, REQ_F41113.1.2 | `HR.EMPLOYEE.EDIT` |
| 13.4 | Select Employee Interface | Dialog in HR forms | REQ_F41113.1.1 | `HR.EMPLOYEE.VIEW` |
| 13.5 | Workforce Assignment Create Interface | `/hr/assignments/new` | REQ_F41113.2.1 | `HR.ASSIGNMENT.EDIT` |
| 13.6 | Workforce Structure View Interface | `/hr/workforce-structure` | REQ_F41113.2.2 | `HR.ASSIGNMENT.VIEW` |
| 13.7 | Shift Roster View Interface | `/hr/rosters` | REQ_F41113.3.1 | `HR.ROSTER.VIEW` |
| 13.8 | Shift Roster Create Interface | `/hr/rosters/new` | REQ_F41113.3.1 | `HR.ROSTER.CREATE` |
| 13.9 | Shift Roster Edit Interface | `/hr/rosters/:id/edit` | REQ_F41113.3.1 | `HR.ROSTER.EDIT` |
| 13.10 | Attendance View Interface | `/hr/attendance` | REQ_F41113.3.1, REQ_F41113.3.2 | `HR.ATTENDANCE.VIEW` |
| 13.11 | Attendance Exception Detail Interface | `/hr/attendance/exceptions/:id` | REQ_F41113.3.2 | `HR.ATTENDANCE.APPROVE` |
| 13.12 | Payroll Run View Interface | `/hr/payroll-runs` | REQ_F41113.4.1, REQ_F41113.4.2 | `HR.PAYROLL.VIEW` |
| 13.13 | Payroll Run Create Interface | `/hr/payroll-runs/new` | REQ_F41113.4.1 | `HR.PAYROLL.CREATE` |
| 13.14 | Payroll Run Detail Interface | `/hr/payroll-runs/:id` | REQ_F41113.4.1, REQ_F41113.4.2 | `HR.PAYROLL.VIEW` |
| 13.15 | Leave Request View Interface | `/hr/leave-requests` | REQ_F41113.5.1, REQ_F41113.5.2 | `HR.LEAVE.VIEW` |
| 13.16 | Leave Request Create Interface | `/hr/leave-requests/new` | REQ_F41113.5.1 | `HR.LEAVE.CREATE` |
| 13.17 | Leave Balance Report Interface | `/hr/leave-balances` | REQ_F41113.5.2 | `HR.LEAVE.VIEW` |
| 13.18 | Vacancy View Interface | `/hr/vacancies` | REQ_F41113.6.1 | `HR.RECRUITMENT.VIEW` |
| 13.19 | Vacancy Create Interface | `/hr/vacancies/new` | REQ_F41113.6.1 | `HR.RECRUITMENT.CREATE` |
| 13.20 | Candidate Application View Interface | `/hr/applications` | REQ_F41113.6.1, REQ_F41113.6.2 | `HR.RECRUITMENT.VIEW` |
| 13.21 | Candidate Application Edit Interface | `/hr/applications/:id/edit` | REQ_F41113.6.1, REQ_F41113.6.2 | `HR.RECRUITMENT.EDIT` |
| 13.22 | Performance Review View Interface | `/hr/performance-reviews` | REQ_F41113.7.1, REQ_F41113.7.2 | `HR.REVIEW.VIEW` |
| 13.23 | Performance Review Create Interface | `/hr/performance-reviews/new` | REQ_F41113.7.1 | `HR.REVIEW.CREATE` |
| 13.24 | Performance Review Edit Interface | `/hr/performance-reviews/:id/edit` | REQ_F41113.7.1 | `HR.REVIEW.EDIT` |
| 13.25 | Training Session View Interface | `/hr/training-sessions` | REQ_F41113.8.1 | `HR.TRAINING.VIEW` |
| 13.26 | Training Session Create Interface | `/hr/training-sessions/new` | REQ_F41113.8.1 | `HR.TRAINING.CREATE` |
| 13.27 | Training Compliance Report Interface | `/hr/training-compliance` | REQ_F41113.8.2 | `HR.TRAINING.VIEW` |

## 13.1 Employee View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.1.1 | Employee Filters (Input) | Employee code, name keyword, status (Active, Suspended, Ended), workforce unit and start date range; a reversed range is explained and not sent. | Find employees. | Text / enum / date | Current company and authorized data scope | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.1.2 | Employee List (Table) | Code, name, unit, manager, status tag, start and end date with server paging. Personal identifiers are masked. Rows are shown only to users with HR.EMPLOYEE.VIEW in the current company and data scope; self-service users see only their own record. | Open an employee. | Paged table | HR.EMPLOYEE.VIEW; current company | REQ_IO_A13.1.1 | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.1.3 | Sensitive Fields (Panel) | Legal identity reference, birth date and personal contact details. Masked unless the user holds HR.EMPLOYEE.SENSITIVE_VIEW for the employee's company and scope; each reveal is audited. | Protect personal data. | Masked fields | HR.EMPLOYEE.SENSITIVE_VIEW | REQ_IO_A13.1.2 | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.1.4 | Employment Action (Button) | Transfer, Suspend or End with an effective date and reason, with HR.EMPLOYEE.EDIT. Overlapping active employment is refused with the conflicting period. The confirmation states that a linked user login is not changed. | Change employment status. | Button + confirm | HR.EMPLOYEE.EDIT | REQ_IO_A13.1.2 | Developer | REQ_F41113.1.2 |
| REQ_IO_A13.1.5 | List State (Alert) | Distinct messages for no employees, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.1.2 | Developer | REQ_F41113.1.1 |

## 13.2 Employee Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.2.1 | Employee Code (Input) | Required and unique per company, including deleted history; a duplicate is reported beside the field. | Identify the employee. | Text | Current company | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.2 | Employee Name (Input) | Required legal and preferred name. | Name the employee. | Text | 1 to 200 characters | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.3 | Legal Identity Reference (Input) | Restricted field. After saving it is visible only to users with HR.EMPLOYEE.SENSITIVE_VIEW in the current company, and it never appears in error messages. | Record the legal identity. | Masked text | HR.EMPLOYEE.SENSITIVE_VIEW | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.4 | Employment Dates (Date Picker) | Start date required; end date optional and not before start. Overlap with another active employment of the same person is refused. | Set the employment period. | Date range | End on or after start | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.5 | Linked User (Dropdown) | Optional active user of the current company. Linking grants no login, permission or organization change. | Connect the employee to a user account. | User picker | Current company | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.6 | Save (Button) | Disabled while saving. Success names the employee code; duplicate, server errors (trace ID) and timeouts each explain the outcome. | Save the employee. | Button | HR.EMPLOYEE.CREATE | REQ_IO_A13.2.1, REQ_IO_A13.2.4 | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.2.7 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.2.6 | Developer | REQ_F41113.1.1 |

## 13.3 Employee Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.3.1 | Employee Details (Form) | Name, dates and linked user are editable; the code is read-only. Sensitive fields stay masked and are editable only with HR.EMPLOYEE.SENSITIVE_VIEW. | Revise the record. | Field group | HR.EMPLOYEE.EDIT; current company | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.3.2 | Effective Date (Date Picker) | Date from which the change applies; earlier history is preserved. | Date the change. | Date | Within employment period | REQ_IO_A13.3.1 | Developer | REQ_F41113.1.2 |
| REQ_IO_A13.3.3 | Employment History (Table) | Prior effective-dated status and assignment records with actor and time. | Show what changed before. | Table | HR.EMPLOYEE.VIEW | — | Developer | REQ_F41113.1.2 |
| REQ_IO_A13.3.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success states the effective date. | Save the revision. | Button | HR.EMPLOYEE.EDIT; matching version | REQ_IO_A13.3.1, REQ_IO_A13.3.2 | Developer | REQ_F41113.1.1, REQ_F41113.1.2 |
| REQ_IO_A13.3.5 | Validation Summary (Alert) | Lists field errors, including overlapping employment, and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.3.4 | Developer | REQ_F41113.1.1 |

## 13.4 Select Employee Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.4.1 | Employee Search (Input) | Code or name keyword and optional unit. | Narrow the choices. | Text | — | — | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.4.2 | Employee List (Table) | Active employees in the current company and the user's data scope, showing code, name and unit only; no personal identifiers. | Pick an employee. | Paged table | HR.EMPLOYEE.VIEW; current company | REQ_IO_A13.4.1 | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.4.3 | Select (Button) | Disabled until a row is chosen; returns the employee to the calling form. | Confirm the choice. | Button | — | REQ_IO_A13.4.2 | Developer | REQ_F41113.1.1 |
| REQ_IO_A13.4.4 | Empty Result (Alert) | Explains no match or a load failure with trace ID. | Explain an empty dialog. | Alert | — | REQ_IO_A13.4.2 | Developer | REQ_F41113.1.1 |

## 13.5 Workforce Assignment Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.5.1 | Employee (Selection Dialog) | Active employee chosen in 13.4. | Choose who is assigned. | Select dialog | Current company and scope | REQ_IO_A13.4.2 | Developer | REQ_F41113.2.1 |
| REQ_IO_A13.5.2 | Workforce Unit (Dropdown) | Company, branch and department verified by SYS; inactive units are refused with a reason. | Choose the unit. | Tree picker | Active units | — | Developer | REQ_F41113.2.1 |
| REQ_IO_A13.5.3 | Manager (Selection Dialog) | Active employee other than the assignee; a reporting loop is refused. | Set the manager. | Select dialog | Current company | REQ_IO_A13.4.2 | Developer | REQ_F41113.2.1 |
| REQ_IO_A13.5.4 | Effective Period (Date Picker) | Start date required, end optional; overlap with another assignment of the employee is refused. | Date the assignment. | Date range | End on or after start | — | Developer | REQ_F41113.2.1 |
| REQ_IO_A13.5.5 | Save (Button) | Disabled while saving. Success names the employee and unit and states that user access and organization settings are unchanged. Server errors show a trace ID. | Save the assignment. | Button | HR.ASSIGNMENT.EDIT | REQ_IO_A13.5.1, REQ_IO_A13.5.2 | Developer | REQ_F41113.2.1 |
| REQ_IO_A13.5.6 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.5.5 | Developer | REQ_F41113.2.1 |

## 13.6 Workforce Structure View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.6.1 | As-of Date (Date Picker) | Date at which the structure is shown; defaults to today. | Choose the point in time. | Date | Valid calendar date | — | Developer | REQ_F41113.2.2 |
| REQ_IO_A13.6.2 | Unit Filter (Dropdown) | Company, branch or department to start from. | Narrow the structure. | Tree picker | Current company | — | Developer | REQ_F41113.2.2 |
| REQ_IO_A13.6.3 | Structure Tree (Table) | Units with manager chain and assigned employees at the as-of date; inactive units are labeled Inactive. Employees are shown only within the user's company and data scope. | Review the historical structure. | Tree table | HR.ASSIGNMENT.VIEW | REQ_IO_A13.6.1, REQ_IO_A13.6.2 | Developer | REQ_F41113.2.2 |
| REQ_IO_A13.6.4 | Structure State (Alert) | Distinct messages for no assignments at that date, unit data unavailable, missing permission and load failure with trace ID. | Explain an empty or failed view. | Alert | — | REQ_IO_A13.6.3 | Developer | REQ_F41113.2.2 |

## 13.7 Shift Roster View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.7.1 | Roster Filters (Input) | Unit, period and status (Draft, Published). | Find rosters. | Text / enum / date | Current company | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.7.2 | Roster List (Table) | Period, unit, version, timezone, status tag and shift count. | Open a roster. | Paged table | HR.ROSTER.VIEW | REQ_IO_A13.7.1 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.7.3 | Publish Roster (Button) | Draft only, with HR.ROSTER.PUBLISH. Overlapping shifts block publishing and are listed; success states the frozen version. | Publish the roster. | Button + confirm | HR.ROSTER.PUBLISH; Draft | REQ_IO_A13.7.2 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.7.4 | List State (Alert) | Distinct messages for no rosters, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.7.2 | Developer | REQ_F41113.3.1 |

## 13.8 Shift Roster Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.8.1 | Roster Period (Date Picker) | Start and end date of the roster, plus the workforce unit. | Define the roster period. | Date range | End on or after start | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.8.2 | Timezone (Dropdown) | Timezone used for all shift boundaries; defaults to the unit timezone. | Fix shift times. | Enum | Valid timezones | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.8.3 | Shift Grid (Table) | Employees by day with shift start and end; overnight shifts are marked. | Plan shifts. | Editable grid | Employees in current company and scope | REQ_IO_A13.8.1 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.8.4 | Overlap Warning (Alert) | Lists employees with overlapping shifts; they must be resolved before publishing. | Prevent double booking. | Alert | — | REQ_IO_A13.8.3 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.8.5 | Save (Button) | Saves a Draft roster. Success states the shift count; server errors show a trace ID. | Save the roster. | Button | HR.ROSTER.CREATE | REQ_IO_A13.8.3 | Developer | REQ_F41113.3.1 |

## 13.9 Shift Roster Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.9.1 | Not Editable (Alert) | A Published roster opens read-only; changes require a new roster version. | Prevent edits the server would refuse. | Alert | Draft only editable | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.9.2 | Shift Grid (Table) | Same grid as on create, with timezone read-only once shifts exist. | Revise shifts. | Editable grid | HR.ROSTER.EDIT; Draft | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.9.3 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. | Save the revision. | Button | HR.ROSTER.EDIT; matching version | REQ_IO_A13.9.2 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.9.4 | Validation Summary (Alert) | Lists invalid or overlapping shifts and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.9.3 | Developer | REQ_F41113.3.1 |

## 13.10 Attendance View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.10.1 | Attendance Filters (Input) | Employee, unit, date range and exception type; a reversed range is explained and not sent. | Find attendance records. | Text / enum / date | Current company and authorized scope | — | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.10.2 | Attendance List (Table) | Employee, date, rostered shift, clock-in and clock-out with source and timezone. Duplicate clock events are shown as resolved with the rule applied. Self-service users see only their own records. | Review attendance. | Paged table | HR.ATTENDANCE.VIEW; current company | REQ_IO_A13.10.1 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.10.3 | Exception Type (Tag) | Missing, Late, Overtime or Disputed; links to 13.11. | Highlight exceptions. | Tag | — | REQ_IO_A13.10.2 | Developer | REQ_F41113.3.2 |
| REQ_IO_A13.10.4 | Record Correction (Button) | With HR.ATTENDANCE.EDIT. Adds a correction event with reason; the original clock evidence is kept. | Correct attendance. | Button + form | HR.ATTENDANCE.EDIT | REQ_IO_A13.10.2 | Developer | REQ_F41113.3.1 |
| REQ_IO_A13.10.5 | List State (Alert) | Distinct messages for no records, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.10.2 | Developer | REQ_F41113.3.1 |

## 13.11 Attendance Exception Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.11.1 | Evidence (Panel) | Original clock events, rostered shift, exception type and submitted reason. | Show the facts behind the exception. | Panel | HR.ATTENDANCE.APPROVE; current company | — | Developer | REQ_F41113.3.2 |
| REQ_IO_A13.11.2 | Correction History (Table) | Correction events with author, time and reason; approved corrections cannot change. | Audit corrections. | Table | — | REQ_IO_A13.11.1 | Developer | REQ_F41113.3.2 |
| REQ_IO_A13.11.3 | Approve or Reject (Button) | Requires a reason. Disabled with a reason when the user is the author or lacks HR.ATTENDANCE.APPROVE. | Decide the exception. | Button + confirm | HR.ATTENDANCE.APPROVE; approver differs from author | REQ_IO_A13.11.1 | Developer | REQ_F41113.3.2 |
| REQ_IO_A13.11.4 | Payroll Cutoff Notice (Alert) | When the period's payroll cutoff is already frozen, explains that an approval will be applied as an adjustment in a later payroll run. | Explain payroll impact. | Alert | — | REQ_IO_A13.11.3 | Developer | REQ_F41113.3.2 |

## 13.12 Payroll Run View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.12.1 | Run Filters (Input) | Payroll period and status. | Find payroll runs. | Enum / period | Current company | — | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.12.2 | Payroll Run List (Table) | Run number, period, employee count, gross, deduction and net totals with currency, and separate calculation, payment and accounting statuses. Visible only to users with HR.PAYROLL.VIEW in the current company. | Open a payroll run. | Paged table | HR.PAYROLL.VIEW; current company | REQ_IO_A13.12.1 | Developer | REQ_F41113.4.1, REQ_F41113.4.2 |
| REQ_IO_A13.12.3 | Payroll Status (Tag) | Draft, Calculated, Approved, Released or Reversed; accounting shows Pending, Confirmed or Failed. | Show run progress. | Tag | — | REQ_IO_A13.12.2 | Developer | REQ_F41113.4.2 |
| REQ_IO_A13.12.4 | List State (Alert) | Distinct messages for no runs, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.12.2 | Developer | REQ_F41113.4.1 |

## 13.13 Payroll Run Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.13.1 | Payroll Period (Dropdown) | Open payroll periods of the current company without an active run. | Choose the period. | Enum | Open periods | — | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.13.2 | Eligible Employees (Table) | Preview of included employees; excluded employees are listed with the reason, such as no approved attendance. Pay data is not shown here. | Confirm who is paid. | Table | HR.PAYROLL.CREATE; current company | REQ_IO_A13.13.1 | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.13.3 | Source Cutoff (Panel) | Approved attendance and leave cutoff, pay component and rate versions that will be frozen. | Show what the calculation uses. | Panel | — | REQ_IO_A13.13.1 | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.13.4 | Calculate (Button) | Creates and calculates the run. Result shows calculated, skipped and failed employee counts with reasons; zero calculated is a warning, not success. | Calculate payroll. | Button + confirm | HR.PAYROLL.CREATE | REQ_IO_A13.13.2, REQ_IO_A13.13.3 | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.13.5 | Validation Summary (Alert) | Explains a missing period, a closed period or an existing run; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.13.4 | Developer | REQ_F41113.4.1 |

## 13.14 Payroll Run Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.14.1 | Run Summary (Panel) | Period, frozen versions and cutoff, totals, calculation status, payment status and accounting status shown separately. | Explain the run. | Panel | HR.PAYROLL.VIEW | — | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.14.2 | Employee Results (Table) | Gross, deductions and net per employee, which reconcile to the totals. Amounts are masked unless the user holds HR.PAYROLL.SENSITIVE_VIEW in the current company; self-service never shows colleagues. | Review individual pay. | Paged table | HR.PAYROLL.SENSITIVE_VIEW; current company | REQ_IO_A13.14.1 | Developer | REQ_F41113.4.1 |
| REQ_IO_A13.14.3 | Approve Run (Button) | Calculated only, with HR.PAYROLL.APPROVE. Disabled with a reason when the user calculated the run. | Approve payroll. | Button + confirm | HR.PAYROLL.APPROVE; Calculated | REQ_IO_A13.14.1 | Developer | REQ_F41113.4.2 |
| REQ_IO_A13.14.4 | Release Run (Button) | Approved only, with HR.PAYROLL.RELEASE. A repeated request cannot pay twice. Release is shown apart from payment delivery, and accounting stays Pending until the accounting module confirms. | Release payroll. | Button + confirm | HR.PAYROLL.RELEASE; Approved | REQ_IO_A13.14.1 | Developer | REQ_F41113.4.2 |
| REQ_IO_A13.14.5 | Reverse Run (Button) | Released only, with HR.PAYROLL.REVERSE and a required reason; history is kept. | Reverse payroll. | Button + confirm | HR.PAYROLL.REVERSE; Released | REQ_IO_A13.14.1 | Developer | REQ_F41113.4.2 |
| REQ_IO_A13.14.6 | Outcome Notice (Alert) | Explains partial results, pending or failed accounting confirmation, conflicts and server errors with trace ID; a timeout reports an unknown outcome with a status lookup. | Explain action results. | Alert | — | REQ_IO_A13.14.4 | Developer | REQ_F41113.4.2 |

## 13.15 Leave Request View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.15.1 | Leave Filters (Input) | Employee, leave type, status and date range. | Find leave requests. | Text / enum / date | Current company and authorized scope | — | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.15.2 | Leave Request List (Table) | Employee, leave type, dates, days, status and approver. Self-service users see only their own requests. | Open a request. | Paged table | HR.LEAVE.VIEW; current company | REQ_IO_A13.15.1 | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.15.3 | Approve or Reject (Button) | Pending only, with HR.LEAVE.APPROVE; rejection requires a reason. Insufficient balance or overlap is explained. | Decide the request. | Button + confirm | HR.LEAVE.APPROVE; Pending | REQ_IO_A13.15.2 | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.15.4 | Revoke Leave (Button) | Approved only, with a reason. After the payroll cutoff is frozen, the confirmation explains that an adjustment is created instead of changing history. | Cancel approved leave. | Button + confirm | HR.LEAVE.APPROVE; Approved | REQ_IO_A13.15.2 | Developer | REQ_F41113.5.2 |
| REQ_IO_A13.15.5 | List State (Alert) | Distinct messages for no requests, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.15.2 | Developer | REQ_F41113.5.1 |

## 13.16 Leave Request Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.16.1 | Employee (Selection Dialog) | Chosen in 13.4 by HR users; fixed to the user's own record in self-service. | Choose who takes leave. | Select dialog | Current company and scope | REQ_IO_A13.4.2 | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.2 | Leave Type (Dropdown) | Leave types with an effective policy for the employee. | Classify the leave. | Enum | Effective policies | — | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.3 | Leave Period (Date Picker) | Start and end in the declared timezone, with a half-day option if the policy allows. Overlap with approved leave is refused. | Set the dates. | Date range | End on or after start | — | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.4 | Balance Preview (Panel) | Available balance at the start date, with pending requests listed separately. | Show remaining entitlement. | Panel | — | REQ_IO_A13.16.2, REQ_IO_A13.16.3 | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.5 | Reason (Textarea) | Optional note, up to 1000 characters. | Explain the request. | Text | 0 to 1000 characters | — | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.6 | Submit (Button) | Sends the request for approval. Success names the approver; insufficient balance and overlap show field reasons. | Request leave. | Button | HR.LEAVE.CREATE | REQ_IO_A13.16.3 | Developer | REQ_F41113.5.1 |
| REQ_IO_A13.16.7 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.16.6 | Developer | REQ_F41113.5.1 |

## 13.17 Leave Balance Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.17.1 | As-of Date (Date Picker) | Cutoff date for the balance; defaults to today. | Choose the point in time. | Date | Valid calendar date | — | Developer | REQ_F41113.5.2 |
| REQ_IO_A13.17.2 | Employee Filter (Input) | Employee, unit and leave type. | Narrow the report. | Text / enum | Current company and authorized scope | — | Developer | REQ_F41113.5.2 |
| REQ_IO_A13.17.3 | Balance Table (Table) | Granted, used, reversed, pending and available days by employee and type at the as-of date. Self-service users see only their own balance. | Review balances. | Paged table | HR.LEAVE.VIEW; current company | REQ_IO_A13.17.1, REQ_IO_A13.17.2 | Developer | REQ_F41113.5.2 |
| REQ_IO_A13.17.4 | Report State (Alert) | Distinct messages for no balances, missing permission and load failure with trace ID. | Explain an empty or failed report. | Alert | — | REQ_IO_A13.17.3 | Developer | REQ_F41113.5.2 |

## 13.18 Vacancy View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.18.1 | Vacancy Filters (Input) | Position title, unit and status (Draft, Pending Approval, Open, Filled, Closed). | Find vacancies. | Text / enum | Current company | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.18.2 | Vacancy List (Table) | Title, unit, headcount, filled count, target start date and status tag. | Open a vacancy. | Paged table | HR.RECRUITMENT.VIEW | REQ_IO_A13.18.1 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.18.3 | Submit for Approval (Button) | Draft only. Disabled with a reason for other statuses or missing HR.RECRUITMENT.EDIT. | Request approval. | Button + confirm | HR.RECRUITMENT.EDIT; Draft | REQ_IO_A13.18.2 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.18.4 | List State (Alert) | Distinct messages for no vacancies, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.18.2 | Developer | REQ_F41113.6.1 |

## 13.19 Vacancy Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.19.1 | Position Title (Input) | Required, 1 to 200 characters. | Name the position. | Text | 1 to 200 characters | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.19.2 | Workforce Unit (Dropdown) | Active unit of the current company. | Place the position. | Tree picker | Active units | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.19.3 | Headcount (Input) | Positive whole number. | Set how many to hire. | Integer | 1 or more | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.19.4 | Target Start Date (Date Picker) | Planned start date for hires. | Plan hiring. | Date | Valid calendar date | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.19.5 | Save (Button) | Saves a Draft vacancy. Success names the vacancy; server errors show a trace ID. | Save the vacancy. | Button | HR.RECRUITMENT.CREATE | REQ_IO_A13.19.1, REQ_IO_A13.19.3 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.19.6 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.19.5 | Developer | REQ_F41113.6.1 |

## 13.20 Candidate Application View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.20.1 | Application Filters (Input) | Vacancy, candidate name keyword and stage. | Find applications. | Text / enum | Current company | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.20.2 | Application List (Table) | Candidate name, vacancy, stage, consent status and retention end date. Contact details are masked and shown only to users with HR.RECRUITMENT.VIEW for the vacancy's company and scope. | Open an application. | Paged table | HR.RECRUITMENT.VIEW; current company | REQ_IO_A13.20.1 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.20.3 | Duplicate Review (Tag) | Marks applications that may belong to the same candidate; they are reviewed, never merged automatically. | Flag possible duplicates. | Tag | — | REQ_IO_A13.20.2 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.20.4 | Conversion Status (Tag) | Not Converted, Converted (with employee code) or Conversion Failed. | Show conversion outcome. | Tag | — | REQ_IO_A13.20.2 | Developer | REQ_F41113.6.2 |
| REQ_IO_A13.20.5 | List State (Alert) | Distinct messages for no applications, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.20.2 | Developer | REQ_F41113.6.1 |

## 13.21 Candidate Application Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.21.1 | Candidate Details (Form) | Name and contact details, editable only with HR.RECRUITMENT.EDIT in the current company. The candidate stays separate from employees and user accounts. | Revise candidate data. | Field group | HR.RECRUITMENT.EDIT; current company | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.21.2 | Consent Record (Checkbox) | Candidate consent with date and retention end date; without consent the application cannot advance. | Record consent and retention. | Checkbox + date | Consent required to advance | — | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.21.3 | Stage (Dropdown) | Permitted next stages such as Screening, Interview, Offer, Accepted or Rejected. | Progress the application. | Enum | Permitted transitions | REQ_IO_A13.21.2 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.21.4 | Stage History (Table) | Stage changes with actor, time and reason. | Audit the process. | Table | — | REQ_IO_A13.21.3 | Developer | REQ_F41113.6.1 |
| REQ_IO_A13.21.5 | Convert to Employee (Button) | Accepted only. A repeated request returns the same employee instead of creating a duplicate; a failure keeps the candidate unchanged and shows the reason. | Create the employee record. | Button + confirm | HR.EMPLOYEE.CREATE; Accepted | REQ_IO_A13.21.3 | Developer | REQ_F41113.6.2 |
| REQ_IO_A13.21.6 | Save (Button) | Sends the loaded version; a stale version offers a confirmed reload. Field errors are listed and focused without sending. | Save the application. | Button | HR.RECRUITMENT.EDIT; matching version | REQ_IO_A13.21.1 | Developer | REQ_F41113.6.1 |

## 13.22 Performance Review View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.22.1 | Review Filters (Input) | Employee, reviewer, period and status. | Find reviews. | Text / enum / date | Current company and authorized scope | — | Developer | REQ_F41113.7.2 |
| REQ_IO_A13.22.2 | Review History (Table) | Period, employee, reviewer at the time, template version, status and calibrated result. Restricted feedback is excluded; employees see only their own reviews. | Review performance history. | Paged table | HR.REVIEW.VIEW; current company | REQ_IO_A13.22.1 | Developer | REQ_F41113.7.2 |
| REQ_IO_A13.22.3 | Approve Review (Button) | Submitted only, with HR.REVIEW.APPROVE; disabled with a reason otherwise. | Approve the calibrated result. | Button + confirm | HR.REVIEW.APPROVE; Submitted | REQ_IO_A13.22.2 | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.22.4 | List State (Alert) | Distinct messages for no reviews, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.22.2 | Developer | REQ_F41113.7.2 |

## 13.23 Performance Review Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.23.1 | Employee (Selection Dialog) | Active employee chosen in 13.4. | Choose who is reviewed. | Select dialog | Current company and scope | REQ_IO_A13.4.2 | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.23.2 | Review Period (Date Picker) | Start and end of the review period; overlap with another review of the same template is refused. | Set the period. | Date range | End on or after start | — | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.23.3 | Template (Dropdown) | Active review templates; the version is frozen on save. | Choose the criteria. | Enum | Active templates | — | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.23.4 | Reviewer (Selection Dialog) | Active employee other than the reviewee. | Assign the reviewer. | Select dialog | Current company | REQ_IO_A13.4.2 | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.23.5 | Save (Button) | Saves a Draft review. Success names the employee and period; server errors show a trace ID. | Save the review. | Button | HR.REVIEW.CREATE | REQ_IO_A13.23.1, REQ_IO_A13.23.3 | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.23.6 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.23.5 | Developer | REQ_F41113.7.1 |

## 13.24 Performance Review Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.24.1 | Not Editable (Alert) | Approved reviews open read-only; employees can only acknowledge. | Prevent edits the server would refuse. | Alert | Draft or Submitted editable | — | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.24.2 | Review Ratings (Form) | Ratings and comments per template criterion. | Record the assessment. | Field group | HR.REVIEW.EDIT; current company | — | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.24.3 | Restricted Feedback (Textarea) | Visible only to the reviewer and users with HR.REVIEW.APPROVE in the employee's company and scope; never shown to the employee. | Keep confidential feedback. | Text | 0 to 4000 characters | REQ_IO_A13.24.2 | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.24.4 | Employee Acknowledgement (Checkbox) | The employee confirms having seen the result; acknowledgement does not mean agreement. | Record acknowledgement. | Checkbox | Reviewed employee only | — | Developer | REQ_F41113.7.1 |
| REQ_IO_A13.24.5 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Field errors are listed and focused without sending. | Save the review. | Button | HR.REVIEW.EDIT; matching version | REQ_IO_A13.24.2 | Developer | REQ_F41113.7.1 |

## 13.25 Training Session View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.25.1 | Session Filters (Input) | Course, session date range and status (Planned, Open, Full, Completed, Canceled). | Find sessions. | Text / enum / date | Current company | — | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.25.2 | Session List (Table) | Course and version, date, capacity, enrolled, waitlisted and status tag. | Open a session. | Paged table | HR.TRAINING.VIEW | REQ_IO_A13.25.1 | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.25.3 | Enroll Employees (Button) | With HR.TRAINING.EDIT. Result shows enrolled, waitlisted and skipped counts with reasons such as missing prerequisite or full session; zero enrolled is a warning. | Enroll employees. | Button + dialog | HR.TRAINING.EDIT | REQ_IO_A13.25.2 | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.25.4 | Record Completion (Button) | Records completion with evidence for enrolled employees; result shows changed, skipped and failed counts. | Record completion. | Button + dialog | HR.TRAINING.EDIT | REQ_IO_A13.25.2 | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.25.5 | List State (Alert) | Distinct messages for no sessions, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A13.25.2 | Developer | REQ_F41113.8.1 |

## 13.26 Training Session Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.26.1 | Course (Dropdown) | Active courses; the course version is frozen on save. | Choose the course. | Enum | Active courses | — | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.2 | Session Date (Date Picker) | Start and end date and time in the declared timezone. | Schedule the session. | Date and time range | End after start | — | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.3 | Capacity (Input) | Positive whole number of seats. | Limit enrollment. | Integer | 1 or more | — | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.4 | Prerequisites (Tag) | Courses that must be completed before enrollment, taken from the course version. | Show entry requirements. | Tags | — | REQ_IO_A13.26.1 | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.5 | Cost (Input) | Non-negative decimal with an ISO currency. | Record the cost. | Decimal + currency | Zero or greater | — | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.6 | Save (Button) | Saves a Planned session. Success names the course and date; server errors show a trace ID. | Save the session. | Button | HR.TRAINING.CREATE | REQ_IO_A13.26.1, REQ_IO_A13.26.3 | Developer | REQ_F41113.8.1 |
| REQ_IO_A13.26.7 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A13.26.6 | Developer | REQ_F41113.8.1 |

## 13.27 Training Compliance Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A13.27.1 | As-of Date (Date Picker) | Date used to decide due and expired status; the rule version is shown beside it. | Choose the point in time. | Date | Valid calendar date | — | Developer | REQ_F41113.8.2 |
| REQ_IO_A13.27.2 | Compliance Filter (Dropdown) | Unit, course and status (Compliant, Due Soon, Expired, Never Completed). | Narrow the report. | Enum | Current company and authorized scope | — | Developer | REQ_F41113.8.2 |
| REQ_IO_A13.27.3 | Compliance Summary (Chart) | Employee counts per status that reconcile with the list below. | Summarize compliance. | Bar chart | HR.TRAINING.VIEW | REQ_IO_A13.27.1, REQ_IO_A13.27.2 | Developer | REQ_F41113.8.2 |
| REQ_IO_A13.27.4 | Compliance List (Table) | Employee, course, last completion, expiry date and status, only for employees within the user's company and data scope. | Find who needs training. | Paged table | HR.TRAINING.VIEW; current company | REQ_IO_A13.27.3 | Developer | REQ_F41113.8.2 |
| REQ_IO_A13.27.5 | Report State (Alert) | Distinct messages for no matching employees, missing permission and load failure with trace ID. | Explain an empty or failed report. | Alert | — | REQ_IO_A13.27.4 | Developer | REQ_F41113.8.2 |
