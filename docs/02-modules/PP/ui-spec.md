# PP — Planned interfaces

The interfaces below are planned for phase 2. None of them is implemented yet; no page, route or menu entry exists. SDS 4.2 shows a planned-interface wireframe for each of them. Interface numbers and REQ_IO item IDs are fixed here so that the SRS and SDS list the same interfaces; implementation may refine wording but must keep the numbering.

Design notes that remain valid for implementation:

- Every screen needs three-language labels, light and dark states, distinct zero / partial / failure / unknown-outcome messages, disabled-action reasons and accessible controls.
- A PP approval or completion is never shown as a stock posting. Stock quantities change only after inventory confirms a Posted movement; screens show "requested" until then.
- Requested, approved, issued, reversed, completed, accepted and Posted quantities are shown as separate measures.
- Out-of-scope or other-company identities are shown as "not found"; missing permission hides the action or shows a permission note.
- The released plan demand read (REQ_F4113.2.7) is an internal read without its own PP screen. The supply chain comparison screen that consumes it must label OwnerMissing, Partial, cursor cutoff and explicit empty buckets separately from zero demand, and must show that production plan demand is an overlay rather than additional sales demand.

## Interface list

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 3.1 | BOM List View Interface | `/pp/boms` | REQ_F4113.1.1, REQ_F4113.1.4, REQ_F4113.1.5, REQ_F4113.1.6 | `PP.BOM.VIEW` |
| 3.2 | BOM Create Interface | `/pp/boms/new` | REQ_F4113.1.2 | `PP.BOM.CREATE` |
| 3.3 | BOM Edit Interface | `/pp/boms/:id/edit` | REQ_F4113.1.3 | `PP.BOM.EDIT` |
| 3.4 | BOM Group View Interface | `/pp/bom-groups` | REQ_F4113.1.7, REQ_F4113.1.10 | `PP.BOM_GROUP.VIEW` |
| 3.5 | BOM Group Create Interface | `/pp/bom-groups/new` | REQ_F4113.1.8 | `PP.BOM_GROUP.CREATE` |
| 3.6 | BOM Group Edit Interface | `/pp/bom-groups/:id/edit` | REQ_F4113.1.9 | `PP.BOM_GROUP.EDIT` |
| 3.7 | Select BOM Interface | Dialog | REQ_F4113.1.1 | `PP.BOM.VIEW` |
| 3.8 | Production Plan View Interface | `/pp/plans` | REQ_F4113.2.1, REQ_F4113.2.4, REQ_F4113.2.5, REQ_F4113.2.6 | `PP.PLAN.VIEW` |
| 3.9 | Production Plan Create Interface | `/pp/plans/new` | REQ_F4113.2.2 | `PP.PLAN.CREATE` |
| 3.10 | Production Plan Edit Interface | `/pp/plans/:id/edit` | REQ_F4113.2.3 | `PP.PLAN.EDIT` |
| 3.11 | Select Production Plan Interface | Dialog | REQ_F4113.2.1 | `PP.PLAN.VIEW` |
| 3.12 | Material Requisition View Interface | `/pp/material-requisitions` | REQ_F4113.3.1, REQ_F4113.3.4, REQ_F4113.3.5, REQ_F4113.3.6 | `PP.REQUISITION.VIEW` |
| 3.13 | Material Requisition Create Interface | `/pp/material-requisitions/new` | REQ_F4113.3.2 | `PP.REQUISITION.CREATE` |
| 3.14 | Material Requisition Edit Interface | `/pp/material-requisitions/:id/edit` | REQ_F4113.3.3 | `PP.REQUISITION.EDIT` |
| 3.15 | Production Inbound View Interface | `/pp/completions` | REQ_F4113.4.1, REQ_F4113.4.4, REQ_F4113.4.5, REQ_F4113.4.6 | `PP.COMPLETION.VIEW` |
| 3.16 | Production Inbound Create Interface | `/pp/completions/new` | REQ_F4113.4.2 | `PP.COMPLETION.CREATE` |
| 3.17 | Production Inbound Edit Interface | `/pp/completions/:id/edit` | REQ_F4113.4.3 | `PP.COMPLETION.EDIT` |
| 3.18 | Production Routing View Interface | `/pp/routings` | REQ_F4113.5.1 | `PP.ROUTING.VIEW` |
| 3.19 | Production Routing Create Interface | `/pp/routings/new` | REQ_F4113.5.1 | `PP.ROUTING.CREATE` |
| 3.20 | Production Routing Edit Interface | `/pp/routings/:id/edit` | REQ_F4113.5.1 | `PP.ROUTING.EDIT` |
| 3.21 | Master Production Schedule View Interface | `/pp/mps-runs` | REQ_F4113.6.1 | `PP.MPS.VIEW` |
| 3.22 | Master Production Schedule Detail Interface | `/pp/mps-runs/:id` | REQ_F4113.6.1 | `PP.MPS.VIEW` |
| 3.23 | Material Requirements Planning View Interface | `/pp/mrp-runs` | REQ_F4113.7.1 | `PP.MRP.VIEW` |
| 3.24 | Material Requirements Planning Detail Interface | `/pp/mrp-runs/:id` | REQ_F4113.7.1 | `PP.MRP.VIEW` |
| 3.25 | Work Order View Interface | `/pp/work-orders` | REQ_F4113.8.1 | `PP.WORK_ORDER.VIEW` |
| 3.26 | Work Order Create Interface | `/pp/work-orders/new` | REQ_F4113.8.1 | `PP.WORK_ORDER.RELEASE` |
| 3.27 | Work Order Detail Interface | `/pp/work-orders/:id` | REQ_F4113.8.1 | `PP.WORK_ORDER.VIEW` |
| 3.28 | Select Work Order Interface | Dialog | REQ_F4113.8.1 | `PP.WORK_ORDER.VIEW` |
| 3.29 | Capacity Load Report Interface | `/pp/capacity` | REQ_F4113.9.1 | `PP.CAPACITY.VIEW` |
| 3.30 | Shop Floor Progress View Interface | `/pp/shop-floor-progress` | REQ_F4113.9.1 | `PP.SHOP_FLOOR.VIEW` |

