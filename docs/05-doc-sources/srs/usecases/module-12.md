The Maintenance use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 12.1 Equipment; 12.2 Preventive Maintenance; 12.4 Spare Parts.

```usecase
system MyERP - Maintenance
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u12_1 12.1 Equipment
case left u12_2 12.2 Preventive Maintenance
case left u12_3 12.3 Maintenance Orders
case left u12_4 12.4 Spare Parts
case right au12_3 Approve Maintenance Orders
case right view View permitted records
link primary u12_1
link primary u12_2
link primary u12_3
extend au12_3 u12_3
link approver au12_3
link primary u12_4
link reader view
```

Figure 4.1.1.12 Maintenance Use Case Diagram
