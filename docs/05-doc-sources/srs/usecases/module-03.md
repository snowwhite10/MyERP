The Production use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 BOM and BOM Groups"])
    actor --> u1
    approver --> u1
    reader --> u1
    u2(["2 Production Plans"])
    actor --> u2
    approver --> u2
    reader --> u2
    u3(["3 Material Requisitions"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Production Inbound"])
    actor --> u4
    approver --> u4
    reader --> u4
    u5(["5 Production Routing"])
    actor --> u5
    approver --> u5
    u6(["6 Master Production Schedule"])
    actor --> u6
    u7(["7 Material Requirements Planning"])
    actor --> u7
    u8(["8 Work Orders"])
    actor --> u8
    u9(["9 Capacity and Shop Floor"])
    actor --> u9
    reader --> u9
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.3 Production Use Case Diagram
