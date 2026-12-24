The Project use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 14.1 Projects; 14.4 Resource Reservations; 14.5 Milestones.

```usecase
system MyERP - Project
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u14_1 14.1 Projects
case left u14_2 14.2 Project Budgets
case left u14_3 14.3 Project Time
case left u14_4 14.4 Resource Reservations
case left u14_5 14.5 Milestones
case left u14_6 14.6 Project Billing
case right au14_2 Approve or reject Project Budgets
case right au14_3 Approve Project Time
case right au14_5 Approve Milestones
case right view View permitted records
link primary u14_1
link primary u14_2
extend au14_2 u14_2
link approver au14_2
link primary u14_3
extend au14_3 u14_3
link approver au14_3
link primary u14_4
link primary u14_5
extend au14_5 u14_5
link approver au14_5
link primary u14_6
link reader view
```

Figure 4.1.1.14 Project Use Case Diagram
