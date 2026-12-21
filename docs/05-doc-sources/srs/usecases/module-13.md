The CRM use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope.

```mermaid
flowchart LR
    actor["Operational user"]
    u1(["1 Sales Leads"])
    actor --> u1
    reader --> u1
    u2(["2 Sales Opportunities"])
    actor --> u2
    reader --> u2
    u3(["3 Customer Interactions"])
    actor --> u3
    reader --> u3
    u4(["4 Marketing Campaigns"])
    actor --> u4
    approver --> u4
    u5(["5 Service Tickets"])
    actor --> u5
    reader --> u5
    approver["Approver"]
    reader["Read-only user"]
```

Figure 4.1.1.13 CRM Use Case Diagram
