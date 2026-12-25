The Controlling use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 9.1 Cost Centers; 9.2 Profit Centers; 9.3 Product Costing.

```usecase
system MyERP - Controlling
actor left primary Finance user
actor right approver Approver
actor right reader Read-only user
case left u9_1 9.1 Cost Centers
case left u9_2 9.2 Profit Centers
case left u9_3 9.3 Product Costing
case left u9_4 9.4 Budgets and Variances
case right au9_3 Approve Product Costing
case right view View permitted records
link primary u9_1
link primary u9_2
link primary u9_3
extend au9_3 u9_3
link approver au9_3
link primary u9_4
link reader view
```

Figure 4.1.1.9 Controlling Use Case Diagram
