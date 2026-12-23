The Purchase use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 4.1 Purchase Order; 4.2 Purchase Inbound; 4.3 Purchase Requisition; 4.4 Request for Quotation; 4.5 Supplier Quotation; 4.7 Purchase Return; 4.8 Purchase Invoice and Three-Way Match.

```usecase
system MyERP - Purchase
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u4_1 4.1 Purchase Order
case left u4_2 4.2 Purchase Inbound
case left u4_3 4.3 Purchase Requisition
case left u4_4 4.4 Request for Quotation
case left u4_5 4.5 Supplier Quotation
case left u4_6 4.6 Quotation Comparison
case left u4_7 4.7 Purchase Return
case left u4_8 4.8 Purchase Invoice and Three-Way Match
case right au4_1 Approve or reject Purchase Order
case right au4_2 Approve or reject Purchase Inbound
case right au4_3 Approve or reject Purchase Requisition
case right au4_7 Approve or reject Purchase Return
case right view View permitted records
link primary u4_1
extend au4_1 u4_1
link approver au4_1
link primary u4_2
extend au4_2 u4_2
link approver au4_2
link primary u4_3
extend au4_3 u4_3
link approver au4_3
link primary u4_4
link primary u4_5
link primary u4_6
link primary u4_7
extend au4_7 u4_7
link approver au4_7
link primary u4_8
link reader view
```

Figure 4.1.1.4 Purchase Use Case Diagram
