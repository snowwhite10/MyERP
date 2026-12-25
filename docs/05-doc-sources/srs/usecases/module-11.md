The Maintenance use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 11.1 Equipment; 11.2 Preventive Maintenance; 11.4 Spare Parts.

```usecase
system MyERP - Maintenance
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u11_1 11.1 Equipment
case left u11_2 11.2 Preventive Maintenance
case left u11_3 11.3 Maintenance Orders
case left u11_4 11.4 Spare Parts
case right au11_3 Approve Maintenance Orders
case right view View permitted records
link primary u11_1
link primary u11_2
link primary u11_3
extend au11_3 u11_3
link approver au11_3
link primary u11_4
link reader view
```

Figure 4.1.1.11 Maintenance Use Case Diagram
