The first delivery phase runs from 4 January 2027 to 30 April 2027. It covers system administration, master data, inventory, purchase, sales, finance and reporting, followed by integration testing, user acceptance and deployment. Each stage starts when the stages it depends on have produced working, tested features. Some stages overlap so that later modules can start on stable interfaces before the earlier module is formally closed.

| No. | Stage | Scope | Start | End |
|---|---|---|---|---|
| 1 | Planning and requirements | Project charter, backlog, SRS review and sign-off | 2027-01-04 | 2027-01-15 |
| 2 | System design | SDS, database design, interface design and platform setup | 2027-01-11 | 2027-01-22 |
| 3 | System administration and master data | Users, roles, permissions, approval workflow, companies, clients, suppliers, products and warehouses | 2027-01-18 | 2027-02-05 |
| 4 | Inventory and purchase | Stock movements, stock counts, purchase requisitions, orders, receipts, returns and payments | 2027-02-01 | 2027-02-26 |
| 5 | Sales | Quotations, sales orders, deliveries, returns, invoices and collections | 2027-02-22 | 2027-03-12 |
| 6 | Finance | Chart of accounts, journal vouchers, receivables, payables, statements and period closing | 2027-03-01 | 2027-03-26 |
| 7 | Reporting and analytics | Operational reports, financial reports and dashboards | 2027-03-22 | 2027-04-09 |
| 8 | System integration testing | End-to-end business flows across modules, performance and security checks | 2027-04-05 | 2027-04-16 |
| 9 | User acceptance testing | Client testing with business scenarios, defect fixing and acceptance sign-off | 2027-04-12 | 2027-04-23 |
| 10 | Deployment and handover | Production setup, data loading, user training and final documents | 2027-04-26 | 2027-04-30 |

```mermaid
gantt
    title Phase 1 delivery schedule (January to April 2027)
    dateFormat YYYY-MM-DD
    axisFormat %d %b
    todayMarker off
    section Planning and design
    Planning and requirements :a1, 2027-01-04, 2027-01-15
    System design :a2, 2027-01-11, 2027-01-22
    section Development
    System administration and master data :b1, 2027-01-18, 2027-02-05
    Inventory and purchase :b2, 2027-02-01, 2027-02-26
    Sales :b3, 2027-02-22, 2027-03-12
    Finance :b4, 2027-03-01, 2027-03-26
    Reporting and analytics :b5, 2027-03-22, 2027-04-09
    section Testing and delivery
    System integration testing :c1, 2027-04-05, 2027-04-16
    User acceptance testing :c2, 2027-04-12, 2027-04-23
    Deployment and handover :c3, 2027-04-26, 2027-04-30
```

Figure 4.6.2.1 Phase 1 delivery schedule

Production, controlling, quality management, plant maintenance, CRM, human resources, project system and supply chain modules belong to the second phase. They will be scheduled after the first phase is accepted.
