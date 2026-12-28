The Accounting use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 5.11 Customer and Supplier Statement Source; 5.12 Cash and Bank Book; 5.13 Financial Report Sources.

```usecase
system MyERP - Accounting
actor left primary Finance user
actor right reader Read-only user
case left u5_11 5.11 Customer and Supplier Statement Source
case left u5_12 5.12 Cash and Bank Book
case left u5_13 5.13 Financial Report Sources
case right view View permitted records
link primary u5_11
link primary u5_12
link primary u5_13
link reader view
```

Figure 4.1.1.5 Accounting Use Case Diagram (Part 2 of 2)
