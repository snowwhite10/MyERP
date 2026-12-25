# QM — Planned interfaces

The interfaces below are planned for phase 2. They are not implemented yet; the generated SDS section 4.2 shows a planned-interface wireframe for each of them. Interface numbers, routes, permissions and item IDs are fixed here so that later screen work keeps the same traceability.

Design notes that every QM screen must follow when built:

- Three languages and light/dark themes.
- Show the source owner and source version, units, inspected / accepted / rejected / pending quantities, plan version, decision state and owner confirmation as separate values.
- Disabled actions explain why (state, scope, permission or unavailable owner).
- Empty, denied, validation, server failure, partial and success states show precise counts and row reasons.
- A pending PUR / PP / INV owner action must never look like posted stock or accepted output.
- Report view and download expose one frozen cutoff and a completeness status.

## Interface list

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 10.1 | Inspection Plan View Interface | `/qm/inspection-plans` | REQ_F41110.1.1 | `QM.PLAN.VIEW` |
| 10.2 | Inspection Plan Create Interface | `/qm/inspection-plans/new` | REQ_F41110.1.1 | `QM.PLAN.CREATE` |
| 10.3 | Inspection Plan Edit Interface | `/qm/inspection-plans/:id/edit` | REQ_F41110.1.1 | `QM.PLAN.CREATE` |
| 10.4 | Incoming Inspection View Interface | `/qm/incoming-inspections` | REQ_F41110.1.2, REQ_F41110.1.4 | `QM.INCOMING.VIEW` |
| 10.5 | Incoming Inspection Edit Interface | `/qm/incoming-inspections/:id/edit` | REQ_F41110.1.3 | `QM.INCOMING.RECORD` |
| 10.6 | Incoming Inspection Detail Interface | `/qm/incoming-inspections/:id` | REQ_F41110.1.2, REQ_F41110.1.3, REQ_F41110.1.4 | `QM.INCOMING.VIEW`; decision needs `QM.INCOMING.SUBMIT` / `QM.INCOMING.APPROVE` |
| 10.7 | Process Checkpoint View Interface | `/qm/process-checkpoints` | REQ_F41110.2.1 | `QM.CHECKPOINT.VIEW` |
| 10.8 | Process Checkpoint Create Interface | `/qm/process-checkpoints/new` | REQ_F41110.2.1 | `QM.CHECKPOINT.CREATE` |
| 10.9 | Process Checkpoint Edit Interface | `/qm/process-checkpoints/:id/edit` | REQ_F41110.2.1 | `QM.CHECKPOINT.CREATE` |
| 10.10 | Select Work Order Operation Interface | Dialog in 10.8, 10.9 and 10.11 | REQ_F41110.2.1, REQ_F41110.2.2 | `QM.CHECKPOINT.CREATE` or `QM.PROCESS.VIEW` |
| 10.11 | Process Inspection View Interface | `/qm/process-inspections` | REQ_F41110.2.2 | `QM.PROCESS.VIEW` |
| 10.12 | Process Inspection Edit Interface | `/qm/process-inspections/:id/edit` | REQ_F41110.2.3 | `QM.PROCESS.RECORD`; decision needs `QM.PROCESS.APPROVE` |
| 10.13 | Nonconformance View Interface | `/qm/nonconformances` | REQ_F41110.3.1, REQ_F41110.3.3 | `QM.NONCONFORMANCE.VIEW` |
| 10.14 | Select Failed Inspection Interface | Dialog in 10.15 | REQ_F41110.3.1 | `QM.NONCONFORMANCE.CREATE` |
| 10.15 | Nonconformance Create Interface | `/qm/nonconformances/new` | REQ_F41110.3.1 | `QM.NONCONFORMANCE.CREATE` |
| 10.16 | Nonconformance Edit Interface | `/qm/nonconformances/:id/edit` | REQ_F41110.3.2 | `QM.NONCONFORMANCE.DISPOSITION` |
| 10.17 | Nonconformance Detail Interface | `/qm/nonconformances/:id` | REQ_F41110.3.2, REQ_F41110.3.3 | `QM.NONCONFORMANCE.VIEW`; closing needs `QM.NONCONFORMANCE.CLOSE` |
| 10.18 | Quality Result Report Interface | `/qm/quality-reports` | REQ_F41110.4.1, REQ_F41110.4.2 | `QM.REPORT.VIEW`; download needs `QM.REPORT.EXPORT` |
| 10.19 | Nonconformance Trend View Interface | `/qm/quality-reports/trends` | REQ_F41110.4.1 | `QM.REPORT.VIEW` |

