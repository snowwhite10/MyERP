# PS — Planned interfaces

以下介面為第二期規劃，尚未實作；SDS 4.2 對這些介面顯示「規劃中介面」線框圖。正式畫面實作時如有調整，同步修訂本檔的介面與欄位表。

設計要點：畫面支援三語及亮／暗模式。預算比較顯示 FI 已過帳截止點、幣別及缺少的來源；工時顯示當地時區與審批狀態；資源預留顯示產能日曆與衝突；里程碑顯示驗收證據；開票分開顯示提案、SD 發票及 FI 應收狀態。批次操作顯示變更／略過／失敗／待確認筆數及逐行原因，零變更以警告呈現。停用的操作須說明狀態、權限或來源模組不可用的原因。正常、空、無權、驗證、伺服器錯誤、部分成功與成功狀態須與保存結果一致。匯出凍結來源範圍並重新檢查下載權限。

## 14.1 Projects

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.1 | Project View Interface | `/ps/projects` | REQ_F41114.1.1, REQ_F41114.1.2 | `PS.PROJECT.VIEW` |
| 14.2 | Project Create Interface | `/ps/projects/new` | REQ_F41114.1.1 | `PS.PROJECT.CREATE` |
| 14.3 | Project Edit Interface | `/ps/projects/:id/edit` | REQ_F41114.1.1 | `PS.PROJECT.EDIT` |
| 14.4 | Select Project Interface | Shared select dialog on PS forms | REQ_F41114.1.2, REQ_F41114.2.1, REQ_F41114.3.1, REQ_F41114.4.1, REQ_F41114.5.1 | Calling form CREATE or EDIT; options use the caller's scope |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.1.1 | Project Filters (Input) | Project code or name keyword, status, customer and owner. Invalid values are explained beside the field and not sent. | Find projects. | Text / enum | Current company and data scope | — | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.1.2 | As-of Date (Date Picker) | Shows the project state and totals as of the chosen date; the committed cutoff is displayed above the table and kept for paging and export. | Review historical project state. | Date | Not later than today | REQ_IO_A14.1.1 | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.1.3 | Project List (Table) | Code, name, customer, currency, start and end dates, owner, status tag and version, with server sort and paging. Empty, no-result and load-failed states have distinct messages. | Open a project. | Paged table | Current company and data scope | REQ_IO_A14.1.2 | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.1.4 | Close Project (Button) | Available to users with edit rights on open projects. Confirmation explains that new time, reservations and billing are blocked while history is kept. A stale version shows a reload prompt. | Close a finished project. | Button + confirm | Open projects only | REQ_IO_A14.1.3 | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.1.5 | Export (Button) | Downloads the filtered list at the displayed cutoff. Disabled with a reason while loading, after a failed load or when no rows match; zero rows warns that no file was produced. | Take the portfolio to a spreadsheet. | Button | Requires export right | REQ_IO_A14.1.1 | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.1.6 | Load Error (Alert) | Shows the failure reason and a trace ID for server errors; the previous list is cleared when the company changes or a request fails. | Explain why no data is shown. | Alert | Any failed request | REQ_IO_A14.1.3 | Developer | REQ_F41114.1.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.2.1 | Project Code (Input) | Required code, unique in the company including deleted history. A duplicate is reported beside the field after saving. | Identify the project. | Text | 1 to 30 characters | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.2 | Project Name (Input) | Required display name. | Describe the project. | Text | 1 to 200 characters | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.3 | Customer (Selection Dialog) | Picks an active customer of the current company; an inactive or unavailable customer is explained in the dialog. | Link the project to its customer. | Select dialog | Active customers of the current company | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.4 | Currency and Owner (Dropdown) | Project currency and responsible owner; both are required. | Set money and responsibility. | Dropdown | Active currencies and authorized users | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.5 | Project Dates (Date Picker) | Start and planned end dates; an end date before the start date is explained and not sent. | Define the project period. | Date range | End date on or after start date | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.6 | Save (Button) | Validates locally, lists errors and focuses the first one. Success names the saved code; a timeout says the result is unknown and offers a status check. | Save the project. | Button | Requires create right | REQ_IO_A14.2.1, REQ_IO_A14.2.5 | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.2.7 | Validation (Alert) | Lists field and business-rule errors returned by the server with the field each one belongs to. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A14.2.6 | Developer | REQ_F41114.1.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.3.1 | Saved Project (Panel) | Shows code, status, version and last change. A closed project shows that it cannot be edited and no form is displayed. | Show what is being revised. | Panel | Open projects | — | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.3.2 | Project Fields (Form) | Name, customer, owner and dates can be revised; the code and currency are read-only once commitments exist. | Correct project details. | Form | Same rules as the create form | REQ_IO_A14.3.1 | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.3.3 | Save Revision (Button) | Sends the loaded version. A stale version offers a confirmed reload; local errors are focused without a request. | Save the revised project. | Button | Requires edit right and matching version | REQ_IO_A14.3.2 | Developer | REQ_F41114.1.1 |
| REQ_IO_A14.3.4 | Conflict (Alert) | Explains a version conflict or a refused state change and keeps the typed values. | Prevent silent overwrites. | Alert | Any refused save | REQ_IO_A14.3.3 | Developer | REQ_F41114.1.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.4.1 | Keyword (Input) | Searches project code or name. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.4.2 | Project Options (Table) | Code, name, customer, status and dates of open projects the user may use; closed projects are not offered. Empty and failed states have distinct messages. | Pick a project. | Paged table | Open projects in the caller's scope | REQ_IO_A14.4.1 | Developer | REQ_F41114.1.2, REQ_F41114.2.1, REQ_F41114.3.1, REQ_F41114.4.1, REQ_F41114.5.1 |
| REQ_IO_A14.4.3 | Select (Button) | Returns the chosen project to the calling form; disabled until a row is selected. | Confirm the choice. | Button | One selected row | REQ_IO_A14.4.2 | Developer | REQ_F41114.1.2 |
| REQ_IO_A14.4.4 | Cancel (Button) | Closes the dialog without changing the calling form. | Leave without choosing. | Button | Always available | — | Developer | REQ_F41114.1.2 |

