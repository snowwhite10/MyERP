# CRM — Planned interfaces

本檔列出 CRM 第二期規劃介面。這些介面尚未實作，沒有前端畫面；SDS 4.2 以規劃介面線框圖（planned-interface wireframe）呈現。介面編號 12.1～12.20 依子功能順序連續編排，欄位編號 REQ_IO_A12.x.k 在實作畫面時沿用。

設計要點（實作時仍須遵守）：

- 三語與亮暗模式；每頁顯示公司、負責人、資料版本、MD／SD 已確認連結及來源截止時間。
- 商機預估金額、SD 已確認報價／訂單與 FI 實際收入必須使用不同標籤；預估不是收入。
- 活動受眾數、排隊、已送達、略過、失敗、待定數需逐行原因；零變更以警告顯示。同意與收件人明細受資料範圍限制。
- 服務單 SLA 顯示政策版本、時區、暫停原因與來源可用性。
- 停用的動作說明狀態、權限或擁有模組不可用的原因；空白、無權、驗證、伺服器錯誤、部分成功與成功狀態必須與已保存結果一致；逾時顯示結果未知並可按指令鍵查詢。
- 匯出凍結來源成員並在下載時重新檢查權限。
- 聯絡人、收件人與客戶資料只對持有對應 CRM 權限、且在目前公司及授權資料範圍內的使用者顯示；他公司資料一律隱藏為 404。

## 介面總表

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 12.1 | Sales Lead View Interface | `/crm/leads` | REQ_F41112.1.1, REQ_F41112.1.2, REQ_F41112.1.3 | `CRM.LEAD.VIEW` |
| 12.2 | Sales Lead Create Interface | `/crm/leads/new` | REQ_F41112.1.1 | `CRM.LEAD.CREATE` |
| 12.3 | Sales Lead Edit Interface | `/crm/leads/:id/edit` | REQ_F41112.1.1, REQ_F41112.1.2 | `CRM.LEAD.EDIT` |
| 12.4 | Sales Opportunity View Interface | `/crm/opportunities` | REQ_F41112.2.2, REQ_F41112.2.3 | `CRM.OPPORTUNITY.VIEW` |
| 12.5 | Sales Opportunity Create Interface | `/crm/opportunities/new` | REQ_F41112.2.1 | `CRM.OPPORTUNITY.CREATE` |
| 12.6 | Sales Opportunity Edit Interface | `/crm/opportunities/:id/edit` | REQ_F41112.2.1, REQ_F41112.2.2 | `CRM.OPPORTUNITY.EDIT` |
| 12.7 | Select Qualified Lead Interface | Dialog in 12.5 / 12.6 | REQ_F41112.2.1 | `CRM.LEAD.VIEW` |
| 12.8 | Customer Interaction View Interface | `/crm/interactions` | REQ_F41112.3.2 | `CRM.INTERACTION.VIEW` |
| 12.9 | Customer Interaction Create Interface | `/crm/interactions/new` | REQ_F41112.3.1 | `CRM.INTERACTION.CREATE` |
| 12.10 | Customer Interaction Edit Interface | `/crm/interactions/:id/edit` | REQ_F41112.3.1 | `CRM.INTERACTION.EDIT` |
| 12.11 | Select Interaction Target Interface | Dialog in 12.9 | REQ_F41112.3.1 | `CRM.INTERACTION.CREATE` |
| 12.12 | Marketing Campaign View Interface | `/crm/campaigns` | REQ_F41112.4.1, REQ_F41112.4.2 | `CRM.CAMPAIGN.VIEW` |
| 12.13 | Marketing Campaign Create Interface | `/crm/campaigns/new` | REQ_F41112.4.1 | `CRM.CAMPAIGN.CREATE` |
| 12.14 | Marketing Campaign Edit Interface | `/crm/campaigns/:id/edit` | REQ_F41112.4.1 | `CRM.CAMPAIGN.EDIT` |
| 12.15 | Campaign Recipient Detail Interface | `/crm/campaign-executions/:id` | REQ_F41112.4.2 | `CRM.CAMPAIGN.VIEW` |
| 12.16 | Campaign Response Report Interface | `/crm/campaigns/:id/responses` | REQ_F41112.4.3 | `CRM.CAMPAIGN.VIEW` |
| 12.17 | Service Ticket View Interface | `/crm/service-tickets` | REQ_F41112.5.2, REQ_F41112.5.3 | `CRM.TICKET.VIEW` |
| 12.18 | Service Ticket Create Interface | `/crm/service-tickets/new` | REQ_F41112.5.1 | `CRM.TICKET.CREATE` |
| 12.19 | Service Ticket Edit Interface | `/crm/service-tickets/:id/edit` | REQ_F41112.5.1, REQ_F41112.5.2 | `CRM.TICKET.EDIT` |
| 12.20 | Service Ticket Detail Interface | `/crm/service-tickets/:id` | REQ_F41112.5.3 | `CRM.TICKET.VIEW` |

