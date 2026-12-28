The Settings use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope.

```usecase
system MyERP - Settings
actor left primary Master data steward
actor right approver Approver
case left u7_1 7.1 Client Management
case left u7_2 7.2 Supplier Management
case left u7_3 7.3 Product Management
case left u7_4 7.4 Warehouse Management
case left u7_5 7.5 Account Management
case left u7_6 7.6 Process Management
case left u7_7 7.7 Client Category
case left u7_8 7.8 Supplier Category
case left u7_9 7.9 Item Category
case right au7_1 Approve or reject Clients
case right au7_2 Approve or reject Suppliers
link primary u7_1
extend au7_1 u7_1
link approver au7_1
link primary u7_2
extend au7_2 u7_2
link approver au7_2
link primary u7_3
link primary u7_4
link primary u7_5
link primary u7_6
link primary u7_7
link primary u7_8
link primary u7_9
```

Figure 4.1.1.7 Settings Use Case Diagram (Part 1 of 5)
