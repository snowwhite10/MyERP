The Settings use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope.

```usecase
system MyERP - Settings
actor left primary System administrator
actor right approver Approver
case left u7_23 7.23 Role, Permission and Data Scope
case left u7_24 7.24 Web Security Middleware
case left u7_25 7.25 Audit Log
case left u7_26 7.26 Document Number Rule
case left u7_27 7.27 Approval Workflow
case left u7_28 7.28 Shared Dialogs and Page Templates
case left u7_29 7.29 IP Whitelist
case left u7_30 7.30 In-app Notification
case right au7_27 Approve or reject Submitted Documents
link primary u7_23
link primary u7_24
link primary u7_25
link primary u7_26
link primary u7_27
extend au7_27 u7_27
link approver au7_27
link primary u7_28
link primary u7_29
link primary u7_30
```

Figure 4.1.1.7 Settings Use Case Diagram (Part 5 of 5)
