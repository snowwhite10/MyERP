The Controlling use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Finance user"]
    u1(["1 Cost Centers"])
    actor --> u1
    reader --> u1
    u2(["2 Profit Centers"])
    actor --> u2
    reader --> u2
    u3(["3 Product Costing"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Budgets and Variances"])
    actor --> u4
    approver --> u4
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.10 Controlling Use Case Diagram
