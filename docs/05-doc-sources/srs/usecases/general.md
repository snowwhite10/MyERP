The diagram shows the principal user classes and the functional modules covered by this specification. Permissions and company data scope still govern each operation.

```mermaid
flowchart LR
    admin["System administrator"]
    steward["Master data steward"]
    operations["Operational user"]
    approver["Approver"]
    finance["Finance user"]
    analyst["Manager or analyst"]
    reader["Read-only user"]
    m1(["User"])
    operations --> m1
    admin --> m1
    reader --> m1
    m2(["Sales"])
    operations --> m2
    approver --> m2
    reader --> m2
    m3(["Production"])
    operations --> m3
    approver --> m3
    reader --> m3
    m4(["Purchase"])
    operations --> m4
    approver --> m4
    reader --> m4
    m5(["Inventory"])
    operations --> m5
    approver --> m5
    reader --> m5
    m6(["Accounting"])
    finance --> m6
    approver --> m6
    reader --> m6
    m7(["Report"])
    analyst --> m7
    finance --> m7
    reader --> m7
    m8(["Settings"])
    admin --> m8
    steward --> m8
    m10(["Controlling"])
    finance --> m10
    analyst --> m10
    m11(["Quality"])
    operations --> m11
    approver --> m11
    reader --> m11
    m12(["Maintenance"])
    operations --> m12
    approver --> m12
    reader --> m12
    m13(["CRM"])
    operations --> m13
    approver --> m13
    reader --> m13
    m14(["Human Resources"])
    operations --> m14
    approver --> m14
    reader --> m14
    m15(["Project"])
    operations --> m15
    approver --> m15
    reader --> m15
    m16(["Supply Chain"])
    operations --> m16
    approver --> m16
    reader --> m16
```

Figure 4.1 General Use Case Diagram
