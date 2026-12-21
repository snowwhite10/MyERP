The Purchase use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Purchase Order"])
    actor --> u1
    approver --> u1
    reader --> u1
    u2(["2 Purchase Inbound"])
    actor --> u2
    approver --> u2
    reader --> u2
    u3(["3 Purchase Requisition"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Request for Quotation"])
    actor --> u4
    reader --> u4
    u5(["5 Supplier Quotation"])
    actor --> u5
    reader --> u5
    u6(["6 Quotation Comparison"])
    actor --> u6
    u7(["7 Purchase Return"])
    actor --> u7
    approver --> u7
    reader --> u7
    u8(["8 Purchase Invoice and Three-Way Match"])
    actor --> u8
    reader --> u8
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.4 Purchase Use Case Diagram