## 12.1 Sales Lead View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.1.1 | Lead Filters (Input) | Lead code, name keyword, source and status (Draft, Pending Owner, Qualified, Disqualified). Invalid values are explained beside the field and not sent. | Find leads. | Text / enum | Current company and authorized data scope | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.1.2 | Lead List (Table) | Code, name, source, assignee, consent status, status tag and version with server paging and sort. Email and phone are masked in the list; full contact details appear only on the detail panel for users with CRM.LEAD.VIEW in the lead's company and data scope. | Open a lead. | Paged table | CRM.LEAD.VIEW; current company | REQ_IO_A12.1.1 | Developer | REQ_F41112.1.1, REQ_F41112.1.3 |
| REQ_IO_A12.1.3 | Lead History (Panel) | Status changes with actor and time. CRM status is shown separately from the confirmed MD customer identity; a pending or unavailable MD outcome is labeled as such and never shown as Qualified. | Explain lead history and conversion outcome. | Panel | CRM.LEAD.VIEW | REQ_IO_A12.1.2 | Developer | REQ_F41112.1.3 |
| REQ_IO_A12.1.4 | Qualify Lead (Button) | Draft only, with CRM.LEAD.QUALIFY. Shows duplicate customer candidates before the user links an existing MD customer or confirms a new one. A retry replays the saved result instead of creating a second link. Disabled with a reason for wrong status, missing permission or unavailable MD service; a timeout shows an unknown outcome with a status lookup. | Convert a lead to a customer link. | Button + confirm | CRM.LEAD.QUALIFY; Draft only | REQ_IO_A12.1.3 | Developer | REQ_F41112.1.2 |
| REQ_IO_A12.1.5 | Disqualify Lead (Button) | Draft only. Requires a reason of 1 to 500 characters; success names the lead and its new status. Stale version offers a confirmed reload. | Close a lead that will not convert. | Button + confirm | CRM.LEAD.QUALIFY; Draft only | REQ_IO_A12.1.3 | Developer | REQ_F41112.1.2 |
| REQ_IO_A12.1.6 | List State (Alert) | Distinct messages for no leads yet, no results for the filters, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A12.1.2 | Developer | REQ_F41112.1.1 |

