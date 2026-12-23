The Accounting use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 6.13 External Bank Reconciliation; 6.14 Fixed Asset Acquisition; 6.16 Fixed Asset Disposal; 6.19 Financial Report Sources.

```usecase
system MyERP - Accounting
actor left primary Finance user
actor right approver Approver
actor right reader Read-only user
case left u6_11 6.11 Customer and Supplier Statement Source
case left u6_12 6.12 Cash and Bank Book
case left u6_13 6.13 External Bank Reconciliation
case left u6_14 6.14 Fixed Asset Acquisition
case left u6_15 6.15 Fixed Asset Depreciation
case left u6_16 6.16 Fixed Asset Disposal
case left u6_17 6.17 Tax Source and Filing
case left u6_18 6.18 Foreign-Currency Exposure and Exchange Differences
case left u6_19 6.19 Financial Report Sources
case left u6_20 6.20 Month and Year Close
case right au6_13 Approve or reject External Bank Reconciliation
case right au6_16 Approve Fixed Asset Disposal
case right au6_17 Approve Tax Filings
case right view View permitted records
link primary u6_11
link primary u6_12
link primary u6_13
extend au6_13 u6_13
link approver au6_13
link primary u6_14
link primary u6_15
link primary u6_16
extend au6_16 u6_16
link approver au6_16
link primary u6_17
extend au6_17 u6_17
link approver au6_17
link primary u6_18
link primary u6_19
link primary u6_20
link reader view
```

Figure 4.1.1.6 Accounting Use Case Diagram (Part 2 of 2)