## 3.1 BOM List View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.1.1 | BOM Filters (Input) | Parent item code or name (at most 100 characters), BOM group, site, state and effective date. Invalid input is explained beside the field and is not sent. | Find BOM revisions. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.1.2 | BOM List (Table) | Parent item, site, revision, effective dates, group, component count and state tag, with server sort and paging. No BOM yet, no filter result and load failure have separate messages. | Open a BOM revision. | Paged table | PP.BOM.VIEW | REQ_IO_A3.1.1 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.1.3 | BOM Detail (Panel) | Components with item, base-unit quantity, unit and scrap policy, plus approval history and where-used references. Deactivated items keep their saved code and name; an out-of-scope ID shows "not found". | Explain the saved revision. | Panel | PP.BOM.VIEW | REQ_IO_A3.1.2 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.1.4 | Approve (Button) | Pending revisions only. The confirmation names parent, site and effective dates; an overlapping approved revision or a component cycle is refused with the conflicting revision named. Approval posts no stock. | Make one revision effective. | Button + confirm | PP.BOM.APPROVE; Pending only | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.4 |
| REQ_IO_A3.1.5 | Reject (Button) | Pending revisions only; a reason of 1 to 500 characters is required. The prior approved revision stays effective. | Return a revision with a reason. | Button + dialog | PP.BOM.REJECT; Pending only | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.5 |
| REQ_IO_A3.1.6 | Delete (Button) | Unreferenced drafts only. Disabled with the reason when the revision is approved or used by a plan or work order. | Remove an unused draft. | Button + confirm | PP.BOM.DELETE; Draft only | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.6 |
| REQ_IO_A3.1.7 | Action Result (Alert) | Success names the BOM and revision; a refusal shows its reason; a stale version offers a reload; a server failure shows a trace ID; a timeout says the outcome is unknown and re-reads the detail. | Report the action outcome. | Alert | All row actions | REQ_IO_A3.1.4 | Developer | REQ_F4113.1.4, REQ_F4113.1.5, REQ_F4113.1.6 |

## 3.2 BOM Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.2.1 | Parent Item (Selection Dialog) | Active items of the current company, searched by code or name. Changing the parent after lines are entered asks for confirmation first. | Choose the produced item. | Select dialog | Current company; active items | — | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.2 | BOM Header (Form) | Site, revision label, effective from and to dates, optional BOM group and base output quantity. The end date cannot be earlier than the start date. | Define the revision scope. | Form | Output quantity positive, six decimal places | REQ_IO_A3.2.1 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.3 | Component Lines (Table) | Item, quantity per output in base units, unit and scrap percentage. A duplicate component or a component equal to the parent is flagged on its line. | Enter the components. | Editable table | 1 to 1000 lines; positive quantities | REQ_IO_A3.2.1 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.4 | Save Draft (Button) | Disabled with the reason until a parent and one line exist. A direct or indirect cycle is refused with the item path shown. Success names the new draft revision. | Save a draft BOM. | Button | PP.BOM.CREATE | REQ_IO_A3.2.2, REQ_IO_A3.2.3 | Developer | REQ_F4113.1.2 |
| REQ_IO_A3.2.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent while local errors remain. | Explain why the draft cannot be saved. | Alert | Shown on save | REQ_IO_A3.2.4 | Developer | REQ_F4113.1.2 |

## 3.3 BOM Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.3.1 | Not Editable (Alert) | An approved, pending or referenced revision shows its state and that a new revision must be created instead; no form is shown. | Prevent edits the server would refuse. | Alert | Non-draft revisions | — | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.3.2 | Saved Parent (Panel) | Parent item, site and revision shown read-only. | Keep the revision tied to its parent. | Read-only panel | Draft only | REQ_IO_A3.1.3 | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.3.3 | BOM Header (Form) | Effective dates, BOM group and base output quantity can be changed. | Correct the revision scope. | Form | Draft only | REQ_IO_A3.3.2 | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.3.4 | Component Lines (Table) | Saved components appear first and can be changed, removed or added with the same checks as on create. | Correct the components. | Editable table | 1 to 1000 lines | REQ_IO_A3.3.2 | Developer | REQ_F4113.1.3 |
| REQ_IO_A3.3.5 | Save Changes (Button) | Sends the loaded version. A stale version offers a confirmed reload; local errors are focused without a request; success names the revision. | Save the corrected draft. | Button | PP.BOM.EDIT; matching version | REQ_IO_A3.3.3, REQ_IO_A3.3.4 | Developer | REQ_F4113.1.3 |

