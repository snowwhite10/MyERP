The Maintenance use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Equipment"])
    actor --> u1
    reader --> u1
    u2(["2 Preventive Maintenance"])
    actor --> u2
    reader --> u2
    u3(["3 Maintenance Orders"])
    actor --> u3
    approver --> u3
    u4(["4 Spare Parts"])
    actor --> u4
    reader --> u4
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.12 Maintenance Use Case Diagram