## 12.2 Sales Lead Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.2.1 | Lead Code (Input) | Required and unique per company, including deleted history. A duplicate is reported beside the field and the field is focused. | Identify the lead. | Text | Current company | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.2 | Lead Source (Dropdown) | Active lead sources of the current company, such as campaign, referral or website form. | Record where the lead came from. | Enum | Active sources | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.3 | Contact Details (Form) | Name plus minimal contact fields (email, phone). At least one contact method is required and formats are validated. Visible only to users with CRM.LEAD.CREATE in the current company. | Record how to reach the lead. | Field group | CRM.LEAD.CREATE; current company | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.4 | Consent Status (Dropdown) | Granted, Refused or Unknown. Granted requires consent evidence (source and date), which is kept for audit. | Record contact consent. | Enum + evidence | Evidence required for Granted | REQ_IO_A12.2.3 | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.5 | Assignee (Dropdown) | Active users of the current company who hold CRM lead access. | Assign follow-up responsibility. | User picker | Current company | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.6 | Save (Button) | Disabled while saving. Success names the lead code. Duplicate code, invalid consent and server errors show their reason (trace ID for server errors); a timeout reports that the save could not be confirmed. | Save a Draft lead. | Button | CRM.LEAD.CREATE | REQ_IO_A12.2.1, REQ_IO_A12.2.3 | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.2.7 | Validation Summary (Alert) | Lists local field errors and focuses the first one; nothing is sent until they are fixed. | Guide correction. | Alert | — | REQ_IO_A12.2.6 | Developer | REQ_F41112.1.1 |

## 12.3 Sales Lead Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.3.1 | Not Editable (Alert) | A Qualified, Disqualified or pending lead opens read-only with its status and the reason editing is not allowed. | Prevent edits the server would refuse. | Alert | Draft only editable | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.3.2 | Lead Details (Form) | Source, contact details, consent and assignee are editable; the lead code is read-only. Contact details follow the same permission and company scope as on create. | Revise the lead. | Field group | CRM.LEAD.EDIT; Draft | — | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.3.3 | Duplicate Candidates (Table) | Existing leads and customers with similar name or email, with the similarity reason. Candidates are never merged automatically. | Show possible duplicates before qualification. | Table | Current company and scope | REQ_IO_A12.3.2 | Developer | REQ_F41112.1.2 |
| REQ_IO_A12.3.4 | Save Revision (Button) | Sends the loaded version. A stale version offers a confirmed reload without losing typed values; success names the lead and new version. | Save the revised lead. | Button | CRM.LEAD.EDIT; matching version | REQ_IO_A12.3.2 | Developer | REQ_F41112.1.1 |
| REQ_IO_A12.3.5 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.3.4 | Developer | REQ_F41112.1.1 |

## 12.4 Sales Opportunity View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.4.1 | Opportunity Filters (Input) | Customer or lead keyword, stage, owner, currency and expected close date range. A reversed date range is explained and not sent. | Find opportunities. | Text / enum / date | Current company and authorized scope | — | Developer | REQ_F41112.2.3 |
| REQ_IO_A12.4.2 | Pipeline List (Table) | Customer or lead, stage tag, owner, expected close date, estimated value with currency and SD link state. Pages come from one frozen source set whose cutoff time is shown. | Review the pipeline. | Paged table | CRM.OPPORTUNITY.VIEW | REQ_IO_A12.4.1 | Developer | REQ_F41112.2.3 |
| REQ_IO_A12.4.3 | Pipeline Totals (Panel) | Estimated value totals grouped by currency, labeled as estimates and not revenue. No conversion between currencies is shown unless a named exchange-rate snapshot applies. | Summarize the pipeline. | Panel | Same source set as the list | REQ_IO_A12.4.2 | Developer | REQ_F41112.2.3 |
| REQ_IO_A12.4.4 | Advance Stage (Button) | Offers only permitted next stages. Disabled with a reason for Won or Lost opportunities or missing CRM.OPPORTUNITY.ADVANCE. | Move an opportunity forward. | Button | CRM.OPPORTUNITY.ADVANCE | REQ_IO_A12.4.2 | Developer | REQ_F41112.2.2 |
| REQ_IO_A12.4.5 | Mark Won or Lost (Button) | Won requires choosing a confirmed SD quotation or order of the same company and customer; Lost requires a loss reason. The confirmation states that winning does not create a sale or revenue. | Close an opportunity. | Button + confirm | CRM.OPPORTUNITY.ADVANCE | REQ_IO_A12.4.2 | Developer | REQ_F41112.2.2 |
| REQ_IO_A12.4.6 | List State (Alert) | Distinct messages for no opportunities, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A12.4.2 | Developer | REQ_F41112.2.3 |