## 3.4 BOM Group View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.4.1 | Group Filters (Input) | Code or name keyword (at most 100 characters) and status. | Find BOM groups. | Text / dropdown | Current company | — | Developer | REQ_F4113.1.7 |
| REQ_IO_A3.4.2 | Group List (Table) | Code, name, active member count and status, with paging. No group yet, no filter result and load failure have separate messages. | Open a group. | Paged table | PP.BOM_GROUP.VIEW | REQ_IO_A3.4.1 | Developer | REQ_F4113.1.7 |
| REQ_IO_A3.4.3 | Group Members (Panel) | Active member BOMs and historical references. A note states that grouping does not change any quantity. | Show what the group classifies. | Panel | PP.BOM_GROUP.VIEW | REQ_IO_A3.4.2 | Developer | REQ_F4113.1.7 |
| REQ_IO_A3.4.4 | Delete Group (Button) | Unused groups only. A referenced group is refused with the reason and the number of references; history is kept. | Remove an unused group. | Button + confirm | PP.BOM_GROUP.DELETE | REQ_IO_A3.4.3 | Developer | REQ_F4113.1.10 |
| REQ_IO_A3.4.5 | Action Result (Alert) | Success names the deleted group; a refusal, stale version or server failure (with trace ID) is explained. | Report the outcome. | Alert | Delete action | REQ_IO_A3.4.4 | Developer | REQ_F4113.1.10 |

## 3.5 BOM Group Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.5.1 | Group Code (Input) | Required code, unique in the company including deleted codes. A duplicate is shown beside the field. | Identify the group. | Text | 1 to 30 characters, no invisible characters | — | Developer | REQ_F4113.1.8 |
| REQ_IO_A3.5.2 | Group Name (Input) | Required display name. | Describe the group. | Text | 1 to 100 characters | — | Developer | REQ_F4113.1.8 |
| REQ_IO_A3.5.3 | Save (Button) | Disabled while saving. Success names the new group and returns to the list. | Create the group. | Button | PP.BOM_GROUP.CREATE | REQ_IO_A3.5.1, REQ_IO_A3.5.2 | Developer | REQ_F4113.1.8 |
| REQ_IO_A3.5.4 | Validation Message (Alert) | Lists missing or invalid fields and focuses the first one; nothing is sent. | Explain why the group cannot be saved. | Alert | Shown on save | REQ_IO_A3.5.3 | Developer | REQ_F4113.1.8 |

## 3.6 BOM Group Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.6.1 | Group Code (Panel) | Saved code shown read-only. | Identify the edited group. | Read-only text | Saved group | — | Developer | REQ_F4113.1.9 |
| REQ_IO_A3.6.2 | Group Name (Input) | Editable display name. | Correct the name. | Text | 1 to 100 characters | REQ_IO_A3.6.1 | Developer | REQ_F4113.1.9 |
| REQ_IO_A3.6.3 | Reclassification Notice (Alert) | States that changing the group does not alter saved production snapshots. | Set the right expectation. | Alert | Always shown | — | Developer | REQ_F4113.1.9 |
| REQ_IO_A3.6.4 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the group. | Save the group. | Button | PP.BOM_GROUP.EDIT; matching version | REQ_IO_A3.6.2 | Developer | REQ_F4113.1.9 |

## 3.7 Select BOM Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.7.1 | Search (Input) | Parent item or revision keyword; the parent and site are preset by the calling screen. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.7.2 | Approved Revisions (Table) | Only approved revisions effective on the required date for the site, with revision, effective dates and component count. | Choose a valid revision. | Paged table | PP.BOM.VIEW; approved only | REQ_IO_A3.7.1 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.7.3 | Select (Button) | Disabled until a row is chosen; returns the revision to the calling screen. | Confirm the choice. | Button | One row | REQ_IO_A3.7.2 | Developer | REQ_F4113.1.1 |
| REQ_IO_A3.7.4 | No Revision (Alert) | Explains that no approved revision is effective on that date; drafts are never offered. | Explain an empty result. | Alert | Empty result | REQ_IO_A3.7.2 | Developer | REQ_F4113.1.1 |

