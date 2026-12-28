The Inventory use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 4.10 Inventory Posting Foundation; 4.11 Product Initial Stock; 4.12 Lot and Serial Tracking; 4.13 Inventory Valuation; 4.14 Safety Stock; 4.15 Inventory Movement Report; 4.16 Posted Movement Snapshot Reader.

```usecase
system MyERP - Inventory
actor left primary Operational user
actor right reader Read-only user
case left u4_9 4.9 Inventory Foundation
case left u4_10 4.10 Inventory Posting Foundation
case left u4_11 4.11 Product Initial Stock
case left u4_12 4.12 Lot and Serial Tracking
case left u4_13 4.13 Inventory Valuation
case left u4_14 4.14 Safety Stock
case left u4_15 4.15 Inventory Movement Report
case left u4_16 4.16 Posted Movement Snapshot Reader
case right view View permitted records
link primary u4_9
link primary u4_10
link primary u4_11
link primary u4_12
link primary u4_13
link primary u4_14
link primary u4_15
link primary u4_16
link reader view
```

Figure 4.1.1.4 Inventory Use Case Diagram (Part 2 of 2)