## 12.5 Sales Opportunity Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.5.1 | Customer or Lead (Selection Dialog) | Exactly one of an active MD customer verified by MD or a qualified lead chosen in 12.7. Inactive customers are refused with a reason. | Identify who the opportunity is for. | Select dialog | Current company | REQ_IO_A12.7.2 | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.2 | Stage (Dropdown) | Initial stage, Open or Qualified. | Set the starting stage. | Enum | Open, Qualified | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.3 | Expected Close Date (Date Picker) | Required business date. | Plan the close. | Date | Valid calendar date | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.4 | Estimated Value (Input) | Non-negative decimal amount with an ISO currency chosen from active currencies. | Record the expected deal size. | Decimal + currency | Zero or greater | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.5 | Owner (Dropdown) | Active users of the current company with CRM opportunity access. | Assign responsibility. | User picker | Current company | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.6 | Save (Button) | Disabled while saving. Success names the opportunity; customer or lead no longer valid, server errors (trace ID) and timeouts each explain the outcome. | Save the opportunity. | Button | CRM.OPPORTUNITY.CREATE | REQ_IO_A12.5.1, REQ_IO_A12.5.4 | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.5.7 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.5.6 | Developer | REQ_F41112.2.1 |

## 12.6 Sales Opportunity Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.6.1 | Not Editable (Alert) | Won or Lost opportunities open read-only with their stage and closing reason. | Prevent edits the server would refuse. | Alert | Open stages only editable | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.6.2 | Opportunity Details (Form) | Expected close date, estimated value, currency and owner are editable; customer or lead is read-only once saved. | Revise the opportunity. | Field group | CRM.OPPORTUNITY.EDIT | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.6.3 | SD Link (Panel) | Linked SD quotation or order with its SD-confirmed status. A link canceled in SD shows as unavailable without changing the CRM stage. | Show the confirmed sales link. | Panel | SD view permission for details | — | Developer | REQ_F41112.2.2 |
| REQ_IO_A12.6.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the opportunity and new version. | Save the revision. | Button | CRM.OPPORTUNITY.EDIT; matching version | REQ_IO_A12.6.2 | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.6.5 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.6.4 | Developer | REQ_F41112.2.1 |

## 12.7 Select Qualified Lead Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.7.1 | Lead Search (Input) | Lead code or name keyword. | Narrow the choices. | Text | — | — | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.7.2 | Qualified Lead List (Table) | Only Qualified leads with a confirmed MD customer, in the current company and the user's scope. Contact details stay masked. | Pick a lead. | Paged table | CRM.LEAD.VIEW; current company | REQ_IO_A12.7.1 | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.7.3 | Select (Button) | Disabled until a row is chosen; returns the lead to the calling form. | Confirm the choice. | Button | — | REQ_IO_A12.7.2 | Developer | REQ_F41112.2.1 |
| REQ_IO_A12.7.4 | Empty Result (Alert) | Explains that no qualified lead matches, or that leads could not be loaded (trace ID). | Explain an empty dialog. | Alert | — | REQ_IO_A12.7.2 | Developer | REQ_F41112.2.1 |

## 12.8 Customer Interaction View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.8.1 | Timeline Filters (Input) | Target, interaction type, owner and occurred date range; a reversed range is explained and not sent. | Find interactions. | Text / enum / date | Current company and authorized scope | — | Developer | REQ_F41112.3.2 |
| REQ_IO_A12.8.2 | Interaction Timeline (Table) | Occurred time with timezone, type, target, owner, summary and follow-up date, in stable page order. Deleted targets are labeled Deleted; restricted notes are replaced by a Restricted marker; other-company records never appear. | Review contact history. | Paged table | CRM.INTERACTION.VIEW | REQ_IO_A12.8.1 | Developer | REQ_F41112.3.2 |
| REQ_IO_A12.8.3 | Follow-up State (Tag) | Due Today or Overdue tag on open follow-ups. | Highlight pending follow-up. | Tag | — | REQ_IO_A12.8.2 | Developer | REQ_F41112.3.2 |
| REQ_IO_A12.8.4 | Timeline State (Alert) | Distinct messages for no interactions, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed timeline. | Alert | — | REQ_IO_A12.8.2 | Developer | REQ_F41112.3.2 |

