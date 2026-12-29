The Sales use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 2.1 Sales Quotation; 2.2 Sales Order; 2.3 Sales Outbound.

```usecase
system MyERP - Sales
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u2_1 2.1 Sales Quotation
case left u2_2 2.2 Sales Order
case left u2_3 2.3 Sales Outbound
case left u2_4 2.4 Pricing and Discount
case left u2_5 2.5 Sales Invoice
case left u2_6 2.6 Credit Control
case left u2_7 2.7 Sales Return
case right au2_1 Approve or reject Sales Quotation
case right au2_2 Approve or reject Sales Order
case right au2_3 Approve or reject Sales Outbound
case right au2_7 Approve or reject Sales Return
case right view View permitted records
link primary u2_1
extend au2_1 u2_1
link approver au2_1
link primary u2_2
extend au2_2 u2_2
link approver au2_2
link primary u2_3
extend au2_3 u2_3
link approver au2_3
link primary u2_4
link primary u2_5
link primary u2_6
link primary u2_7
extend au2_7 u2_7
link approver au2_7
link reader view
```

Figure 4.1.1.2 Sales Use Case Diagram
