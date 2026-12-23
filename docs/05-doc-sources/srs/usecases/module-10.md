The Controlling use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 10.1 Cost Centers; 10.2 Profit Centers; 10.3 Product Costing.

```usecase
system MyERP - Controlling
actor left primary Finance user
actor right approver Approver
actor right reader Read-only user
case left u10_1 10.1 Cost Centers
case left u10_2 10.2 Profit Centers
case left u10_3 10.3 Product Costing
case left u10_4 10.4 Budgets and Variances
case right au10_3 Approve Product Costing
case right view View permitted records
link primary u10_1
link primary u10_2
link primary u10_3
extend au10_3 u10_3
link approver au10_3
link primary u10_4
link reader view
```

Figure 4.1.1.10 Controlling Use Case Diagram