## 12.9 Customer Interaction Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.9.1 | Target (Selection Dialog) | Exactly one lead, opportunity or MD customer chosen in 12.11; access is verified by the owning module on save. | Identify who the interaction concerns. | Select dialog | Current company and scope | REQ_IO_A12.11.2 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.2 | Interaction Type (Dropdown) | Call, Meeting, Email, Visit or Other. | Classify the interaction. | Enum | Listed values | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.3 | Occurred Time (Date Picker) | Date and time in the declared company timezone; future times are refused. | Record when it happened. | Date and time | Not in the future | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.4 | Summary (Textarea) | Required, 1 to 2000 characters. | Describe the interaction. | Text | 1 to 2000 characters | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.5 | Follow-up Date (Date Picker) | Optional; not earlier than the occurred date. | Plan the next step. | Date | On or after occurred date | REQ_IO_A12.9.3 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.6 | Visibility (Dropdown) | Scope (everyone in the record's data scope), Owner Only or Role Restricted. | Protect private notes. | Enum | Listed values | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.7 | Save (Button) | Disabled while saving. Success names the target; hidden or inactive target, server errors (trace ID) and timeouts each explain the outcome. | Save the interaction. | Button | CRM.INTERACTION.CREATE | REQ_IO_A12.9.1 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.9.8 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.9.7 | Developer | REQ_F41112.3.1 |

## 12.10 Customer Interaction Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.10.1 | Interaction Details (Form) | Type, occurred time, summary, follow-up date and visibility are editable; the target is read-only and keeps its label if it was deleted. | Revise the interaction. | Field group | CRM.INTERACTION.EDIT; current company | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.10.2 | Edit Restriction (Alert) | Explains when the user is neither the owner nor authorized for the record's scope, and shows the record read-only. | Explain why editing is blocked. | Alert | — | REQ_IO_A12.10.1 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.10.3 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success states the new version. | Save the revision. | Button | CRM.INTERACTION.EDIT; matching version | REQ_IO_A12.10.1 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.10.4 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.10.3 | Developer | REQ_F41112.3.1 |

## 12.11 Select Interaction Target Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.11.1 | Target Type (Dropdown) | Lead, Opportunity or Customer, plus a code or name keyword. | Choose what to search. | Enum + text | Listed values | — | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.11.2 | Target List (Table) | Records the user may access in the current company. Customer identity is verified by MD; inactive customers are shown disabled with a reason. | Pick the target. | Paged table | Current company and scope | REQ_IO_A12.11.1 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.11.3 | Select (Button) | Disabled until an enabled row is chosen; returns the target to the form. | Confirm the choice. | Button | — | REQ_IO_A12.11.2 | Developer | REQ_F41112.3.1 |
| REQ_IO_A12.11.4 | Empty or Unavailable (Alert) | Explains no matches, or that customer data is temporarily unavailable and must not be treated as absent. | Explain an empty dialog. | Alert | — | REQ_IO_A12.11.2 | Developer | REQ_F41112.3.1 |

