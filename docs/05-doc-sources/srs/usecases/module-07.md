The Report use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Manager or analyst"]
    u1(["1 Purchase Reports"])
    actor --> u1
    reader --> u1
    u2(["2 Sales Reports"])
    actor --> u2
    reader --> u2
    u3(["3 Production Reports"])
    actor --> u3
    reader --> u3
    u4(["4 Inventory Reports"])
    actor --> u4
    reader --> u4
    u5(["5 Financial Reports"])
    actor --> u5
    reader --> u5
    u6(["6 Management Dashboard KPIs"])
    actor --> u6
    approver --> u6
    reader --> u6
    u7(["7 Report Comparison, Drill-down and Scheduling"])
    actor --> u7
    approver --> u7
    reader --> u7
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.7 Report Use Case Diagram
