The CRM use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 12.1 Sales Leads; 12.2 Sales Opportunities; 12.3 Customer Interactions; 12.5 Service Tickets.

```usecase
system MyERP - CRM
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u12_1 12.1 Sales Leads
case left u12_2 12.2 Sales Opportunities
case left u12_3 12.3 Customer Interactions
case left u12_4 12.4 Marketing Campaigns
case left u12_5 12.5 Service Tickets
case right au12_4 Approve Marketing Campaigns
case right view View permitted records
link primary u12_1
link primary u12_2
link primary u12_3
link primary u12_4
extend au12_4 u12_4
link approver au12_4
link primary u12_5
link reader view
```

Figure 4.1.1.12 CRM Use Case Diagram
