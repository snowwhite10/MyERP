# PM — Planned interfaces

The interfaces below are planned for phase 2. They are not implemented yet; the generated SDS section 4.2 shows a planned-interface wireframe for each of them. Interface numbers, routes, permissions and item IDs are fixed here so that later screen work keeps the same traceability.

Design notes that every PM screen must follow when built:

- Three languages and light/dark themes.
- Each screen shows company, equipment, plan or owner version, due key and timezone, status, unit and explicit requested / reserved / issued / returned / net quantities.
- PM estimates, INV confirmed movements and FI posted cost have distinct labels.
- Disabled actions explain the state, scope or missing owner that blocks them.
- Empty, denied, validation, server failure, partial and success states show precise counts and row reasons; a pending INV or FI action cannot look completed.
- A history or reconciliation export uses one frozen source set and rechecks download permission.

## Interface list

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 11.1 | Equipment View Interface | `/pm/equipment` | REQ_F41111.1.1, REQ_F41111.1.3 | `PM.EQUIPMENT.VIEW`; retirement needs `PM.EQUIPMENT.RETIRE` |
| 11.2 | Equipment Create Interface | `/pm/equipment/new` | REQ_F41111.1.1 | `PM.EQUIPMENT.CREATE` |
| 11.3 | Equipment Edit Interface | `/pm/equipment/:id/edit` | REQ_F41111.1.1 | `PM.EQUIPMENT.EDIT` |
| 11.4 | Select Fixed Asset Interface | Dialog in 11.2 and 11.3 | REQ_F41111.1.1 | `PM.EQUIPMENT.CREATE` or `PM.EQUIPMENT.EDIT` |
| 11.5 | Equipment History Detail Interface | `/pm/equipment/:id/history` | REQ_F41111.1.2 | `PM.EQUIPMENT.VIEW`; download needs `PM.HISTORY.EXPORT` |
| 11.6 | Maintenance Plan View Interface | `/pm/maintenance-plans` | REQ_F41111.2.1 | `PM.PLAN.VIEW` |
| 11.7 | Maintenance Plan Create Interface | `/pm/maintenance-plans/new` | REQ_F41111.2.1 | `PM.PLAN.CREATE` |
| 11.8 | Maintenance Plan Edit Interface | `/pm/maintenance-plans/:id/edit` | REQ_F41111.2.1 | `PM.PLAN.EDIT` |
| 11.9 | Due Maintenance View Interface | `/pm/due-occurrences` | REQ_F41111.2.2, REQ_F41111.2.3 | `PM.PLAN.VIEW`; generation needs `PM.ORDER.GENERATE` |
| 11.10 | Select Equipment Interface | Dialog in 11.7, 11.8 and 11.12 | REQ_F41111.2.1, REQ_F41111.3.1 | `PM.PLAN.CREATE` or `PM.ORDER.CREATE` |
| 11.11 | Maintenance Order View Interface | `/pm/maintenance-orders` | REQ_F41111.3.1, REQ_F41111.3.2, REQ_F41111.3.3 | `PM.ORDER.VIEW` |
| 11.12 | Maintenance Order Create Interface | `/pm/maintenance-orders/new` | REQ_F41111.3.1 | `PM.ORDER.CREATE` |
| 11.13 | Maintenance Order Edit Interface | `/pm/maintenance-orders/:id/edit` | REQ_F41111.3.1 | `PM.ORDER.EDIT` |
| 11.14 | Maintenance Order Detail Interface | `/pm/maintenance-orders/:id` | REQ_F41111.3.2, REQ_F41111.3.3 | `PM.ORDER.VIEW`; actions need `PM.ORDER.APPROVE` / `PM.ORDER.EXECUTE` / `PM.ORDER.COMPLETE` |
| 11.15 | Spare Request View Interface | `/pm/spare-requests` | REQ_F41111.4.1, REQ_F41111.4.3 | `PM.SPARE.VIEW`; actions need `PM.SPARE.ISSUE` / `PM.SPARE.RETURN` |
| 11.16 | Spare Request Create Interface | `/pm/spare-requests/new` | REQ_F41111.4.1 | `PM.SPARE.CREATE` |
| 11.17 | Select Spare Item Interface | Dialog in 11.16 | REQ_F41111.4.1 | `PM.SPARE.CREATE` |
| 11.18 | Spare Reconciliation Report Interface | `/pm/spare-requests/reconciliation` | REQ_F41111.4.2 | `PM.SPARE.VIEW`; download needs `PM.SPARE.EXPORT` |

