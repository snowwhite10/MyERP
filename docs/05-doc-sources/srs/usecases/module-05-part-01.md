The Inventory use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Inventory Query"])
    actor --> u1
    reader --> u1
    u2(["2 Other Inbound"])
    actor --> u2
    approver --> u2
    reader --> u2
    u3(["3 Other Outbound"])
    actor --> u3
    approver --> u3
    reader --> u3
    u4(["4 Product Assembly"])
    actor --> u4
    approver --> u4
    reader --> u4
    u5(["5 Product Disassembly"])
    actor --> u5
    approver --> u5
    reader --> u5
    u6(["6 Inventory Transfer"])
    actor --> u6
    approver --> u6
    reader --> u6
    u7(["7 Stocktake"])
    actor --> u7
    approver --> u7
    reader --> u7
    u20(["20 Select Data"])
    actor --> u20
    reader --> u20
    u21(["21 Inventory Foundation"])
    actor --> u21
    approver --> u21
    u22(["22 Inventory Posting Foundation"])
    actor --> u22
    u23(["23 Product Initial Stock"])
    actor --> u23
    reader --> u23
    u24(["24 Lot and Serial Tracking"])
    actor --> u24
    reader --> u24
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.5 Inventory Use Case Diagram (Part 1 of 2)
