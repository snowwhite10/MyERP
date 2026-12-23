The Report use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of every sub-function in this diagram. Finance users also use the financial reports (7.5).

```usecase
system MyERP - Report
actor left primary Manager or analyst
actor right reader Read-only user
case left u7_1 7.1 Purchase Reports
case left u7_2 7.2 Sales Reports
case left u7_3 7.3 Production Reports
case left u7_4 7.4 Inventory Reports
case left u7_5 7.5 Financial Reports
case left u7_6 7.6 Management Dashboard KPIs
case left u7_7 7.7 Report Comparison, Drill-down and Scheduling
case right view View permitted records
link primary u7_1
link primary u7_2
link primary u7_3
link primary u7_4
link primary u7_5
link primary u7_6
link primary u7_7
link reader view
```

Figure 4.1.1.7 Report Use Case Diagram