## 11.1 Equipment View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.1.1 | Equipment Filters (Input) | Equipment code, name, site and responsible team. | Find equipment. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.1.2 | Equipment Status (Dropdown) | Active, Out of Service, Retired or all; the default hides Retired. | Narrow equipment by state. | Enum | Listed states / All | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.1.3 | Equipment List (Table) | Code, name, site, responsible team, linked asset number, status tag, open order count and version; server sort and paging. | Review registered equipment. | Paged table | Current company and authorized data scope | REQ_IO_A11.1.1 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.1.4 | New / Edit / History (Button) | New opens 11.2, Edit opens 11.3, History opens 11.5; Edit is disabled with a reason for retired equipment or without permission. | Act on equipment. | Buttons | Matching PM.EQUIPMENT permission | REQ_IO_A11.1.3 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.1.5 | Retire (Button) | Confirmation states that the linked fixed asset is not disposed. Disabled with a reason naming the open orders or pending spare movements that block retirement. | Retire equipment. | Button + confirm | PM.EQUIPMENT.RETIRE; no open order or pending spare movement | REQ_IO_A11.1.3 | Developer | REQ_F41111.1.3 |
| REQ_IO_A11.1.6 | List State (Alert) | Distinguishes no equipment, no results and load failure with trace ID; retirement refusals list their blocking documents. | Explain an empty list or a refused action. | Alert | — | REQ_IO_A11.1.5 | Developer | REQ_F41111.1.1, REQ_F41111.1.3 |

## 11.2 Equipment Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.2.1 | Equipment Code and Name (Input) | Code must be unique within the company, including retired and deleted history; a duplicate is explained beside the field. | Identify the equipment. | Text | Code 1 to 40 characters; name 1 to 200 characters | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.2.2 | Site and Team (Dropdown) | Site from active locations and the responsible team. | Assign location and responsibility. | Enum | Active entries of the current company | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.2.3 | Initial Status (Dropdown) | Active or Out of Service. | Set the starting state. | Enum | Active / Out of Service | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.2.4 | Fixed Asset (Selection Dialog) | Optional; opens 11.4. The asset is verified by its owner and its book values are never changed. | Link equipment to an asset record. | Select dialog | Active assets of the current company | REQ_IO_A11.4.3 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.2.5 | Save Equipment (Button) | Validates locally and focuses the first error; success names the code and version. | Register the equipment. | Button | PM.EQUIPMENT.CREATE | REQ_IO_A11.2.1, REQ_IO_A11.2.2 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.2.6 | Validation Summary (Alert) | Lists field errors, a duplicate code, an asset that failed verification and server refusals with trace ID. | Explain why the equipment was not saved. | Alert | — | REQ_IO_A11.2.5 | Developer | REQ_F41111.1.1 |

## 11.3 Equipment Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.3.1 | Equipment Header (Panel) | Code, current version, status and last change; the code is read-only. | Show what is being revised. | Read-only panel | Not retired | REQ_IO_A11.1.3 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.3.2 | Revision Fields (Form) | Name, site, responsible team and status (Active or Out of Service), prefilled from the saved version. | Revise equipment details. | Form | Same rules as 11.2 | REQ_IO_A11.3.1 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.3.3 | Fixed Asset (Selection Dialog) | Change or clear the linked asset through 11.4; the change is verified by the asset owner. | Correct the asset link. | Select dialog | Active assets of the current company | REQ_IO_A11.4.3 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.3.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. No change is not reported as saved. | Save the revised equipment. | Button | PM.EQUIPMENT.EDIT | REQ_IO_A11.3.2, REQ_IO_A11.3.3 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.3.5 | Validation Summary (Alert) | Lists field errors, conflicts and server refusals; the first error is focused. | Explain why the revision was not saved. | Alert | — | REQ_IO_A11.3.4 | Developer | REQ_F41111.1.1 |

