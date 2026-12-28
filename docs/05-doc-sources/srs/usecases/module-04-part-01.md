The Inventory use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 4.1 Inventory Query; 4.2 Other Inbound; 4.3 Other Outbound; 4.4 Product Assembly; 4.5 Product Disassembly; 4.6 Inventory Transfer; 4.7 Stocktake.

```usecase
system MyERP - Inventory
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u4_1 4.1 Inventory Query
case left u4_2 4.2 Other Inbound
case left u4_3 4.3 Other Outbound
case left u4_4 4.4 Product Assembly
case left u4_5 4.5 Product Disassembly
case left u4_6 4.6 Inventory Transfer
case left u4_7 4.7 Stocktake
case left u4_8 4.8 Select Data
case right au4_2 Approve or reject Other Inbound
case right au4_3 Approve or reject Other Outbound
case right au4_4 Approve or reject Product Assembly
case right au4_5 Approve or reject Product Disassembly
case right au4_6 Approve or reject Inventory Transfer
case right au4_7 Approve or reject Stocktake
case right view View permitted records
link primary u4_1
link primary u4_2
extend au4_2 u4_2
link approver au4_2
link primary u4_3
extend au4_3 u4_3
link approver au4_3
link primary u4_4
extend au4_4 u4_4
link approver au4_4
link primary u4_5
extend au4_5 u4_5
link approver au4_5
link primary u4_6
extend au4_6 u4_6
link approver au4_6
link primary u4_7
extend au4_7 u4_7
link approver au4_7
link primary u4_8
link reader view
```

Figure 4.1.1.4 Inventory Use Case Diagram (Part 1 of 2)
