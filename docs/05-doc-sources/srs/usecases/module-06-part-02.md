The Accounting use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Finance user"]
    u13(["13 External Bank Reconciliation"])
    actor --> u13
    approver --> u13
    reader --> u13
    u14(["14 Fixed Asset Acquisition"])
    actor --> u14
    approver --> u14
    reader --> u14
    u15(["15 Fixed Asset Depreciation"])
    actor --> u15
    u16(["16 Fixed Asset Disposal"])
    actor --> u16
    approver --> u16
    reader --> u16
    u17(["17 Tax Source and Filing"])
    actor --> u17
    approver --> u17
    reader --> u17
    u18(["18 Foreign-Currency Exposure and Exchange Differences"])
    actor --> u18
    approver --> u18
    reader --> u18
    u19(["19 Financial Report Sources"])
    actor --> u19
    reader --> u19
    u20(["20 Month and Year Close"])
    actor --> u20
    approver --> u20
    reader --> u20
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.6 Accounting Use Case Diagram (Part 2 of 2)