## 11.4 Select Fixed Asset Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.4.1 | Search (Input) | Keyword matching asset number or name. | Find an asset. | Text | Up to 80 characters | — | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.4.2 | Asset List (Table) | Asset number, name, category, status and equipment already linked to it. | Compare candidate assets. | Paged table | Current company; disposed assets excluded | REQ_IO_A11.4.1 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.4.3 | Select (Button) | Returns the chosen asset to the calling form; disabled until a row is selected. | Confirm the choice. | Button | One row | REQ_IO_A11.4.2 | Developer | REQ_F41111.1.1 |
| REQ_IO_A11.4.4 | Source State (Alert) | No matching assets, or the asset source is unavailable; the latter is never shown as an empty list. | Explain why nothing can be chosen. | Alert | — | REQ_IO_A11.4.2 | Developer | REQ_F41111.1.1 |

## 11.5 Equipment History Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.5.1 | Equipment Summary (Panel) | Code, name, site, status, linked asset and current availability. | Identify the equipment. | Panel | Current company and authorized data scope | REQ_IO_A11.1.3 | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.2 | History Period (Date Picker) | Event date range; a reversed range is explained and not sent. | Limit the history window. | Date range | From on or before To | — | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.3 | Maintenance Events (Table) | Ordered orders, inspections and status changes with date, order number, type and result. | Review what was done. | Paged table | Read-only | REQ_IO_A11.5.2 | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.4 | Downtime Intervals (Table) | Start, end, duration and cause of each downtime interval. | Review availability loss. | Table | Read-only | REQ_IO_A11.5.2 | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.5 | Source Cutoff (Panel) | Named asset and inventory cutoffs; a missing source is shown as unavailable rather than zero. | Show what data the history includes. | Panel | Read-only | REQ_IO_A11.5.3 | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.6 | Export History (Button) | Downloads the displayed frozen source set; permission is checked again at download. Disabled with a reason with no rows or after a failure. | Take the history to a spreadsheet. | Button | PM.HISTORY.EXPORT | REQ_IO_A11.5.3 | Developer | REQ_F41111.1.2 |
| REQ_IO_A11.5.7 | History State (Alert) | Distinguishes no events, incomplete sources, export success with row count and failure with trace ID. | Explain an empty, partial or failed result. | Alert | — | REQ_IO_A11.5.6 | Developer | REQ_F41111.1.2 |

## 11.6 Maintenance Plan View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.6.1 | Plan Filters (Input) | Plan number and equipment code. | Find plans. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.6.2 | Trigger and Status (Dropdown) | Trigger kind (calendar or meter) and status (Draft, Approved, Superseded). | Narrow plans. | Enum | Listed values / All | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.6.3 | Plan List (Table) | Plan number, version, equipment, trigger kind, interval or threshold with unit, timezone, effective range and status tag. | Review plan versions. | Paged table | Current company and authorized data scope | REQ_IO_A11.6.1 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.6.4 | New / Revise Plan (Button) | New opens 11.7; Revise opens 11.8. Disabled with a reason without permission. | Start plan maintenance. | Buttons | PM.PLAN.CREATE / PM.PLAN.EDIT | REQ_IO_A11.6.3 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.6.5 | List State (Alert) | Distinguishes no plans, no results and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A11.6.3 | Developer | REQ_F41111.2.1 |