## 14.2 Project Budgets

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.5 | Project Budget View Interface | `/ps/budget-versions` | REQ_F41114.2.1, REQ_F41114.2.2 | `PS.BUDGET.VIEW` |
| 14.6 | Project Budget Create Interface | `/ps/budget-versions/new` | REQ_F41114.2.1 | `PS.BUDGET.CREATE` |
| 14.7 | Project Budget Edit Interface | `/ps/budget-versions/:id/edit` | REQ_F41114.2.1 | `PS.BUDGET.EDIT` |
| 14.8 | Budget Actual Comparison Report Interface | `/ps/budget-versions/:id/comparison` | REQ_F41114.2.2 | `PS.BUDGET.VIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.5.1 | Budget Filters (Input) | Project, status and effective period. | Find budget versions. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.5.2 | Budget Versions (Table) | Project, version number, status tag, currency, cost and revenue totals, author and effective period. The effective approved version is marked. | Open a budget version. | Paged table | Current company and data scope | REQ_IO_A14.5.1 | Developer | REQ_F41114.2.1, REQ_F41114.2.2 |
| REQ_IO_A14.5.3 | Submit (Button) | Draft only. Confirmation explains that the version is frozen for approval. Disabled with a reason when totals do not reconcile. | Send a draft for approval. | Button + confirm | Draft versions; requires edit right | REQ_IO_A14.5.2 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.5.4 | Approve or Reject (Button) | Submitted only, for an approver who is not the author. Reject requires a reason; success is shown only after the approval result is confirmed. | Decide a submitted version. | Button + confirm | Requires approve right | REQ_IO_A14.5.2 | Developer | REQ_F41114.2.2 |
| REQ_IO_A14.5.5 | Status (Alert) | Shows empty, no-result, load-failed and pending-confirmation messages; an unknown approval outcome is labeled as pending. | Explain the list state. | Alert | Any list state | REQ_IO_A14.5.2 | Developer | REQ_F41114.2.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.6.1 | Project (Selection Dialog) | Picks an open project; the project currency is shown read-only. | Choose the budgeted project. | Select dialog | Open projects | REQ_IO_A14.4.3 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.6.2 | Budget Lines (Form) | Cost or revenue category, currency, amount and effective period per line, with live cost, revenue and margin totals. | Enter the planned amounts. | Row form | 1 to 1000 lines; non-negative amounts with up to 4 decimals | REQ_IO_A14.6.1 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.6.3 | Notes (Textarea) | Optional explanation of the version. | Record assumptions. | Text | At most 500 characters | — | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.6.4 | Save Draft (Button) | Disabled with a reason until a project is chosen. Local errors are focused without a request; success names the version number. | Save a draft budget. | Button | Requires create right | REQ_IO_A14.6.2 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.6.5 | Validation (Alert) | Lists line errors such as a missing category, a period outside the project dates or totals that do not reconcile. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A14.6.4 | Developer | REQ_F41114.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.7.1 | Not Editable (Alert) | A submitted or approved version shows its state and that only a draft can be edited; no form is shown. | Prevent edits that would be refused. | Alert | Non-draft versions | — | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.7.2 | Budget Lines (Form) | Saved lines can be revised, added or removed with live totals; the project is read-only. | Correct the draft budget. | Row form | Draft only; 1 to 1000 lines | REQ_IO_A14.7.1 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.7.3 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload and keeps the typed values. | Save the revised draft. | Button | Requires edit right and matching version | REQ_IO_A14.7.2 | Developer | REQ_F41114.2.1 |
| REQ_IO_A14.7.4 | Validation (Alert) | Lists field, line and conflict errors returned by the server. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A14.7.3 | Developer | REQ_F41114.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.8.1 | Cutoff and Period (Date Picker) | Comparison period and posted-actual cutoff; the cutoff used is displayed with the result. | Fix what the comparison covers. | Date range | Within the budget effective period | — | Developer | REQ_F41114.2.2 |
| REQ_IO_A14.8.2 | Comparison (Table) | Budget, posted actual and variance per category in the project currency, with the exchange-rate policy named. | Compare plan with actuals. | Table | Approved budget versions | REQ_IO_A14.8.1 | Developer | REQ_F41114.2.2 |
| REQ_IO_A14.8.3 | Variance Chart (Chart) | Budget versus actual bars per category; unavailable categories are shown as gaps, never as zero. | See variances at a glance. | Bar chart | Same data as the table | REQ_IO_A14.8.2 | Developer | REQ_F41114.2.2 |
| REQ_IO_A14.8.4 | Source Unavailable (Alert) | Names the categories or periods whose posted actuals could not be read and explains that they are not counted as zero. | Prevent misleading totals. | Alert | Any unavailable source | REQ_IO_A14.8.2 | Developer | REQ_F41114.2.2 |
| REQ_IO_A14.8.5 | Export (Button) | Downloads the comparison at the displayed cutoff; disabled with a reason while loading or when nothing was returned. | Share the comparison. | Button | Requires export right | REQ_IO_A14.8.2 | Developer | REQ_F41114.2.2 |

## 14.3 Project Time

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.9 | Project Time View Interface | `/ps/work-logs` | REQ_F41114.3.1, REQ_F41114.3.2 | `PS.WORKLOG.VIEW` |
| 14.10 | Project Time Create Interface | `/ps/work-logs/new` | REQ_F41114.3.1 | `PS.WORKLOG.CREATE` |
| 14.11 | Project Time Edit Interface | `/ps/work-logs/:id/edit` | REQ_F41114.3.1 | `PS.WORKLOG.EDIT` |
| 14.12 | Select Employee Interface | Shared select dialog on time and reservation forms | REQ_F41114.3.1, REQ_F41114.4.1 | Calling form CREATE or EDIT; options use the caller's scope |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.9.1 | Time Filters (Input) | Project, employee, status and work date range; a reversed range is explained and not sent. | Find work time entries. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.9.2 | Time Entries (Table) | Employee, project and task, local work date with timezone, duration, status tag, approver and billing cutoff. Corrections appear as linked reversal or adjustment rows. | Review recorded time. | Paged table | Current company and data scope | REQ_IO_A14.9.1 | Developer | REQ_F41114.3.1, REQ_F41114.3.2 |
| REQ_IO_A14.9.3 | Approve (Button) | Approves selected submitted entries; entries authored by the approver are skipped with a reason. The result shows approved, skipped and failed counts. | Approve work time. | Button + confirm | Requires approve right | REQ_IO_A14.9.2 | Developer | REQ_F41114.3.2 |
| REQ_IO_A14.9.4 | Freeze Cutoff (Button) | Freezes approved entries up to the chosen date as the billing-eligible set. Confirmation states the entry count; zero eligible entries gives a warning, not success. | Fix the billable set. | Button + confirm | Requires approve right | REQ_IO_A14.9.2 | Developer | REQ_F41114.3.2 |
| REQ_IO_A14.9.5 | Status (Alert) | Empty, no-result, load-failed and partial-result messages with row reasons. | Explain the list and batch outcome. | Alert | Any list or batch state | REQ_IO_A14.9.3 | Developer | REQ_F41114.3.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.10.1 | Employee (Selection Dialog) | Picks an active employee; an inactive employee or an unavailable HR source is explained. | Identify who worked. | Select dialog | Active employees | REQ_IO_A14.12.4 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.2 | Project and Task (Selection Dialog) | Picks an open project and one of its tasks. | Assign the time. | Select dialog | Open projects | REQ_IO_A14.4.3 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.3 | Work Date and Timezone (Date Picker) | Local work date with the timezone of the work location. | Record when the work happened. | Date + timezone | Not later than today | — | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.4 | Start, End or Duration (Input) | Either start and end times or a duration; negative or zero duration is refused. | Record how long the work took. | Time / decimal hours | Up to 24 hours per entry | REQ_IO_A14.10.3 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.5 | Evidence (Textarea) | Short description of the work performed. | Support approval and billing. | Text | 1 to 500 characters | — | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.6 | Save (Button) | Local errors are focused without a request. Success names the date and duration. | Save the time entry. | Button | Requires create right | REQ_IO_A14.10.4 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.10.7 | Overlap (Alert) | Explains that the entry overlaps another entry of the same employee and names that entry. | Prevent double-counted time. | Alert | Any refused save | REQ_IO_A14.10.6 | Developer | REQ_F41114.3.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.11.1 | Saved Entry (Panel) | Shows the saved entry, status and version. An approved or billed entry explains that a correction creates a reversal and adjustment instead of changing the original. | Show what is being corrected. | Panel | Existing entries | — | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.11.2 | Time Fields (Form) | Work date, times or duration, task and evidence can be revised. | Correct the entry. | Form | Same rules as the create form | REQ_IO_A14.11.1 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.11.3 | Correction Reason (Textarea) | Required when correcting an approved or billed entry. | Explain the correction. | Text | 1 to 500 characters | REQ_IO_A14.11.1 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.11.4 | Save Correction (Button) | Sends the loaded version; a stale version offers a confirmed reload. | Save the correction. | Button | Requires edit right and matching version | REQ_IO_A14.11.2 | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.11.5 | Validation (Alert) | Lists overlap, negative duration and conflict errors and keeps the typed values. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A14.11.4 | Developer | REQ_F41114.3.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.12.1 | Keyword (Input) | Searches employee number or name. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F41114.3.1 |
| REQ_IO_A14.12.2 | Employee Options (Table) | Employee number, name, department and employment status as confirmed by HR; inactive employees are not offered. | Pick an employee. | Paged table | Active employees in the caller's scope | REQ_IO_A14.12.1 | Developer | REQ_F41114.3.1, REQ_F41114.4.1 |
| REQ_IO_A14.12.3 | Source Unavailable (Alert) | Explains that employee data cannot be read now; no options are shown and nothing is guessed. | Explain an empty dialog. | Alert | HR source unavailable | REQ_IO_A14.12.2 | Developer | REQ_F41114.3.1, REQ_F41114.4.1 |
| REQ_IO_A14.12.4 | Select (Button) | Returns the chosen employee to the calling form; disabled until a row is selected. | Confirm the choice. | Button | One selected row | REQ_IO_A14.12.2 | Developer | REQ_F41114.3.1, REQ_F41114.4.1 |

## 14.4 Resource Reservations

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.13 | Resource Reservation View Interface | `/ps/resource-reservations` | REQ_F41114.4.1, REQ_F41114.4.2 | `PS.RESERVATION.VIEW` |
| 14.14 | Resource Reservation Create Interface | `/ps/resource-reservations/new` | REQ_F41114.4.1 | `PS.RESERVATION.CREATE` |
| 14.15 | Resource Allocation Report Interface | `/ps/resource-reservations/allocation` | REQ_F41114.4.2 | `PS.RESERVATION.VIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.13.1 | Reservation Filters (Input) | Project, employee, status and effective date range. | Find reservations. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41114.4.2 |
| REQ_IO_A14.13.2 | Reservations (Table) | Employee, project, effective dates, reserved hours, capacity calendar and status tag; released reservations remain listed with release time and reason. | Review allocations. | Paged table | Current company and data scope | REQ_IO_A14.13.1 | Developer | REQ_F41114.4.1, REQ_F41114.4.2 |
| REQ_IO_A14.13.3 | Release (Button) | Releases selected active reservations with a required reason. The result shows released, skipped and failed counts with row reasons. | Free unused capacity. | Button + confirm | Active reservations; requires edit right | REQ_IO_A14.13.2 | Developer | REQ_F41114.4.2 |
| REQ_IO_A14.13.4 | Status (Alert) | Empty, no-result, load-failed and partial-release messages; zero released is a warning. | Explain the list and batch outcome. | Alert | Any list or batch state | REQ_IO_A14.13.3 | Developer | REQ_F41114.4.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.14.1 | Project (Selection Dialog) | Picks an open project. | Choose the demand. | Select dialog | Open projects | REQ_IO_A14.4.3 | Developer | REQ_F41114.4.1 |
| REQ_IO_A14.14.2 | Employees (Selection Dialog) | Picks one or more active employees; status is confirmed by HR. | Choose the resources. | Select dialog | Active employees | REQ_IO_A14.12.4 | Developer | REQ_F41114.4.1 |
| REQ_IO_A14.14.3 | Effective Dates (Date Picker) | Reservation start and end; must fall within the project dates. | Set the reservation period. | Date range | End date on or after start date | — | Developer | REQ_F41114.4.1 |
| REQ_IO_A14.14.4 | Hours per Day (Input) | Requested hours, checked against the named capacity calendar and competing reservations. | Set the reserved load. | Decimal | Greater than 0, up to 24 | REQ_IO_A14.14.3 | Developer | REQ_F41114.4.1 |
| REQ_IO_A14.14.5 | Reserve (Button) | Reserves all chosen employees in one request. The result shows reserved, skipped and failed counts. | Save the reservations. | Button | Requires create right | REQ_IO_A14.14.4 | Developer | REQ_F41114.4.1 |
| REQ_IO_A14.14.6 | Capacity Conflict (Alert) | Lists each employee that could not be reserved with the reason, such as no remaining capacity or inactive status. | Explain refused rows. | Alert | Any skipped or failed row | REQ_IO_A14.14.5 | Developer | REQ_F41114.4.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.15.1 | Period and Calendar (Date Picker) | Reporting period and capacity calendar; the committed cutoff is displayed with the result. | Fix what the report covers. | Date range / enum | At most 12 months | — | Developer | REQ_F41114.4.2 |
| REQ_IO_A14.15.2 | Allocation (Table) | Capacity, reserved hours and utilization per employee and period. | Compare load with capacity. | Table | Current company and data scope | REQ_IO_A14.15.1 | Developer | REQ_F41114.4.2 |
| REQ_IO_A14.15.3 | Utilization Chart (Chart) | Utilization per period; periods without capacity data are shown as gaps. | See overloads at a glance. | Bar chart | Same data as the table | REQ_IO_A14.15.2 | Developer | REQ_F41114.4.2 |
| REQ_IO_A14.15.4 | Empty or Error (Alert) | Distinguishes no reservations, unavailable capacity calendar and load failure. | Explain missing figures. | Alert | Any empty or failed result | REQ_IO_A14.15.2 | Developer | REQ_F41114.4.2 |

