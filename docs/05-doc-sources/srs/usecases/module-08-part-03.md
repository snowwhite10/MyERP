The Settings use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["System administrator"]
    steward["Master data steward"]
    u27(["27 Audit Log"])
    actor --> u27
    approver --> u27
    u28(["28 Document Number Rule"])
    actor --> u28
    u29(["29 Approval Workflow"])
    actor --> u29
    approver --> u29
    u30(["30 Development Seed Data"])
    actor --> u30
    u31(["31 Shared Dialogs and Page Templates"])
    actor --> u31
    u32(["32 IP Whitelist"])
    actor --> u32
    approver --> u32
    u33(["33 In-app Notification"])
    actor --> u33
    u34(["34 Master Data Portal"])
    steward --> u34
    u35(["35 Currency"])
    steward --> u35
    u36(["36 Exchange Rate"])
    steward --> u36
    u37(["37 Tax Code"])
    steward --> u37
    u38(["38 Tax Rate"])
    steward --> u38
    approver["Approver"]
```

Figure 4.1.1.8 Settings Use Case Diagram (Part 3 of 4)
