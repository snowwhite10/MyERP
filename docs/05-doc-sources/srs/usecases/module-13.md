The Human Resources use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 13.2 Workforce Assignment; 13.5 Leave; 13.7 Performance Reviews; 13.8 Training.

```usecase
system MyERP - Human Resources
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u13_1 13.1 Employee Records
case left u13_2 13.2 Workforce Assignment
case left u13_3 13.3 Attendance
case left u13_4 13.4 Payroll
case left u13_5 13.5 Leave
case left u13_6 13.6 Recruitment
case left u13_7 13.7 Performance Reviews
case left u13_8 13.8 Training
case right au13_3 Approve Attendance
case right au13_4 Approve Payroll
case right au13_5 Approve Leave
case right au13_7 Approve Performance Reviews
case right view View permitted records
link primary u13_1
link primary u13_2
link primary u13_3
extend au13_3 u13_3
link approver au13_3
link primary u13_4
extend au13_4 u13_4
link approver au13_4
link primary u13_5
extend au13_5 u13_5
link approver au13_5
link primary u13_6
link primary u13_7
extend au13_7 u13_7
link approver au13_7
link primary u13_8
link reader view
```

Figure 4.1.1.13 Human Resources Use Case Diagram
