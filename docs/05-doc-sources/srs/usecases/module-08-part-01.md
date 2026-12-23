The Settings use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope.

```usecase
system MyERP - Settings
actor left primary Master data steward
actor right approver Approver
case left u8_1 8.1 Client Management
case left u8_2 8.2 Supplier Management
case left u8_3 8.3 Product Management
case left u8_4 8.4 Warehouse Management
case left u8_5 8.5 Account Management
case left u8_7 8.7 Process Management
case left u8_8 8.8 Client Category
case left u8_9 8.9 Supplier Category
case left u8_10 8.10 Item Category
case right au8_1 Approve or reject Clients
case right au8_2 Approve or reject Suppliers
link primary u8_1
extend au8_1 u8_1
link approver au8_1
link primary u8_2
extend au8_2 u8_2
link approver au8_2
link primary u8_3
link primary u8_4
link primary u8_5
link primary u8_7
link primary u8_8
link primary u8_9
link primary u8_10
```

Figure 4.1.1.8 Settings Use Case Diagram (Part 1 of 5)
