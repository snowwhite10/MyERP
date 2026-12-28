The Purchase use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 3.1 Purchase Order; 3.2 Purchase Inbound; 3.3 Purchase Requisition; 3.4 Request for Quotation; 3.5 Supplier Quotation; 3.7 Purchase Return; 3.8 Purchase Invoice and Three-Way Match.

```usecase
system MyERP - Purchase
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u3_1 3.1 Purchase Order
case left u3_2 3.2 Purchase Inbound
case left u3_3 3.3 Purchase Requisition
case left u3_4 3.4 Request for Quotation
case left u3_5 3.5 Supplier Quotation
case left u3_6 3.6 Quotation Comparison
case left u3_7 3.7 Purchase Return
case left u3_8 3.8 Purchase Invoice and Three-Way Match
case right au3_1 Approve or reject Purchase Order
case right au3_2 Approve or reject Purchase Inbound
case right au3_3 Approve or reject Purchase Requisition
case right au3_7 Approve or reject Purchase Return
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
link primary u3_5
link primary u3_6
link primary u3_7
extend au3_7 u3_7
link approver au3_7
link primary u3_8
link reader view
```

Figure 4.1.1.3 Purchase Use Case Diagram
