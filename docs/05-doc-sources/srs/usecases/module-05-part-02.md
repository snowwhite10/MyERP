The Inventory use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u25(["25 Inventory Valuation"])
    actor --> u25
    approver --> u25
    reader --> u25
    u26(["26 Safety Stock"])
    actor --> u26
    approver --> u26
    reader --> u26
    u27(["27 Inventory Movement Report"])
    actor --> u27
    reader --> u27
    u28(["28 Posted Movement Snapshot Reader"])
    actor --> u28
    reader --> u28
    u29(["29 Inventory Demo Number Rules"])
    actor --> u29
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.5 Inventory Use Case Diagram (Part 2 of 2)