## 11.7 Maintenance Plan Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.7.1 | Equipment (Selection Dialog) | Opens 11.10; retired equipment cannot be chosen. | Choose the maintained equipment. | Select dialog | Active or Out of Service equipment | REQ_IO_A11.10.3 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.7.2 | Trigger (Dropdown) | Calendar with interval and timezone, or meter with unit, threshold and interval. | Define when work is due. | Enum + decimal | Positive interval and threshold | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.7.3 | Effective Range (Date Picker) | Start date and optional end date. | Define when the plan applies. | Date range | End on or after start | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.7.4 | Checklist (Table) | One row per task with description and a required flag. | Define the work to perform. | Row form | 1 to 100 rows | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.7.5 | Save Plan (Button) | Validates locally and focuses the first error; an overlapping approved rule for the same trigger is a conflict naming that plan. | Save a new plan version. | Button | PM.PLAN.CREATE | REQ_IO_A11.7.2, REQ_IO_A11.7.4 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.7.6 | Validation Summary (Alert) | Lists field errors, overlap conflicts and server refusals with trace ID. | Explain why the plan was not saved. | Alert | — | REQ_IO_A11.7.5 | Developer | REQ_F41111.2.1 |

## 11.8 Maintenance Plan Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.8.1 | Current Version (Panel) | Plan number, current version, equipment and released orders generated from it. | Show what a revision affects. | Read-only panel | Current company | REQ_IO_A11.6.3 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.8.2 | Revision Fields (Form) | Trigger, interval, timezone, effective range and checklist prefilled from the current version. | Prepare the next plan version. | Form | Same rules as 11.7 | REQ_IO_A11.8.1 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.8.3 | Revision Note (Textarea) | Reason for the revision; a note states that only future occurrences are affected. | Record why the plan changed. | Text | 1 to 500 characters | — | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.8.4 | Save Revision (Button) | Saves a new version without changing released orders; a stale version offers a confirmed reload. | Save the revised plan. | Button | PM.PLAN.EDIT | REQ_IO_A11.8.2, REQ_IO_A11.8.3 | Developer | REQ_F41111.2.1 |
| REQ_IO_A11.8.5 | Revision Result (Alert) | Success names the new version; errors are listed and focused; no change is not reported as saved. | Explain the revision outcome. | Alert | — | REQ_IO_A11.8.4 | Developer | REQ_F41111.2.1 |

## 11.9 Due Maintenance View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.9.1 | Due Date (Date Picker) | Due date range in the plan timezone. | Limit occurrences by due date. | Date range | From on or before To | — | Developer | REQ_F41111.2.2 |
| REQ_IO_A11.9.2 | Occurrence Status (Dropdown) | Due, Order Created, Skipped or all. | Narrow occurrences. | Enum | Listed values / All | — | Developer | REQ_F41111.2.2 |
| REQ_IO_A11.9.3 | Due Occurrences (Table) | Equipment, plan and version, due key, due date or meter threshold, source reading with unit, linked order and status. | Review what is due. | Paged table | Current company and authorized data scope | REQ_IO_A11.9.1 | Developer | REQ_F41111.2.2 |
| REQ_IO_A11.9.4 | Row Selection (Checkbox) | Selects occurrences for generation; occurrences that already have an order cannot be selected and show why. | Choose occurrences to generate. | Checkbox | Due occurrences without an order | REQ_IO_A11.9.3 | Developer | REQ_F41111.2.3 |
| REQ_IO_A11.9.5 | Generate Orders (Button) | Generates one order per selected due key; disabled with a reason when nothing is selected or without permission. | Create preventive orders. | Button + confirm | PM.ORDER.GENERATE | REQ_IO_A11.9.4 | Developer | REQ_F41111.2.3 |
| REQ_IO_A11.9.6 | Generation Result (Alert) | Shows created, existing, skipped and failed counts with per-occurrence reasons; zero created is a warning, not a success. | Explain the generation outcome. | Alert | — | REQ_IO_A11.9.5 | Developer | REQ_F41111.2.3 |

