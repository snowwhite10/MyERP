# Undeveloped functions (left out of SRS, SDS and the requirements workbook)

ADR-299, ADR-308. The sub-functions and requirements listed here belong to developed modules but are not developed yet: they have
no screen, and their test-plan cases have not passed (some have backend rule classes with unit tests only). DocGen leaves them out of the SRS, SDS and requirements workbook; their rows in
`docs/02-modules/*/requirements.md` only keep the design draft. A sub-function whose requirements are all listed is left
out as well. A data structure whose related requirements are all listed is left out too, even when its table exists in the
database (number it last with `--ds-last`); a table shared with a developed function only loses its links to these requirements,
and test cases that only verify these requirements are not traced.

Every listed sub-function must be numbered after the developed sub-functions of its module, and a listed requirement
after the developed requirements of its sub-function, so that the output has no numbering gap (DocGen reports
`NUMBERING_GAP`). Move entries to the end with `renumber-requirements.mjs --sub-last` before adding them here.

Remove a row as soon as the function is developed (screen or API delivered and its tests pass); renumber first if
it now sits before another undeveloped entry.

Only the first column is read by DocGen: `REQ_F411M.S` is a whole sub-function, `REQ_F411M.S.Q` one requirement.

| Function | Name | Why it is not output |
|---|---|---|
| REQ_F4112.1.3 | Quotation submission, approval and voiding | API only: no screen has these actions. |
| REQ_F4112.2.6 | Sales order deletion and cancellation | API only: no screen has these actions. |
| REQ_F4113.4.6 | Request for quotation deletion | API only: no screen has this action. |
| REQ_F4113.8.6 | Purchase invoice voiding | Design only: no API or screen. |
| REQ_F4114.16 | Posted Movement Snapshot Reader | Design only: no contract, table, API or test. |
| REQ_F4115.9.7 | Purchase credit | API with tests exists, but there is no screen. |
| REQ_F4115.12.6 | Book balance against external bank reconciliation | Depends on REQ_F4115.14; no bank statement data exists. |
| REQ_F4115.14 | External Bank Reconciliation | Design only: no table, API, screen or test. |
| REQ_F4115.15 | Fixed Asset Acquisition | Draft, approval and posting API with integration tests exist, but there is no screen. |
| REQ_F4115.16 | Fixed Asset Depreciation | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.17 | Fixed Asset Disposal | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.18 | Tax Source and Filing | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.19 | Foreign-Currency Exposure and Exchange Differences | Only domain rule classes with unit tests exist; no API or screen, test-plan cases TODO. |
| REQ_F4115.20 | Month and Year Close | Design only: no table, API, screen or test. |
| REQ_F4116.6 | Production Reports | Reads the phase 2 Production module, which is not developed. |
| REQ_F4116.7 | Report Comparison, Drill-down and Scheduling | Design only: no table, API, screen or test. |
| REQ_F4117.3.8 | Base-unit conversion evidence | Design only: no API or test. |
| REQ_F4117.6.5 | Process lookup for production planning | No module uses it yet (Production is phase 2). |
| REQ_F4117.13.5 | Settlement method lookup | No module uses it yet. |
| REQ_F4117.16.3 | Print settings for printing modules | No document print reads the settings yet. |
| REQ_F4117.17.3 | Logo and stamp for printing modules | No document print reads the images yet. |
| REQ_F4117.28.6 | Standard document page template | The component exists, but no screen uses it. |
