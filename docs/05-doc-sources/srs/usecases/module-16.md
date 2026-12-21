The Supply Chain use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Demand Forecasts"])
    actor --> u1
    approver --> u1
    u2(["2 Transport Planning"])
    actor --> u2
    u3(["3 Supplier Collaboration"])
    actor --> u3
    approver --> u3
    reader --> u3
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.16 Supply Chain Use Case Diagram