## 11.10 Select Equipment Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.10.1 | Search (Input) | Keyword matching equipment code, name or site. | Find equipment. | Text | Up to 80 characters | — | Developer | REQ_F41111.2.1, REQ_F41111.3.1 |
| REQ_IO_A11.10.2 | Equipment List (Table) | Code, name, site, status and open order count; retired equipment is excluded. | Compare candidate equipment. | Paged table | Current company and authorized data scope | REQ_IO_A11.10.1 | Developer | REQ_F41111.2.1, REQ_F41111.3.1 |
| REQ_IO_A11.10.3 | Select (Button) | Returns the chosen equipment to the calling form; disabled until a row is selected. | Confirm the choice. | Button | One row | REQ_IO_A11.10.2 | Developer | REQ_F41111.2.1, REQ_F41111.3.1 |
| REQ_IO_A11.10.4 | Empty State (Alert) | No matching equipment, or loading failed with trace ID. | Explain why nothing can be chosen. | Alert | — | REQ_IO_A11.10.2 | Developer | REQ_F41111.2.1, REQ_F41111.3.1 |

## 11.11 Maintenance Order View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.11.1 | Order Filters (Input) | Order number, equipment code and assigned team. | Find orders. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.11.2 | Type and Status (Dropdown) | Type (corrective or preventive) and status (Draft, Pending Approval, Released, In Progress, Completed, Canceled). | Narrow orders. | Enum | Listed values / All | — | Developer | REQ_F41111.3.1, REQ_F41111.3.2 |
| REQ_IO_A11.11.3 | Planned Window (Date Picker) | Planned start date range; a reversed range is explained and not sent. | Limit orders by schedule. | Date range | From on or before To | — | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.11.4 | Order List (Table) | Order number, type, equipment, priority, assigned team, planned window, status tag and spare status (none, pending, confirmed). | Review maintenance orders. | Paged table | Current company and authorized data scope | REQ_IO_A11.11.1 | Developer | REQ_F41111.3.1, REQ_F41111.3.3 |
| REQ_IO_A11.11.5 | New / Edit / Open (Button) | New opens 11.12, Edit opens 11.13 for Draft orders, Open shows 11.14; disabled actions state the order status or missing permission. | Act on an order. | Buttons | Matching PM.ORDER permission | REQ_IO_A11.11.4 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.11.6 | List State (Alert) | Distinguishes no orders, no results and load failure with trace ID. | Explain an empty or failed list. | Alert | — | REQ_IO_A11.11.4 | Developer | REQ_F41111.3.1 |

## 11.12 Maintenance Order Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.12.1 | Equipment (Selection Dialog) | Opens 11.10; the chosen equipment and optional plan reference are frozen on the order. | Choose the maintained equipment. | Select dialog | Active or Out of Service equipment | REQ_IO_A11.10.3 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.2 | Type and Priority (Dropdown) | Corrective or preventive, and priority. | Classify the order. | Enum | Listed values | — | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.3 | Problem Description (Textarea) | Problem or work to perform. | Describe the job. | Text | 1 to 2000 characters | — | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.4 | Assigned Team (Dropdown) | Team responsible for the work. | Assign the work. | Enum | Active teams of the current company | — | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.5 | Planned Window (Date Picker) | Planned start and end; overlapping downtime on the same equipment is shown as a warning before release. | Schedule the work. | Date-time range | End after start | REQ_IO_A11.12.1 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.6 | Save Order (Button) | Saves a Draft and names the order number and version. | Create the order. | Button | PM.ORDER.CREATE | REQ_IO_A11.12.3, REQ_IO_A11.12.5 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.12.7 | Validation Summary (Alert) | Lists field errors, downtime conflicts and server refusals with trace ID; the first error is focused. | Explain why the order was not saved. | Alert | — | REQ_IO_A11.12.6 | Developer | REQ_F41111.3.1 |

## 11.13 Maintenance Order Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.13.1 | Order Header (Panel) | Order number, version, status, frozen equipment and plan reference. | Show what is being revised. | Read-only panel | Draft orders only | REQ_IO_A11.11.4 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.13.2 | Revision Fields (Form) | Priority, problem, assigned team and planned window prefilled from the saved order. | Revise the order. | Form | Same rules as 11.12 | REQ_IO_A11.13.1 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.13.3 | Downtime Conflict (Alert) | Lists other orders whose downtime overlaps the planned window on the same equipment. | Expose conflicts before release. | Alert | — | REQ_IO_A11.13.2 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.13.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload; a non-Draft order explains that it can no longer be edited. | Save the revised order. | Button | PM.ORDER.EDIT | REQ_IO_A11.13.2 | Developer | REQ_F41111.3.1 |
| REQ_IO_A11.13.5 | Validation Summary (Alert) | Lists field errors and server refusals; no change is not reported as saved. | Explain the revision outcome. | Alert | — | REQ_IO_A11.13.4 | Developer | REQ_F41111.3.1 |

