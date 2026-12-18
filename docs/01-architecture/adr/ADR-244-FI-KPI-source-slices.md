# ADR-244 — FI dashboard KPI source slices

Date: 2026-12-02
Status: Accepted

## Decision

Split WU-BI-003a3 into 003a3a (exact, fail-closed Posted sales revenue calculation), 003a3b (FI durable committed revenue reader and owner contract), and 003a3c (FI open AR as-of reader and owner contract). The BI dashboard consumes only FI Contracts. A pure calculation cannot claim a fixed source set or authorisation; those belong to the FI readers and must be proven with real SQL before a BI route displays a value.

## Reason

Revenue is an interval sum of saved net invoice and credit source amounts. Open AR is an as-of balance including allocations. They need different source sets and cutoff semantics. Separate tests prevent a valid calculation from being mistaken for a complete authorised product read.
