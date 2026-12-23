The CRM use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 13.1 Sales Leads; 13.2 Sales Opportunities; 13.3 Customer Interactions; 13.5 Service Tickets.

```usecase
system MyERP - CRM
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u13_1 13.1 Sales Leads
case left u13_2 13.2 Sales Opportunities
case left u13_3 13.3 Customer Interactions
case left u13_4 13.4 Marketing Campaigns
case left u13_5 13.5 Service Tickets
case right au13_4 Approve Marketing Campaigns
case right view View permitted records
link primary u13_1
link primary u13_2
link primary u13_3
link primary u13_4
extend au13_4 u13_4
link approver au13_4
link primary u13_5
link reader view
```

Figure 4.1.1.13 CRM Use Case Diagram
