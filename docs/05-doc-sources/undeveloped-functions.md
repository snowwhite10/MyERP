# Undeveloped functions (left out of SRS, SDS and the requirements workbook)

ADR-299. The sub-functions and requirements listed here belong to developed modules but are not developed yet: they have
no screen, and their test-plan cases have not passed (some have backend rule classes with unit tests only). DocGen leaves them out of the SRS, SDS and requirements workbook; their rows in
`docs/02-modules/*/requirements.md` only keep the design draft. A sub-function whose requirements are all listed is left
out as well. Data structures of real database tables are still output; only their links to these requirements are removed,
and test cases that only verify these requirements are not traced.

Every listed sub-function must be numbered after the developed sub-functions of its module, and a listed requirement
after the developed requirements of its sub-function, so that the output has no numbering gap (DocGen reports
`NUMBERING_GAP`). Move entries to the end with `renumber-requirements.mjs --sub-last` before adding them here.

Remove a row as soon as the function is developed (screen or API delivered and its tests pass); renumber first if
it now sits before another undeveloped entry.

Only the first column is read by DocGen: `REQ_F411M.S` is a whole sub-function, `REQ_F411M.S.Q` one requirement.

| Function | Name | Why it is not output |
|---|---|---|
| REQ_F4114.16 | Posted Movement Cursor for Consumers | Backend contract with unit and integration tests only; it has no screen of its own and no consumer reads it yet. |
| REQ_F4115.14 | External Bank Reconciliation | Design only: no table, API, screen or test. |
| REQ_F4115.15 | Fixed Asset Acquisition | Backend draft and approval API with unit tests exist, but there is no screen and every test-plan case is still TODO. |
| REQ_F4115.16 | Fixed Asset Depreciation | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.17 | Fixed Asset Disposal | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.18 | Tax Source and Filing | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.19 | Foreign-Currency Exposure and Exchange Differences | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.20 | Month and Year Close | Design only: no table, API, screen or test. |
| REQ_F4116.5.3 | Approved Sales Order Count KPI | The source contract exists, but the dashboard does not show this card yet. |
| REQ_F4116.5.4 | Low Stock Item Count KPI | The source contract exists, but the dashboard does not show this card yet. |
| REQ_F4116.6 | Production Reports | Reads the phase 2 Production module, which is not developed. |
| REQ_F4116.7 | Report Comparison, Drill-down and Scheduling | Design only: no table, API, screen or test. |
| REQ_F4117.3.8 | Base-unit conversion evidence | Design only: no API or test. |