## 10.1 Inspection Plan View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.1.1 | Plan Filters (Input) | Item or category code, characteristic and plan number; a filter value that is too long is explained and not sent. | Find inspection plans. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.1.2 | Plan Status (Dropdown) | Draft, Active, Superseded or all; the default shows Active plans. | Narrow plans by lifecycle state. | Enum | Draft / Active / Superseded / All | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.1.3 | Effective Date (Date Picker) | Shows only plans effective on the chosen date; an empty value lists all versions. | Check which plan applies on a date. | Date | Any valid date | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.1.4 | Plan List (Table) | Plan number, version, item or category, characteristic, unit, lower and upper limits, sample rule, effective interval and state tag; server sort and paging. | Review defined plans. | Paged table | Current company and authorized data scope | REQ_IO_A10.1.1 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.1.5 | New / Revise Plan (Button) | New opens 10.2; Revise opens 10.3 for the selected version. Disabled with a reason when the user lacks the create permission. | Start plan maintenance. | Button | QM.PLAN.CREATE | REQ_IO_A10.1.4 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.1.6 | List State (Alert) | Distinguishes no plans yet, no results for the filters, and load failure with trace ID; a hidden plan from another company is reported as not found. | Explain an empty or failed list. | Alert | — | REQ_IO_A10.1.4 | Developer | REQ_F41110.1.1 |

## 10.2 Inspection Plan Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.2.1 | Selection Key (Input) | Item or item category the plan applies to; inactive or deleted items cannot be chosen. | Define what the plan inspects. | Code lookup | Active items and categories of the current company | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.2.2 | Effective Interval (Date Picker) | Start date and optional end date; an end before the start is explained beside the field. | Define when the plan applies. | Date range | End on or after start | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.2.3 | Sample Rule (Dropdown) | Fixed sample size or percentage of lot, with the size or rate entered next to it. | Define how many units are sampled. | Enum + decimal | Positive size; rate above 0 and up to 100 | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.2.4 | Characteristics (Table) | One row per characteristic: name, unit, lower limit, upper limit; a lower limit above the upper limit is flagged on the row. | Define measured values and limits. | Row form | 1 to 50 rows; decimal limits | REQ_IO_A10.2.1 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.2.5 | Save Plan (Button) | Validates locally first and focuses the first error. Success names the plan number and version. An overlapping active plan for the same key is reported as a conflict naming that plan. | Save a new plan version. | Button | QM.PLAN.CREATE | REQ_IO_A10.2.2, REQ_IO_A10.2.4 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.2.6 | Validation Summary (Alert) | Lists field errors and server refusals; a timeout says the result is unknown and offers to look up the plan before retrying. | Explain why the plan was not saved. | Alert | — | REQ_IO_A10.2.5 | Developer | REQ_F41110.1.1 |

