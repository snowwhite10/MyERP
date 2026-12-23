The Inventory use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 5.22 Inventory Posting Foundation; 5.23 Product Initial Stock; 5.24 Lot and Serial Tracking; 5.25 Inventory Valuation; 5.26 Safety Stock; 5.27 Inventory Movement Report; 5.28 Posted Movement Snapshot Reader.

```usecase
system MyERP - Inventory
actor left primary Operational user
actor right reader Read-only user
case left u5_22 5.22 Inventory Posting Foundation
case left u5_23 5.23 Product Initial Stock
case left u5_24 5.24 Lot and Serial Tracking
case left u5_25 5.25 Inventory Valuation
case left u5_26 5.26 Safety Stock
case left u5_27 5.27 Inventory Movement Report
case left u5_28 5.28 Posted Movement Snapshot Reader
case left u5_29 5.29 Inventory Demo Number Rules
case right view View permitted records
link primary u5_22
link primary u5_23
link primary u5_24
link primary u5_25
link primary u5_26
link primary u5_27
link primary u5_28
link primary u5_29
link reader view
```

Figure 4.1.1.5 Inventory Use Case Diagram (Part 2 of 2)