## 3.8 Production Plan View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.8.1 | Plan Filters (Input) | Plan number, site, state, required date range and demand source (Manual, MPS, MRP). A reversed date range is explained and not sent. | Find plans. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.8.2 | Plan List (Table) | Number, plan date, site, line count and state tag, with server sort and paging. Empty, no-result and load-failed messages differ. | Open a plan. | Paged table | PP.PLAN.VIEW | REQ_IO_A3.8.1 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.8.3 | Plan Detail (Panel) | Lines with demand source, item, base-unit quantity, required date, BOM and routing revisions and released quantity, plus approval history. A note states that a plan is not stock. | Explain the saved plan. | Panel | PP.PLAN.VIEW | REQ_IO_A3.8.2 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.8.4 | Approve (Button) | Pending plans only. The confirmation says approval freezes demand, BOM and routing snapshots and creates no stock movement or journal entry. | Approve a plan. | Button + confirm | PP.PLAN.APPROVE; Pending only | REQ_IO_A3.8.3 | Developer | REQ_F4113.2.4 |
| REQ_IO_A3.8.5 | Reject (Button) | Pending plans only; a reason of 1 to 500 characters is required. No work order is created. | Return a plan with a reason. | Button + dialog | PP.PLAN.REJECT; Pending only | REQ_IO_A3.8.3 | Developer | REQ_F4113.2.5 |
| REQ_IO_A3.8.6 | Delete (Button) | Unreferenced drafts only. Disabled with the reason for approved or released plans, which keep their history and use explicit cancellation. | Remove an unused draft. | Button + confirm | PP.PLAN.DELETE; Draft only | REQ_IO_A3.8.3 | Developer | REQ_F4113.2.6 |
| REQ_IO_A3.8.7 | Action Result (Alert) | Success names the plan; refusals, stale versions, server failures with trace ID and unknown timeout outcomes are explained separately. | Report the outcome. | Alert | All row actions | REQ_IO_A3.8.4 | Developer | REQ_F4113.2.4, REQ_F4113.2.5, REQ_F4113.2.6 |

## 3.9 Production Plan Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.9.1 | Plan Header (Form) | Site, plan date and remark. One plan covers one company and one site. | Define the plan scope. | Form | Authorized sites; valid date | — | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.9.2 | Plan Lines (Table) | Item, base-unit quantity, required date, BOM revision and routing revision for each line. | Enter planned demand. | Editable table | Positive quantity, six decimal places | REQ_IO_A3.9.1 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.9.3 | BOM Revision (Selection Dialog) | Opens the BOM selection dialog filtered by line item, site and required date; only approved effective revisions can be chosen. | Choose a valid BOM revision. | Select dialog | Approved and effective | REQ_IO_A3.7.2 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.9.4 | Save Draft (Button) | Disabled with the reason until the header and one line are valid. A duplicate manual or planning source key is refused with the existing plan named. | Save a draft plan. | Button | PP.PLAN.CREATE | REQ_IO_A3.9.2 | Developer | REQ_F4113.2.2 |
| REQ_IO_A3.9.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent. | Explain why the plan cannot be saved. | Alert | Shown on save | REQ_IO_A3.9.4 | Developer | REQ_F4113.2.2 |

## 3.10 Production Plan Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.10.1 | Not Editable (Alert) | A released or consumed plan shows its state and that revision or cancellation is required; no form is shown. | Prevent edits the server would refuse. | Alert | Non-draft plans | — | Developer | REQ_F4113.2.3 |
| REQ_IO_A3.10.2 | Plan Header (Form) | Plan date and remark can be changed; the site is read-only. | Correct the plan header. | Form | Draft only | — | Developer | REQ_F4113.2.3 |
| REQ_IO_A3.10.3 | Plan Lines (Table) | Saved lines appear first and can be changed with the same checks as on create. | Correct planned demand. | Editable table | Draft only | REQ_IO_A3.10.2 | Developer | REQ_F4113.2.3 |
| REQ_IO_A3.10.4 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload while keeping typed values visible. Success names the plan. | Save the corrected draft. | Button | PP.PLAN.EDIT; matching version | REQ_IO_A3.10.3 | Developer | REQ_F4113.2.3 |

## 3.11 Select Production Plan Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.11.1 | Search (Input) | Plan number or item keyword, with site preset by the calling screen. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.11.2 | Approved Plan Lines (Table) | Approved plan lines with item, required date, planned quantity and open quantity not yet released. | Choose a plan line. | Paged table | PP.PLAN.VIEW; open quantity above zero | REQ_IO_A3.11.1 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.11.3 | Select (Button) | Disabled until a row is chosen; returns the line to the calling screen. | Confirm the choice. | Button | One row | REQ_IO_A3.11.2 | Developer | REQ_F4113.2.1 |
| REQ_IO_A3.11.4 | No Plan (Alert) | Explains that no approved plan line has open quantity for the filter. | Explain an empty result. | Alert | Empty result | REQ_IO_A3.11.2 | Developer | REQ_F4113.2.1 |