## 10.3 Inspection Plan Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.3.1 | Current Version (Panel) | Shows the plan number, current version, state and the lots that already froze this version. | Show what a revision affects. | Read-only panel | Current company | REQ_IO_A10.1.4 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.3.2 | Revision Fields (Form) | Effective interval, sample rule and characteristic limits, prefilled from the current version. The selection key is read-only. | Prepare the next plan version. | Form | Same rules as 10.2 | REQ_IO_A10.3.1 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.3.3 | Revision Note (Textarea) | Reason for the revision. | Record why limits changed. | Text | 1 to 500 characters | — | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.3.4 | Save Revision (Button) | Saves a new version and leaves earlier lots on their frozen version. A stale version offers a confirmed reload; an overlap conflict names the other plan. | Save the revised plan. | Button | QM.PLAN.CREATE; loaded version must be current | REQ_IO_A10.3.2, REQ_IO_A10.3.3 | Developer | REQ_F41110.1.1 |
| REQ_IO_A10.3.5 | Revision Result (Alert) | Success names the new version; validation errors are listed and focused; nothing is reported as saved when no field changed. | Explain the revision outcome. | Alert | — | REQ_IO_A10.3.4 | Developer | REQ_F41110.1.1 |

## 10.4 Incoming Inspection View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.4.1 | Lot Filters (Input) | Lot number, receipt number, supplier code and item code. | Find inspection lots. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41110.1.2 |
| REQ_IO_A10.4.2 | Lot Status (Dropdown) | Pending, Recorded, Submitted, Approved, Rejected, Released or all. | Narrow lots by decision state. | Enum | Listed states / All | — | Developer | REQ_F41110.1.2 |
| REQ_IO_A10.4.3 | Receipt Date (Date Picker) | Receipt date range; a reversed range is explained and not sent. | Limit lots by receipt period. | Date range | From on or before To | — | Developer | REQ_F41110.1.2 |
| REQ_IO_A10.4.4 | Lot List (Table) | Lot number, receipt number and line, source version, item, unit, received, inspected, accepted, rejected and pending quantity, state tag and release status. | Review lots and their quantities. | Paged table | Current company and authorized data scope | REQ_IO_A10.4.1 | Developer | REQ_F41110.1.2, REQ_F41110.1.4 |
| REQ_IO_A10.4.5 | Open / Record (Button) | Open shows 10.6; Record opens 10.5 and is disabled with a reason for decided lots or without the record permission. | Act on a lot. | Row buttons | QM.INCOMING.VIEW / QM.INCOMING.RECORD | REQ_IO_A10.4.4 | Developer | REQ_F41110.1.2 |
| REQ_IO_A10.4.6 | List State (Alert) | Distinguishes no lots, no results and load failure; an unavailable purchasing source is shown as unavailable, not as zero quantity. | Explain an empty, partial or failed list. | Alert | — | REQ_IO_A10.4.4 | Developer | REQ_F41110.1.2 |

## 10.5 Incoming Inspection Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.5.1 | Lot Header (Panel) | Lot number, receipt line, source version, item, unit, received quantity and the frozen plan version with its limits. | Show what is being inspected. | Read-only panel | Undecided lots only | REQ_IO_A10.4.4 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.5.2 | Sample Observations (Table) | One row per sample and characteristic with a decimal measured value; values outside the frozen limits are flagged on the row. | Record measured results. | Row form | Decimal values; rows up to the sample size | REQ_IO_A10.5.1 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.5.3 | Proposed Quantities (Input) | Accepted, rejected and pending quantity in the source unit; their sum must equal the received quantity. | Propose the lot disposition. | Decimal | Non-negative; sum equals received quantity | REQ_IO_A10.5.1 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.5.4 | Inspection Remark (Textarea) | Optional remark for the approver. | Explain the proposal. | Text | Up to 500 characters | — | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.5.5 | Save Results (Button) | Saves observations and proposed quantities with the loaded version. A stale version or changed receipt quantity reports a conflict and asks for reload instead of rescaling. | Save inspection results. | Button | QM.INCOMING.RECORD | REQ_IO_A10.5.2, REQ_IO_A10.5.3 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.5.6 | Validation Summary (Alert) | Lists quantity mismatch, out-of-range values and server refusals; the first error is focused. | Explain why results were not saved. | Alert | — | REQ_IO_A10.5.5 | Developer | REQ_F41110.1.3 |