## 14.5 Milestones

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.16 | Milestone View Interface | `/ps/milestones` | REQ_F41114.5.1, REQ_F41114.5.2 | `PS.MILESTONE.VIEW` |
| 14.17 | Milestone Create Interface | `/ps/milestones/new` | REQ_F41114.5.1 | `PS.MILESTONE.CREATE` |
| 14.18 | Milestone Edit Interface | `/ps/milestones/:id/edit` | REQ_F41114.5.1 | `PS.MILESTONE.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.16.1 | Milestone Filters (Input) | Project, status and due date range. | Find milestones. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41114.5.2 |
| REQ_IO_A14.16.2 | Milestones (Table) | Project, sequence, name, due date, status tag, acceptance evidence and billing state. Overdue milestones are marked. | Track progress. | Paged table | Current company and data scope | REQ_IO_A14.16.1 | Developer | REQ_F41114.5.2 |
| REQ_IO_A14.16.3 | Accept (Button) | Confirms completion of a milestone with evidence; disabled with a reason for the author or when evidence is missing. | Independently confirm completion. | Button + confirm | Requires accept right | REQ_IO_A14.16.2 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.16.4 | Reopen (Button) | Reopens an accepted milestone with a required reason. A billed milestone warns that a billing adjustment is required. | Reopen with an audit trail. | Button + confirm | Accepted milestones; requires accept right | REQ_IO_A14.16.2 | Developer | REQ_F41114.5.2 |
| REQ_IO_A14.16.5 | State History (Panel) | Every state event of the selected milestone with actor, time and reason; accepted and billed evidence is read-only. | Audit milestone changes. | Panel | Selected milestone | REQ_IO_A14.16.2 | Developer | REQ_F41114.5.2 |
| REQ_IO_A14.16.6 | Status (Alert) | Empty, no-result and load-failed messages, and refused actions with their reason. | Explain the page state. | Alert | Any list or action state | REQ_IO_A14.16.2 | Developer | REQ_F41114.5.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.17.1 | Project (Selection Dialog) | Picks an open project. | Choose the project. | Select dialog | Open projects | REQ_IO_A14.4.3 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.17.2 | Milestone Name and Sequence (Input) | Required name and a sequence unique within the project. | Identify the milestone. | Text / integer | Name 1 to 200 characters; sequence 1 to 999 | REQ_IO_A14.17.1 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.17.3 | Due Date (Date Picker) | Planned completion date within the project period. | Schedule the milestone. | Date | Within the project dates | REQ_IO_A14.17.1 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.17.4 | Acceptance Criteria (Textarea) | Required criteria the reviewer checks before accepting. | Define what completion means. | Text | 1 to 1000 characters | — | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.17.5 | Save (Button) | Local errors are focused without a request; success names the milestone and project. | Save the milestone. | Button | Requires create right | REQ_IO_A14.17.2 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.17.6 | Validation (Alert) | Lists duplicate sequence, date and field errors returned by the server. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A14.17.5 | Developer | REQ_F41114.5.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.18.1 | Not Editable (Alert) | An accepted or billed milestone shows its state and that it must be reopened from the list first; no form is shown. | Prevent edits that would be refused. | Alert | Accepted or billed milestones | — | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.18.2 | Milestone Fields (Form) | Name, sequence, due date and acceptance criteria can be revised; the project is read-only. | Correct the milestone. | Form | Same rules as the create form | REQ_IO_A14.18.1 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.18.3 | Evidence (Textarea) | Completion evidence submitted for acceptance. | Support independent acceptance. | Text | At most 1000 characters | REQ_IO_A14.18.2 | Developer | REQ_F41114.5.1 |
| REQ_IO_A14.18.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload and keeps the typed values. | Save the revised milestone. | Button | Requires edit right and matching version | REQ_IO_A14.18.2 | Developer | REQ_F41114.5.1 |

## 14.6 Project Billing

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 14.19 | Project Billing View Interface | `/ps/billing-proposals` | REQ_F41114.6.1, REQ_F41114.6.2 | `PS.BILLING.VIEW` |
| 14.20 | Project Billing Create Interface | `/ps/billing-proposals/new` | REQ_F41114.6.1 | `PS.BILLING.CREATE` |
| 14.21 | Project Billing Detail Interface | `/ps/billing-proposals/:id` | REQ_F41114.6.1, REQ_F41114.6.2 | `PS.BILLING.VIEW`; submit needs `PS.BILLING.BILL` |
| 14.22 | Select Billing Source Interface | Select dialog on the billing create form | REQ_F41114.6.1 | `PS.BILLING.CREATE` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.19.1 | Billing Filters (Input) | Project, customer, status and proposal date range. | Find billing proposals. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41114.6.2 |
| REQ_IO_A14.19.2 | Billing Proposals (Table) | Proposal number, project, customer, currency, amount, source count and separate proposal, invoice and receivable status tags. | Open a proposal. | Paged table | Current company and data scope | REQ_IO_A14.19.1 | Developer | REQ_F41114.6.1, REQ_F41114.6.2 |
| REQ_IO_A14.19.3 | New Proposal (Button) | Opens the create form; hidden without create right. | Start a billing proposal. | Button | Requires create right | — | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.19.4 | Status (Alert) | Empty, no-result and load-failed messages; pending and unknown outcomes are labeled distinctly from billed or posted. | Explain the list state. | Alert | Any list state | REQ_IO_A14.19.2 | Developer | REQ_F41114.6.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.20.1 | Project (Selection Dialog) | Picks an open project; customer, currency and contract terms are shown read-only. | Choose what to bill. | Select dialog | Open projects with a billing contract | REQ_IO_A14.4.3 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.20.2 | Billing Cutoff (Date Picker) | Only approved time within a frozen cutoff and accepted milestones up to this date are offered. | Fix the billable period. | Date | Frozen cutoffs of the project | REQ_IO_A14.20.1 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.20.3 | Billing Sources (Table) | Chosen sources with source ID, version, quantity or milestone, rate, amount and tax-policy reference, plus live totals. | Review what will be billed. | Table | 1 to 1000 sources | REQ_IO_A14.22.4 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.20.4 | Add Sources (Button) | Opens the billing source dialog. | Add approved time or milestones. | Button | Project and cutoff chosen | REQ_IO_A14.20.2 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.20.5 | Save Draft (Button) | Disabled with a reason until at least one source is chosen; success names the proposal number. | Save the proposal. | Button | Requires create right | REQ_IO_A14.20.3 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.20.6 | Duplicate Source (Alert) | Lists sources already claimed by another billing version, or changed since they were offered, and keeps the other rows. | Prevent double billing. | Alert | Any refused save | REQ_IO_A14.20.5 | Developer | REQ_F41114.6.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.21.1 | Proposal Header (Panel) | Number, project, customer, currency, total, version and frozen cutoff. | Identify the proposal. | Panel | Proposals in scope | — | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.21.2 | Frozen Sources (Table) | Saved source IDs, versions, amounts and tax-policy references; read-only. | Show exactly what is billed. | Table | Saved proposal | REQ_IO_A14.21.1 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.21.3 | Submit for Invoicing (Button) | Draft only. Confirmation names the total and currency. Success is shown only after the invoice result is confirmed; a timeout shows a pending state with a status check. | Request the customer invoice. | Button + confirm | Requires bill right | REQ_IO_A14.21.1 | Developer | REQ_F41114.6.2 |
| REQ_IO_A14.21.4 | Outcome Status (Tag) | Separate tags for proposal, invoice and receivable: draft, submitted, pending, rejected, unknown, invoiced and posted. | Trace the downstream result. | Tags | Saved proposal | REQ_IO_A14.21.3 | Developer | REQ_F41114.6.2 |
| REQ_IO_A14.21.5 | Invoice and Receivable (Link) | Invoice and receivable numbers link to their pages when the user has view rights; otherwise plain text. | Navigate to the confirmed records. | Link | Confirmed outcomes only | REQ_IO_A14.21.4 | Developer | REQ_F41114.6.2 |
| REQ_IO_A14.21.6 | Outcome (Alert) | Explains a rejection reason, an unknown outcome or a server error with trace ID. | Explain the current status. | Alert | Any non-final or refused outcome | REQ_IO_A14.21.4 | Developer | REQ_F41114.6.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A14.22.1 | Source Type (Dropdown) | Approved time or accepted milestones. | Choose the source kind. | Dropdown | Time or Milestone | — | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.22.2 | Eligible Sources (Table) | Unbilled sources within the cutoff with ID, version, date, quantity or milestone and amount. Already-claimed sources are not offered. | Pick billable sources. | Paged table | Project and cutoff of the form | REQ_IO_A14.22.1 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.22.3 | Select All (Checkbox) | Selects every eligible source on the current page. | Speed up selection. | Checkbox | Current page | REQ_IO_A14.22.2 | Developer | REQ_F41114.6.1 |
| REQ_IO_A14.22.4 | Add Selected (Button) | Adds the selected sources to the form; disabled until at least one is selected. Empty results explain that nothing is eligible. | Confirm the choice. | Button | At least one selected row | REQ_IO_A14.22.2 | Developer | REQ_F41114.6.1 |
