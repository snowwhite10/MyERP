# CO — Planned interfaces

The interfaces below are planned for phase 2. None of them is implemented yet; no page, route or menu entry exists. SDS 4.2 shows a planned-interface wireframe for each of them. Interface numbers and REQ_IO item IDs are fixed here so that the SRS and SDS list the same interfaces; implementation may refine wording but must keep the numbering.

Design notes that remain valid for implementation:

- Every screen needs three-language labels, light and dark states, role-specific empty and denied views, disabled-action reasons and accessible controls.
- Owner source cutoffs and the budget version are always visible; an incomplete or unavailable source is shown with its reason and never as zero.
- A provisional product cost and a frozen approved baseline have distinct labels.
- Budget actuals show the financial source cutoff and the unassigned amount before export.
- Out-of-scope or other-company identities are shown as "not found"; missing permission hides the action or shows a permission note.

## Interface list

| Interface No. | Interface | Route | Related REQ_F | Access |
|---|---|---|---|---|
| 9.1 | Cost Center View Interface | `/co/cost-centers` | REQ_F4119.1.1, REQ_F4119.1.3 | `CO.COST_CENTER.VIEW` |
| 9.2 | Cost Center Create Interface | `/co/cost-centers/new` | REQ_F4119.1.2 | `CO.COST_CENTER.CREATE` |
| 9.3 | Cost Center Edit Interface | `/co/cost-centers/:id/edit` | REQ_F4119.1.2 | `CO.COST_CENTER.EDIT` |
| 9.4 | Select Cost Center Interface | Dialog | REQ_F4119.1.1 | `CO.COST_CENTER.VIEW` |
| 9.5 | Profit Center View Interface | `/co/profit-centers` | REQ_F4119.2.1, REQ_F4119.2.3 | `CO.PROFIT_CENTER.VIEW` |
| 9.6 | Profit Center Create Interface | `/co/profit-centers/new` | REQ_F4119.2.2 | `CO.PROFIT_CENTER.CREATE` |
| 9.7 | Profit Center Edit Interface | `/co/profit-centers/:id/edit` | REQ_F4119.2.2 | `CO.PROFIT_CENTER.EDIT` |
| 9.8 | Select Profit Center Interface | Dialog | REQ_F4119.2.1 | `CO.PROFIT_CENTER.VIEW` |
| 9.9 | Product Cost Run View Interface | `/co/product-cost-runs` | REQ_F4119.3.1 | `CO.PRODUCT_COST.VIEW` |
| 9.10 | Product Cost Run Create Interface | `/co/product-cost-runs/new` | REQ_F4119.3.2 | `CO.PRODUCT_COST.RUN` |
| 9.11 | Product Cost Run Detail Interface | `/co/product-cost-runs/:id` | REQ_F4119.3.1, REQ_F4119.3.3 | `CO.PRODUCT_COST.VIEW` |
| 9.12 | Budget View Interface | `/co/budgets` | REQ_F4119.4.1 | `CO.BUDGET.VIEW` |
| 9.13 | Budget Create Interface | `/co/budgets/new` | REQ_F4119.4.1 | `CO.BUDGET.CREATE` |
| 9.14 | Budget Edit Interface | `/co/budgets/:id/edit` | REQ_F4119.4.1 | `CO.BUDGET.EDIT` |
| 9.15 | Budget Comparison Report Interface | `/co/budget-comparisons` | REQ_F4119.4.2, REQ_F4119.4.4 | `CO.BUDGET.VIEW` |
| 9.16 | Budget Variance Detail Interface | `/co/budget-comparisons/:id/variances` | REQ_F4119.4.3 | `CO.BUDGET.DRILL` |

## 9.1 Cost Center View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.1.1 | Cost Center Filters (Input) | Code or name keyword (at most 100 characters), status, parent and effective date. Invalid input is explained and not sent. | Find cost centers. | Text / dropdown / date | Current company | — | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.1.2 | Cost Center Hierarchy (Table) | Code, name, parent, effective dates and status, shown as a tree as of the chosen date, with paging. Empty, no-result and load-failed messages differ. | Browse the hierarchy. | Tree table | CO.COST_CENTER.VIEW | REQ_IO_A9.1.1 | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.1.3 | Cost Center Detail (Panel) | Saved fields, historical codes and parents, version and last change. An out-of-scope ID shows "not found". | Explain the cost center. | Panel | CO.COST_CENTER.VIEW | REQ_IO_A9.1.2 | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.1.4 | Deactivate (Button) | Active, unused cost centers only. Disabled with the reason when an active budget or allocation policy references it; history stays readable. | Retire a cost center. | Button + confirm | CO.COST_CENTER.DEACTIVATE | REQ_IO_A9.1.3 | Developer | REQ_F4119.1.3 |
| REQ_IO_A9.1.5 | Action Result (Alert) | Success names the cost center; a blocking reference, stale version or server failure with trace ID is explained. | Report the outcome. | Alert | Deactivate action | REQ_IO_A9.1.4 | Developer | REQ_F4119.1.3 |