## 10.6 Incoming Inspection Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.6.1 | Lot Summary (Panel) | Source receipt line and version, plan version, unit and received, inspected, accepted, rejected and pending quantity. | Explain the saved lot. | Panel | Current company and authorized data scope | REQ_IO_A10.4.4 | Developer | REQ_F41110.1.2 |
| REQ_IO_A10.6.2 | Observations (Table) | Saved sample values with pass or fail per characteristic. | Show the evidence for the decision. | Table | Read-only | REQ_IO_A10.6.1 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.6.3 | Submit / Approve / Reject (Button) | Submit sends the lot for approval; Approve and Reject record the final decision. Each is disabled with a reason for the wrong state, a missing permission or a duplicate decision. | Decide the lot. | Button + confirm | QM.INCOMING.SUBMIT / QM.INCOMING.APPROVE | REQ_IO_A10.6.1 | Developer | REQ_F41110.1.3 |
| REQ_IO_A10.6.4 | Release to Receipt (Button) | Approved lots only. Sends the accepted quantity once to purchasing; the result shows released, pending owner or unavailable, and never claims stock was posted. | Allow purchasing to post accepted quantity. | Button + confirm | QM.INCOMING.APPROVE; approved and not yet released | REQ_IO_A10.6.3 | Developer | REQ_F41110.1.4 |
| REQ_IO_A10.6.5 | Decision Status (Tag) | Shows Pending, Submitted, Approved, Rejected, Released or Pending Owner. | Show the lot state at a glance. | Tag | — | REQ_IO_A10.6.1 | Developer | REQ_F41110.1.3, REQ_F41110.1.4 |
| REQ_IO_A10.6.6 | Action Result (Alert) | Success, conflict, invalid state and failure messages with trace ID; a timeout reports an unknown outcome and offers a lookup by decision key. | Explain the action outcome. | Alert | — | REQ_IO_A10.6.3, REQ_IO_A10.6.4 | Developer | REQ_F41110.1.3, REQ_F41110.1.4 |

## 10.7 Process Checkpoint View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.7.1 | Checkpoint Filters (Input) | Item code, routing operation and checkpoint number. | Find checkpoints. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.7.2 | Checkpoint Status (Dropdown) | Draft, Active, Superseded or all. | Narrow checkpoints by state. | Enum | Listed states / All | — | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.7.3 | Checkpoint List (Table) | Checkpoint number, version, operation and operation version, item, effective period, sample rule, pass rule and state tag. | Review checkpoint versions. | Paged table | Current company and authorized data scope | REQ_IO_A10.7.1 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.7.4 | New / Revise Checkpoint (Button) | New opens 10.8; Revise opens 10.9. Disabled with a reason without the create permission. | Start checkpoint maintenance. | Button | QM.CHECKPOINT.CREATE | REQ_IO_A10.7.3 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.7.5 | List State (Alert) | Distinguishes no checkpoints, no results and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A10.7.3 | Developer | REQ_F41110.2.1 |

## 10.8 Process Checkpoint Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.8.1 | Operation (Selection Dialog) | Opens 10.10 to choose the production operation and version; the chosen operation is shown with its item. | Define where inspection happens. | Select dialog | Released operations of the current company | REQ_IO_A10.10.3 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.8.2 | Effective Period (Date Picker) | Start date and optional end date. | Define when the checkpoint applies. | Date range | End on or after start | — | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.8.3 | Sample and Pass Rule (Form) | Sample size or rate, characteristic limits and the pass rule (all samples or a minimum pass count). | Define how output is judged. | Form | Positive sample size; decimal limits | — | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.8.4 | Save Checkpoint (Button) | Validates locally and focuses the first error; success names checkpoint number and version; an overlapping active checkpoint is a conflict. | Save a new checkpoint version. | Button | QM.CHECKPOINT.CREATE | REQ_IO_A10.8.1, REQ_IO_A10.8.3 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.8.5 | Validation Summary (Alert) | Lists field errors and server refusals; an unavailable production source is named instead of being treated as empty. | Explain why the checkpoint was not saved. | Alert | — | REQ_IO_A10.8.4 | Developer | REQ_F41110.2.1 |

