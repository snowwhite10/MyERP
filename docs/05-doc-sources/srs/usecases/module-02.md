The Sales use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Sales Quotation"])
    actor --> u1
    approver --> u1
    reader --> u1
    u2(["2 Sales Order"])
    actor --> u2
    approver --> u2
    reader --> u2
    u3(["3 Sales Outbound"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Pricing and Discount"])
    actor --> u4
    approver --> u4
    u5(["5 Sales Invoice"])
    actor --> u5
    u6(["6 Credit Control"])
    actor --> u6
    approver --> u6
    u7(["7 Sales Return"])
    actor --> u7
    approver --> u7
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.2 Sales Use Case Diagram