## 9.2 Cost Center Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.2.1 | Code (Input) | Required code, permanently unique in the company including deactivated and deleted codes. A duplicate is shown beside the field. | Identify the cost center. | Text | 1 to 30 characters, no invisible characters | — | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.2.2 | Name (Input) | Required display name. | Describe the cost center. | Text | 1 to 100 characters | — | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.2.3 | Parent (Selection Dialog) | Optional active parent in the same company, chosen from the cost center selection dialog. A choice that would create a cycle is refused. | Place it in the hierarchy. | Select dialog | Active, same company | REQ_IO_A9.4.2 | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.2.4 | Effective Dates (Date Picker) | Effective from (required) and optional effective to date. | Set when it applies. | Date range | End date not before start date | — | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.2.5 | Save (Button) | Disabled while saving. Local errors are focused without a request; success names the new cost center. | Create the cost center. | Button | CO.COST_CENTER.CREATE | REQ_IO_A9.2.1, REQ_IO_A9.2.3 | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.2.6 | Validation Message (Alert) | Lists missing or invalid fields, duplicate code and hierarchy errors. | Explain why it cannot be saved. | Alert | Shown on save | REQ_IO_A9.2.5 | Developer | REQ_F4119.1.2 |

## 9.3 Cost Center Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.3.1 | Code (Panel) | Saved code shown read-only. | Identify the edited cost center. | Read-only text | Saved record | — | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.3.2 | Name (Input) | Editable display name. | Correct the name. | Text | 1 to 100 characters | REQ_IO_A9.3.1 | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.3.3 | Parent (Selection Dialog) | Change the parent for future dates; saved historical assignments are not reparented. A cycle is refused. | Move it in the hierarchy. | Select dialog | Active, same company | REQ_IO_A9.4.2 | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.3.4 | Effective Dates (Date Picker) | Effective from and to dates. | Adjust when it applies. | Date range | End date not before start date | — | Developer | REQ_F4119.1.2 |
| REQ_IO_A9.3.5 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload while keeping typed values visible. | Save the cost center. | Button | CO.COST_CENTER.EDIT; matching version | REQ_IO_A9.3.2, REQ_IO_A9.3.3 | Developer | REQ_F4119.1.2 |

## 9.4 Select Cost Center Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.4.1 | Search (Input) | Code or name keyword. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.4.2 | Cost Centers (Table) | Active cost centers of the current company effective on the date given by the calling screen, with code, name and parent. | Choose a cost center. | Paged table | CO.COST_CENTER.VIEW; active only | REQ_IO_A9.4.1 | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.4.3 | Select (Button) | Disabled until a row is chosen; returns it to the calling screen. | Confirm the choice. | Button | One row | REQ_IO_A9.4.2 | Developer | REQ_F4119.1.1 |
| REQ_IO_A9.4.4 | No Match (Alert) | Explains that no active cost center matches the filter. | Explain an empty result. | Alert | Empty result | REQ_IO_A9.4.2 | Developer | REQ_F4119.1.1 |

## 9.5 Profit Center View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.5.1 | Profit Center Filters (Input) | Code or name keyword (at most 100 characters), status, parent and effective date. | Find profit centers. | Text / dropdown / date | Current company | — | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.5.2 | Profit Center Hierarchy (Table) | Code, name, parent, effective dates and status as a tree, with paging. A note states that profit centers are separate from legal entities and accounts. | Browse the hierarchy. | Tree table | CO.PROFIT_CENTER.VIEW | REQ_IO_A9.5.1 | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.5.3 | Profit Center Detail (Panel) | Saved fields, historical assignments, version and last change. An out-of-scope ID shows "not found". | Explain the profit center. | Panel | CO.PROFIT_CENTER.VIEW | REQ_IO_A9.5.2 | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.5.4 | Deactivate (Button) | Active, unused profit centers only. Disabled with the reason when an active policy or budget references it; saved assignments and actuals are kept. | Retire a profit center. | Button + confirm | CO.PROFIT_CENTER.DEACTIVATE | REQ_IO_A9.5.3 | Developer | REQ_F4119.2.3 |
| REQ_IO_A9.5.5 | Action Result (Alert) | Success names the profit center; a blocking reference, stale version or server failure with trace ID is explained. | Report the outcome. | Alert | Deactivate action | REQ_IO_A9.5.4 | Developer | REQ_F4119.2.3 |

