The Inventory use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 5.1 Inventory Query; 5.2 Other Inbound; 5.3 Other Outbound; 5.4 Product Assembly; 5.5 Product Disassembly; 5.6 Inventory Transfer; 5.7 Stocktake.

```usecase
system MyERP - Inventory
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u5_1 5.1 Inventory Query
case left u5_2 5.2 Other Inbound
case left u5_3 5.3 Other Outbound
case left u5_4 5.4 Product Assembly
case left u5_5 5.5 Product Disassembly
case left u5_6 5.6 Inventory Transfer
case left u5_7 5.7 Stocktake
case left u5_20 5.20 Select Data
case left u5_21 5.21 Inventory Foundation
case right au5_2 Approve or reject Other Inbound
case right au5_3 Approve or reject Other Outbound
case right au5_4 Approve or reject Product Assembly
case right au5_5 Approve or reject Product Disassembly
case right au5_6 Approve or reject Inventory Transfer
case right au5_7 Approve or reject Stocktake
case right view View permitted records
link primary u5_1
link primary u5_2
extend au5_2 u5_2
link approver au5_2
link primary u5_3
extend au5_3 u5_3
link approver au5_3
link primary u5_4
extend au5_4 u5_4
link approver au5_4
link primary u5_5
extend au5_5 u5_5
link approver au5_5
link primary u5_6
extend au5_6 u5_6
link approver au5_6
link primary u5_7
extend au5_7 u5_7
link approver au5_7
link primary u5_20
link primary u5_21
link reader view
```

Figure 4.1.1.5 Inventory Use Case Diagram (Part 1 of 2)
