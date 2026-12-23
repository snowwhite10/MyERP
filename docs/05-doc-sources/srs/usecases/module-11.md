The Quality use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 11.1 Incoming Inspection; 11.2 In-process Inspection; 11.4 Quality Analysis.

```usecase
system MyERP - Quality
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u11_1 11.1 Incoming Inspection
case left u11_2 11.2 In-process Inspection
case left u11_3 11.3 Nonconformance
case left u11_4 11.4 Quality Analysis
case right au11_1 Approve or reject Incoming Inspection
case right au11_3 Approve Nonconformance
case right view View permitted records
link primary u11_1
extend au11_1 u11_1
link approver au11_1
link primary u11_2
link primary u11_3
extend au11_3 u11_3
link approver au11_3
link primary u11_4
link reader view
```

Figure 4.1.1.11 Quality Use Case Diagram
