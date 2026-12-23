The Accounting use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 6.1 Sales Collection; 6.2 Other Collection; 6.3 Purchase Payment; 6.4 Other Payment; 6.5 Collection Write-off; 6.6 Payment Write-off; 6.8 Sales Receivable Posting; 6.9 Purchase Payable Posting.

```usecase
system MyERP - Accounting
actor left primary Finance user
actor right approver Approver
actor right reader Read-only user
case left u6_1 6.1 Sales Collection
case left u6_2 6.2 Other Collection
case left u6_3 6.3 Purchase Payment
case left u6_4 6.4 Other Payment
case left u6_5 6.5 Collection Write-off
case left u6_6 6.6 Payment Write-off
case left u6_7 6.7 Customer Credit Limit
case left u6_8 6.8 Sales Receivable Posting
case left u6_9 6.9 Purchase Payable Posting
case left u6_10 6.10 General Ledger Posting
case right au6_1 Approve or reject Sales Collection
case right au6_2 Approve or reject Other Collection
case right au6_3 Approve or reject Purchase Payment
case right au6_4 Approve or reject Other Payment
case right au6_5 Approve or reject Collection Write-off
case right au6_6 Approve or reject Payment Write-off
case right view View permitted records
link primary u6_1
extend au6_1 u6_1
link approver au6_1
link primary u6_2
extend au6_2 u6_2
link approver au6_2
link primary u6_3
extend au6_3 u6_3
link approver au6_3
link primary u6_4
extend au6_4 u6_4
link approver au6_4
link primary u6_5
extend au6_5 u6_5
link approver au6_5
link primary u6_6
extend au6_6 u6_6
link approver au6_6
link primary u6_7
link primary u6_8
link primary u6_9
link primary u6_10
link reader view
```

Figure 4.1.1.6 Accounting Use Case Diagram (Part 1 of 2)