## 3.12 Material Requisition View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.12.1 | Requisition Filters (Input) | Requisition number, work order number, state and date range. Invalid input is explained and not sent. | Find requisitions. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.12.2 | Requisition List (Table) | Number, date, work order, warehouse, line count and state tag, with paging. Empty, no-result and load-failed messages differ. | Open a requisition. | Paged table | PP.REQUISITION.VIEW | REQ_IO_A3.12.1 | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.12.3 | Requisition Detail (Panel) | Per line requested, reserved, Posted issued, reversed and open quantities, which reconcile by source line, plus confirmed inventory movement references. | Explain issue progress. | Panel | PP.REQUISITION.VIEW | REQ_IO_A3.12.2 | Developer | REQ_F4113.3.1 |
| REQ_IO_A3.12.4 | Approve (Button) | Pending only. The confirmation says approval requests an inventory issue and that stock decreases only after inventory confirms the Posted movement. | Authorize the issue request. | Button + confirm | PP.REQUISITION.APPROVE; Pending only | REQ_IO_A3.12.3 | Developer | REQ_F4113.3.4 |
| REQ_IO_A3.12.5 | Reject (Button) | Pending only; a reason of 1 to 500 characters is required. Work-order demand is kept and no issue is requested. | Return a requisition with a reason. | Button + dialog | PP.REQUISITION.REJECT; Pending only | REQ_IO_A3.12.3 | Developer | REQ_F4113.3.5 |
| REQ_IO_A3.12.6 | Delete (Button) | Unissued drafts only. Disabled with the reason when any confirmed movement is linked. | Remove an unused draft. | Button + confirm | PP.REQUISITION.DELETE; Draft only | REQ_IO_A3.12.3 | Developer | REQ_F4113.3.6 |
| REQ_IO_A3.12.7 | Action Result (Alert) | Distinguishes success, partial confirmation with per-line reasons, refusal, stale version, server failure with trace ID and unknown outcome. | Report the outcome. | Alert | All row actions | REQ_IO_A3.12.4 | Developer | REQ_F4113.3.4, REQ_F4113.3.5, REQ_F4113.3.6 |

## 3.13 Material Requisition Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.13.1 | Work Order (Selection Dialog) | Opens the work order selection dialog; changing the work order after lines are filled asks first. | Choose the work order to supply. | Select dialog | Released work orders | REQ_IO_A3.28.2 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.13.2 | Requisition Header (Form) | Warehouse and requisition date. | Define where material is issued from. | Form | Authorized warehouses | REQ_IO_A3.13.1 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.13.3 | Requisition Lines (Table) | Prefilled from the frozen work-order BOM: component, unit, required, already requested and quantity to request. Units cannot be changed. | Enter quantities to request. | Editable table | Positive quantity, six decimal places | REQ_IO_A3.13.1 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.13.4 | Save Draft (Button) | A repeated request returns the existing requisition and says that no duplicate was created. Success names the new requisition. | Save a draft requisition. | Button | PP.REQUISITION.CREATE | REQ_IO_A3.13.2, REQ_IO_A3.13.3 | Developer | REQ_F4113.3.2 |
| REQ_IO_A3.13.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent. | Explain why the requisition cannot be saved. | Alert | Shown on save | REQ_IO_A3.13.4 | Developer | REQ_F4113.3.2 |

## 3.14 Material Requisition Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.14.1 | Not Editable (Alert) | A non-draft requisition shows its state and that only a draft can be edited; no form is shown. | Prevent edits the server would refuse. | Alert | Non-draft requisitions | — | Developer | REQ_F4113.3.3 |
| REQ_IO_A3.14.2 | Saved Work Order (Panel) | Work order number, output item and warehouse shown read-only. | Keep the requisition tied to its source. | Read-only panel | Draft only | — | Developer | REQ_F4113.3.3 |
| REQ_IO_A3.14.3 | Requisition Lines (Table) | Issued lines are read-only. A quantity above the approved variance is flagged as needing explicit approval. | Correct requested quantities. | Editable table | Draft only | REQ_IO_A3.14.2 | Developer | REQ_F4113.3.3 |
| REQ_IO_A3.14.4 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the requisition. | Save the corrected draft. | Button | PP.REQUISITION.EDIT; matching version | REQ_IO_A3.14.3 | Developer | REQ_F4113.3.3 |

## 3.15 Production Inbound View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.15.1 | Inbound Filters (Input) | Document number, work order number, state and date range. Invalid input is explained and not sent. | Find inbound requests. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.15.2 | Inbound List (Table) | Number, date, work order, output item, warehouse and state tag, with paging. Empty, no-result and load-failed messages differ. | Open an inbound request. | Paged table | PP.COMPLETION.VIEW | REQ_IO_A3.15.1 | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.15.3 | Inbound Detail (Panel) | Completed, accepted, rejected, Posted received and reversed quantities shown separately, with confirmed inventory receipt references. | Explain receipt progress. | Panel | PP.COMPLETION.VIEW | REQ_IO_A3.15.2 | Developer | REQ_F4113.4.1 |
| REQ_IO_A3.15.4 | Approve (Button) | Pending only. The confirmation says approval sends one inventory receipt request and that stock rises only after inventory confirms the Posted receipt. | Authorize the receipt request. | Button + confirm | PP.COMPLETION.APPROVE; Pending only | REQ_IO_A3.15.3 | Developer | REQ_F4113.4.4 |
| REQ_IO_A3.15.5 | Reject (Button) | Pending only; a reason of 1 to 500 characters is required. No receipt is requested. | Return a request with a reason. | Button + dialog | PP.COMPLETION.REJECT; Pending only | REQ_IO_A3.15.3 | Developer | REQ_F4113.4.5 |
| REQ_IO_A3.15.6 | Delete (Button) | Unposted drafts only. Disabled for posted requests with the reason that corrections use reversal. | Remove an unused draft. | Button + confirm | PP.COMPLETION.DELETE; Draft only | REQ_IO_A3.15.3 | Developer | REQ_F4113.4.6 |
| REQ_IO_A3.15.7 | Action Result (Alert) | Distinguishes success, refusal, stale version, server failure with trace ID and unknown outcome, which is re-read before any retry. | Report the outcome. | Alert | All row actions | REQ_IO_A3.15.4 | Developer | REQ_F4113.4.4, REQ_F4113.4.5, REQ_F4113.4.6 |

