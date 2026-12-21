The Human Resources use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Employee Records"])
    actor --> u1
    approver --> u1
    u2(["2 Workforce Assignment"])
    actor --> u2
    reader --> u2
    u3(["3 Attendance"])
    actor --> u3
    approver --> u3
    u4(["4 Payroll"])
    actor --> u4
    approver --> u4
    u5(["5 Leave"])
    actor --> u5
    approver --> u5
    reader --> u5
    u6(["6 Recruitment"])
    actor --> u6
    approver --> u6
    u7(["7 Performance Reviews"])
    actor --> u7
    approver --> u7
    reader --> u7
    u8(["8 Training"])
    actor --> u8
    reader --> u8
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.14 Human Resources Use Case Diagram