## 9.6 Profit Center Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.6.1 | Code (Input) | Required code, permanently unique in the company including deactivated codes. A duplicate is shown beside the field. | Identify the profit center. | Text | 1 to 30 characters, no invisible characters | — | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.6.2 | Name (Input) | Required display name. | Describe the profit center. | Text | 1 to 100 characters | — | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.6.3 | Parent (Selection Dialog) | Optional active parent in the same company; a choice that would create a cycle is refused. | Place it in the hierarchy. | Select dialog | Active, same company | REQ_IO_A9.8.2 | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.6.4 | Effective Dates (Date Picker) | Effective from (required) and optional effective to date. | Set when it applies. | Date range | End date not before start date | — | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.6.5 | Save (Button) | Disabled while saving. Local errors are focused without a request; success names the new profit center. | Create the profit center. | Button | CO.PROFIT_CENTER.CREATE | REQ_IO_A9.6.1, REQ_IO_A9.6.3 | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.6.6 | Validation Message (Alert) | Lists missing or invalid fields, duplicate code and hierarchy errors. | Explain why it cannot be saved. | Alert | Shown on save | REQ_IO_A9.6.5 | Developer | REQ_F4119.2.2 |

## 9.7 Profit Center Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.7.1 | Code (Panel) | Saved code shown read-only. | Identify the edited profit center. | Read-only text | Saved record | — | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.7.2 | Name (Input) | Editable display name. | Correct the name. | Text | 1 to 100 characters | REQ_IO_A9.7.1 | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.7.3 | Parent (Selection Dialog) | Change the parent for future dates; saved assignments are not reparented. A cycle is refused. | Move it in the hierarchy. | Select dialog | Active, same company | REQ_IO_A9.8.2 | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.7.4 | Effective Dates (Date Picker) | Effective from and to dates. | Adjust when it applies. | Date range | End date not before start date | — | Developer | REQ_F4119.2.2 |
| REQ_IO_A9.7.5 | Save Changes (Button) | Sends the loaded version; a stale version offers a confirmed reload while keeping typed values visible. | Save the profit center. | Button | CO.PROFIT_CENTER.EDIT; matching version | REQ_IO_A9.7.2, REQ_IO_A9.7.3 | Developer | REQ_F4119.2.2 |

## 9.8 Select Profit Center Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.8.1 | Search (Input) | Code or name keyword. | Narrow the choices. | Text | At most 100 characters | — | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.8.2 | Profit Centers (Table) | Active profit centers of the current company effective on the date given by the calling screen, with code, name and parent. | Choose a profit center. | Paged table | CO.PROFIT_CENTER.VIEW; active only | REQ_IO_A9.8.1 | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.8.3 | Select (Button) | Disabled until a row is chosen; returns it to the calling screen. | Confirm the choice. | Button | One row | REQ_IO_A9.8.2 | Developer | REQ_F4119.2.1 |
| REQ_IO_A9.8.4 | No Match (Alert) | Explains that no active profit center matches the filter. | Explain an empty result. | Alert | Empty result | REQ_IO_A9.8.2 | Developer | REQ_F4119.2.1 |

## 9.9 Product Cost Run View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.9.1 | Run Filters (Input) | Item, period, costing policy, state (Provisional, Pending, Approved, Rejected) and completeness. | Find cost runs. | Text / dropdown | Current company | — | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.9.2 | Run List (Table) | Run number, item, period, policy version, total cost with currency, completeness tag and state tag, with server sort and paging. Empty, no-result and load-failed messages differ. | Open a cost run. | Paged table | CO.PRODUCT_COST.VIEW | REQ_IO_A9.9.1 | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.9.3 | Cost Status (Tag) | Distinguishes a provisional cost from an approved baseline, and a complete run from one with unavailable sources. | Prevent misreading a provisional cost. | Tag | Per run | REQ_IO_A9.9.2 | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.9.4 | New Calculation (Button) | Opens the product cost run create screen; hidden without run permission. | Start a calculation. | Button | CO.PRODUCT_COST.RUN | — | Developer | REQ_F4119.3.1 |

