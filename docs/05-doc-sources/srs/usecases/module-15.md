The Project use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Projects"])
    actor --> u1
    reader --> u1
    u2(["2 Project Budgets"])
    actor --> u2
    approver --> u2
    u3(["3 Project Time"])
    actor --> u3
    approver --> u3
    u4(["4 Resource Reservations"])
    actor --> u4
    reader --> u4
    u5(["5 Milestones"])
    actor --> u5
    approver --> u5
    reader --> u5
    u6(["6 Project Billing"])
    actor --> u6
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.15 Project Use Case Diagram
