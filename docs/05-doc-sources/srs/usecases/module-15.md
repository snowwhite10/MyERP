The Project use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 15.1 Projects; 15.4 Resource Reservations; 15.5 Milestones.

```usecase
system MyERP - Project
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u15_1 15.1 Projects
case left u15_2 15.2 Project Budgets
case left u15_3 15.3 Project Time
case left u15_4 15.4 Resource Reservations
case left u15_5 15.5 Milestones
case left u15_6 15.6 Project Billing
case right au15_2 Approve or reject Project Budgets
case right au15_3 Approve Project Time
case right au15_5 Approve Milestones
case right view View permitted records
link primary u15_1
link primary u15_2
extend au15_2 u15_2
link approver au15_2
link primary u15_3
extend au15_3 u15_3
link approver au15_3
link primary u15_4
link primary u15_5
extend au15_5 u15_5
link approver au15_5
link primary u15_6
link reader view
```

Figure 4.1.1.14 Project Use Case Diagram
