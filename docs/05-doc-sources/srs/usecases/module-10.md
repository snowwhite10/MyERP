The Quality use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope. Read-only users can view the permitted records of: 10.1 Incoming Inspection; 10.2 In-process Inspection; 10.4 Quality Analysis.

```usecase
system MyERP - Quality
actor left primary Operational user
actor right approver Approver
actor right reader Read-only user
case left u10_1 10.1 Incoming Inspection
case left u10_2 10.2 In-process Inspection
case left u10_3 10.3 Nonconformance
case left u10_4 10.4 Quality Analysis
case right au10_1 Approve or reject Incoming Inspection
case right au10_3 Approve Nonconformance
case right view View permitted records
link primary u10_1
extend au10_1 u10_1
link approver au10_1
link primary u10_2
link primary u10_3
extend au10_3 u10_3
link approver au10_3
link primary u10_4
link reader view
```

Figure 4.1.1.10 Quality Use Case Diagram