## 3.16 Production Inbound Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.16.1 | Work Order (Selection Dialog) | Opens the work order selection dialog showing released orders with remaining output. | Choose the completed work order. | Select dialog | Released work orders | REQ_IO_A3.28.2 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.16.2 | Inbound Header (Form) | Receiving warehouse and completion date. | Define where output is received. | Form | Authorized warehouses | REQ_IO_A3.16.1 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.16.3 | Output Lines (Table) | Output item, completed, accepted and rejected base-unit quantities, with remaining order quantity shown. Quantities above the authorized overproduction limit are flagged. | Enter completed output. | Editable table | Positive accepted quantity, six decimal places | REQ_IO_A3.16.1 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.16.4 | Save Draft (Button) | Disabled with the reason until a work order and one valid line exist. Success names the new request. | Save a draft inbound request. | Button | PP.COMPLETION.CREATE | REQ_IO_A3.16.2, REQ_IO_A3.16.3 | Developer | REQ_F4113.4.2 |
| REQ_IO_A3.16.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent. | Explain why the request cannot be saved. | Alert | Shown on save | REQ_IO_A3.16.4 | Developer | REQ_F4113.4.2 |

## 3.17 Production Inbound Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.17.1 | Not Editable (Alert) | A request with a confirmed receipt or quality disposition shows its state and that it cannot be changed. | Prevent edits the server would refuse. | Alert | Non-draft requests | — | Developer | REQ_F4113.4.3 |
| REQ_IO_A3.17.2 | Saved Work Order (Panel) | Work order number, output item and warehouse shown read-only. | Keep the request tied to its source. | Read-only panel | Draft only | — | Developer | REQ_F4113.4.3 |
| REQ_IO_A3.17.3 | Output Lines (Table) | Completed, accepted and rejected quantities can be revised with the same checks as on create. | Correct reported output. | Editable table | Draft only | REQ_IO_A3.17.2 | Developer | REQ_F4113.4.3 |
| REQ_IO_A3.17.4 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the request. | Save the corrected draft. | Button | PP.COMPLETION.EDIT; matching version | REQ_IO_A3.17.3 | Developer | REQ_F4113.4.3 |

## 3.18 Production Routing View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.18.1 | Routing Filters (Input) | Item, site, state and effective date. | Find routing revisions. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.18.2 | Routing List (Table) | Item, site, revision, effective dates, operation count and state tag, with paging. Empty, no-result and load-failed messages differ. | Open a routing. | Paged table | PP.ROUTING.VIEW | REQ_IO_A3.18.1 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.18.3 | Operations (Panel) | Ordered operations with sequence, work center, standard duration and capacity unit, plus approval history and references. | Explain the routing. | Panel | PP.ROUTING.VIEW | REQ_IO_A3.18.2 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.18.4 | Approve (Button) | Pending revisions only. Overlapping effective dates for the same item and site are refused with the conflicting revision named. | Make a routing revision effective. | Button + confirm | PP.ROUTING.APPROVE; Pending only | REQ_IO_A3.18.3 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.18.5 | Action Result (Alert) | Success names the revision; refusal, stale version and server failure with trace ID are explained. | Report the outcome. | Alert | Approve action | REQ_IO_A3.18.4 | Developer | REQ_F4113.5.1 |

## 3.19 Production Routing Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.19.1 | Routing Header (Form) | Item, site, revision label and effective from and to dates. | Define the routing scope. | Form | Active item; end date not before start date | — | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.19.2 | Operation Lines (Table) | Sequence, work center, standard duration and capacity unit per operation. Duplicate sequence numbers are flagged. | Enter the operations. | Editable table | 1 to 200 operations; positive duration | REQ_IO_A3.19.1 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.19.3 | Work Center (Dropdown) | Active work centers of the selected site. | Choose where an operation runs. | Dropdown | Active work centers | REQ_IO_A3.19.2 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.19.4 | Save Draft (Button) | Disabled with the reason until the header and one operation are valid. Success names the new draft revision. | Save a draft routing. | Button | PP.ROUTING.CREATE | REQ_IO_A3.19.1, REQ_IO_A3.19.2 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.19.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent. | Explain why the routing cannot be saved. | Alert | Shown on save | REQ_IO_A3.19.4 | Developer | REQ_F4113.5.1 |

## 3.20 Production Routing Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.20.1 | Not Editable (Alert) | An approved or referenced revision shows its state and that a new revision must be created; no form is shown. | Prevent edits the server would refuse. | Alert | Non-draft revisions | — | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.20.2 | Routing Header (Form) | Effective dates can be changed; item, site and revision are read-only. | Correct the routing scope. | Form | Draft only | — | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.20.3 | Operation Lines (Table) | Saved operations appear in sequence and can be changed with the same checks as on create. | Correct the operations. | Editable table | Draft only | REQ_IO_A3.20.2 | Developer | REQ_F4113.5.1 |
| REQ_IO_A3.20.4 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the revision. | Save the corrected draft. | Button | PP.ROUTING.EDIT; matching version | REQ_IO_A3.20.3 | Developer | REQ_F4113.5.1 |

