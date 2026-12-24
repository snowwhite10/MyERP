The Inventory use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 5.10 Inventory Posting Foundation; 5.11 Product Initial Stock; 5.12 Lot and Serial Tracking; 5.13 Inventory Valuation; 5.14 Safety Stock; 5.15 Inventory Movement Report; 5.16 Posted Movement Snapshot Reader.

```usecase
system MyERP - Inventory
actor left primary Operational user
actor right reader Read-only user
case left u5_9 5.9 Inventory Foundation
case left u5_10 5.10 Inventory Posting Foundation
case left u5_11 5.11 Product Initial Stock
case left u5_12 5.12 Lot and Serial Tracking
case left u5_13 5.13 Inventory Valuation
case left u5_14 5.14 Safety Stock
case left u5_15 5.15 Inventory Movement Report
case left u5_16 5.16 Posted Movement Snapshot Reader
case right view View permitted records
link primary u5_9
link primary u5_10
link primary u5_11
link primary u5_12
link primary u5_13
link primary u5_14
link primary u5_15
link primary u5_16
link reader view
```

Figure 4.1.1.5 Inventory Use Case Diagram (Part 2 of 2)
