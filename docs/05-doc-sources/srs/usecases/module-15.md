The Supply Chain use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 15.3 Supplier Collaboration.

```usecase
system MyERP - Supply Chain
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u15_1 15.1 Demand Forecasts
case left u15_2 15.2 Transport Planning
case left u15_3 15.3 Supplier Collaboration
case right au15_1 Approve Demand Forecasts
case right view View permitted records
link primary u15_1
extend au15_1 u15_1
link approver au15_1
link primary u15_2
link primary u15_3
link reader view
```

Figure 4.1.1.15 Supply Chain Use Case Diagram