## 9.10 Product Cost Run Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.10.1 | Item (Selection Dialog) | Active items of the current company, searched by code or name. | Choose the costed item. | Select dialog | Current company; active items | — | Developer | REQ_F4119.3.2 |
| REQ_IO_A9.10.2 | Period (Dropdown) | Fiscal period of the current company. | Choose the costing period. | Dropdown | Open or closed fiscal periods | — | Developer | REQ_F4119.3.2 |
| REQ_IO_A9.10.3 | Costing Policy (Dropdown) | Active costing policy and version that defines allocation bases. | Choose how cost is built. | Dropdown | Active policies | — | Developer | REQ_F4119.3.2 |
| REQ_IO_A9.10.4 | Calculate (Button) | Disabled with the reason until item, period and policy are chosen. Success opens the new provisional run; a timeout says the outcome is unknown and checks by request key before retry. | Calculate a provisional cost. | Button | CO.PRODUCT_COST.RUN | REQ_IO_A9.10.1, REQ_IO_A9.10.2, REQ_IO_A9.10.3 | Developer | REQ_F4119.3.2 |
| REQ_IO_A9.10.5 | Source Availability (Alert) | Names missing or unpriced inventory cost and absent production actuals as unavailable, never as zero, and states that the run is incomplete. | Explain incomplete sources. | Alert | Shown after calculation | REQ_IO_A9.10.4 | Developer | REQ_F4119.3.2 |

## 9.11 Product Cost Run Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.11.1 | Run Header (Panel) | Item, company, period, policy version, source cutoffs, currency, completeness, state and version. | Explain what the run used. | Panel | CO.PRODUCT_COST.VIEW | REQ_IO_A9.9.2 | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.11.2 | Cost Components (Table) | Material, labor and overhead lines with source, base and amount; line totals reconcile to the run total after four-place rounding. | Review the cost build-up. | Table | CO.PRODUCT_COST.VIEW | REQ_IO_A9.11.1 | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.11.3 | Variance (Panel) | Difference from the current approved baseline by component, or a note that no baseline exists. | Compare with the baseline. | Panel | CO.PRODUCT_COST.VIEW | REQ_IO_A9.11.2 | Developer | REQ_F4119.3.1 |
| REQ_IO_A9.11.4 | Approve Baseline (Button) | Complete provisional runs only. The confirmation says approval freezes the run and policy and does not change inventory valuation or posted journals; disabled with the reason for incomplete runs. | Freeze a cost baseline. | Button + confirm | CO.PRODUCT_COST.APPROVE | REQ_IO_A9.11.1 | Developer | REQ_F4119.3.3 |
| REQ_IO_A9.11.5 | Action Result (Alert) | Success names the baseline version; refusal, stale version, server failure with trace ID and unknown outcome are explained separately. Corrections require a new run. | Report the outcome. | Alert | Approve action | REQ_IO_A9.11.4 | Developer | REQ_F4119.3.3 |

## 9.12 Budget View Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.12.1 | Budget Filters (Input) | Fiscal period, center type, center, account or category, state and version. | Find budgets. | Dropdown / text | Current company | — | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.12.2 | Budget List (Table) | Period, center, account or category, version, amount with currency and state tag, with paging. Empty, no-result and load-failed messages differ. | Open a budget. | Paged table | CO.BUDGET.VIEW | REQ_IO_A9.12.1 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.12.3 | Version History (Panel) | All versions of the selected budget key with state, amount, approver and time; the effective approved version is marked. | Trace budget revisions. | Panel | CO.BUDGET.VIEW | REQ_IO_A9.12.2 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.12.4 | Approve (Button) | Pending versions only. The confirmation says the approved version replaces the prior effective version for the same key, which is kept in history. | Approve a budget version. | Button + confirm | CO.BUDGET.APPROVE; Pending only | REQ_IO_A9.12.3 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.12.5 | Action Result (Alert) | Success names the budget key and version; refusal, stale version and server failure with trace ID are explained. | Report the outcome. | Alert | Approve action | REQ_IO_A9.12.4 | Developer | REQ_F4119.4.1 |

## 9.13 Budget Create Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.13.1 | Fiscal Period (Dropdown) | Fiscal period of the current company. | Choose the budget period. | Dropdown | Current company periods | — | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.13.2 | Center (Selection Dialog) | Center type and an active cost or profit center chosen from the matching selection dialog. | Choose the budgeted center. | Select dialog | Active, same company | REQ_IO_A9.4.2 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.13.3 | Budget Lines (Table) | Account or category, currency and amount per line. A duplicate key is flagged on its line. | Enter budget amounts. | Editable table | Amount up to four decimal places | REQ_IO_A9.13.2 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.13.4 | Save Draft (Button) | Disabled with the reason until period, center and one line are valid. Success names the new draft version. | Save a draft budget. | Button | CO.BUDGET.CREATE | REQ_IO_A9.13.1, REQ_IO_A9.13.3 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.13.5 | Validation Message (Alert) | Lists field and line errors and focuses the first one; nothing is sent. | Explain why the budget cannot be saved. | Alert | Shown on save | REQ_IO_A9.13.4 | Developer | REQ_F4119.4.1 |

