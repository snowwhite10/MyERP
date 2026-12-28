The Report use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of every sub-function in this diagram. Finance users also use the financial reports (6.4).

```usecase
system MyERP - Report
actor left primary Manager or analyst
actor right reader Read-only user
case left u6_1 6.1 Purchase Reports
case left u6_2 6.2 Sales Reports
case left u6_3 6.3 Inventory Reports
case left u6_4 6.4 Financial Reports
case left u6_5 6.5 Management Dashboard KPIs
case right view View permitted records
link primary u6_1
link primary u6_2
link primary u6_3
link primary u6_4
link primary u6_5
link reader view
```

Figure 4.1.1.6 Report Use Case Diagram
