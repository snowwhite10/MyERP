# Planned interfaces (SDS 4.2 wireframes)

WU-DOC-P1-SDS-ALL-SHOTS. SDS 4.2 embeds an image for every interface. An interface listed here is not implemented in
the system yet: SDS 4.2 embeds a separately rendered wireframe that carries a "Planned interface" banner (never the
SRS 4.5 image, ADR-295), with the caption "Wireframe – planned interface". Every other
interface must have a real screenshot in `system/`; DocGen reports `OUTPUT_UI_IMAGE_MISSING` when it has none.

A module whose interfaces are all listed here is not developed yet (the phase 2 modules 8–15): it is left out of the SRS, SDS and
requirements workbook entirely (ADR-298), and its rows only keep the design draft. A planned interface of a developed module
(for example 7.89) is not output either, together with its REQ_IO items (ADR-299); it must be numbered after the module's
implemented interfaces so that the output has no numbering gap (`renumber-requirements.mjs --iface-last`).

Remove a row as soon as the interface is implemented and captured. Only the first column is read by DocGen.

| Interface | Name | Why it is planned |
|---|---|---|
| 7.89 | Standard Document Page Template | The shared document page component exists (`shared/document-page`), but no module screen uses it yet; document screens build their own layout. |
| 8.1 | BOM List View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.2 | BOM Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.3 | BOM Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.4 | BOM Group View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.5 | BOM Group Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.6 | BOM Group Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.7 | Select BOM Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.8 | Production Plan View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.9 | Production Plan Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.10 | Production Plan Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.11 | Select Production Plan Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.12 | Material Requisition View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.13 | Material Requisition Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.14 | Material Requisition Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.15 | Production Inbound View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.16 | Production Inbound Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.17 | Production Inbound Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.18 | Production Routing View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.19 | Production Routing Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.20 | Production Routing Edit Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.21 | Master Production Schedule View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.22 | Master Production Schedule Detail Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.23 | Material Requirements Planning View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.24 | Material Requirements Planning Detail Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.25 | Work Order View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.26 | Work Order Create Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.27 | Work Order Detail Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.28 | Select Work Order Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.29 | Capacity Load Report Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 8.30 | Shop Floor Progress View Interface | Phase 2 PP module interface; the module is at design stage and the screen is not implemented yet. |
| 9.1 | Cost Center View Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.2 | Cost Center Create Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.3 | Cost Center Edit Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.4 | Select Cost Center Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.5 | Profit Center View Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.6 | Profit Center Create Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.7 | Profit Center Edit Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.8 | Select Profit Center Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.9 | Product Cost Run View Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.10 | Product Cost Run Create Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.11 | Product Cost Run Detail Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.12 | Budget View Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.13 | Budget Create Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.14 | Budget Edit Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.15 | Budget Comparison Report Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 9.16 | Budget Variance Detail Interface | Phase 2 CO module interface; the module is at design stage and the screen is not implemented yet. |
| 10.1 | Inspection Plan View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.2 | Inspection Plan Create Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.3 | Inspection Plan Edit Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.4 | Incoming Inspection View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.5 | Incoming Inspection Edit Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.6 | Incoming Inspection Detail Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.7 | Process Checkpoint View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.8 | Process Checkpoint Create Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.9 | Process Checkpoint Edit Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.10 | Select Work Order Operation Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.11 | Process Inspection View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.12 | Process Inspection Edit Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.13 | Nonconformance View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.14 | Select Failed Inspection Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.15 | Nonconformance Create Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.16 | Nonconformance Edit Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.17 | Nonconformance Detail Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.18 | Quality Result Report Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 10.19 | Nonconformance Trend View Interface | Phase 2 QM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.1 | Equipment View Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.2 | Equipment Create Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.3 | Equipment Edit Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.4 | Select Fixed Asset Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.5 | Equipment History Detail Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.6 | Maintenance Plan View Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.7 | Maintenance Plan Create Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.8 | Maintenance Plan Edit Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.9 | Due Maintenance View Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.10 | Select Equipment Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.11 | Maintenance Order View Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.12 | Maintenance Order Create Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.13 | Maintenance Order Edit Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.14 | Maintenance Order Detail Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.15 | Spare Request View Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.16 | Spare Request Create Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.17 | Select Spare Item Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 11.18 | Spare Reconciliation Report Interface | Phase 2 PM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.1 | Sales Lead View Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.2 | Sales Lead Create Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.3 | Sales Lead Edit Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.4 | Sales Opportunity View Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.5 | Sales Opportunity Create Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.6 | Sales Opportunity Edit Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.7 | Select Qualified Lead Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.8 | Customer Interaction View Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.9 | Customer Interaction Create Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.10 | Customer Interaction Edit Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.11 | Select Interaction Target Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.12 | Marketing Campaign View Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.13 | Marketing Campaign Create Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.14 | Marketing Campaign Edit Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.15 | Campaign Recipient Detail Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.16 | Campaign Response Report Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.17 | Service Ticket View Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.18 | Service Ticket Create Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.19 | Service Ticket Edit Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 12.20 | Service Ticket Detail Interface | Phase 2 CRM module interface; the module is at design stage and the screen is not implemented yet. |
| 13.1 | Employee View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.2 | Employee Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.3 | Employee Edit Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.4 | Select Employee Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.5 | Workforce Assignment Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.6 | Workforce Structure View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.7 | Shift Roster View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.8 | Shift Roster Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.9 | Shift Roster Edit Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.10 | Attendance View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.11 | Attendance Exception Detail Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.12 | Payroll Run View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.13 | Payroll Run Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.14 | Payroll Run Detail Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.15 | Leave Request View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.16 | Leave Request Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.17 | Leave Balance Report Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.18 | Vacancy View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.19 | Vacancy Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.20 | Candidate Application View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.21 | Candidate Application Edit Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.22 | Performance Review View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.23 | Performance Review Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.24 | Performance Review Edit Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.25 | Training Session View Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.26 | Training Session Create Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 13.27 | Training Compliance Report Interface | Phase 2 HR module interface; the module is at design stage and the screen is not implemented yet. |
| 14.1 | Project View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.2 | Project Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.3 | Project Edit Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.4 | Select Project Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.5 | Project Budget View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.6 | Project Budget Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.7 | Project Budget Edit Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.8 | Budget Actual Comparison Report Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.9 | Project Time View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.10 | Project Time Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.11 | Project Time Edit Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.12 | Select Employee Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.13 | Resource Reservation View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.14 | Resource Reservation Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.15 | Resource Allocation Report Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.16 | Milestone View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.17 | Milestone Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.18 | Milestone Edit Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.19 | Project Billing View Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.20 | Project Billing Create Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.21 | Project Billing Detail Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 14.22 | Select Billing Source Interface | Phase 2 PS module interface; the module is at design stage and the screen is not implemented yet. |
| 15.1 | Demand Forecast View Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.2 | Demand Forecast Create Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.3 | Demand Forecast Edit Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.4 | Forecast Comparison Report Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.5 | Transport Consignment View Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.6 | Transport Consignment Create Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.7 | Transport Consignment Edit Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.8 | Carrier Event Create Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.9 | Delivery Reconciliation Report Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.10 | Select Transport Source Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.11 | Supplier Invitation View Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.12 | Supplier Invitation Create Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.13 | Select Purchase Order Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.14 | Supplier Order View Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.15 | Supplier Proposal Create Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.16 | Supplier Proposal View Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
| 15.17 | Supplier Proposal Detail Interface | Phase 2 SCM module interface; the module is at design stage and the screen is not implemented yet. |