## 9.14 Budget Edit Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.14.1 | Revision Notice (Alert) | For an approved budget, states that saving creates a new draft version and the approved version stays effective until the new one is approved. | Set the right expectation. | Alert | Approved budgets | — | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.14.2 | Budget Key (Panel) | Period, center and version shown read-only. | Keep the revision tied to its key. | Read-only panel | Saved budget | — | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.14.3 | Budget Lines (Table) | Saved lines appear first and can be changed with the same checks as on create. | Revise budget amounts. | Editable table | Amount up to four decimal places | REQ_IO_A9.14.2 | Developer | REQ_F4119.4.1 |
| REQ_IO_A9.14.4 | Save Revision (Button) | Sends the loaded version; a stale version offers a confirmed reload. Success names the saved version. | Save the revised budget. | Button | CO.BUDGET.EDIT; matching version | REQ_IO_A9.14.3 | Developer | REQ_F4119.4.1 |

## 9.15 Budget Comparison Report Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.15.1 | Comparison Filters (Input) | Fiscal period, center type, center and account or category. Changing a filter creates a new comparison. | Define the comparison. | Dropdown / text | Current company | — | Developer | REQ_F4119.4.2 |
| REQ_IO_A9.15.2 | Comparison Basis (Panel) | Approved budget version, financial source cutoff and completeness, repeated on every page. | Show what the figures are based on. | Panel | CO.BUDGET.VIEW | REQ_IO_A9.15.1 | Developer | REQ_F4119.4.2 |
| REQ_IO_A9.15.3 | Comparison Table (Table) | Center, account or category, budget, actual, variance and variance percentage, with paging. Unassigned actuals appear as a separate row. | Compare budget with actuals. | Paged table | CO.BUDGET.VIEW | REQ_IO_A9.15.2 | Developer | REQ_F4119.4.2 |
| REQ_IO_A9.15.4 | Variance Chart (Chart) | Budget against actual per center for the current page. | See variances at a glance. | Chart | CO.BUDGET.VIEW | REQ_IO_A9.15.3 | Developer | REQ_F4119.4.2 |
| REQ_IO_A9.15.5 | Drill Down (Link) | Opens the variance detail for a row; shown as plain text without drill permission. | Investigate a variance. | Link | CO.BUDGET.DRILL | REQ_IO_A9.15.3 | Developer | REQ_F4119.4.2 |
| REQ_IO_A9.15.6 | Export (Button) | Downloads the same budget version, sources, filters, scope and cutoff shown on screen; permission is checked again at download. Disabled with the reason while loading or when the result is empty. | Take the frozen comparison to a spreadsheet. | Button | CO.BUDGET.EXPORT | REQ_IO_A9.15.2 | Developer | REQ_F4119.4.4 |
| REQ_IO_A9.15.7 | Incomplete Source (Alert) | Names missing mappings or an unavailable financial source and states that actuals are incomplete, not zero. | Prevent misreading missing data. | Alert | Incomplete comparisons | REQ_IO_A9.15.2 | Developer | REQ_F4119.4.2 |

## 9.16 Budget Variance Detail Interface

| Requirement ID | Item | Description | Purpose | Format | Valid Range | Related I/O | Author | Related REQ_F |
|---|---|---|---|---|---|---|---|---|
| REQ_IO_A9.16.1 | Variance Header (Panel) | Center, account or category, budget, actual and variance of the selected row, with budget version and source cutoff. | Identify the analyzed row. | Panel | CO.BUDGET.DRILL | REQ_IO_A9.15.3 | Developer | REQ_F4119.4.3 |
| REQ_IO_A9.16.2 | Actual Details (Table) | Posted source lines with date, document reference, description and base-currency amount; the authorized total equals the shown aggregate. | Explain the actual amount. | Paged table | CO.BUDGET.DRILL | REQ_IO_A9.16.1 | Developer | REQ_F4119.4.3 |
| REQ_IO_A9.16.3 | Reconciliation (Tag) | Shows Reconciled when detail equals the aggregate, otherwise Incomplete with the reason. | Confirm the detail is complete. | Tag | Per drill result | REQ_IO_A9.16.2 | Developer | REQ_F4119.4.3 |
| REQ_IO_A9.16.4 | Detail Message (Alert) | Missing mapping, unavailable source, revoked permission and load failure with trace ID have separate messages. | Explain an incomplete or failed drill. | Alert | Drill states | REQ_IO_A9.16.1 | Developer | REQ_F4119.4.3 |