## 3.21 Master Production Schedule View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.21.1 | Run Filters (Input) | Site, horizon start date range and run state. | Find schedule runs. | Dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.21.2 | Run List (Table) | Run number, site, planning horizon, demand and supply cutoffs, completeness tag, run by and run time. Empty and load-failed messages differ. | Open a schedule run. | Paged table | PP.MPS.VIEW | REQ_IO_A3.21.1 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.21.3 | Run Schedule (Button) | Opens a dialog for site and horizon start and end dates. The confirmation says the run freezes sales demand and available supply at their cutoffs. | Start a new schedule run. | Button + dialog | PP.MPS.RUN; horizon end after start | — | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.21.4 | Source Status (Tag) | Complete, Partial or Unavailable for each source with its reason. An absent source is shown as unavailable, never as zero demand. | Show how reliable a run is. | Tag | Per run | REQ_IO_A3.21.2 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.21.5 | Run Result (Alert) | Success names the run; partial sources, refusal, server failure with trace ID and unknown timeout outcome are explained separately. | Report the run outcome. | Alert | Run action | REQ_IO_A3.21.3 | Developer | REQ_F4113.6.1 |

## 3.22 Master Production Schedule Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.22.1 | Run Header (Panel) | Site, planning horizon, owner cutoffs per source, completeness and run audit. | Explain what the run used. | Panel | PP.MPS.VIEW | REQ_IO_A3.21.2 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.22.2 | Period Filter (Dropdown) | Item and period range within the horizon. | Focus the schedule. | Dropdown | Within horizon | REQ_IO_A3.22.1 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.22.3 | Schedule Grid (Table) | Item by period with demand, available supply and scheduled quantity, shown with exact decimals. | Review the schedule. | Table | PP.MPS.VIEW | REQ_IO_A3.22.2 | Developer | REQ_F4113.6.1 |
| REQ_IO_A3.22.4 | Unavailable Source (Alert) | Names each missing or incomplete source and states that its figures are not zero. | Prevent misreading missing data. | Alert | Partial or unavailable runs | REQ_IO_A3.22.1 | Developer | REQ_F4113.6.1 |

## 3.23 Material Requirements Planning View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.23.1 | Run Filters (Input) | Site, run date range and run state. | Find planning runs. | Dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.23.2 | Run List (Table) | Run number, site, horizon, inventory and supply cutoffs, shortage count, completeness tag, run by and run time. Empty and load-failed messages differ. | Open a planning run. | Paged table | PP.MRP.VIEW | REQ_IO_A3.23.1 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.23.3 | Run Planning (Button) | Opens a dialog for site and horizon. The confirmation says the run freezes demand, inventory availability and committed supply once. | Start a new planning run. | Button + dialog | PP.MRP.RUN | — | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.23.4 | Source Status (Tag) | Complete, Partial or Unavailable for each source with its reason; missing data is never treated as zero. | Show how reliable a run is. | Tag | Per run | REQ_IO_A3.23.2 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.23.5 | Run Result (Alert) | Success names the run; a BOM cycle, partial sources, server failure with trace ID and unknown timeout outcome are explained separately. | Report the run outcome. | Alert | Run action | REQ_IO_A3.23.3 | Developer | REQ_F4113.7.1 |

## 3.24 Material Requirements Planning Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.24.1 | Run Header (Panel) | BOM revisions used, inventory and committed supply cutoffs, completeness and run audit. | Explain what the run used. | Panel | PP.MRP.VIEW | REQ_IO_A3.23.2 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.24.2 | Net Requirements (Table) | Item and period with gross requirement, available stock, committed supply, net requirement and shortage. | Review material needs. | Paged table | PP.MRP.VIEW | REQ_IO_A3.24.1 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.24.3 | Pegging (Panel) | For a selected requirement, the demand lines and BOM revision that each proposed quantity covers. | Trace why a quantity is proposed. | Panel | Selected row | REQ_IO_A3.24.2 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.24.4 | Proposals (Table) | Proposed purchase and work orders with item, quantity, due date and source, labeled as proposed until the owning module confirms them. | Review proposed supply. | Table | PP.MRP.VIEW | REQ_IO_A3.24.2 | Developer | REQ_F4113.7.1 |
| REQ_IO_A3.24.5 | Shortage (Alert) | Summarizes the number of short items and names unavailable sources that make the result incomplete. | Highlight unmet demand. | Alert | Runs with shortage or missing source | REQ_IO_A3.24.2 | Developer | REQ_F4113.7.1 |

## 3.25 Work Order View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.25.1 | Work Order Filters (Input) | Work order number, item, site, state and due date range. | Find work orders. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.25.2 | Work Order List (Table) | Number, item, site, released, issued, completed, accepted and Posted quantities and state tag, with paging. | Track work orders. | Paged table | PP.WORK_ORDER.VIEW | REQ_IO_A3.25.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.25.3 | Release from Plan (Button) | Opens the work order create screen; hidden without release permission. | Start a release. | Button | PP.WORK_ORDER.RELEASE | — | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.25.4 | List Message (Alert) | No work order yet, no filter result and load failure with trace ID have separate messages. | Explain an empty or failed list. | Alert | List states | REQ_IO_A3.25.2 | Developer | REQ_F4113.8.1 |