## 10.9 Process Checkpoint Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.9.1 | Current Version (Panel) | Checkpoint number, current version, operation and the released work orders that keep this version. | Show what a revision affects. | Read-only panel | Current company | REQ_IO_A10.7.3 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.9.2 | Revision Fields (Form) | Effective period, sample rule and pass rule prefilled from the current version; the operation is read-only. | Prepare the next checkpoint version. | Form | Same rules as 10.8 | REQ_IO_A10.9.1 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.9.3 | Revision Note (Textarea) | Reason for the revision. | Record why the rule changed. | Text | 1 to 500 characters | — | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.9.4 | Save Revision (Button) | Saves a new version; released work orders keep their selected version. A stale version offers a confirmed reload. | Save the revised checkpoint. | Button | QM.CHECKPOINT.CREATE | REQ_IO_A10.9.2, REQ_IO_A10.9.3 | Developer | REQ_F41110.2.1 |
| REQ_IO_A10.9.5 | Revision Result (Alert) | Success names the new version; errors are listed and focused; no change is not reported as saved. | Explain the revision outcome. | Alert | — | REQ_IO_A10.9.4 | Developer | REQ_F41110.2.1 |

## 10.10 Select Work Order Operation Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.10.1 | Search (Input) | Keyword matching work order number, operation code or item code. | Find an operation. | Text | Up to 80 characters | — | Developer | REQ_F41110.2.1, REQ_F41110.2.2 |
| REQ_IO_A10.10.2 | Operation List (Table) | Work order, operation and version, item, operation state and reported completed quantity with owner cutoff. | Compare candidate operations. | Paged table | Current company and authorized data scope | REQ_IO_A10.10.1 | Developer | REQ_F41110.2.1, REQ_F41110.2.2 |
| REQ_IO_A10.10.3 | Select (Button) | Returns the chosen operation to the calling screen; disabled until a row is selected. | Confirm the choice. | Button | One row | REQ_IO_A10.10.2 | Developer | REQ_F41110.2.1, REQ_F41110.2.2 |
| REQ_IO_A10.10.4 | Source State (Alert) | No matching operations, or the production source is unavailable; the latter is never shown as an empty list. | Explain why nothing can be chosen. | Alert | — | REQ_IO_A10.10.2 | Developer | REQ_F41110.2.2 |

## 10.11 Process Inspection View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.11.1 | Work Order Operation (Selection Dialog) | Opens 10.10 to filter by one work order operation; clearing it lists all. | Focus on one operation. | Select dialog | Current company | REQ_IO_A10.10.3 | Developer | REQ_F41110.2.2 |
| REQ_IO_A10.11.2 | Inspection Status (Dropdown) | Pending, Recorded, Approved, Rejected, Awaiting Rework or all. | Narrow inspections by state. | Enum | Listed states / All | — | Developer | REQ_F41110.2.2 |
| REQ_IO_A10.11.3 | Inspection List (Table) | Work order, operation, operation state, unit, reported completed, measured, accepted, rejected and pending quantity, owner cutoff and state tag. | Review inspections and quantities. | Paged table | Current company and authorized data scope | REQ_IO_A10.11.1 | Developer | REQ_F41110.2.2 |
| REQ_IO_A10.11.4 | Record (Button) | Opens 10.12; disabled with a reason for decided inspections or without the record permission. | Start recording results. | Row button | QM.PROCESS.RECORD | REQ_IO_A10.11.3 | Developer | REQ_F41110.2.2 |
| REQ_IO_A10.11.5 | List State (Alert) | Distinguishes no inspections, no results and load failure; an absent production source is shown as unavailable rather than zero. | Explain an empty, partial or failed list. | Alert | — | REQ_IO_A10.11.3 | Developer | REQ_F41110.2.2 |

