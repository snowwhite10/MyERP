The Accounting use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Finance user"]
    u1(["1 Sales Collection"])
    actor --> u1
    approver --> u1
    reader --> u1
    u2(["2 Other Collection"])
    actor --> u2
    approver --> u2
    reader --> u2
    u3(["3 Purchase Payment"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Other Payment"])
    actor --> u4
    approver --> u4
    reader --> u4
    u5(["5 Collection Write-off"])
    actor --> u5
    approver --> u5
    reader --> u5
    u6(["6 Payment Write-off"])
    actor --> u6
    approver --> u6
    reader --> u6
    u7(["7 Customer Credit Limit"])
    actor --> u7
    reader --> u7
    u8(["8 Sales Receivable Posting"])
    actor --> u8
    reader --> u8
    u9(["9 Purchase Payable Posting"])
    actor --> u9
    reader --> u9
    u10(["10 General Ledger Posting"])
    actor --> u10
    u11(["11 Customer and Supplier Statement Source"])
    actor --> u11
    u12(["12 Cash and Bank Book"])
    actor --> u12
    reader --> u12
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.6 Accounting Use Case Diagram (Part 1 of 2)