## 11.14 Maintenance Order Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.14.1 | Order Summary (Panel) | Type, equipment, plan reference, priority, team, planned window, status, version and approval history. | Explain the saved order. | Panel | Current company and authorized data scope | REQ_IO_A11.11.4 | Developer | REQ_F41111.3.2 |
| REQ_IO_A11.14.2 | Submit / Start / Complete (Button) | Submit sends the Draft for approval; Start moves a Released order to In Progress; Complete is disabled with a reason while required checklist items or spare outcomes are open. | Move the order through its lifecycle. | Buttons + confirm | PM.ORDER.APPROVE / PM.ORDER.EXECUTE / PM.ORDER.COMPLETE | REQ_IO_A11.14.1 | Developer | REQ_F41111.3.2 |
| REQ_IO_A11.14.3 | Actuals (Form) | Labor duration, downtime start and end, cause, action taken and checklist results; negative durations and overlapping downtime are refused. Read-only after completion. | Record the work performed. | Form | In Progress orders only | REQ_IO_A11.14.2 | Developer | REQ_F41111.3.2 |
| REQ_IO_A11.14.4 | Cost and Outcome (Table) | Labor estimate, confirmed spare quantities from inventory and posted cost from finance in separate labeled columns; pending owner results are labeled pending. | Trace order costs and outcomes. | Table | Read-only | REQ_IO_A11.14.1 | Developer | REQ_F41111.3.3 |
| REQ_IO_A11.14.5 | Source Cutoff (Tag) | Shows the frozen source cutoff and whether the inventory and finance sources are complete or unavailable. | Show what data the costs include. | Tag | — | REQ_IO_A11.14.4 | Developer | REQ_F41111.3.3 |
| REQ_IO_A11.14.6 | Action Result (Alert) | Success, conflict, invalid state and failure messages with trace ID; a timeout reports an unknown outcome. | Explain the action outcome. | Alert | — | REQ_IO_A11.14.2 | Developer | REQ_F41111.3.2 |

## 11.15 Spare Request View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.15.1 | Request Filters (Input) | Request number, order number and item code. | Find spare requests. | Text | Current company; up to 80 characters each | — | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.15.2 | Request Status (Dropdown) | Open, Reserved, Partially Issued, Issued, Closed, Canceled or all. | Narrow requests. | Enum | Listed values / All | — | Developer | REQ_F41111.4.1, REQ_F41111.4.3 |
| REQ_IO_A11.15.3 | Request List (Table) | Request number, order, item, unit, requested, reserved, issued, returned and net consumed quantity, owner status and request status. | Review spare requests. | Paged table | Current company and authorized data scope | REQ_IO_A11.15.1 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.15.4 | Issue / Return (Button) | Sends an issue or return request to inventory with a permanent key; stock is shown as consumed or returned only after inventory confirms. Disabled with a reason for the wrong state or quantity. | Move spare parts. | Buttons + confirm | PM.SPARE.ISSUE / PM.SPARE.RETURN; returned not above issued | REQ_IO_A11.15.3 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.15.5 | Close / Cancel (Button) | Releases open reservations through inventory; a request with posted issues needs a return or a justified consumption reason before it can close. | End a spare request. | Button + confirm | PM.SPARE.ISSUE | REQ_IO_A11.15.3 | Developer | REQ_F41111.4.3 |
| REQ_IO_A11.15.6 | Action Result (Alert) | Shows changed, skipped, failed and pending counts with row reasons; a pending inventory response is labeled pending, not completed. | Explain the action outcome. | Alert | — | REQ_IO_A11.15.4, REQ_IO_A11.15.5 | Developer | REQ_F41111.4.1, REQ_F41111.4.3 |

