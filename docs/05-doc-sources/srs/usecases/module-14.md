The Human Resources use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 14.2 Workforce Assignment; 14.5 Leave; 14.7 Performance Reviews; 14.8 Training.

```usecase
system MyERP - Human Resources
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u14_1 14.1 Employee Records
case left u14_2 14.2 Workforce Assignment
case left u14_3 14.3 Attendance
case left u14_4 14.4 Payroll
case left u14_5 14.5 Leave
case left u14_6 14.6 Recruitment
case left u14_7 14.7 Performance Reviews
case left u14_8 14.8 Training
case right au14_3 Approve Attendance
case right au14_4 Approve Payroll
case right au14_5 Approve Leave
case right au14_7 Approve Performance Reviews
case right view View permitted records
link primary u14_1
link primary u14_2
link primary u14_3
extend au14_3 u14_3
link approver au14_3
link primary u14_4
extend au14_4 u14_4
link approver au14_4
link primary u14_5
extend au14_5 u14_5
link approver au14_5
link primary u14_6
link primary u14_7
extend au14_7 u14_7
link approver au14_7
link primary u14_8
link reader view
```

Figure 4.1.1.14 Human Resources Use Case Diagram
