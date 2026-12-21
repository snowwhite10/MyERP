The Settings use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["System administrator"]
    steward["Master data steward"]
    u1(["1 Client Management"])
    steward --> u1
    approver --> u1
    u2(["2 Supplier Management"])
    steward --> u2
    approver --> u2
    u3(["3 Product Management"])
    steward --> u3
    u4(["4 Warehouse Management"])
    steward --> u4
    u5(["5 Account Management"])
    steward --> u5
    u7(["7 Process Management"])
    steward --> u7
    u8(["8 Client Category"])
    steward --> u8
    u9(["9 Supplier Category"])
    steward --> u9
    u10(["10 Item Category"])
    steward --> u10
    u11(["11 Item Brand"])
    steward --> u11
    u12(["12 Income & Expense Category"])
    steward --> u12
    u13(["13 Unit of Measurement"])
    steward --> u13
    approver["Approver"]
```

Figure 4.1.1.8 Settings Use Case Diagram (Part 1 of 4)