## 11.16 Spare Request Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.16.1 | Maintenance Order (Input) | Order number of a Released or In Progress order; other states are refused with a reason. | Link the request to an order. | Text lookup | Released / In Progress orders of the current company | — | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.16.2 | Spare Lines (Table) | One row per item with unit and requested quantity; available quantity from inventory is shown, or unavailable when the source cannot answer. | Request spare parts. | Row form | 1 to 100 rows; positive quantities | REQ_IO_A11.16.3 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.16.3 | Item (Selection Dialog) | Opens 11.17 to add an item to the lines. | Choose spare items. | Select dialog | Active items of the current company | REQ_IO_A11.17.3 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.16.4 | Reserve on Save (Checkbox) | When checked, asks inventory to reserve the requested quantity after saving. | Hold stock for the order. | Checkbox | — | — | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.16.5 | Save Request (Button) | Saves the request with a permanent key; success names the request number and states whether the reservation is confirmed or pending. | Create the spare request. | Button | PM.SPARE.CREATE | REQ_IO_A11.16.1, REQ_IO_A11.16.2 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.16.6 | Validation Summary (Alert) | Lists line errors, refused reservations with reason and server failures with trace ID. | Explain why the request was not saved. | Alert | — | REQ_IO_A11.16.5 | Developer | REQ_F41111.4.1 |

## 11.17 Select Spare Item Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.17.1 | Search (Input) | Keyword matching item code or name. | Find a spare item. | Text | Up to 80 characters | — | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.17.2 | Item List (Table) | Item code, name, base unit and available quantity from inventory; inactive items are excluded. | Compare candidate items. | Paged table | Current company | REQ_IO_A11.17.1 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.17.3 | Select (Button) | Adds the chosen item to the request lines; disabled until a row is selected. | Confirm the choice. | Button | One or more rows | REQ_IO_A11.17.2 | Developer | REQ_F41111.4.1 |
| REQ_IO_A11.17.4 | Source State (Alert) | No matching items, or availability is unavailable; unavailable is never shown as zero stock. | Explain missing data. | Alert | — | REQ_IO_A11.17.2 | Developer | REQ_F41111.4.1 |

## 11.18 Spare Reconciliation Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A11.18.1 | Report Period (Date Picker) | Order date range; a reversed range is explained and not sent. | Set the reporting period. | Date range | From on or before To | — | Developer | REQ_F41111.4.2 |
| REQ_IO_A11.18.2 | Report Filters (Input) | Order number, equipment code and item code. | Narrow the reconciliation. | Text | Current company and authorized data scope | — | Developer | REQ_F41111.4.2 |
| REQ_IO_A11.18.3 | Reconciliation (Table) | Per order, item and unit: requested, reserved, issued, returned and net consumed quantity with inventory movement numbers; rows where net consumed differs from issued minus returned are flagged. | Reconcile spare demand and movements. | Paged table | Read-only | REQ_IO_A11.18.2 | Developer | REQ_F41111.4.2 |
| REQ_IO_A11.18.4 | Source Completeness (Tag) | Complete, or Unavailable naming the inventory source and its cutoff. | Warn about missing movement data. | Tag | — | REQ_IO_A11.18.3 | Developer | REQ_F41111.4.2 |
| REQ_IO_A11.18.5 | Export (Button) | Downloads the displayed frozen source set; permission is checked again at download. Disabled with a reason with no rows or after a failure. | Take the reconciliation to a spreadsheet. | Button | PM.SPARE.EXPORT | REQ_IO_A11.18.3 | Developer | REQ_F41111.4.2 |
| REQ_IO_A11.18.6 | Report State (Alert) | Distinguishes no data, unavailable source, export success with row count and failure with trace ID. | Explain the report outcome. | Alert | — | REQ_IO_A11.18.5 | Developer | REQ_F41111.4.2 |