## 10.12 Process Inspection Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.12.1 | Operation Header (Panel) | Work order, operation and checkpoint version, unit and reported completed quantity with owner cutoff. | Show what is being inspected. | Read-only panel | Undecided inspections only | REQ_IO_A10.11.3 | Developer | REQ_F41110.2.3 |
| REQ_IO_A10.12.2 | Observations (Table) | One row per sample and characteristic with a decimal measured value; out-of-limit values are flagged. | Record measured results. | Row form | Decimal values | REQ_IO_A10.12.1 | Developer | REQ_F41110.2.3 |
| REQ_IO_A10.12.3 | Accepted Quantity (Input) | Accepted and rejected quantity; accepted cannot exceed the reported completed quantity. | Propose the acceptance. | Decimal | 0 up to reported completed quantity | REQ_IO_A10.12.1 | Developer | REQ_F41110.2.3 |
| REQ_IO_A10.12.4 | Save / Approve / Reject (Button) | Save keeps the results; Approve and Reject decide them with the loaded version. A failed checkpoint states that production acceptance stays blocked until a new decision or rework result. | Decide in-process acceptance. | Button + confirm | QM.PROCESS.RECORD / QM.PROCESS.APPROVE | REQ_IO_A10.12.2, REQ_IO_A10.12.3 | Developer | REQ_F41110.2.3 |
| REQ_IO_A10.12.5 | Validation Summary (Alert) | Lists quantity and value errors, stale version conflicts and server refusals with trace ID. | Explain why the decision was not saved. | Alert | — | REQ_IO_A10.12.4 | Developer | REQ_F41110.2.3 |

## 10.13 Nonconformance View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.13.1 | Case Filters (Input) | Case number, source lot or inspection number, and item code. | Find nonconformance cases. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41110.3.1, REQ_F41110.3.3 |
| REQ_IO_A10.13.2 | Severity and Status (Dropdown) | Severity (minor, major, critical) and status (Open, Disposition Pending, Disposition Approved, Awaiting Owner, Closed). | Narrow cases. | Enum | Listed values / All | — | Developer | REQ_F41110.3.3 |
| REQ_IO_A10.13.3 | Case List (Table) | Case number, source inspection, reason, severity, affected and unresolved quantity with unit, owner, disposition and state tag. | Review open and closed cases. | Paged table | Current company and authorized data scope | REQ_IO_A10.13.1 | Developer | REQ_F41110.3.1, REQ_F41110.3.3 |
| REQ_IO_A10.13.4 | New / Open / Disposition (Button) | New opens 10.15, Open shows 10.17, Disposition opens 10.16; each is disabled with a reason for the wrong state or a missing permission. | Act on a case. | Buttons | Matching QM.NONCONFORMANCE permission | REQ_IO_A10.13.3 | Developer | REQ_F41110.3.1, REQ_F41110.3.3 |
| REQ_IO_A10.13.5 | List State (Alert) | Distinguishes no cases, no results and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A10.13.3 | Developer | REQ_F41110.3.3 |

## 10.14 Select Failed Inspection Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.14.1 | Search (Input) | Keyword matching lot, inspection or item code. | Find a failed inspection. | Text | Up to 80 characters | — | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.14.2 | Failed Inspection List (Table) | Incoming or in-process decision, source line, item, unit, rejected quantity and quantity not yet covered by an active case. | Compare candidate decisions. | Paged table | Rejected decisions of the current company with uncovered quantity | REQ_IO_A10.14.1 | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.14.3 | Select (Button) | Returns the chosen decision to 10.15; disabled until a row is selected. | Confirm the choice. | Button | One row | REQ_IO_A10.14.2 | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.14.4 | Empty State (Alert) | States that no failed inspection has uncovered quantity, or that loading failed. | Explain why nothing can be chosen. | Alert | — | REQ_IO_A10.14.2 | Developer | REQ_F41110.3.1 |