## 12.12 Marketing Campaign View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.12.1 | Campaign Filters (Input) | Name keyword, status and campaign window range; a reversed range is explained and not sent. | Find campaigns. | Text / enum / date | Current company | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.12.2 | Campaign List (Table) | Code, name, version, window, budget estimate with currency and status tag (Draft, Pending Approval, Approved, Active, Completed). | Open a campaign. | Paged table | CRM.CAMPAIGN.VIEW | REQ_IO_A12.12.1 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.12.3 | Submit for Approval (Button) | Draft only. The confirmation lists any overlapping campaigns; activation waits for final approval. Disabled with a reason for other statuses or missing CRM.CAMPAIGN.EDIT. | Request approval. | Button + confirm | CRM.CAMPAIGN.EDIT; Draft | REQ_IO_A12.12.2 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.12.4 | Execute Campaign (Button) | Approved only, with CRM.CAMPAIGN.EXECUTE. The confirmation shows the audience count that will be frozen. The result shows queued, skipped and failed counts; queued is never reported as delivered. | Start delivery. | Button + confirm | CRM.CAMPAIGN.EXECUTE; Approved | REQ_IO_A12.12.2 | Developer | REQ_F41112.4.2 |
| REQ_IO_A12.12.5 | List State (Alert) | Distinct messages for no campaigns, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A12.12.2 | Developer | REQ_F41112.4.1 |

## 12.13 Marketing Campaign Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.13.1 | Campaign Name (Input) | Required, 1 to 200 characters. | Identify the campaign. | Text | 1 to 200 characters | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.2 | Campaign Window (Date Picker) | Start and end date; end not before start. Overlapping campaigns are listed as a warning but do not block saving. | Schedule the campaign. | Date range | End on or after start | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.3 | Budget Estimate (Input) | Non-negative decimal with an ISO currency; labeled as an estimate. | Plan spending. | Decimal + currency | Zero or greater | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.4 | Audience Rules (Form) | Criteria on customer segments and lead attributes. The matching count is shown as an estimate only; the real audience is frozen at execution. | Define who is targeted. | Rule builder | Current company | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.5 | Consent Policy (Dropdown) | Required consent policy, such as explicit opt-in only. Recipients without matching consent are skipped at delivery. | Respect contact consent. | Enum | Active policies | REQ_IO_A12.13.4 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.6 | Save (Button) | Disabled while saving. Success names the campaign and version; server errors show a trace ID and timeouts report an unconfirmed save. | Save a Draft campaign. | Button | CRM.CAMPAIGN.CREATE | REQ_IO_A12.13.2, REQ_IO_A12.13.4 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.13.7 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.13.6 | Developer | REQ_F41112.4.1 |

## 12.14 Marketing Campaign Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.14.1 | Not Editable (Alert) | Pending Approval, Active and Completed campaigns open read-only with the reason. Revising an Approved campaign creates a new version; executed snapshots never change. | Prevent edits the server would refuse. | Alert | Draft or Approved | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.14.2 | Campaign Details (Form) | Name, window, budget estimate, audience rules and consent policy. | Revise the campaign. | Field group | CRM.CAMPAIGN.EDIT | — | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.14.3 | Overlap Warning (Alert) | Lists campaigns whose window overlaps the edited window. | Disclose schedule overlap. | Alert | — | REQ_IO_A12.14.2 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.14.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the new version. | Save the revision. | Button | CRM.CAMPAIGN.EDIT; matching version | REQ_IO_A12.14.2 | Developer | REQ_F41112.4.1 |
| REQ_IO_A12.14.5 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.14.4 | Developer | REQ_F41112.4.1 |

