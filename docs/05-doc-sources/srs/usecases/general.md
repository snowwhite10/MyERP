The diagram shows the principal user classes and the Phase 1 modules: User, Sales, Purchase, Inventory, Accounting, Report and Settings. An approval use case extends the business use case whose documents it decides. Every user class is also a signed-in user. Permissions and company data scope still govern each operation.

The Production, Controlling, Quality, Maintenance, CRM, Human Resources, Project and Supply Chain modules belong to Phase 2; their use cases are shown only in the module diagrams of section 4.1.1.

```usecase
system MyERP - Phase 1
actor left operations Operational user
actor left finance Finance user
actor left analyst Manager or analyst
actor left steward Master data steward
actor left admin System administrator
actor right approver Approver
actor right reader Read-only user
actor right anyone Any signed-in user
case left sales Manage sales|Module 2 Sales
case left purchase Manage purchasing|Module 4 Purchase
case left inventory Manage inventory|Module 5 Inventory
case left accounting Manage accounting|Module 6 Accounting
case left report Analyze reports|Module 7 Report
case left master Maintain master data|Module 8 Settings
case left system Administer the system|Module 8 Settings
case right approve Approve or reject documents|Modules 2, 4, 5, 6 and 8
case right view View permitted records|Modules 2, 4, 5, 6 and 7
case right profile Use homepage and preferences|Module 1 User
link operations sales
link operations purchase
link operations inventory
link finance accounting
link finance report
link analyst report
link steward master
link admin system
extend approve sales
extend approve purchase
extend approve inventory
extend approve accounting
extend approve master
link approver approve
link reader view
link anyone profile
```

Figure 4.1 General Use Case Diagram (Phase 1)
