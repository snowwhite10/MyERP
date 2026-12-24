The Supply Chain use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 16.3 Supplier Collaboration.

```usecase
system MyERP - Supply Chain
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u16_1 16.1 Demand Forecasts
case left u16_2 16.2 Transport Planning
case left u16_3 16.3 Supplier Collaboration
case right au16_1 Approve Demand Forecasts
case right view View permitted records
link primary u16_1
extend au16_1 u16_1
link approver au16_1
link primary u16_2
link primary u16_3
link reader view
```

Figure 4.1.1.15 Supply Chain Use Case Diagram