## 12.15 Campaign Recipient Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.15.1 | Execution Summary (Panel) | Campaign version, execution time, frozen audience count and sent, delivered, skipped, failed and pending counts that add up to the audience count. | Reconcile delivery outcomes. | Panel | CRM.CAMPAIGN.VIEW | — | Developer | REQ_F41112.4.2 |
| REQ_IO_A12.15.2 | Outcome Filter (Dropdown) | All, Delivered, Pending, Skipped or Failed. | Focus on one outcome. | Enum | Listed values | — | Developer | REQ_F41112.4.2 |
| REQ_IO_A12.15.3 | Recipient List (Table) | Recipient, channel, outcome and reason (for example consent withdrawn or suppressed). Contact details are masked; recipients are shown only to users with CRM.CAMPAIGN.VIEW in the current company and data scope. | Review each recipient. | Paged table | CRM.CAMPAIGN.VIEW; current company | REQ_IO_A12.15.2 | Developer | REQ_F41112.4.2 |
| REQ_IO_A12.15.4 | Outcome Notice (Alert) | Warning for partial delivery, all skipped, all failed or zero recipients, with the counts and the main reasons. | Explain incomplete delivery. | Alert | — | REQ_IO_A12.15.1 | Developer | REQ_F41112.4.2 |
| REQ_IO_A12.15.5 | Export Recipients (Button) | With CRM.CAMPAIGN.EXPORT only. Exports the frozen recipient set and rechecks permission at download; zero rows download no file and say so. | Take outcomes to a spreadsheet. | Button | CRM.CAMPAIGN.EXPORT | REQ_IO_A12.15.3 | Developer | REQ_F41112.4.2 |

## 12.16 Campaign Response Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.16.1 | Response Metrics (Chart) | Queued, delivered, responded, leads created and opportunities created, with delivered shown separately from merely queued. | Measure campaign results. | Bar chart | CRM.CAMPAIGN.VIEW | — | Developer | REQ_F41112.4.3 |
| REQ_IO_A12.16.2 | Response List (Table) | Response key, received time, masked recipient, linked lead or opportunity and a marker for repeated responses that created nothing new. | Trace each response. | Paged table | CRM.CAMPAIGN.VIEW; current company | REQ_IO_A12.16.1 | Developer | REQ_F41112.4.3 |
| REQ_IO_A12.16.3 | Linked Record (Link) | Opens the linked lead (12.1) or opportunity (12.4) when the user holds that view permission; otherwise plain text. | Navigate to the outcome. | Link | Target view permission | REQ_IO_A12.16.2 | Developer | REQ_F41112.4.3 |
| REQ_IO_A12.16.4 | Report State (Alert) | Distinct messages for no responses yet, missing permission and load failure with trace ID. | Explain an empty or failed report. | Alert | — | REQ_IO_A12.16.2 | Developer | REQ_F41112.4.3 |

## 12.17 Service Ticket View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.17.1 | Ticket Filters (Input) | Ticket number, customer, category, priority, status, assignee and SLA state. | Find tickets. | Text / enum | Current company and authorized scope | — | Developer | REQ_F41112.5.2 |
| REQ_IO_A12.17.2 | Ticket List (Table) | Number, customer, category, priority, assignee, status tag and SLA due time, with server paging. | Open a ticket. | Paged table | CRM.TICKET.VIEW | REQ_IO_A12.17.1 | Developer | REQ_F41112.5.2, REQ_F41112.5.3 |
| REQ_IO_A12.17.3 | SLA State (Tag) | On Track, Paused or Breached, computed from the frozen SLA policy. | Highlight SLA risk. | Tag | — | REQ_IO_A12.17.2 | Developer | REQ_F41112.5.3 |
| REQ_IO_A12.17.4 | Resolve or Reopen (Button) | Resolve with CRM.TICKET.RESOLVE, Reopen with CRM.TICKET.REOPEN; both require a reason and evidence. Disabled with a reason for the wrong status or missing permission. | Change ticket state from the list. | Button + confirm | CRM.TICKET.RESOLVE / CRM.TICKET.REOPEN | REQ_IO_A12.17.2 | Developer | REQ_F41112.5.2 |
| REQ_IO_A12.17.5 | List State (Alert) | Distinct messages for no tickets, no filter results, missing permission and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A12.17.2 | Developer | REQ_F41112.5.2 |

