The Production use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 3.1 BOM and BOM Groups; 3.2 Production Plans; 3.3 Material Requisitions; 3.4 Production Inbound; 3.9 Capacity and Shop Floor.

```usecase
system MyERP - Production
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u3_1 3.1 BOM and BOM Groups
case left u3_2 3.2 Production Plans
case left u3_3 3.3 Material Requisitions
case left u3_4 3.4 Production Inbound
case left u3_5 3.5 Production Routing
case left u3_6 3.6 Master Production Schedule
case left u3_7 3.7 Material Requirements Planning
case left u3_8 3.8 Work Orders
case left u3_9 3.9 Capacity and Shop Floor
case right au3_1 Approve or reject BOM and BOM Groups
case right au3_2 Approve or reject Production Plans
case right au3_3 Approve or reject Material Requisitions
case right au3_4 Approve or reject Production Inbound
case right au3_5 Approve Production Routing
case right view View permitted records
link primary u3_1
extend au3_1 u3_1
link approver au3_1
link primary u3_2
extend au3_2 u3_2
link approver au3_2
link primary u3_3
extend au3_3 u3_3
link approver au3_3
link primary u3_4
extend au3_4 u3_4
link approver au3_4
link primary u3_5
extend au3_5 u3_5
link approver au3_5
link primary u3_6
link primary u3_7
link primary u3_8
link primary u3_9
link reader view
```

Figure 4.1.1.3 Production Use Case Diagram