## 10.15 Nonconformance Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.15.1 | Source Inspection (Selection Dialog) | Opens 10.14; the chosen decision and source line are then shown read-only. | Link the case to one failed decision. | Select dialog | Rejected decisions with uncovered quantity | REQ_IO_A10.14.3 | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.15.2 | Reason and Severity (Dropdown) | Defect reason code and severity. | Classify the nonconformance. | Enum | Active reason codes; minor / major / critical | — | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.15.3 | Affected Quantity (Input) | Quantity in the source unit. | Define the affected slice. | Decimal | Above 0 and up to the uncovered rejected quantity | REQ_IO_A10.15.1 | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.15.4 | Owner and Evidence (Textarea) | Responsible owner and evidence description. | Record accountability and evidence. | Text | Evidence 1 to 1000 characters | — | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.15.5 | Create Case (Button) | Creates the case once per decision and slice; a repeated submission returns the same case and says no new case was created. | Open the case. | Button | QM.NONCONFORMANCE.CREATE | REQ_IO_A10.15.3, REQ_IO_A10.15.4 | Developer | REQ_F41110.3.1 |
| REQ_IO_A10.15.6 | Validation Summary (Alert) | Lists field errors, quantity limits and server refusals; the first error is focused. | Explain why the case was not created. | Alert | — | REQ_IO_A10.15.5 | Developer | REQ_F41110.3.1 |

## 10.16 Nonconformance Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.16.1 | Case Summary (Panel) | Case number, source inspection, affected and unresolved quantity, current disposition version. | Show what is being disposed. | Read-only panel | Open cases only | REQ_IO_A10.13.3 | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.16.2 | Disposition (Dropdown) | Rework, supplier return, scrap, concession or no action; options the user is not authorized for are disabled with a reason. | Choose how the case is resolved. | Enum | Listed values | — | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.16.3 | Disposition Quantity (Input) | Quantity for the chosen disposition. | Split the affected quantity. | Decimal | Above 0 and up to the unresolved quantity | REQ_IO_A10.16.1 | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.16.4 | Justification (Textarea) | Required evidence or justification; concession needs a stated reason. | Meet the evidence rule of the disposition. | Text | 1 to 1000 characters | REQ_IO_A10.16.2 | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.16.5 | Submit Disposition (Button) | Saves the disposition for approval with the loaded version; states that approval alone does not move stock or change production or purchasing documents. | Request disposition approval. | Button + confirm | QM.NONCONFORMANCE.DISPOSITION | REQ_IO_A10.16.3, REQ_IO_A10.16.4 | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.16.6 | Validation Summary (Alert) | Lists missing evidence, quantity errors, stale version conflicts and server refusals. | Explain why the disposition was not saved. | Alert | — | REQ_IO_A10.16.5 | Developer | REQ_F41110.3.2 |