## 12.18 Service Ticket Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.18.1 | Customer (Selection Dialog) | Active customer verified by MD in the current company. A missing or inactive customer is refused with a reason. | Identify the customer. | Select dialog | Current company | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.2 | Category (Dropdown) | Active ticket categories. | Classify the request. | Enum | Active categories | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.3 | Priority (Dropdown) | Low, Normal, High or Urgent; determines the applicable SLA policy. | Set urgency. | Enum | Listed values | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.4 | Assignee (Dropdown) | Requires CRM.TICKET.ASSIGN; without it the ticket is saved unassigned and the field explains why it is disabled. | Assign the ticket. | User picker | Current company | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.5 | Request Time (Date Picker) | Date and time in the declared company timezone; defaults to now and cannot be in the future. | Start the SLA clock. | Date and time | Not in the future | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.6 | Description (Textarea) | Required, 1 to 4000 characters. | Describe the request. | Text | 1 to 4000 characters | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.7 | Save (Button) | Disabled while saving. Success names the ticket and the frozen SLA policy version; server errors show a trace ID and timeouts report an unconfirmed save. | Save the ticket. | Button | CRM.TICKET.CREATE | REQ_IO_A12.18.1, REQ_IO_A12.18.3 | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.18.8 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.18.7 | Developer | REQ_F41112.5.1 |

## 12.19 Service Ticket Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.19.1 | Ticket Details (Form) | Category, priority, assignee and description; customer, request time and SLA policy version are read-only. Closed tickets open read-only. | Revise the ticket. | Field group | CRM.TICKET.EDIT; not Closed | — | Developer | REQ_F41112.5.1 |
| REQ_IO_A12.19.2 | Status Change (Dropdown) | Only permitted next states among Open, In Progress, Resolved, Closed and Reopened. | Progress the ticket. | Enum | Permitted transitions | — | Developer | REQ_F41112.5.2 |
| REQ_IO_A12.19.3 | Reason and Evidence (Textarea) | Required for every state change; attachments or references may be listed as evidence. | Justify the change. | Text | 1 to 2000 characters | REQ_IO_A12.19.2 | Developer | REQ_F41112.5.2 |
| REQ_IO_A12.19.4 | Pause SLA (Checkbox) | Pauses or resumes the SLA clock with a reason; the time is recorded as an event. | Stop the clock while waiting on the customer. | Checkbox + reason | Open or In Progress | — | Developer | REQ_F41112.5.2 |
| REQ_IO_A12.19.5 | Save (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success states the new status. | Save the change. | Button | CRM.TICKET.EDIT; matching version | REQ_IO_A12.19.1, REQ_IO_A12.19.2 | Developer | REQ_F41112.5.1, REQ_F41112.5.2 |
| REQ_IO_A12.19.6 | Validation Summary (Alert) | Lists field errors and focuses the first; nothing is sent. | Guide correction. | Alert | — | REQ_IO_A12.19.5 | Developer | REQ_F41112.5.2 |

## 12.20 Service Ticket Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A12.20.1 | SLA Panel (Panel) | Policy version, business calendar, timezone, due time, elapsed time, pauses with reasons and breach state, all computed from recorded events. | Explain the SLA status. | Panel | CRM.TICKET.VIEW | — | Developer | REQ_F41112.5.3 |
| REQ_IO_A12.20.2 | Ticket History (Table) | Immutable state events with actor, time, reason and evidence. | Audit ticket handling. | Table | CRM.TICKET.VIEW | — | Developer | REQ_F41112.5.3 |
| REQ_IO_A12.20.3 | Linked Sales History (Table) | Customer quotations and orders read from SD; shown only when the user also holds SD view permission for the current company. | Give sales context. | Table | SD view permission; current company | — | Developer | REQ_F41112.5.3 |
| REQ_IO_A12.20.4 | Source Unavailable (Alert) | States that sales history is unavailable (not empty) when SD cannot be read, or that permission is missing. | Avoid showing missing data as zero. | Alert | — | REQ_IO_A12.20.3 | Developer | REQ_F41112.5.3 |
