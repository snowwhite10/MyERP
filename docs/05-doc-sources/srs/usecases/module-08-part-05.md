The Settings use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope.

```usecase
system MyERP - Settings
actor left primary System administrator
actor right approver Approver
case left u8_23 8.23 Role, Permission and Data Scope
case left u8_24 8.24 Web Security Middleware
case left u8_25 8.25 Audit Log
case left u8_26 8.26 Document Number Rule
case left u8_27 8.27 Approval Workflow
case left u8_28 8.28 Shared Dialogs and Page Templates
case left u8_29 8.29 IP Whitelist
case left u8_30 8.30 In-app Notification
case right au8_27 Approve or reject Submitted Documents
link primary u8_23
link primary u8_24
link primary u8_25
link primary u8_26
link primary u8_27
extend au8_27 u8_27
link approver au8_27
link primary u8_28
link primary u8_29
link primary u8_30
```

Figure 4.1.1.8 Settings Use Case Diagram (Part 5 of 5)