## 10.17 Nonconformance Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.17.1 | Case Summary (Panel) | Source decision, reason, severity, affected quantity, owner, evidence and state. | Explain the saved case. | Panel | Current company and authorized data scope | REQ_IO_A10.13.3 | Developer | REQ_F41110.3.3 |
| REQ_IO_A10.17.2 | Disposition History (Table) | Each disposition version with kind, quantity, approver, decision time and approval result. | Audit disposition decisions. | Table | Read-only | REQ_IO_A10.17.1 | Developer | REQ_F41110.3.2, REQ_F41110.3.3 |
| REQ_IO_A10.17.3 | Owner Outcomes (Table) | Rework, return or scrap outcomes reported by their owner with confirmed quantity; pending outcomes are labeled pending. | Reconcile the affected quantity. | Table | Read-only | REQ_IO_A10.17.2 | Developer | REQ_F41110.3.3 |
| REQ_IO_A10.17.4 | Approve Disposition (Button) | Approves or rejects the pending disposition; disabled with a reason for the wrong state or without approval authority. | Decide the disposition. | Button + confirm | QM.NONCONFORMANCE.DISPOSITION with approval authority | REQ_IO_A10.17.2 | Developer | REQ_F41110.3.2 |
| REQ_IO_A10.17.5 | Close Case (Button) | Enabled only when every movement or rework outcome is confirmed and the affected quantity is fully reconciled; otherwise the disabled reason names the open quantity. | Close a resolved case. | Button + confirm | QM.NONCONFORMANCE.CLOSE | REQ_IO_A10.17.3 | Developer | REQ_F41110.3.3 |
| REQ_IO_A10.17.6 | Action Result (Alert) | Success, conflict, invalid state and failure with trace ID; a hidden case reports not found. | Explain the action outcome. | Alert | — | REQ_IO_A10.17.4, REQ_IO_A10.17.5 | Developer | REQ_F41110.3.2, REQ_F41110.3.3 |

## 10.18 Quality Result Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.18.1 | Report Period (Date Picker) | Decision date range; a reversed range is explained and not sent. | Set the reporting period. | Date range | From on or before To | — | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.18.2 | Report Filters (Dropdown) | Inspection type (incoming, in-process), supplier, item and rate denominator (inspected quantity or lot count). | Define the analysis scope. | Enum | Current company and authorized data scope | — | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.18.3 | Result Summary (Table) | Lots, inspected, accepted and rejected quantity with unit, defect rate and case count per group; a zero denominator shows N/A. | Review quality results. | Table | Committed decisions only | REQ_IO_A10.18.2 | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.18.4 | Source Cutoff (Panel) | The frozen source set and the named purchasing, production and inventory cutoffs used by the report. | Show what data the figures include. | Panel | Read-only | REQ_IO_A10.18.3 | Developer | REQ_F41110.4.1, REQ_F41110.4.2 |
| REQ_IO_A10.18.5 | Completeness (Tag) | Complete or Incomplete; Incomplete names each missing owner source. | Warn about partial figures. | Tag | — | REQ_IO_A10.18.4 | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.18.6 | Export (Button) | Downloads the displayed frozen filters, scope, source IDs, cutoffs and completeness; permission is checked again at download. Disabled with a reason while loading, after a failure or with no rows. | Take the report to a spreadsheet. | Button | QM.REPORT.EXPORT | REQ_IO_A10.18.3 | Developer | REQ_F41110.4.2 |
| REQ_IO_A10.18.7 | Report State (Alert) | Distinguishes no data, partial data, export success with row count, and failure with trace ID. | Explain the report outcome. | Alert | — | REQ_IO_A10.18.6 | Developer | REQ_F41110.4.1, REQ_F41110.4.2 |

## 10.19 Nonconformance Trend View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A10.19.1 | Trend Period (Date Picker) | Date range and grouping (week or month). | Set the trend window. | Date range + enum | From on or before To | — | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.19.2 | Trend Dimension (Dropdown) | Group by reason, severity, supplier or item. | Choose the trend breakdown. | Enum | Listed values | — | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.19.3 | Trend Chart (Chart) | Case count and affected quantity per period and group from committed cases. | See how nonconformance develops. | Chart | Current company and authorized data scope | REQ_IO_A10.19.2 | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.19.4 | Trend Data (Table) | The values behind the chart with unit and the source cutoff. | Read exact figures. | Table | Read-only | REQ_IO_A10.19.3 | Developer | REQ_F41110.4.1 |
| REQ_IO_A10.19.5 | Trend State (Alert) | Distinguishes no cases in the period, incomplete owner sources and load failure with trace ID. | Explain an empty or partial trend. | Alert | — | REQ_IO_A10.19.3 | Developer | REQ_F41110.4.1 |
