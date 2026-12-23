The Settings use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope.

```usecase
system MyERP - Settings
actor left primary System administrator
actor right approver Approver
case left u8_26 8.26 Web Security Middleware
case left u8_27 8.27 Audit Log
case left u8_28 8.28 Document Number Rule
case left u8_29 8.29 Approval Workflow
case left u8_30 8.30 Development Seed Data
case left u8_31 8.31 Shared Dialogs and Page Templates
case left u8_32 8.32 IP Whitelist
case left u8_33 8.33 In-app Notification
case right au8_29 Approve or reject Submitted Documents
link primary u8_26
link primary u8_27
link primary u8_28
link primary u8_29
extend au8_29 u8_29
link approver au8_29
link primary u8_30
link primary u8_31
link primary u8_32
link primary u8_33
```

Figure 4.1.1.8 Settings Use Case Diagram (Part 5 of 5)