## 3.26 Work Order Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.26.1 | Plan Line (Selection Dialog) | Opens the production plan selection dialog showing approved lines with open quantity. | Choose what to release. | Select dialog | Approved plan lines | REQ_IO_A3.11.2 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.26.2 | Release Form (Form) | Quantity to release, start and due dates; the frozen BOM and routing revisions are shown read-only. | Define the work order. | Form | Quantity positive and not above open quantity | REQ_IO_A3.26.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.26.3 | Release (Button) | Disabled with the reason until a plan line and valid quantity exist. A repeated release returns the existing work order and says that no second order was created. | Release the work order. | Button + confirm | PP.WORK_ORDER.RELEASE | REQ_IO_A3.26.2 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.26.4 | Validation Message (Alert) | Lists field errors and server refusals such as an expired revision; a timeout says the outcome is unknown and re-reads by the release key. | Explain why release failed. | Alert | Shown on release | REQ_IO_A3.26.3 | Developer | REQ_F4113.8.1 |

## 3.27 Work Order Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.27.1 | Work Order Header (Panel) | Number, item, site, dates, state and frozen plan, BOM and routing revisions. | Explain the released order. | Panel | PP.WORK_ORDER.VIEW | REQ_IO_A3.25.2 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.27.2 | Quantity Reconciliation (Table) | Per component and output, requested, issued, completed, accepted and Posted quantities; lines that do not reconcile are flagged with a reason. | Check progress against stock. | Table | PP.WORK_ORDER.VIEW | REQ_IO_A3.27.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.27.3 | Related Documents (Link) | Material requisitions and production inbound requests of this order; shown as plain text without view permission. | Navigate to source documents. | Links | Per document permission | REQ_IO_A3.27.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.27.4 | Cancel Work Order (Button) | Requires a reason. The confirmation states that Posted movements are not erased and must be reversed separately; disabled with the reason when the order is closed. | Stop an order without losing history. | Button + dialog | PP.WORK_ORDER.RELEASE; open orders | REQ_IO_A3.27.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.27.5 | Action Result (Alert) | Success, refusal, stale version, server failure with trace ID and unknown outcome are explained separately. | Report the outcome. | Alert | Cancel action | REQ_IO_A3.27.4 | Developer | REQ_F4113.8.1 |

## 3.28 Select Work Order Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.28.1 | Search (Input) | Work order number or item keyword, with site preset by the calling screen. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.28.2 | Released Work Orders (Table) | Released orders with item, due date, released quantity and remaining quantity for the calling purpose. | Choose a work order. | Paged table | PP.WORK_ORDER.VIEW; released only | REQ_IO_A3.28.1 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.28.3 | Select (Button) | Disabled until a row is chosen; returns the order to the calling screen. | Confirm the choice. | Button | One row | REQ_IO_A3.28.2 | Developer | REQ_F4113.8.1 |
| REQ_IO_A3.28.4 | No Work Order (Alert) | Explains that no released work order matches the filter. | Explain an empty result. | Alert | Empty result | REQ_IO_A3.28.2 | Developer | REQ_F4113.8.1 |

## 3.29 Capacity Load Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.29.1 | Report Filters (Input) | Site, work center, date range and period granularity. A reversed range is explained and not sent. | Choose the load window. | Dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.29.2 | Load Chart (Chart) | Scheduled load against available capacity per period from the versioned work center calendar. | See load at a glance. | Chart | PP.CAPACITY.VIEW | REQ_IO_A3.29.1 | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.29.3 | Load Table (Table) | Work center, period, available capacity, scheduled load and load percentage, matching the chart. | Read exact figures. | Table | PP.CAPACITY.VIEW | REQ_IO_A3.29.1 | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.29.4 | Overload (Tag) | Marks periods where scheduled load exceeds available capacity. | Highlight bottlenecks. | Tag | Load above 100 percent | REQ_IO_A3.29.3 | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.29.5 | Report Message (Alert) | No scheduled load, missing calendar and load failure with trace ID have separate messages. | Explain an empty or failed report. | Alert | Report states | REQ_IO_A3.29.1 | Developer | REQ_F4113.9.1 |

## 3.30 Shop Floor Progress View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A3.30.1 | Progress Filters (Input) | Work order number, work center and date range. | Find progress records. | Text / dropdown / date | Current company and authorized sites | — | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.30.2 | Progress List (Table) | Work order, operation, work center, standard duration, actual time and completed quantity, with paging. A note states that progress does not change stock. | Track operations. | Paged table | PP.SHOP_FLOOR.VIEW | REQ_IO_A3.30.1 | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.30.3 | Audit Trail (Panel) | Who reported each time and quantity entry, and when. | Audit shop floor reports. | Panel | PP.SHOP_FLOOR.VIEW | REQ_IO_A3.30.2 | Developer | REQ_F4113.9.1 |
| REQ_IO_A3.30.4 | List Message (Alert) | No progress yet, no filter result and load failure with trace ID have separate messages. | Explain an empty or failed list. | Alert | List states | REQ_IO_A3.30.2 | Developer | REQ_F4113.9.1 |
