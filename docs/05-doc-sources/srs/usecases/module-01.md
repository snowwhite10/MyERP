The User use cases below correspond to the defined requirements and carry their numbers. Every user class is a signed-in user.

```usecase
system MyERP - User
actor left primary Any signed-in user
case left u1_1_2 1.1.2 Change password
case left u1_1_4 1.1.4 View the homepage
case left u1_1_5 1.1.5 Save language and theme preferences
link primary u1_1_2
link primary u1_1_4
link primary u1_1_5
```

Figure 4.1.1.1 User Use Case Diagram
