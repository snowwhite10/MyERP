The Production use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 8.1 BOM and BOM Groups; 8.2 Production Plans; 8.3 Material Requisitions; 8.4 Production Inbound; 8.9 Capacity and Shop Floor.

```usecase
system MyERP - Production
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u8_1 8.1 BOM and BOM Groups
case left u8_2 8.2 Production Plans
case left u8_3 8.3 Material Requisitions
case left u8_4 8.4 Production Inbound
case left u8_5 8.5 Production Routing
case left u8_6 8.6 Master Production Schedule
case left u8_7 8.7 Material Requirements Planning
case left u8_8 8.8 Work Orders
case left u8_9 8.9 Capacity and Shop Floor
case right au8_1 Approve or reject BOM and BOM Groups
case right au8_2 Approve or reject Production Plans
case right au8_3 Approve or reject Material Requisitions
case right au8_4 Approve or reject Production Inbound
case right au8_5 Approve Production Routing
case right view View permitted records
link primary u8_1
extend au8_1 u8_1
link approver au8_1
link primary u8_2
extend au8_2 u8_2
link approver au8_2
link primary u8_3
extend au8_3 u8_3
link approver au8_3
link primary u8_4
extend au8_4 u8_4
link approver au8_4
link primary u8_5
extend au8_5 u8_5
link approver au8_5
link primary u8_6
link primary u8_7
link primary u8_8
link primary u8_9
link reader view
```

Figure 4.1.1.8 Production Use Case Diagram
