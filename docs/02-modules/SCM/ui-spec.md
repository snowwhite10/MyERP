# SCM — Planned interfaces

以下介面為第二期規劃，尚未實作；SDS 4.2 對這些介面顯示「規劃中介面」線框圖。正式畫面實作時如有調整，同步修訂本檔的介面與欄位表。

設計要點：畫面支援三語及亮／暗模式。預測畫面顯示方法與版本、粒度、單位、期間、各來源截止點及缺少的來源；不可用來源不得當作零。運輸畫面分開顯示承運商送達、PUR 已收貨、SD 已出貨及 INV 已過帳。供應商協同在 MyERP 內由經授權的使用者操作，只顯示已授權的採購單，提案清楚標示為待 PUR 確認。批次操作顯示變更／略過／失敗／待確認筆數及逐行原因，零變更以警告呈現。停用的操作須說明狀態、權限或來源模組不可用的原因。正常、空、無權、驗證、伺服器錯誤、部分成功與成功狀態須與保存結果一致。匯出凍結來源範圍並重新檢查下載權限。

## 15.1 Demand Forecasts

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 15.1 | Demand Forecast View Interface | `/scm/forecast-versions` | REQ_F41115.1.1, REQ_F41115.1.2 | `SCM.FORECAST.VIEW` |
| 15.2 | Demand Forecast Create Interface | `/scm/forecast-versions/new` | REQ_F41115.1.1 | `SCM.FORECAST.CREATE` |
| 15.3 | Demand Forecast Edit Interface | `/scm/forecast-versions/:id/edit` | REQ_F41115.1.2 | `SCM.FORECAST.EDIT` |
| 15.4 | Forecast Comparison Report Interface | `/scm/forecast-comparisons` | REQ_F41115.1.3 | `SCM.FORECAST.VIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.1.1 | Forecast Filters (Input) | Item, site, status and bucket range; a reversed range is explained and not sent. | Find forecast versions. | Text / enum / month | Current company and data scope | — | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.1.2 | Forecast Versions (Table) | Item, site, unit, bucket range, method and version, source status per owner, status tag, author and approver. | Open a forecast version. | Paged table | Current company and data scope | REQ_IO_A15.1.1 | Developer | REQ_F41115.1.1, REQ_F41115.1.2 |
| REQ_IO_A15.1.3 | Approve (Button) | Submitted versions only, for an approver who is not the author. Disabled with a reason when the required demand source is partial or unavailable. Approval freezes the version. | Publish a reviewed forecast. | Button + confirm | Requires approve right | REQ_IO_A15.1.2 | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.1.4 | Source Status (Tag) | Complete, Partial or Unavailable per source owner, with the reason shown on hover. | Show source completeness. | Tags | Every listed version | REQ_IO_A15.1.2 | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.1.5 | Status (Alert) | Empty, no-result and load-failed messages; a refused approval shows its reason and a trace ID for server errors. | Explain the page state. | Alert | Any list or action state | REQ_IO_A15.1.2 | Developer | REQ_F41115.1.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.2.1 | Item and Site (Selection Dialog) | Picks an active item and site of the current company; the base unit is shown read-only. | Define the forecast grain. | Select dialog | Active items and sites | — | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.2.2 | Bucket Range (Date Picker) | First and last forecast month. | Set the horizon. | Month range | Closed monthly buckets; at most 24 months | REQ_IO_A15.2.1 | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.2.3 | Method (Dropdown) | Versioned forecast method with its parameters shown read-only. | Choose how the baseline is calculated. | Dropdown | Active method versions | — | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.2.4 | Create Forecast (Button) | Captures the source cutoffs and calculates the baseline. Success names the version and the status of each source. | Create a forecast version. | Button | Requires create right | REQ_IO_A15.2.3 | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.2.5 | Source Result (Panel) | Cutoff, row count and availability for each source owner. | Show what the version is based on. | Panel | After creation | REQ_IO_A15.2.4 | Developer | REQ_F41115.1.1 |
| REQ_IO_A15.2.6 | Insufficient Source (Alert) | Explains that the baseline could not be calculated because required history is missing or unavailable; missing values are never shown as zero. | Explain a blocked forecast. | Alert | Any insufficient or failed source | REQ_IO_A15.2.5 | Developer | REQ_F41115.1.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.3.1 | Version Header (Panel) | Item, site, unit, method, version, status and source cutoffs. An approved version shows that it is read-only and that changes need a new version. | Show what is being adjusted. | Panel | Draft versions are editable | — | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.3.2 | Forecast Buckets (Form) | Baseline quantity per month with an override input and required reason for each changed bucket; overrides show author and time. | Adjust the forecast. | Row form | Non-negative quantities with up to 6 decimals | REQ_IO_A15.3.1 | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.3.3 | Override Reason (Textarea) | Required for every overridden bucket. | Explain each manual change. | Text | 1 to 500 characters | REQ_IO_A15.3.2 | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.3.4 | Save Adjustments (Button) | Sends the loaded version; a stale version offers a confirmed reload and keeps the typed values. | Save the overrides. | Button | Requires edit right and matching version | REQ_IO_A15.3.2 | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.3.5 | Submit for Approval (Button) | Draft only; disabled with a reason while the required source is unavailable. | Send the version for independent approval. | Button + confirm | Requires edit right | REQ_IO_A15.3.4 | Developer | REQ_F41115.1.2 |
| REQ_IO_A15.3.6 | Validation (Alert) | Lists missing reasons, invalid quantities and conflict errors. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A15.3.4 | Developer | REQ_F41115.1.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.4.1 | Forecast Version (Dropdown) | Picks an approved forecast version; the comparison uses its saved source cutoffs. | Choose what to compare. | Dropdown | Approved versions in scope | — | Developer | REQ_F41115.1.3 |
| REQ_IO_A15.4.2 | Comparison (Table) | Forecast, confirmed sales demand, released production demand and posted movement per month, each with its cutoff, unit and availability. | Compare forecast with demand and movement. | Paged table | Saved version manifest | REQ_IO_A15.4.1 | Developer | REQ_F41115.1.3 |
| REQ_IO_A15.4.3 | Trend Chart (Chart) | Lines per measure; unavailable measures are shown as gaps, never as zero. | See deviations at a glance. | Line chart | Same data as the table | REQ_IO_A15.4.2 | Developer | REQ_F41115.1.3 |
| REQ_IO_A15.4.4 | Unavailable Measure (Alert) | Names each measure that is partial or unavailable and its reason. | Prevent misleading comparisons. | Alert | Any partial or unavailable measure | REQ_IO_A15.4.2 | Developer | REQ_F41115.1.3 |
| REQ_IO_A15.4.5 | Export (Button) | Downloads the comparison using the same saved source membership as the screen; disabled with a reason while loading or when nothing was returned. | Share the comparison. | Button | Requires export right | REQ_IO_A15.4.2 | Developer | REQ_F41115.1.3 |

## 15.2 Transport Planning

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 15.5 | Transport Consignment View Interface | `/scm/consignments` | REQ_F41115.2.1, REQ_F41115.2.2 | `SCM.CONSIGNMENT.VIEW` |
| 15.6 | Transport Consignment Create Interface | `/scm/consignments/new` | REQ_F41115.2.1 | `SCM.CONSIGNMENT.CREATE` |
| 15.7 | Transport Consignment Edit Interface | `/scm/consignments/:id/edit` | REQ_F41115.2.1 | `SCM.CONSIGNMENT.EDIT` |
| 15.8 | Carrier Event Create Interface | `/scm/consignments/:id/events/new` | REQ_F41115.2.2 | `SCM.CONSIGNMENT.EDIT` |
| 15.9 | Delivery Reconciliation Report Interface | `/scm/consignments/reconciliation` | REQ_F41115.2.3 | `SCM.CONSIGNMENT.VIEW` |
| 15.10 | Select Transport Source Interface | Select dialog on consignment forms | REQ_F41115.2.1 | `SCM.CONSIGNMENT.CREATE` or `SCM.CONSIGNMENT.EDIT` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.5.1 | Consignment Filters (Input) | Consignment number, direction, carrier, status and delivery window range. | Find consignments. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.5.2 | Consignments (Table) | Number, direction, source document, carrier, route, delivery window, latest event and status tag. | Open a consignment. | Paged table | Current company and data scope | REQ_IO_A15.5.1 | Developer | REQ_F41115.2.1, REQ_F41115.2.2 |
| REQ_IO_A15.5.3 | Event History (Panel) | Events of the selected consignment ordered by event time, showing received time, carrier event key, quantity, evidence and exceptions. Late events are marked, not hidden. | Track transport progress. | Panel | Selected consignment | REQ_IO_A15.5.2 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.5.4 | Record Event (Button) | Opens the carrier event form; disabled with a reason for closed consignments. | Add a carrier event. | Button | Requires edit right | REQ_IO_A15.5.3 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.5.5 | Status (Alert) | Empty, no-result and load-failed messages with a trace ID for server errors. | Explain the page state. | Alert | Any list state | REQ_IO_A15.5.2 | Developer | REQ_F41115.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.6.1 | Direction (Dropdown) | Inbound or outbound. | Decide which source documents apply. | Dropdown | Inbound or Outbound | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.2 | Source Document (Selection Dialog) | Picks an authorized purchase receipt for inbound or a shipment request for outbound. | Link the consignment to its source. | Select dialog | Sources in the caller's scope | REQ_IO_A15.10.4 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.3 | Carrier and Route (Input) | Required carrier and route description. | Define how goods move. | Text / dropdown | Active carriers; route at most 200 characters | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.4 | Delivery Window (Date Picker) | Earliest and latest delivery time; a reversed window is explained and not sent. | Plan the delivery. | Date-time range | End on or after start | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.5 | Packages (Form) | Package count, weight and optional reference per package. | Describe the shipment. | Row form | 1 to 500 packages; positive weights | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.6 | Save (Button) | Local errors are focused without a request. Success names the consignment number and notes that no inventory movement was made. | Save the consignment plan. | Button | Requires create right | REQ_IO_A15.6.5 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.6.7 | Validation (Alert) | Lists field errors and a source document that is no longer valid. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A15.6.6 | Developer | REQ_F41115.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.7.1 | Saved Consignment (Panel) | Number, direction, source document, status and version; the source document is read-only. A delivered or closed consignment explains that it cannot be edited. | Show what is being revised. | Panel | Planned consignments are editable | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.7.2 | Plan Fields (Form) | Carrier, route, delivery window and packages can be revised. | Correct the plan. | Form | Same rules as the create form | REQ_IO_A15.7.1 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.7.3 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload and keeps the typed values. | Save the revised plan. | Button | Requires edit right and matching version | REQ_IO_A15.7.2 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.7.4 | Validation (Alert) | Lists field, state and conflict errors returned by the server. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A15.7.3 | Developer | REQ_F41115.2.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.8.1 | Event Type (Dropdown) | Picked up, in transit, delivered or exception. | Classify the event. | Dropdown | Defined event types | — | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.2 | Event Key and Time (Input) | Carrier event key and event time; the received time is recorded by the system. | Identify the event. | Text / date-time | Key unique per carrier and consignment | REQ_IO_A15.8.1 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.3 | Delivered Quantity (Input) | Quantity confirmed by the carrier; required for delivered events. | Record what arrived. | Decimal | Non-negative, up to 6 decimals | REQ_IO_A15.8.1 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.4 | Exception Reason (Dropdown) | Shortage, damage, late delivery or other; required for exception events, with an optional note. | Explain a problem. | Dropdown + text | Note at most 500 characters | REQ_IO_A15.8.1 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.5 | Delivery Proof (Input) | Proof file or reference; file type and size are checked before upload. | Support the delivered quantity. | File / text | Allowed file types; at most 10 MB | REQ_IO_A15.8.3 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.6 | Save Event (Button) | A repeated identical event is reported as already recorded; the same key with different content is refused. | Save the event. | Button | Requires edit right | REQ_IO_A15.8.2 | Developer | REQ_F41115.2.2 |
| REQ_IO_A15.8.7 | Event Result (Alert) | Explains a duplicate, conflicting or rejected event and confirms that earlier events are kept. | Explain the save outcome. | Alert | Any save outcome other than new success | REQ_IO_A15.8.6 | Developer | REQ_F41115.2.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.9.1 | Reconciliation Filters (Input) | Direction, carrier, discrepancy only and delivery date range. | Narrow the report. | Enum / checkbox / date | Current company and data scope | — | Developer | REQ_F41115.2.3 |
| REQ_IO_A15.9.2 | Reconciliation (Table) | Per consignment line: carrier delivered, purchase received, sales shipped and inventory posted quantities as separate columns, each with its confirmation status and cutoff. | Compare transport with confirmed outcomes. | Paged table | Current company and data scope | REQ_IO_A15.9.1 | Developer | REQ_F41115.2.3 |
| REQ_IO_A15.9.3 | Discrepancy (Tag) | Shortage, excess, pending or unknown outcome per line. | Highlight mismatches. | Tags | Every listed line | REQ_IO_A15.9.2 | Developer | REQ_F41115.2.3 |
| REQ_IO_A15.9.4 | Source Document (Link) | Opens the related receipt, shipment or movement when the user has view rights; otherwise plain text. Corrections are made there. | Navigate to the place of correction. | Link | Confirmed source documents | REQ_IO_A15.9.2 | Developer | REQ_F41115.2.3 |
| REQ_IO_A15.9.5 | Status (Alert) | Distinguishes no consignments, no discrepancies, unavailable confirmation sources and load failure. | Explain missing figures. | Alert | Any empty or failed result | REQ_IO_A15.9.2 | Developer | REQ_F41115.2.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.10.1 | Source Type (Dropdown) | Purchase receipt or shipment request, set from the consignment direction. | Choose the document kind. | Dropdown | Matches the form direction | — | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.10.2 | Keyword (Input) | Searches document number or partner name. | Narrow the choices. | Text | At most 100 characters | REQ_IO_A15.10.1 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.10.3 | Source Options (Table) | Number, date, partner, site and status of documents the user may use. Empty and failed states have distinct messages. | Pick a source document. | Paged table | Sources in the caller's scope | REQ_IO_A15.10.2 | Developer | REQ_F41115.2.1 |
| REQ_IO_A15.10.4 | Select (Button) | Returns the chosen document to the form; disabled until a row is selected. | Confirm the choice. | Button | One selected row | REQ_IO_A15.10.3 | Developer | REQ_F41115.2.1 |

## 15.3 Supplier Collaboration

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 15.11 | Supplier Invitation View Interface | `/scm/supplier-invitations` | REQ_F41115.3.1 | `SCM.INVITATION.VIEW` |
| 15.12 | Supplier Invitation Create Interface | `/scm/supplier-invitations/new` | REQ_F41115.3.1 | `SCM.INVITATION.CREATE` |
| 15.13 | Select Purchase Order Interface | Select dialog on the invitation form | REQ_F41115.3.1 | `SCM.INVITATION.CREATE` |
| 15.14 | Supplier Order View Interface | `/scm/collaboration/orders` | REQ_F41115.3.2 | `SCM.COLLABORATION.VIEW` |
| 15.15 | Supplier Proposal Create Interface | `/scm/collaboration/orders/:id/proposals/new` | REQ_F41115.3.2 | `SCM.PROPOSAL.CREATE` |
| 15.16 | Supplier Proposal View Interface | `/scm/supplier-proposals` | REQ_F41115.3.3 | `SCM.PROPOSAL.VIEW` |
| 15.17 | Supplier Proposal Detail Interface | `/scm/supplier-proposals/:id` | REQ_F41115.3.3 | `SCM.PROPOSAL.VIEW`; decisions need `SCM.PROPOSAL.REVIEW` |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.11.1 | Invitation Filters (Input) | Supplier, collaborator user, status and expiry date range. | Find invitations. | Text / enum / date | Current company | — | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.11.2 | Invitations (Table) | Supplier, collaborator user, granted order count, effective period, status tag and last change. Revoked and expired invitations remain listed. | Review collaboration access. | Paged table | Current company | REQ_IO_A15.11.1 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.11.3 | Revoke (Button) | Revokes an active invitation with a required reason. Confirmation explains that all later reads and submissions are refused at once. | End collaboration access. | Button + confirm | Active invitations; requires edit right | REQ_IO_A15.11.2 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.11.4 | Status (Alert) | Empty, no-result and load-failed messages; a refused revocation shows its reason. | Explain the page state. | Alert | Any list or action state | REQ_IO_A15.11.2 | Developer | REQ_F41115.3.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.12.1 | Supplier (Selection Dialog) | Picks an active supplier of the current company; an inactive supplier is explained. | Bind the invitation to one supplier. | Select dialog | Active suppliers | — | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.12.2 | Collaborator User (Dropdown) | An active MyERP user account that will act for the supplier. | Choose who may collaborate. | Dropdown | Active user accounts of the current company | REQ_IO_A15.12.1 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.12.3 | Effective Period (Date Picker) | Start date and required expiry date. | Limit how long access lasts. | Date range | Expiry after start; at most 1 year | — | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.12.4 | Granted Orders (Table) | Purchase orders the collaborator may see, added through the order dialog and removable per row. | Limit access to specific orders. | Table | 1 to 200 orders of the chosen supplier | REQ_IO_A15.13.4 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.12.5 | Save Invitation (Button) | Disabled with a reason until a supplier, user and at least one order are chosen. Success names the supplier and expiry date. | Grant collaboration access. | Button | Requires create right | REQ_IO_A15.12.4 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.12.6 | Validation (Alert) | Lists field errors, orders that do not belong to the supplier and an existing active invitation for the same user. | Explain why saving failed. | Alert | Any refused save | REQ_IO_A15.12.5 | Developer | REQ_F41115.3.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.13.1 | Keyword (Input) | Searches order number. | Narrow the choices. | Text | At most 50 characters | — | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.13.2 | Order Options (Table) | Approved orders of the chosen supplier with number, date, currency and status. Empty and failed states have distinct messages. | Pick orders to grant. | Paged table | Orders of the chosen supplier | REQ_IO_A15.13.1 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.13.3 | Select All (Checkbox) | Selects every order on the current page. | Speed up selection. | Checkbox | Current page | REQ_IO_A15.13.2 | Developer | REQ_F41115.3.1 |
| REQ_IO_A15.13.4 | Add Selected (Button) | Adds the selected orders to the invitation; disabled until at least one is selected. | Confirm the choice. | Button | At least one selected row | REQ_IO_A15.13.2 | Developer | REQ_F41115.3.1 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.14.1 | Order Filters (Input) | Order number and delivery date range. | Find granted orders. | Text / date | Orders granted to the signed-in collaborator | — | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.14.2 | Granted Orders (Table) | Only orders granted by an active invitation, with approved fields such as number, items, quantities and requested delivery dates. | Review assigned orders. | Paged table | Active invitation scope | REQ_IO_A15.14.1 | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.14.3 | Proposal Status (Tag) | Latest proposal per order: none, pending review, accepted, rejected or unknown. | Show where each proposal stands. | Tags | Every listed order | REQ_IO_A15.14.2 | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.14.4 | New Proposal (Button) | Opens the proposal form for the selected order; disabled with a reason when the invitation has expired or been revoked. | Start a proposal. | Button | Requires proposal create right | REQ_IO_A15.14.2 | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.14.5 | Access (Alert) | Explains an expired or revoked invitation, no granted orders, or a load failure. | Explain why nothing is shown. | Alert | Any empty, denied or failed state | REQ_IO_A15.14.2 | Developer | REQ_F41115.3.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.15.1 | Order Summary (Panel) | Read-only approved fields of the order. | Show what the proposal refers to. | Panel | Granted order | — | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.15.2 | Proposed Lines (Form) | Per order line: proposed delivery date and quantity next to the current values. | Propose changes. | Row form | Positive quantities with up to 6 decimals | REQ_IO_A15.15.1 | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.15.3 | Comment (Textarea) | Required explanation of the proposal. | Explain the change. | Text | 1 to 1000 characters | — | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.15.4 | Submit Proposal (Button) | Disabled with a reason until at least one line differs from the order. Confirmation explains that the proposal cannot be changed after submission and does not change the order until purchasing confirms it. | Submit the proposal. | Button + confirm | Requires proposal create right and active invitation | REQ_IO_A15.15.2 | Developer | REQ_F41115.3.2 |
| REQ_IO_A15.15.5 | Submission Result (Alert) | Confirms the pending proposal, or explains a refused submission such as revoked access or a changed order. | Explain the outcome. | Alert | Any submission outcome | REQ_IO_A15.15.4 | Developer | REQ_F41115.3.2 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.16.1 | Proposal Filters (Input) | Supplier, order number, outcome status and submission date range. | Find proposals. | Text / enum / date | Current company and data scope | — | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.16.2 | Proposals (Table) | Proposal number, supplier, order, submitted by, submission time, changed line count and outcome tag. | Open a proposal. | Paged table | Current company and data scope | REQ_IO_A15.16.1 | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.16.3 | Outcome (Tag) | Pending, accepted, rejected or unknown, kept distinct. | Show each review result. | Tags | Every listed proposal | REQ_IO_A15.16.2 | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.16.4 | Status (Alert) | Empty, no-result and load-failed messages with a trace ID for server errors. | Explain the list state. | Alert | Any list state | REQ_IO_A15.16.2 | Developer | REQ_F41115.3.3 |

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A15.17.1 | Proposal Header (Panel) | Proposal number, supplier, order, submitter, submission time and outcome. | Identify the proposal. | Panel | Proposals in scope | — | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.17.2 | Proposed Changes (Table) | Per line: current and proposed delivery date and quantity with the difference highlighted. | Review the requested changes. | Table | Saved proposal | REQ_IO_A15.17.1 | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.17.3 | Decision Reason (Textarea) | Required reason for accepting or rejecting. | Record why the decision was made. | Text | 1 to 500 characters | — | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.17.4 | Accept or Reject (Button) | Pending only. Accept asks purchasing to confirm the order change; success is shown only after that confirmation, and a timeout shows an unknown outcome with a status check. | Publish the review outcome. | Button + confirm | Requires review right | REQ_IO_A15.17.3 | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.17.5 | Decision History (Panel) | Every decision and confirmation with actor, time, reason and confirmed result. | Audit the review. | Panel | Saved proposal | REQ_IO_A15.17.4 | Developer | REQ_F41115.3.3 |
| REQ_IO_A15.17.6 | Outcome (Alert) | Explains a refused change, a stale version or an unknown outcome, with a trace ID for server errors. | Explain the current status. | Alert | Any non-final or refused outcome | REQ_IO_A15.17.4 | Developer | REQ_F41115.3.3 |
