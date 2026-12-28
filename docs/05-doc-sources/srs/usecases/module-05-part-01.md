The Accounting use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 5.1 Sales Collection; 5.2 Other Collection; 5.3 Purchase Payment; 5.4 Other Payment; 5.5 Collection Write-off; 5.6 Payment Write-off; 5.8 Sales Receivable Posting; 5.9 Purchase Payable Posting.

```usecase
system MyERP - Accounting
actor left primary Finance user
actor right approver Approver
actor right reader Read-only user
case left u5_1 5.1 Sales Collection
case left u5_2 5.2 Other Collection
case left u5_3 5.3 Purchase Payment
case left u5_4 5.4 Other Payment
case left u5_5 5.5 Collection Write-off
case left u5_6 5.6 Payment Write-off
case left u5_7 5.7 Customer Credit Limit
case left u5_8 5.8 Sales Receivable Posting
case left u5_9 5.9 Purchase Payable Posting
case left u5_10 5.10 General Ledger Posting
case right au5_1 Approve or reject Sales Collection
case right au5_2 Approve or reject Other Collection
case right au5_3 Approve or reject Purchase Payment
case right au5_4 Approve or reject Other Payment
case right au5_5 Approve or reject Collection Write-off
case right au5_6 Approve or reject Payment Write-off
case right view View permitted records
link primary u5_1
extend au5_1 u5_1
link approver au5_1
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
link primary u5_8
link primary u5_9
link primary u5_10
link reader view
```

Figure 4.1.1.5 Accounting Use Case Diagram (Part 1 of 2)
