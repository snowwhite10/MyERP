The Quality use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Incoming Inspection"])
    actor --> u1
    approver --> u1
    reader --> u1
    u2(["2 In-process Inspection"])
    actor --> u2
    reader --> u2
    u3(["3 Nonconformance"])
    actor --> u3
    approver --> u3
    u4(["4 Quality Analysis"])
    actor --> u4
    reader --> u4
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.11 Quality Use Case Diagram
