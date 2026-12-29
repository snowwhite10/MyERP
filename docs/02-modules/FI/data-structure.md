# FI data structure

WU-FI-003c2 adds no table or migration. Interface 5.28 reads existing `ap_purchase_source` and `ap_posted_payable` through the WU-FI-003c1 API and displays the GL journal ID stored on the FI source.

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.144 | 1.0 | ar_revenue_manifest | This table stores an immutable, actor-bound, company-bound and interval-bound committed revenue source capture with its integrity digest and expiry. | Developer | REQ_F4116.5.1 |
| REQ_DS43.145 | 1.0 | ar_open_manifest | This table stores an immutable, actor-bound, company-bound and as-of-date-bound FI open receivables source capture, including exact source JSON, SHA-256, source counts and expiry. | Developer | REQ_F4116.5.2, REQ_F4115.13.1 |
| REQ_DS43.148 | 1.1 | ar_statement_manifest | This table stores one immutable, actor-bound, company-bound and customer- or supplier-bound (`partner_kind` Customer/Supplier) statement source capture with an inclusive date range, base currency, exact FI movement JSON, SHA-256, line count and expiry. | Developer | REQ_F4115.11.1, REQ_F4115.11.2, REQ_F4115.11.3, REQ_F4116.4.4, REQ_F4116.4.5 |
| REQ_DS43.149 | 1.0 | fi_cash_book_line | This table stores the original fund identity and same-posting GL source, journal and cash-side line of a future cash or bank book movement. | Developer | REQ_F4115.12.1, REQ_F4115.12.2 |
| REQ_DS43.156 | 1.1 | ar_report_manifest | This table stores one immutable, actor-scope-bound and company-bound FI detail report manifest: report kind (ArDetail/ApDetail/OtherIncomeExpense/CashBook), the repeated binding (partner or fund account, as-of or from/through, kind filter, base currency, page size), cutoff sequence, content digest, ordered member IDs and full-set totals (manifest JSON), the complete report rows (report JSON), payload SHA-256, member count (0–10,000) and expiry. | Developer | REQ_F4115.13.1, REQ_F4115.13.2, REQ_F4115.13.3, REQ_F4116.4.2, REQ_F4116.4.3, REQ_F4116.4.6, REQ_F4116.4.7, REQ_F4115.12.2, REQ_F4116.4.1 |
| REQ_DS43.162 | 1.0 | ap_purchase_credit_doc | This table stores a company-scoped FI purchase credit Draft header, permanent document number, supplier, date, base currency, total, status, version, remark and soft-delete audit. | Developer | REQ_F4115.9.7 |
| REQ_DS43.163 | 1.0 | ap_purchase_credit_doc_line | This table stores ordered FI purchase credit Draft allocations, with company-scoped foreign keys to the credit header and FI Posted payable. | Developer | REQ_F4115.9.7 |
| REQ_DS43.164 | 1.0 | ap_purchase_credit_source | This table stores one immutable FI Posted purchase credit source per saved document, with its company, document version, supplier, business date, base currency, gross reduction, fingerprint and balanced GL journal link. | Developer | REQ_F4115.9.7 |
| REQ_DS43.165 | 1.0 | ap_purchase_credit_allocation | This table stores one immutable base-currency reduction of a FI Posted payable by a committed purchase credit source; company-scoped source and payable keys prevent cross-company linkage. | Developer | REQ_F4115.9.7 |
| REQ_DS43.157 | 1.0 | fi_cash_opening | This table stores one permanent opening claim per company fund account, its effective date and base-currency amount, workflow evidence and optional matching GL source and journal; only Posted certifies history. | Developer | REQ_F4115.12.1, REQ_F4115.12.2, REQ_F4115.12.3, REQ_F4115.12.4, REQ_F4115.12.5 |

WU-FI-010a3b1a (2026-12-19T14:22:00+08:00): `Finance_CashOpeningFoundation` creates empty `fi_cash_opening` with unique `(company_id, fund_account_id)` and optional company-scoped composite GL source/journal linkage. Draft has no approval or GL identity; Pending/Rejected carry a positive SYS approval ID/version but no GL identity; Posted carries approval evidence and either a nonzero amount with matching GL identity or an explicit zero amount without GL rows. The SYS approval and MD fund account remain scalar cross-module references. `fi_cash_book_line` remains the original cash-side projection. The table is not yet written by a command and does not make an account's history complete. Up/Down/Up succeeded on `myerp` with no existing opening rows.

WU-FI-010a3b1c (2026-12-19T14:47:05+08:00, ADR-283): `Finance_CashOpeningOffsetAccount` adds nullable `offset_account_id BIGINT` (MD account scalar reference, no FK) and CHECK `ck_fi_cash_opening_offset`: positive when present, and required for any non-Draft nonzero opening. Up/Down/Up succeeded on `myerp`. Posting now writes `gl_journal`/`gl_journal_line` through the GL source key and one `fi_cash_book_line` for a nonzero Posted opening.

```mermaid
erDiagram
    FI_CASH_OPENING }o--|| GL_SOURCE_KEY : nonzero_posting
    FI_CASH_OPENING }o--|| GL_JOURNAL : matching_source_and_journal
    GL_JOURNAL ||--o{ FI_CASH_BOOK_LINE : cash_side
    FI_CASH_OPENING {
        bigint id PK
        bigint company_id
        bigint fund_account_id
        date effective_date
        char_3 base_currency
        decimal_19_4 amount
        varchar_30 status
        bigint approval_instance_id
        int approval_instance_version
        bigint gl_source_key_id
        bigint gl_journal_id
    }
```

Change record (2026-12-18T18:00:45+08:00, WU-BI-001a16): REQ_DS43.154 and REQ_DS43.135 v1.0 → v1.1 add nullable category-label snapshots through `Finance_OtherSourceCategorySnapshot`. New Posted sources save the label; pre-migration rows remain null and are reported as incomplete, never filled from mutable MD data. Mapped account code/name already come from immutable `gl_journal_line` snapshots.

Change record (2026-12-18T19:00:15+08:00, WU-FI-OTHER-SNAPSHOT-BACKFILL, ADR-277): data-only migration `Finance_OtherSourceCategoryBackfill` fills a NULL `income_category_label`／`expense_category_label` from the MD category name only when that category (same company, matching direction) is provably unchanged since before the source was posted (`version = 1`, `updated_at IS NULL`, `created_at <= source.created_at`, non-blank name). Other NULL rows stay NULL and remain incomplete. Only the label column is written; immutability triggers are disabled for that one statement inside the migration transaction. Down changes no data. No schema change.
WU-FI-009a2 checkpoint: `Finance_CustomerStatementManifest` creates `ar_statement_manifest` with owner, partner, inclusive bounded range, currency and JSON CHECK constraints, a company/partner/expiry index and an UPDATE/DELETE refusal trigger. The FI source reader and paging contract are still pending. The table does not establish a financial cutoff until FI writes verified Posted rows in one Snapshot transaction.

WU-FI-009a3 (2026-12-10, ADR-260): `Finance_SupplierStatementManifestKind` adds `partner_kind varchar(10) NOT NULL DEFAULT 'Customer'` with CHECK `ck_ar_statement_manifest_partner_kind` (Customer/Supplier) and replaces the lookup index by `ix_ar_statement_manifest_company_id_partner_kind_partner_id_expires_at`. Down deletes supplier captures before dropping the column. Verified Up/Down/Up on the development `myerp` database.

The FI manifest codec now serialises every verified opening and period movement into `rows_json`, stores its SHA-256 and period line count, and recalculates the balance after hash and count checks on read. It does not itself verify SQL posting evidence or actor permission; the FI owner must perform those checks before persisting or returning a capture.

```mermaid
erDiagram
    AR_POSTED_RECEIVABLE ||--o{ AR_STATEMENT_MANIFEST : frozen_in
    AR_CREDIT_ALLOCATION ||--o{ AR_STATEMENT_MANIFEST : frozen_in
    AR_COLLECTION_ALLOCATION ||--o{ AR_STATEMENT_MANIFEST : frozen_in
    AR_STATEMENT_MANIFEST {
        bigint id PK
        bigint company_id
        bigint partner_id
        date from_date
        date through_date
        char_3 base_currency
        varchar_64 actor_scope_digest
        nvarchar_max rows_json
        varchar_64 rows_sha256
        int line_count
        datetimeoffset expires_at
    }
```

WU-BI-001a14 (ADR-271) adds `ar_report_manifest` through `Finance_ReportManifest`. A first AR detail page saves the ADR-094 manifest together with the complete Snapshot report rows; continuation pages and exports re-read only the saved rows, so a late or backdated post appears only in a new manifest. CHECK constraints: owner > 0, immutable audit columns, report kind, three-letter currency, page size 1–200, member count 0–10,000, cutoff > 0 and both payloads ISJSON. A trigger rejects UPDATE and DELETE. The `(company_id, expires_at)` index serves lookup by ID within the company and future expiry cleanup. Member IDs are FI principal or source IDs inside the integrity-checked JSON; there are no cross-module FKs.

WU-FI-010a3b2b (ADR-285, 2026-12-19T15:17:05+08:00) adds report kind `CashBook` through `Finance_CashBookManifestKind` (CHECK only; Down re-adds the old CHECK `WITH NOCHECK` because saved rows cannot be deleted). For `CashBook`, `partner_id` holds the MD fund-account ID, `from_date`/`through_date` the inclusive range and `cutoff_sequence` is 1 (the SQL Snapshot is the cutoff). Manifest JSON holds the ordered journal line IDs with opening, debits, credits and closing; report JSON holds the verified snapshot with running balances. REQ_DS43.156 version 1.0 → 1.1.

```mermaid
erDiagram
    AR_POSTED_RECEIVABLE ||--o{ AR_REPORT_MANIFEST : frozen_in
    AR_CREDIT_ALLOCATION ||--o{ AR_REPORT_MANIFEST : frozen_in
    AR_COLLECTION_ALLOCATION ||--o{ AR_REPORT_MANIFEST : frozen_in
    AR_REPORT_MANIFEST {
        bigint id PK
        bigint company_id
        bigint created_by
        varchar_30 report_kind
        varchar_64 actor_scope_digest
        bigint partner_id
        date as_of_date
        char_3 currency
        int page_size
        bigint cutoff_sequence
        varchar_64 content_digest
        nvarchar_max manifest_json
        nvarchar_max report_json
        varchar_64 payload_sha256
        int member_count
        datetimeoffset expires_at
    }
```

WU-BI-003a3c adds `ar_open_manifest` through `Finance_OpenArManifest`. The FI Snapshot reader fixes Posted invoice principals, credit allocations and collection write-offs; it does not use today's mutable `open_base_amount` to reconstruct an old balance. SQL CHECK constraints require a valid owner, three-letter base currency, JSON and nonnegative counts; an UPDATE/DELETE trigger preserves the saved set. The `(company_id, expires_at)` index supports expiry cleanup. `created_by`, `created_at` and `version=1` are immutable. The manifest references FI source IDs inside its integrity-checked JSON; cross-module IDs remain scalar.

```mermaid
erDiagram
    AR_POSTED_RECEIVABLE ||--o{ AR_OPEN_MANIFEST : captured_in
    AR_CREDIT_ALLOCATION ||--o{ AR_OPEN_MANIFEST : captured_in
    AR_COLLECTION_ALLOCATION ||--o{ AR_OPEN_MANIFEST : captured_in
    AR_OPEN_MANIFEST {
        bigint id PK
        bigint company_id
        bigint created_by
        date as_of_date
        char_3 base_currency
        nvarchar_max rows_json
        varchar_64 rows_sha256
        datetimeoffset expires_at
    }
```

WU-BI-003a3b adds `ar_revenue_manifest` through `Finance_RevenueManifest`. It is an FI owner table. The FI Contracts reader now saves and reloads a SQL Snapshot source set, checking linked GL evidence and rejecting an unmatched Posted journal. Source completeness and backdated credit were covered by targeted real-SQL tests; BI has no revenue API yet.

WU-FI-002c2 adds no table or migration. Interface 5.26 reads existing `ar_sales_source` (REQ_DS43.105), `ar_posted_receivable` and `ar_credit_allocation` through the WU-FI-002c1 API, and displays the GL journal ID stored on the FI source. The existing ER relationships below remain the source of truth; no cross-module SQL read is added to the application.

## WU-FI-005b2 collection settlement document (2026-11-14T20:52:12+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.116 | 1.0 | ar_collection_settlement_doc | This table stores FI collection settlement (write-off) documents. Each row holds the number, the customer taken from the posted receipt, the business date, the base currency, the receipt document ID, the total (sum of lines), a remark and the workflow status from Draft to Posted. Delete is soft, and the posted settlement names this row as its source. | Developer | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.6, REQ_F4115.5.4, REQ_F4115.5.5, REQ_F4115.5.7, REQ_F4115.5.8, REQ_F4115.5.10, REQ_F4115.5.11 |
| REQ_DS43.117 | 1.0 | ar_collection_settlement_doc_line | This table stores the allocation lines of a settlement document: line number in receivable ID order, the posted receivable and the positive base amount. An edit replaces the lines as a whole. | Developer | REQ_F4115.5.2, REQ_F4115.5.3, REQ_F4115.5.8, REQ_F4115.5.11 |

```mermaid
erDiagram
    AR_COLLECTION_SETTLEMENT_DOC ||--|{ AR_COLLECTION_SETTLEMENT_DOC_LINE : "has (company_id, settlement_doc_id)"
    AR_POSTED_RECEIVABLE ||--o{ AR_COLLECTION_SETTLEMENT_DOC_LINE : "allocated by (company_id, receivable_id)"
    AR_COLLECTION_SETTLEMENT_DOC ||--o| AR_COLLECTION_SETTLEMENT : "posted as (source_id)"
    AR_COLLECTION_RECEIPT ||--o{ AR_COLLECTION_SETTLEMENT_DOC : "receipt_id = source_id (no FK)"
    AR_COLLECTION_SETTLEMENT_DOC {
        bigint id PK
        bigint company_id
        varchar30 document_no
        bigint customer_id "from posted receipt"
        date business_date
        char3 currency "MD base currency"
        bigint receipt_id "FI receipt document ID"
        decimal19_4 total_amount "sum of lines"
        nvarchar500 remark
        varchar30 status
        nvarchar_max custom_fields
        bit is_deleted
        datetime2 deleted_at
    }
    AR_COLLECTION_SETTLEMENT_DOC_LINE {
        bigint id PK
        bigint company_id
        bigint settlement_doc_id FK
        int line_no
        bigint receivable_id FK
        decimal19_4 amount
    }
```

Migration `Finance_CollectionSettlementDocument` is reversible: Down drops both tables. It is applied to `myerp`, Down/Up was verified, and there are no pending model changes. Both tables have the standard audit and version columns.

| Constraint / index | Purpose |
|---|---|
| `ux_ar_collection_settlement_doc_company_id_document_no` | Number unique per company, including deleted rows. |
| `ix_..._company_id_status_business_date_id` / `_customer_id_business_date` / `_receipt_id` | List by status and date (005b4), customer filter, and settlements of one receipt. |
| `ck_ar_collection_settlement_doc_status` / `_deleted` / `_total` / `_currency` / `_refs` / `_custom_fields_json` | Status is Draft to Posted; a deleted row needs `deleted_at` and Draft or Rejected; total > 0; three uppercase letters; positive customer and receipt IDs and a non-blank number; valid JSON. |
| `ux_ar_collection_settlement_doc_line_company_id_settlement_doc_id_receivable_id` | One line per receivable per document (BR-FI-035); also the index for the header FK. |
| `ux_..._line_company_id_settlement_doc_id_line_no` | Stable line numbering. |
| `ix_ar_collection_settlement_doc_line_company_id_receivable_id` | Index for the receivable FK and receivable-to-draft lookups. |
| `fk_..._line_ar_collection_settlement_doc_company_id_settlement_doc_id`, `fk_..._line_ar_posted_receivable_company_id_receivable_id` | Same-company composite FKs (Restrict); module-internal. |
| `ck_..._line_amount` / `_line_no` | Amount > 0; line number 1–1000. |

## WU-FI-005b1 sales collection receipt document (2026-11-14T20:21:12+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.115 | 1.0 | ar_collection_receipt_doc | This table stores FI sales collection receipt documents: their number, customer, business date, base-currency amount, fund account, bank reference, remark and workflow status from Draft to Posted. Delete is soft, and the posted receipt names this row as its source. | Developer | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.3, REQ_F4115.1.4, REQ_F4115.1.5, REQ_F4115.1.6, REQ_F4115.1.11, REQ_F4115.1.12, REQ_F4115.1.13 |

```mermaid
erDiagram
    AR_COLLECTION_RECEIPT_DOC ||--o| AR_COLLECTION_RECEIPT : "posted as (source_id)"
    AR_COLLECTION_RECEIPT_DOC {
        bigint id PK
        bigint company_id
        varchar30 document_no
        bigint customer_id "MD scalar"
        date business_date
        char3 currency "MD base currency"
        decimal19_4 amount
        bigint bank_account_id "MD fund account scalar"
        nvarchar50 bank_reference
        nvarchar500 remark
        varchar30 status
        nvarchar_max custom_fields
        bit is_deleted
        datetime2 deleted_at
    }
```

Migration `Finance_CollectionReceiptDocument` is reversible: Down drops the table. It is applied to `myerp`, Down/Up was verified, and there are no pending model changes. The table has the standard audit and version columns. There is no FK to the posted table, because the posted row points back by `source_id`. MD customer and fund account IDs are scalars.

| Constraint / index | Purpose |
|---|---|
| `ux_ar_collection_receipt_doc_company_id_document_no` | Number unique per company, including deleted rows (number history). |
| `ux_ar_collection_receipt_doc_company_id_bank_account_id_bank_reference` (filter `is_deleted = 0`) | Live bank reference unique per company and fund account, case-insensitive; decides concurrent inserts (BR-FI-156). |
| `ix_ar_collection_receipt_doc_company_id_status_business_date_id` | List by status and date with a stable id order (005b4). |
| `ix_ar_collection_receipt_doc_company_id_customer_id_business_date` | Customer filter and statements. |
| `ck_..._status` / `_deleted` | Status is one of Draft, Pending, Rejected, Approved, Posted; a deleted row needs `deleted_at` and Draft or Rejected status. |
| `ck_..._amount` / `_currency` / `_refs` / `_custom_fields_json` | Amount > 0; currency is three uppercase letters (binary collation); positive IDs and a non-blank number and reference; `custom_fields` is valid JSON. |

## WU-FI-005a2a sales collection account map (2026-11-14T15:19:02+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.114 | 1.0 | gl_sales_collection_account_map | This table stores each company's unapplied-cash clearing and AR control account codes used to post sales collections and collection write-offs, with the row version as the mapping version. | Developer | REQ_F4115.1.4, REQ_F4115.1.7, REQ_F4115.5.4, REQ_F4115.1.8, REQ_F4115.1.10 |

```mermaid
erDiagram
    GL_SALES_COLLECTION_ACCOUNT_MAP {
        bigint id PK
        bigint company_id UK
        varchar unapplied_cash_account_code
        varchar receivable_account_code
        int version
    }
    GL_SALES_COLLECTION_ACCOUNT_MAP ||--o{ GL_JOURNAL_LINE : "mapping_version snapshot (no FK)"
```

Migration `20261114071701_Finance_SalesCollectionAccountMap` is reversible (Down drops the trigger, then the table); applied to `myerp`, Down/Up verified, no pending model changes. ADR-120: one row serves both `FI/SalesCollection` and `FI/CollectionWriteOff`; the bank debit account comes from the MD fund account. Account codes are MD codes without cross-module FKs.

| Table | Constraint / index | Purpose |
|---|---|---|
| gl_sales_collection_account_map | `ux_gl_sales_collection_account_map_company_id` | One map per company; reads filter by company. |
| gl_sales_collection_account_map | `ck_gl_sales_collection_account_map_identity` (company > 0, version > 0); `ck_gl_sales_collection_account_map_codes` (no blank code); `ck_gl_sales_collection_account_map_distinct` (codes differ, trimmed, case-insensitive) | Usable map only; a settlement can never debit and credit the same account. |
| gl_sales_collection_account_map | Trigger `tr_gl_sales_collection_account_map_guard` (AFTER UPDATE/DELETE → SQL 51030) | No delete, no company change, version must increase, so a version number never names two account sets. |

## WU-FI-005a1 sales collection and settlement posted-source schema (2026-11-14)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.111 | 1.0 | ar_collection_receipt | This table stores each posted sales collection receipt with its source version, fingerprint, GL journal, bank account and reference, base amount and remaining unapplied amount. | Developer | REQ_F4115.1.1, REQ_F4115.1.2, REQ_F4115.1.4, REQ_F4115.1.9, REQ_F4115.1.11 |
| REQ_DS43.112 | 1.0 | ar_collection_settlement | This table stores each posted collection write-off that applies one posted receipt to invoice receivables, with its source version, fingerprint, GL journal and total base amount. | Developer | REQ_F4115.5.1, REQ_F4115.5.4 |
| REQ_DS43.113 | 1.0 | ar_collection_allocation | This table stores each posted allocation of a collection settlement to one posted invoice receivable with its base amount. | Developer | REQ_F4115.5.1, REQ_F4115.5.2, REQ_F4115.5.4 |

```mermaid
erDiagram
    AR_CREDIT_KEY ||--o{ AR_COLLECTION_RECEIPT : "company_id, customer_id"
    AR_CREDIT_KEY ||--o{ AR_COLLECTION_SETTLEMENT : "company_id, customer_id"
    GL_JOURNAL ||--o| AR_COLLECTION_RECEIPT : "company_id, gl_journal_id"
    GL_JOURNAL ||--o| AR_COLLECTION_SETTLEMENT : "company_id, gl_journal_id"
    AR_COLLECTION_RECEIPT ||--o{ AR_COLLECTION_SETTLEMENT : "company_id, receipt_id"
    AR_COLLECTION_SETTLEMENT ||--|{ AR_COLLECTION_ALLOCATION : "company_id, settlement_id"
    AR_COLLECTION_RECEIPT ||--o{ AR_COLLECTION_ALLOCATION : "company_id, receipt_id"
    AR_POSTED_RECEIVABLE ||--o{ AR_COLLECTION_ALLOCATION : "company_id, receivable_id"
    AR_COLLECTION_RECEIPT {
        bigint id PK
        bigint company_id FK
        bigint customer_id FK
        varchar30 source_type
        bigint source_id
        int source_version
        varchar128 fingerprint
        bigint gl_journal_id FK
        date business_date
        bigint bank_account_id
        nvarchar50 bank_reference
        char3 base_currency
        decimal19_4 amount
        decimal19_4 unapplied_amount
    }
    AR_COLLECTION_SETTLEMENT {
        bigint id PK
        bigint company_id FK
        bigint customer_id FK
        varchar30 source_type
        bigint source_id
        int source_version
        varchar128 fingerprint
        bigint gl_journal_id FK
        bigint receipt_id FK
        date business_date
        char3 base_currency
        decimal19_4 total_amount
    }
    AR_COLLECTION_ALLOCATION {
        bigint id PK
        bigint company_id FK
        bigint settlement_id FK
        bigint receipt_id FK
        bigint receivable_id FK
        decimal19_4 amount
    }
```

Migration `Finance_CollectionSourceFoundation` is reversible (Down drops the three triggers, then the tables). It is applied to `myerp`, Down/Up was verified, and there are no pending model changes. ADR-119: these are posted ledger tables only. Draft/workflow documents come in WU-FI-005b, and `source_id` names that document as a scalar. All tables also carry the standard `created_at/created_by/updated_at/updated_by/version` columns. There is no `is_deleted`, so posted history is permanent. MD bank account and customer IDs are scalars with no cross-module FK.

| Table | Constraint / index | Purpose |
|---|---|---|
| ar_collection_receipt | `ux_ar_collection_receipt_company_id_source_type_source_id` | Permanent `SalesCollection` source key; replay lookup (BR-FI-033/038). |
| ar_collection_receipt | `ux_ar_collection_receipt_company_id_bank_account_id_bank_reference` | A bank reference is used once per company and bank, permanently (FI-AR-COLL-008). |
| ar_collection_receipt | `ix_ar_collection_receipt_company_id_customer_id_business_date` INCLUDE `unapplied_amount` | Customer receipt lists and unapplied totals. |
| ar_collection_receipt / ar_collection_settlement | `ux_…_gl_journal_id` | One journal per receipt or settlement. |
| ar_collection_receipt | Checks: identity > 0, non-blank fingerprint, type `SalesCollection`, bank > 0 with non-blank reference, binary-collation `[A-Z]{3}` currency, `amount > 0`, `0 ≤ unapplied ≤ amount` | Valid posted row; no negative unapplied cash. |
| ar_collection_receipt | Trigger `tr_ar_collection_receipt_origin` (AFTER INSERT/UPDATE/DELETE → 51029) | Insert must be fully unapplied; origin columns frozen; unapplied only decreases; no delete (BR-FI-034). |
| ar_collection_settlement | `ux_…_company_id_source_type_source_id`; `ix_…_company_id_receipt_id`; `ix_…_company_id_customer_id` | Permanent `CollectionWriteOff` key; FK/receipt lookup; customer list. |
| ar_collection_settlement | Checks: identity and receipt > 0, type `CollectionWriteOff`, currency, `total_amount > 0`. Trigger `tr_ar_collection_settlement_immutable` (51029) | Customer and currency equal the receipt's; immutable (BR-FI-035/037). |
| ar_collection_allocation | `ux_ar_collection_allocation_company_id_settlement_id_receivable_id` | One row per settlement and receivable. The same receipt and invoice may meet again in a later settlement. |
| ar_collection_allocation | `ix_…_company_id_receipt_id`, `ix_…_company_id_receivable_id` INCLUDE `amount` | FK indexes and committed allocation totals per receipt and receivable for the 005a2 caps. |
| ar_collection_allocation | Checks: refs > 0, `amount > 0`. Trigger `tr_ar_collection_allocation_immutable` (51029) | Receipt equals the settlement's receipt; receivable is an `Invoice` of the same customer and currency; immutable (BR-FI-035/040). |

Aggregate caps (allocations ≤ unapplied receipt, ≤ open receivable, sum = settlement total) are not SQL constraints. The 005a2 service enforces them under ordered locks (BR-FI-036).

## WU-FI-003a2a purchase invoice account map (2026-11-14T10:32:51+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.110 | 1.0 | gl_purchase_invoice_account_map | This table stores each company's payable, purchases or expense and input tax account codes used to post PUR purchase invoices, with the row version as the mapping version. | Developer | REQ_F4115.9.1, REQ_F4115.9.4, REQ_F4115.9.5, REQ_F4115.9.6 |

```mermaid
erDiagram
    GL_PURCHASE_INVOICE_ACCOUNT_MAP {
        bigint id PK
        bigint company_id UK
        varchar payable_account_code
        varchar purchase_account_code
        varchar input_tax_account_code
        int version
    }
    GL_PURCHASE_INVOICE_ACCOUNT_MAP ||--o{ GL_JOURNAL_LINE : "mapping_version snapshot (no FK)"
```

Migration `20261114023046_Finance_PurchaseInvoiceAccountMap` is reversible (Down drops the trigger, then the table); applied to `myerp`, Down/Up verified, no pending model changes. ADR-116: a separate table from the SD map so each GL source type has its own mapping version. Account codes are MD codes without cross-module FKs.

| Table | Constraint / index | Purpose |
|---|---|---|
| gl_purchase_invoice_account_map | `ux_gl_purchase_invoice_account_map_company_id` | One map per company; reads filter by company. |
| gl_purchase_invoice_account_map | `ck_gl_purchase_invoice_account_map_identity` (company > 0, version > 0); `ck_gl_purchase_invoice_account_map_codes` (no blank code) | Usable map only. |
| gl_purchase_invoice_account_map | Trigger `tr_gl_purchase_invoice_account_map_guard` (AFTER UPDATE/DELETE → SQL 51027) | No delete, no company change, version must increase, so a version number never names two account sets. |

## WU-FI-003a1 purchase source and posted payable schema (2026-11-14T10:18:33+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.108 | 1.0 | ap_purchase_source | This table stores each posted PUR purchase invoice source with its version, fingerprint, GL journal and saved original and base net, input tax and gross amounts. | Developer | REQ_F4115.9.1, REQ_F4115.9.2, REQ_F4115.9.3 |
| REQ_DS43.109 | 1.0 | ap_posted_payable | This table stores the payable created by a posted purchase source with its original and open amounts in original and base currency. | Developer | REQ_F4115.9.1, REQ_F4115.9.3 |

```mermaid
erDiagram
    GL_JOURNAL ||--o| AP_PURCHASE_SOURCE : "company_id, gl_journal_id"
    AP_PURCHASE_SOURCE ||--o| AP_POSTED_PAYABLE : "company_id, purchase_source_id"
    AP_PURCHASE_SOURCE {
        bigint id PK
        bigint company_id FK
        bigint supplier_id
        varchar30 source_type
        bigint source_id
        int source_version
        varchar128 fingerprint
        bigint gl_journal_id FK
        date business_date
        char3 currency
        char3 base_currency
        decimal19_8 exchange_rate
        decimal19_4 gross_amount
        decimal19_4 base_gross_amount
    }
    AP_POSTED_PAYABLE {
        bigint id PK
        bigint company_id FK
        bigint supplier_id
        bigint purchase_source_id FK
        date posting_date
        char3 currency
        char3 base_currency
        decimal19_4 original_amount
        decimal19_4 open_amount
        decimal19_4 original_base_amount
        decimal19_4 open_base_amount
    }
```

Migration `20261114021614_Finance_PurchaseSourceFoundation` is reversible. It has been applied to `myerp`, Down/Up was verified there, and `has-pending-model-changes` reports none. Both tables carry the 6.4 audit columns and no soft-delete column (ADR-115). The source stores net, tax and gross for both the original and the base currency, each as decimal(19,4). PUR invoice IDs and the MD supplier ID are scalars without cross-module FKs. There is no supplier lock table; see ADR-115.

| Table | Constraint / index | Purpose |
|---|---|---|
| ap_purchase_source | `ux_ap_purchase_source_company_id_source_type_source_id`; `ux_ap_purchase_source_gl_journal_id`; `ix_ap_purchase_source_company_id_supplier_id_business_date` | Permanent source key (BR-FI-016), one source per journal, supplier/date reads (REQ_F4115.9.3). |
| ap_purchase_source | `fk_ap_purchase_source_gl_journal_company_id_gl_journal_id`; alternate key `(company_id, id)` | The journal must belong to the same company; principal for the payable FK. |
| ap_purchase_source | `ck_ap_purchase_source_identity`, `ck_ap_purchase_source_type` (`PurchaseInvoice` only, BR-FI-022), `ck_ap_purchase_source_currency` (binary-collation upper-case codes, rate > 0), `ck_ap_purchase_source_amounts` (net/tax ≥ 0, gross > 0, net + tax = gross in both currencies) | BR-FI-017 component reconciliation with no rounding plug. |
| ap_posted_payable | `ux_ap_posted_payable_company_id_purchase_source_id`; `ix_ap_posted_payable_company_id_supplier_id_posting_date_id` INCLUDE currency/open amounts; `fk_ap_posted_payable_ap_purchase_source_company_id_purchase_source_id` | One payable per source (BR-FI-019); covered supplier open-payable reads for later payment slices. |
| ap_posted_payable | `ck_ap_posted_payable_refs`, `ck_ap_posted_payable_currency`, `ck_ap_posted_payable_amounts` (original > 0; 0 ≤ open ≤ original in both currencies; both open amounts zero together) | No negative AP and no half-cleared balance. |
| ap_purchase_source | Trigger `tr_ap_purchase_source_immutable` (AFTER UPDATE/DELETE → SQL 51026) | BR-FI-022 immutable history. |
| ap_posted_payable | Trigger `tr_ap_posted_payable_origin` (AFTER INSERT/UPDATE/DELETE → SQL 51026) | Supplier, posting date, currencies and original amounts must equal the source and never change; no delete. Only open amounts and audit/version columns may change. |

## WU-FI-002a4a SD invoice account map (2026-11-14T01:03:01+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.107 | 1.0 | gl_sales_invoice_account_map | This table stores each company's receivable, sales revenue and output tax account codes used to post SD invoices, with the row version as the mapping version. | Developer | REQ_F4115.8.1, REQ_F4115.8.4, REQ_F4115.8.5, REQ_F4115.8.6 |

```mermaid
erDiagram
    GL_SALES_INVOICE_ACCOUNT_MAP {
        bigint id PK
        bigint company_id UK
        varchar receivable_account_code
        varchar revenue_account_code
        varchar output_tax_account_code
        int version
    }
    GL_SALES_INVOICE_ACCOUNT_MAP ||--o{ GL_JOURNAL_LINE : "mapping_version snapshot (no FK)"
```

Migration `20261113165806_Finance_SalesInvoiceAccountMap` is reversible (Down drops the trigger, then the table). ADR-109: one row per company; `version` (6.4 optimistic lock, incremented by the interceptor) is the mapping version that `gl_journal_line.mapping_version` snapshots. Account codes are MD codes without cross-module FKs (validated through `IChartOfAccounts` when posting).

| Table | Constraint / index | Purpose |
|---|---|---|
| gl_sales_invoice_account_map | `ux_gl_sales_invoice_account_map_company_id` | One map per company; the reads filter by company. |
| gl_sales_invoice_account_map | `ck_gl_sales_invoice_account_map_identity` (company > 0, version > 0); `ck_gl_sales_invoice_account_map_codes` (no blank code) | Usable map only. |
| gl_sales_invoice_account_map | Trigger `tr_gl_sales_invoice_account_map_guard` (AFTER UPDATE/DELETE → SQL 51025) | No delete, no company change, version must increase, so a version number never names two account sets. |

## WU-FI-002a1 sales source and credit allocation schema (2026-11-13T23:47:09+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.105 | 1.0 | ar_sales_source | This table stores each posted SD invoice or return source with its version, fingerprint, GL journal and saved original and base net, tax and gross amounts. | Developer | REQ_F4115.8.1, REQ_F4115.8.2, REQ_F4115.8.3 |
| REQ_DS43.106 | 1.0 | ar_credit_allocation | This table stores per-invoice-line credit allocations from a return source to an original posted receivable. | Developer | REQ_F4115.8.2, REQ_F4115.8.3 |

```mermaid
erDiagram
    AR_CREDIT_KEY ||--o{ AR_SALES_SOURCE : "company_id, customer_id"
    GL_JOURNAL ||--o| AR_SALES_SOURCE : "company_id, gl_journal_id"
    AR_SALES_SOURCE ||--o{ AR_CREDIT_ALLOCATION : "company_id, credit_source_id"
    AR_POSTED_RECEIVABLE ||--o{ AR_CREDIT_ALLOCATION : "company_id, receivable_id"
    AR_SALES_SOURCE {
        bigint id PK
        bigint company_id FK
        bigint customer_id FK
        varchar30 source_type
        bigint source_id
        int source_version
        varchar128 fingerprint
        bigint gl_journal_id FK
        date business_date
        char3 currency
        char3 base_currency
        decimal19_8 exchange_rate
        decimal19_4 gross_amount
        decimal19_4 base_gross_amount
    }
    AR_CREDIT_ALLOCATION {
        bigint id PK
        bigint company_id FK
        bigint credit_source_id FK
        bigint receivable_id FK
        bigint invoice_line_id
        decimal19_6 quantity
        decimal19_4 base_gross_amount
    }
```

Migration `20261113154511_Finance_SalesSourceFoundation` is reversible. It has been applied to `myerp`, and Down/Up was verified there. Both tables carry the 6.4 audit columns. Neither has a soft-delete column, so the source key is permanent (ADR-106). The net, tax and gross columns are stored for both the original currency and the base currency, each as decimal(19,4). `ar_posted_receivable` gains the alternate key `ak_ar_posted_receivable_company_id_id`, which the allocation's same-company FK needs. SD invoice/return/line IDs and the MD customer ID are scalars without cross-module FKs.

| Table | Constraint / index | Purpose |
|---|---|---|
| ar_sales_source | `ux_ar_sales_source_company_id_source_type_source_id`; `ux_ar_sales_source_gl_journal_id`; `ix_ar_sales_source_company_id_customer_id_business_date` | Permanent source key (BR-FI-008), one source per journal, customer/date reads (REQ_F4115.8.3). |
| ar_sales_source | `fk_ar_sales_source_ar_credit_key_company_id_customer_id`; `fk_ar_sales_source_gl_journal_company_id_gl_journal_id` | The pair must already have a credit key (lock protocol, ADR-073), and the journal must belong to the same company. |
| ar_sales_source | `ck_ar_sales_source_identity`, `ck_ar_sales_source_type` (`Invoice`/`Return`), `ck_ar_sales_source_currency` (binary-collation upper-case codes, rate > 0), `ck_ar_sales_source_amounts` (net/tax ≥ 0, gross > 0, net + tax = gross in both currencies) | BR-FI-009 component reconciliation with no rounding plug. |
| ar_credit_allocation | `ux_ar_credit_allocation_credit_source_id_invoice_line_id`; `ix_ar_credit_allocation_company_id_receivable_id` INCLUDE base gross; `ix_ar_credit_allocation_company_id_invoice_line_id` INCLUDE quantity/net/tax | No duplicate line per credit source (BR-FI-011); covered cumulative lookups for WU-FI-002a3. |
| ar_credit_allocation | `fk_ar_credit_allocation_ar_sales_source_company_id_credit_source_id`; `fk_ar_credit_allocation_ar_posted_receivable_company_id_receivable_id`; checks `ck_ar_credit_allocation_refs`, `_quantity` (> 0), `_amounts` | Same-company source and receivable; positive reconciled components. |
| both | Triggers `tr_ar_sales_source_immutable`, `tr_ar_credit_allocation_immutable` (AFTER UPDATE/DELETE → SQL 51024) | BR-FI-014 immutable financial history. |

WU-FI-002a2/002a3 own the transaction invariants: the cumulative per-line and per-receivable credit limits, and the open-AR reduction. `FinanceSalesSourceSchemaTests` was first observed red on real SQL (13/13 failing on missing tables; the test only accepts constraint errors, so SQL error 208 for a missing table cannot count as a pass). It is now 13/13 green. The lowercase-currency case exposed a defect: `LIKE` is case-insensitive under the default collation. The new checks use a binary collation to fix it.

## WU-FI-004a3b GL journal foundation (2026-11-05T12:17:07+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.96 | 1.0 | gl_source_key | This table stores permanent company/module/type/source identity, source version and fingerprint. | Developer | REQ_F4115.10.3 |
| REQ_DS43.97 | 1.0 | gl_journal | This table stores the Posted header, accounting period, saved business date and balanced base totals. | Developer | REQ_F4115.10.1, REQ_F4115.10.2, REQ_F4115.10.3 |
| REQ_DS43.98 | 1.1 | gl_journal_line | This table stores immutable base debit or credit legs with scalar MD account ID, code, name and version and the FI mapping version used at posting. | Developer | REQ_F4115.10.2, REQ_F4115.10.3 |

WU-FI-004a3 (2026-11-12T17:18:45+08:00): reversible migration `Finance_GlPostedImmutable` adds UPDATE/DELETE triggers to `gl_source_key`, `gl_journal` and `gl_journal_line`. Affected saved rows raise SQL 51023; FK 547 can reject a referenced parent deletion first. No columns, keys or ER relationships change. This enforces the existing REQ_DS43.96–98 immutable descriptions; their versions remain unchanged.

```mermaid
erDiagram
    GL_PERIOD ||--o{ GL_JOURNAL : "company_id, period_id"
    GL_SOURCE_KEY ||--o| GL_JOURNAL : "company_id, source_key_id"
    GL_JOURNAL ||--|{ GL_JOURNAL_LINE : "company_id, journal_id"
```

Migration `20261105041413_Finance_GlJournalFoundation` is reversible and applied to `myerp`. All three tables use bigint identity PK, company, audit and version fields. Source uniqueness `(company_id, source_module, source_type, source_id)` is permanent because the key table has no soft-delete field. The journal has one unique source key and indexed `(company_id, period_id, business_date, status)` for Posted-date protection. Composite same-company FKs link journal to source key and period, and lines to journal; line `(journal_id, sequence)` is unique. Checks reject invalid source identity, non-Posted or unbalanced header, and zero/both-sided or invalid-reference lines. MD account ID is scalar only. The schema does not itself prove header totals equal the sum of lines, prevent direct updates, or supply an authorized posting path; WU-FI-004a3 owns those transaction invariants. `FinanceJournalSchemaTests` observed missing-table red, then real SQL green.

WU-FI-004a1/004a2a/004a2b/004a2c/004a2d add only pure period date and write-decision policies. WU-FI-004a2e creates the first physical GL table; WU-FI-004a2 still owns real SQL exclusion and transaction proof.

## WU-FI-004a2e accounting period schema (2026-11-05T11:10:23+08:00)

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.95 | 1.0 | gl_period | This table stores inclusive company accounting periods and their Open or Closed state. | Developer | REQ_F4115.10.1 |

```mermaid
erDiagram
    GL_PERIOD {
        bigint id PK
        bigint company_id
        date start_date
        date end_date
        varchar30 status
        int version
    }
```

Migration `20261105030714_Finance_GlPeriod` has a reversible Down and was applied to `myerp`. `gl_period` uses `id bigint identity` as clustered PK; `company_id` is a scalar cross-module reference without SYS FK. It carries audit fields `created_at`, `created_by`, `updated_at`, `updated_by` and positive `version`. SQL checks enforce positive company/version, non-reversed inclusive dates and Open/Closed state. Index `ix_gl_period_company_id_start_date_end_date` supports company overlap and business-date reads. The index alone does not exclude overlapping intervals; WU-FI-004a2 must implement the company transaction lock. `FinancePeriodSchemaTests` observed missing-table red and then 5/5 real SQL green, including rejected invalid rows.

## WU-FI-001a credit foundation schema (2026-11-04T09:21:58+08:00)

WU-FI-001d (ADR-077) adds no column, table, index or migration. Customer code/name are queried from MD through `ICustomerLabels` after FI reads its own company-scoped limits. The existing scalar `customer_id` remains the sole cross-module reference; no MD FK or EF navigation is introduced.

Migration `20261104011440_Finance_CreditFoundation` (module project `MyERP.Modules.Finance`) creates the three FI credit tables and has been applied to `myerp`; Down/Up was verified against `myerp`. `FinanceCreditSchemaTests` was observed red (tables missing) before the migration and is now green, together with `CustomerCreditServiceTests` (SQL checks, FK, unique source key, two-connection lock races).

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.92 | 1.0 | ar_credit_key | This table stores the permanent per-company customer credit lock key. | Developer | REQ_F4115.7.3 |
| REQ_DS43.93 | 1.0 | ar_credit_limit | This table stores dated customer credit limits in the company base currency, including deactivated history. | Developer | REQ_F4115.7.1, REQ_F4115.7.2 |
| REQ_DS43.94 | 1.0 | ar_posted_receivable | This table stores posted receivable sources and their open base-currency balance for credit exposure. | Developer | REQ_F4115.7.2, REQ_F4115.5.9 |

```mermaid
erDiagram
    AR_CREDIT_KEY ||--o{ AR_CREDIT_LIMIT : "company_id, customer_id"
    AR_CREDIT_KEY ||--o{ AR_POSTED_RECEIVABLE : "company_id, customer_id"
    AR_CREDIT_KEY {
        bigint id PK
        bigint company_id UK
        bigint customer_id UK
    }
    AR_CREDIT_LIMIT {
        bigint id PK
        bigint company_id FK
        bigint customer_id FK
        char3 base_currency
        date effective_from
        date effective_to
        decimal19_4 amount
        varchar30 status
    }
    AR_POSTED_RECEIVABLE {
        bigint id PK
        bigint company_id FK
        bigint customer_id FK
        varchar30 source_type
        bigint source_id
        char3 base_currency
        decimal19_4 original_base_amount
        decimal19_4 open_base_amount
        date posting_date
    }
```

All three tables carry the 6.4 audit columns (`company_id`, `created_at`, `created_by`, `updated_at`, `updated_by`, `version`). `customer_id` is a scalar MD reference without database FK or EF navigation. Key/index design:

| Table | Constraint / index | Purpose |
|---|---|---|
| ar_credit_key | `ux_ar_credit_key_company_id_customer_id` (unique constraint, alternate key); `ck_ar_credit_key_refs` (IDs > 0) | One permanent lock row per pair; principal key for both child FKs. |
| ar_credit_limit | `fk_ar_credit_limit_ar_credit_key_company_id_customer_id` (restrict); `ix_ar_credit_limit_company_id_customer_id_effective_from_effective_to` (also covers the FK); checks `ck_ar_credit_limit_dates` (to ≥ from), `ck_ar_credit_limit_amount` (≥ 0), `ck_ar_credit_limit_status` (`Active`/`Deactivated`), `ck_ar_credit_limit_currency` (three upper-case ASCII letters, `COLLATE Latin1_General_BIN` since WU-FI-001f, BR-FI-148) | Effective-date lookup; zero limit valid; reversed interval and negative amount rejected by SQL. Interval non-overlap is enforced by the write path under the key lock (WU-FI-001b, FI-CREDIT-007). |
| ar_posted_receivable | `ux_ar_posted_receivable_company_id_source_type_source_id`; `ix_ar_posted_receivable_company_id_customer_id` INCLUDE (`base_currency`, `open_base_amount`) (also covers the FK); `fk_ar_posted_receivable_ar_credit_key_company_id_customer_id`; checks `ck_ar_posted_receivable_open_amount` (0 ≤ open ≤ original), `ck_ar_posted_receivable_source`, `ck_ar_posted_receivable_currency` (binary-collation upper-case code, WU-FI-001f, BR-FI-148) | Replay of one source cannot add exposure twice; exposure sum is a covered index seek. |

Lock protocol as implemented: see ADR-073. The children use the composite alternate key instead of the planned surrogate `credit_key_id`, so SQL guarantees company/customer consistency between a key and its limits/receivables.

## Earlier planning notes

WU-FI-000d created no table. The section below is the original WU-FI-001a acceptance design; the deployed schema above supersedes its column-level details.

```mermaid
erDiagram
    AR_CREDIT_KEY ||--o{ AR_CREDIT_LIMIT : serializes
    AR_CREDIT_KEY ||--o{ AR_POSTED_RECEIVABLE : summarizes
    AR_POSTED_RECEIVABLE ||--o{ AR_COLLECTION_ALLOCATION : settled_by
```

Planned ownership: a permanent company/customer lock key, versioned effective limits, immutable posted receivable sources and settlement allocations. IDs for MD company/customer are scalar cross-module references without database FK or EF navigation. FI-owned foreign keys and indexes are required for limit intervals, source uniqueness, company/customer exposure and allocations. Amounts use `decimal(19,4)`, currency `char(3)`, business dates `date`, timestamps `datetime2(6)` in UTC+8. The exact schema, constraints and reversible migration belong to WU-FI-001a/b; the diagram uses the deployed table names.

### WU-FI-001a SQL acceptance detail (2026-10-29; pending red test)

| Planned table | Required columns and constraints | Required access path |
|---|---|---|
| `ar_credit_key` | `id bigint identity` PK; `company_id`, `customer_id` positive bigint and immutable. Keep the row permanently after any limit is deactivated so concurrent transactions share one lock target. No MD FK. | Unique `(company_id, customer_id)` over all rows; lock by this key with an update lock held to caller commit/rollback. |
| `ar_credit_limit` | `id bigint identity` PK; FI-owned `credit_key_id` FK; scalar `company_id`, `customer_id`; `base_currency char(3)`; `effective_from date`, `effective_to date` inclusive; `amount decimal(19,4)` nonnegative; `status`, positive `version`, audit identity/time. SQL checks reject reversed dates and negative amount. Historical rows remain after deactivation. | Indexed `(company_id, customer_id, effective_from, effective_to)` and indexed FI FK. The key lock plus overlap query prevents two active approved periods from matching one date, including shared endpoints. |
| `ar_posted_receivable` | `id bigint identity` PK; FI-owned `credit_key_id` FK; scalar `company_id`, `customer_id`; immutable `source_type`, `source_id`; `base_currency char(3)`; `original_base_amount`, `open_base_amount decimal(19,4)`; posted business date and audit time. SQL checks keep `0 <= open_base_amount <= original_base_amount`. This baseline cannot itself claim an SD invoice is posted; WU-FI-002a owns source verification and GL linkage. | Unique `(company_id, source_type, source_id)` including historical rows; indexed `(company_id, customer_id)` and FI FK for exposure sum. |

All FI writes first acquire a transaction-owned SQL application lock for the exact `(company_id, customer_id)` pair, using an unambiguous resource such as `ar_credit:{company_id}:{customer_id}`. A negative `sp_getapplock` return is a named retryable failure. Once held, the caller finds or inserts the permanent key and holds an update/serializable row lock until its existing transaction commits or rolls back; the snapshot then reads approved effective limit and committed open AR. This order also covers first use: a second connection waits before attempting the insert, then sees the first committed row or creates its own if the first transaction rolled back. The unique `(company_id, customer_id)` index remains the final integrity constraint, but a duplicate-key exception is never interpreted as credit approval or blindly retried in a possibly aborted transaction. Every FI/SD credit decision and FI limit/AR write must use this same order. Distinct pairs use distinct application-lock resources; no global lock is permitted. Creation and lock acquisition must join the caller's transaction, so rollback leaves neither key nor exposure. SQL checks protect individual rows; interval exclusion and AR aggregate invariants require transaction-level tests. FI-CREDIT-007/010/018/021 must prove overlap, two-connection serialization, rollback and first-use key creation before this schema is considered delivered. Exact physical columns may be refined by the red/green tests, and REQ_DS43 IDs are allocated only with a verified migration.

## WU-FI-002d sales source model

```mermaid
erDiagram
    AR_POSTED_RECEIVABLE ||--o{ AR_CREDIT_ALLOCATION : credited_by
    AR_SALES_SOURCE ||--o| AR_POSTED_RECEIVABLE : creates
    AR_SALES_SOURCE ||--o{ AR_CREDIT_ALLOCATION : credits
    GL_JOURNAL ||--o{ AR_SALES_SOURCE : records
```

The diagram uses the deployed table names. `AR_POSTED_RECEIVABLE` is linked to `AR_SALES_SOURCE` by the saved source type and ID, without a physical FK.

`AR_SALES_SOURCE` retains company, source module/type/ID/version, canonical fingerprint, posting and GL IDs, currency, original/base net/tax/gross, customer and immutable actor/time. Invoice receivables retain original and open balances; credit allocations reference FI-owned receivables and SD invoice-line scalar IDs. The source key is unique across soft deletion; allocation lookup indexes start with company and original receivable ID. FI-owned rows may have FKs to each other; SD and MD IDs are scalars with no cross-module FK/navigation. Money is `decimal(19,4)` and quantity precision is confirmed against saved SD source at migration design. WU-FI-002a will select exact tables, FK/index names and allocate REQ_DS43 IDs only with migration and SQL tests; no table exists from this design unit.

## WU-FI-003d purchase payable source model (conceptual)

```mermaid
erDiagram
    AP_PURCHASE_SOURCE ||--o| AP_POSTED_PAYABLE : creates
    GL_JOURNAL ||--|| AP_PURCHASE_SOURCE : records
    AP_POSTED_PAYABLE ||--o{ AP_PAYMENT_ALLOCATION : settled_by
```

The planned source stores company, PUR invoice scalar ID/version, canonical fingerprint, supplier scalar ID, source currency and saved original/base net/tax/gross, posting time and FI journal/payable IDs. A permanent unique source key covers soft-deleted history. FI-owned payable and later allocation rows may have FI FKs; PUR, MD and SYS IDs have no cross-module FK or navigation. Indexes must support `(company_id, source_type, source_id)` uniqueness and `(company_id, supplier_id, posting_date, id)` payable reads. Amounts use `decimal(19,4)`, currency `char(3)`, business date `date`, and UTC+8 timestamp `datetime2(6)`. WU-FI-003a chooses the exact schema, reversible migration, constraints and REQ_DS43 IDs with real SQL tests; the diagram uses the deployed table names.

## WU-FI-004d GL foundation (conceptual)

```mermaid
erDiagram
    GL_PERIOD ||--o{ GL_JOURNAL : contains
    GL_JOURNAL ||--|{ GL_JOURNAL_LINE : has
    GL_JOURNAL ||--|| GL_SOURCE_KEY : identifies
```

`gl_period`, `gl_source_key`, `gl_journal` and `gl_journal_line` now have the physical foundation described above. The journal ID is resolved by its unique `source_key_id` link; it is not stored redundantly on the key. FI-owned relationships get FKs and indexed FK columns; MD/SYS/SD/PUR IDs have no cross-module FK/navigation. `date`, `decimal(19,4)`, `char(3)` and UTC+8 `datetime2(6)` follow the database convention. The posting service must still establish immutable Posted headers/lines, source verification, line aggregate balance and document-currency snapshots; this schema alone is not a completed GL posting engine.

WU-FI-004a3e (2026-11-05T16:35:48+08:00): pure `GlAccountSnapshot` includes company ID, MD account ID/code/name/version and FI mapping version. The existing `gl_journal_line` stores only account ID/code; the transaction service must add and test any required persisted name/version/mapping fields in a reversible migration before claiming the full BR-FI-027 immutable snapshot. No cross-module FK or navigation is added.

WU-FI-004a3p (2026-11-06T02:53:12+08:00, REQ_DS43.98 v1.0 → v1.1): migration `20261105185102_Finance_GlJournalLineAccountSnapshot` (reversible, applied to `myerp`) adds `account_name nvarchar(200) NOT NULL`, `account_version int NOT NULL` and `mapping_version int NOT NULL` to `gl_journal_line`, with check `ck_gl_journal_line_account_snapshot` (non-blank name, positive versions). Values are copied from the transaction-time MD contract and FI mapping version; no cross-module FK. No backfill: a legacy row would fail the check (ADR-089). Real SQL `FinanceJournalSchemaTests` observed red then green.

WU-FI-001f (2026-11-14T09:26:16+08:00, ADR-114, BR-FI-148): reversible migration `20261114012308_Finance_CurrencyCheckBinaryCollation` (applied to `myerp`, Down/Up verified) recreates `ck_ar_credit_limit_currency`, `ck_ar_posted_receivable_currency` and `ck_gl_journal_currency` as `[base_currency] COLLATE Latin1_General_BIN LIKE '[A-Z][A-Z][A-Z]'`, trusted (`WITH CHECK`). Before it, the case-insensitive database collation let lowercase codes through. `myerp` had 0 non-conforming rows, and no rows are rewritten. No column or table change.

WU-FI-004a3g (2026-11-05T16:52:27+08:00): the in-memory draft now rejects conflicting snapshots for a repeated account ID or code. No table changes are made; persisted account name/version/mapping fields and their reversible migration remain WU-FI-004a3.

## WU-FI-005d sales collection and settlement (conceptual)

```mermaid
erDiagram
    AR_CREDIT_KEY ||--o{ AR_COLLECTION_RECEIPT : serializes
    AR_COLLECTION_RECEIPT ||--o{ AR_COLLECTION_ALLOCATION : funds
    AR_POSTED_RECEIVABLE ||--o{ AR_COLLECTION_ALLOCATION : settled_by
    AR_COLLECTION_SETTLEMENT ||--|{ AR_COLLECTION_ALLOCATION : contains
    GL_JOURNAL ||--o{ AR_COLLECTION_RECEIPT : posts
    GL_JOURNAL ||--o{ AR_COLLECTION_SETTLEMENT : posts
```

Planned receipt and settlement each retain a permanent company/type/source ID, saved version/fingerprint, customer, base currency, business date, state, journal ID and audit identity. Receipt stores positive posted/base amount and a unique bank reference within company/bank, including soft-deleted Posted history. Allocation stores FI receipt, settlement and receivable IDs, positive base amount and immutable posting reference. FI-owned relationships need FKs and indexed FK columns; MD bank/account and SD invoice IDs remain scalars without cross-module FK/navigation. Unique `(company_id, receipt_id, receivable_id)` is inappropriate because separate valid settlements may apply the same receipt to the same invoice over time; uniqueness is per settlement/receivable row. Indexes must support customer credit totals and ordered receipt/receivable locking. SQL checks enforce positive DECIMAL(19,4) and immutable source keys; transaction locks enforce aggregate balance caps. WU-FI-005a selects exact tables, reversible migration and REQ_DS43 IDs with real SQL tests. No table exists from this design unit.

## WU-FI-006d purchase payment and AP settlement (conceptual)

```mermaid
erDiagram
    AP_PURCHASE_PAYMENT_DOC ||--o| AP_PAYMENT_SOURCE : posted_as
    AP_PAYMENT_SOURCE ||--o{ AP_PAYMENT_ALLOCATION : funds
    AP_PAYMENT_SETTLEMENT ||--|{ AP_PAYMENT_ALLOCATION : contains
    AP_POSTED_PAYABLE ||--o{ AP_PAYMENT_ALLOCATION : settled_by
    GL_JOURNAL ||--o{ AP_PAYMENT_SOURCE : posts
    GL_JOURNAL ||--o{ AP_PAYMENT_SETTLEMENT : posts
```

FI-owned payment and settlement hold permanent company/type/source ID, saved version/fingerprint, supplier, base currency, business date, journal ID and audit identity. The following posted source tables are now present; payment Draft schema is generated but awaits real SQL verification. Draft services, settlement Draft/Pending documents and atomic posting remain to be implemented. Each posted payment starts fully unapplied. The source trigger permits only a decrease of the unapplied balance, while settlement and allocation rows cannot be updated or deleted. Company-scoped FKs connect FI journal, payment, settlement and payable; MD supplier/bank/account and PUR invoice IDs remain scalar cross-module references without FK or navigation. SQL checks enforce positive `decimal(19,4)` and nonnegative stored balances. Aggregate caps and lock order still require the transaction service. Business dates use `date`, currency `char(3)` and audit time UTC+8 `datetime2(6)`.

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.129 | 1.0 | ap_payment_source | This table stores permanent posted purchase payments, their source version and fingerprint, GL journal, bank reference, original base amount and remaining unapplied amount. | Developer | REQ_F4115.3.1, REQ_F4115.3.4 |
| REQ_DS43.130 | 1.0 | ap_payment_settlement | This table stores each permanent posted payment write-off source, payment link, saved version and fingerprint, GL journal and total base allocation. | Developer | REQ_F4115.6.1, REQ_F4115.6.4 |
| REQ_DS43.131 | 1.0 | ap_payment_allocation | This table stores each immutable payment write-off allocation to one posted FI payable with its base amount. | Developer | REQ_F4115.6.1, REQ_F4115.6.2, REQ_F4115.6.4 |
| REQ_DS43.132 | 1.0 | ap_purchase_payment_doc | This table stores a purchase payment Draft and workflow state, saved supplier, date, base-currency amount, fund account, bank reference and audit/version; only Draft or Rejected rows may be soft deleted. | Developer | REQ_F4115.3.1, REQ_F4115.3.2, REQ_F4115.3.3, REQ_F4115.3.6, REQ_F4115.3.4, REQ_F4115.3.5 |
| REQ_DS43.151 | 1.0 | ap_payment_settlement_doc | This table stores a purchase payment write-off Draft and workflow state: permanent company number, Posted payment document ID, supplier derived from that payment, date, base currency, line total and audit/version; only Draft or Rejected rows may be soft deleted. | Developer | REQ_F4115.6.2, REQ_F4115.6.3, REQ_F4115.6.6, REQ_F4115.6.4, REQ_F4115.6.5 |
| REQ_DS43.152 | 1.0 | ap_payment_settlement_doc_line | This table stores each Draft write-off allocation line: line number in ascending payable ID order, one Posted FI payable per document and its positive base amount. | Developer | REQ_F4115.6.2, REQ_F4115.6.3 |
| REQ_DS43.153 | 1.0 | gl_purchase_payment_account_map | This table stores each company's unapplied-payment clearing and AP control account codes used to post purchase payments and payment write-offs, with the row version as the mapping version. | Developer | REQ_F4115.3.4, REQ_F4115.3.7, REQ_F4115.6.4, REQ_F4115.3.8 |

```mermaid
erDiagram
    AP_PURCHASE_PAYMENT_DOC ||--o| AP_PAYMENT_SOURCE : becomes_posted_source
    AP_PAYMENT_SETTLEMENT_DOC ||--|{ AP_PAYMENT_SETTLEMENT_DOC_LINE : has
    AP_POSTED_PAYABLE ||--o{ AP_PAYMENT_SETTLEMENT_DOC_LINE : allocated_by
    AP_PAYMENT_SOURCE ||--o{ AP_PAYMENT_SETTLEMENT_DOC : funds_by_source_id
    AP_PAYMENT_SETTLEMENT_DOC ||--o| AP_PAYMENT_SETTLEMENT : becomes_posted_source
    GL_PURCHASE_PAYMENT_ACCOUNT_MAP ||--o{ AP_PAYMENT_SOURCE : versions_posting
```

WU-FI-006a3 (`Finance_PaymentSettlementDraft`): `ap_payment_settlement_doc` keeps a unique `(company_id, document_no)`, status/date, supplier/date and payment read indexes, `(company_id, id)` alternate key, CHECKs for status, positive IDs and total, uppercase currency, Draft/Rejected-only soft delete and JSON custom fields. `payment_id` is the FI payment document ID matched to `ap_payment_source.source_id`; it has no physical FK because the source key is polymorphic. `ap_payment_settlement_doc_line` has composite FKs to its document and to `ap_posted_payable (company_id, id)`, unique `(company_id, settlement_doc_id, payable_id)` and `(company_id, settlement_doc_id, line_no)`, `line_no` 1–1000 and positive `amount decimal(19,4)`. Drafts reserve no balance; posting (006a4) re-checks payment unapplied and payable open amounts under locks.
WU-FI-006a4a (`Finance_PurchasePaymentAccountMap`, ADR-251): `gl_purchase_payment_account_map` (REQ_DS43.153) has one row per company (unique `company_id`), `varchar(30)` MD codes `unapplied_payment_account_code` and `payable_account_code`, 6.4 audit columns, CHECKs for positive company/version, non-blank codes and distinct codes (trimmed, case-insensitive), and trigger `tr_gl_purchase_payment_account_map_guard` (SQL 51030) that refuses DELETE, company change and non-increasing version. No FK to MD; the bank credit account is the MD fund account ledger account. The row version is the GL mapping version for `FI/PurchasePayment` and `FI/PaymentWriteOff`.

`ap_purchase_payment_doc` is generated by `Finance_PurchasePaymentDocument`; its checks, unique keys and migration Down/Up are verified on real SQL (FI-AP-PAY-DOC-001 to 008). It keeps a permanent company document number, a live company/fund-account/bank-reference unique index, and status/date plus supplier/date read indexes. It has no cross-module FK to MD supplier or fund account. `amount` is positive `decimal(19,4)`; `currency` is uppercase `char(3)`; deleted rows require a timestamp and Draft/Rejected status. Posted references remain protected by `ap_payment_source` and require a future transaction-service check. The posting source refers to this document by permanent `source_id`, without a physical FK because source types are polymorphic.

The indexes keep `(company_id, source_type, source_id)` and `(company_id, bank_account_id, bank_reference)` unique for payments, and `(company_id, source_type, source_id)` unique for settlements. Allocation uniqueness is `(company_id, settlement_id, payable_id)`; separate settlements may allocate the same payment to the same payable. FI FKs use `(company_id, id)` principals. The migration `Finance_PaymentFoundation` drops these tables in reverse dependency order; it adds the required `(company_id, id)` alternate key to `ap_posted_payable` and removes that key on Down.

## WU-FI-007d other collection (conceptual)

```mermaid
erDiagram
    AR_OTHER_COLLECTION_DOC ||--o| AR_OTHER_COLLECTION_SOURCE : posted_as
    GL_JOURNAL ||--o{ AR_OTHER_COLLECTION_SOURCE : posts
    GL_SOURCE_KEY ||--|| GL_JOURNAL : identifies
    GL_OTHER_COLLECTION_ACCOUNT_MAP ||--o{ AR_OTHER_COLLECTION_SOURCE : snapshotted_in
```

The planned FI-owned document retains company, payer description, scalar MD category/bank IDs, reference, business date, base currency, positive base amount, state/version, immutable posting fingerprint, category/account snapshot, source key, journal ID and audit identity. FI owns the category-to-income-account mapping; category, bank and account validation uses MD public contracts without cross-module FK/navigation. FI FKs and indexed FK columns connect only FI-owned rows. Permanent unique `(company_id, source_type, source_id)` and `(company_id, bank_id, reference)` constraints retain Posted history across soft deletion. A company/bank/reference index supports duplicate checks and ordered SQL locks. Amount is `decimal(19,4)`, currency `char(3)`, business date `date`, timestamp UTC+8 `datetime2(6)`. No conceptual relation to AR receivable or collection allocation exists. Exact schema, checks, reversible migration and REQ_DS43 allocation belong to WU-FI-007a; no table is deployed here.

WU-FI-007a1 Draft schema (2026-11-27T18:46:51+08:00, real SQL deferred):

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.133 | 1.0 | ar_other_collection_doc | This table stores an other collection Draft and workflow state, payer description, income category, fund account, bank reference, business date, base-currency amount, custom fields and audit/version; only Draft or Rejected rows may be soft deleted. | Developer | REQ_F4115.2.1, REQ_F4115.2.2, REQ_F4115.2.3, REQ_F4115.2.6, REQ_F4115.2.4, REQ_F4115.2.5 |

```mermaid
erDiagram
    AR_OTHER_COLLECTION_DOC ||--o| GL_SOURCE_KEY : becomes_posted_source
```

`ar_other_collection_doc` is generated by `Finance_OtherCollectionDocument`. It has a permanent company document number, a live `(company_id, bank_account_id, bank_reference)` unique index filtered on `is_deleted = 0`, and `(company_id, status, business_date, id)` plus `(company_id, income_category_id, business_date)` read indexes. MD income category and fund account remain scalar IDs without FK. Checks: positive `decimal(19,4)` amount, uppercase `char(3)` currency, nonblank number/payer/reference and positive IDs, the five workflow states, ISJSON `custom_fields`, and soft delete only with a timestamp for Draft/Rejected. The table has no AR receivable or allocation link. The posted source, category/account snapshot and fingerprint are added by WU-FI-007a2, and that slice also rejects a reference already used by deleted Posted history.


### WU-FI-007a2 Posted other collection source and income-account map

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.154 | 1.1 | ar_other_collection_source | This table stores the permanent Posted source of an other collection: source key, version and fingerprint, GL journal, business date, income category ID and saved label, mapped income account and mapping version snapshot, bank/deposit reference, base currency and amount. Earlier rows without a saved label remain nullable and fail a complete detail report read. | Developer | REQ_F4115.2.1, REQ_F4115.2.4, REQ_F4115.2.6, REQ_F4115.13.3 |
| REQ_DS43.155 | 1.0 | gl_other_collection_account_map | This table stores each company's FI mapping from an MD income category to the MD income account credited by other collections; the row version is the mapping version. | Developer | REQ_F4115.2.4, REQ_F4115.2.7 |

```mermaid
erDiagram
    AR_OTHER_COLLECTION_DOC ||--o| AR_OTHER_COLLECTION_SOURCE : posted_as
    GL_JOURNAL ||--o| AR_OTHER_COLLECTION_SOURCE : records
    GL_OTHER_COLLECTION_ACCOUNT_MAP }o..o{ AR_OTHER_COLLECTION_SOURCE : snapshot_of_account_and_version
```

Both tables are generated by `Finance_OtherCollectionSource` (mirrors the WU-FI-008a2 other payment pair; guard error SQL 51073).

| Table | Index / constraint | Purpose |
|---|---|---|
| ar_other_collection_source | `ux_..._company_id_source_type_source_id` | One permanent source per Draft (BR-FI-054); replay lookup by source key. |
| ar_other_collection_source | `ux_..._company_id_bank_account_id_bank_reference` (unfiltered) | A deposit reference used by Posted history stays reserved even if the Draft row is later released. Withdrawal references (`ap_other_payment_source`, `ap_payment_source`) are a separate direction and do not collide. |
| ar_other_collection_source | `ix_..._company_id_income_category_id_business_date` include `amount` | Income by category/date reads. |
| ar_other_collection_source | `ux_..._gl_journal_id`; FK `(company_id, gl_journal_id)` → `gl_journal`; FK `(company_id, source_id)` → `ar_other_collection_doc` | One journal per source, same company only; both FKs are inside FI. |
| ar_other_collection_source | `ck_..._identity`, `ck_..._type` (`OtherCollection`), `ck_..._refs` (positive category/account/mapping version/bank, nonblank reference), `ck_..._currency` (uppercase char(3)), `ck_..._amount` (> 0, decimal(19,4)) | Usable posted snapshot only. |
| ar_other_collection_source | Trigger `tr_ar_other_collection_source_immutable` (SQL 51073) | No update or delete; an insert must match the saved, undeleted Draft's category, bank, reference (binary), date, currency and amount. |
| ar_other_collection_doc | Trigger `tr_ar_other_collection_doc_posted_reference` (SQL 51073) | A live Draft insert/update cannot use (company, bank, reference) held by another document's Posted source (case-insensitive like the unique index). |
| gl_other_collection_account_map | `ux_..._company_id_income_category_id`; `ck_..._identity` (positive IDs and version) | One unambiguous mapping per company/category. MD category/account are scalar IDs with no FK. |
| gl_other_collection_account_map | Trigger `tr_gl_other_collection_account_map_guard` (SQL 51073) | No delete; company/category immutable; every update must increase the version so a mapping version names one account. |
## WU-FI-008d other payment (conceptual)

```mermaid
erDiagram
    AP_OTHER_PAYMENT_DOC ||--o| AP_OTHER_PAYMENT_SOURCE : posted_as
    GL_JOURNAL ||--o{ AP_OTHER_PAYMENT_SOURCE : posts
    GL_SOURCE_KEY ||--|| GL_JOURNAL : identifies
    GL_OTHER_PAYMENT_ACCOUNT_MAP ||--o{ AP_OTHER_PAYMENT_SOURCE : snapshotted_in
```

The FI-owned payment retains company, payee description, scalar MD expense-category and bank IDs, reference, business date, base currency, positive base amount, state/version, permanent source key and fingerprint, mapped expense-account snapshot, journal ID and audit identity. FI owns category-to-expense mapping; MD category, bank and account are checked through public contracts without cross-module FK/navigation. Only FI-owned rows have FKs and indexed FK columns. Permanent unique `(company_id, source_type, source_id)` and withdrawal-direction `(company_id, bank_id, reference)` keys survive soft deletion. There is no relationship to AP payable or payment allocation; a supplier ID is descriptive only. Amount uses `decimal(19,4)`, currency `char(3)`, business date `date` and audit timestamp UTC+8 `datetime2(6)`. WU-FI-008a owns exact schema, constraints, reversible migration and REQ_DS43 IDs after real SQL red tests; no table is deployed here.

WU-FI-008a1 Draft schema (2026-11-27T18:59:33+08:00, real SQL 9/9):

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.134 | 1.0 | ap_other_payment_doc | This table stores an other payment Draft and workflow state, payee description, expense category, fund account, withdrawal bank reference, business date, base-currency amount, custom fields and audit/version; only Draft or Rejected rows may be soft deleted. | Developer | REQ_F4115.4.1, REQ_F4115.4.2, REQ_F4115.4.3, REQ_F4115.4.6, REQ_F4115.4.4, REQ_F4115.4.5 |

```mermaid
erDiagram
    AP_OTHER_PAYMENT_DOC ||--o| GL_SOURCE_KEY : becomes_posted_source
```

`ap_other_payment_doc` is generated by `Finance_OtherPaymentDocument`. It has a permanent company document number, a live `(company_id, bank_account_id, bank_reference)` unique index filtered on `is_deleted = 0`, and `(company_id, status, business_date, id)` plus `(company_id, expense_category_id, business_date)` read indexes. MD expense category and fund account remain scalar IDs without FK. Checks: positive `decimal(19,4)` amount, uppercase `char(3)` currency, nonblank number/payee/reference and positive IDs, the five workflow states, ISJSON `custom_fields`, and soft delete only with a timestamp for Draft/Rejected. The table has no AP payable, purchase-payment allocation or supplier link (the 008d descriptive supplier ID is not stored in this slice; payee is free text). The posted source, category/expense-account snapshot and fingerprint are added by WU-FI-008a2, which also rejects a reference already used by deleted Posted history.

### WU-FI-008a2 Posted other payment source and expense-account map

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.135 | 1.1 | ap_other_payment_source | This table stores the permanent Posted source of an other payment: source key, version and fingerprint, GL journal, business date, expense category ID and saved label, mapped expense account and mapping version snapshot, bank/withdrawal reference, base currency and amount. Earlier rows without a saved label remain nullable and fail a complete detail report read. | Developer | REQ_F4115.4.1, REQ_F4115.4.4, REQ_F4115.4.6, REQ_F4115.13.3 |
| REQ_DS43.136 | 1.0 | gl_other_payment_account_map | This table stores each company's FI mapping from an MD expense category to the MD expense account debited by other payments; the row version is the mapping version. | Developer | REQ_F4115.4.4, REQ_F4115.4.7 |

```mermaid
erDiagram
    AP_OTHER_PAYMENT_DOC ||--o| AP_OTHER_PAYMENT_SOURCE : posted_as
    GL_JOURNAL ||--o| AP_OTHER_PAYMENT_SOURCE : records
    GL_OTHER_PAYMENT_ACCOUNT_MAP }o..o{ AP_OTHER_PAYMENT_SOURCE : snapshot_of_account_and_version
```

Both tables are generated by `Finance_OtherPaymentSource`.

| Table | Index / constraint | Purpose |
|---|---|---|
| ap_other_payment_source | `ux_..._company_id_source_type_source_id` | One permanent source per Draft (BR-FI-062); replay lookup by source key. |
| ap_other_payment_source | `ux_..._company_id_bank_account_id_bank_reference` (unfiltered) | A withdrawal reference used by Posted history stays reserved even if the Draft row is later released. |
| ap_other_payment_source | `ix_..._company_id_expense_category_id_business_date` include `amount` | Expense by category/date reads. |
| ap_other_payment_source | `ux_..._gl_journal_id`; FK `(company_id, gl_journal_id)` → `gl_journal`; FK `(company_id, source_id)` → `ap_other_payment_doc` | One journal per source, same company only; both FKs are inside FI. |
| ap_other_payment_source | `ck_..._identity`, `ck_..._type` (`OtherPayment`), `ck_..._refs` (positive category/account/mapping version/bank, nonblank reference), `ck_..._currency` (uppercase char(3)), `ck_..._amount` (> 0, decimal(19,4)) | Usable posted snapshot only. |
| ap_other_payment_source | Trigger `tr_ap_other_payment_source_immutable` (SQL 51039) | No update or delete; an insert must match the saved, undeleted Draft's category, bank, reference (binary), date, currency and amount. |
| ap_other_payment_doc | Trigger `tr_ap_other_payment_doc_posted_reference` (SQL 51039) | A live Draft insert/update cannot use (company, bank, reference) held by another document's Posted source (case-insensitive like the unique index). |
| gl_other_payment_account_map | `ux_..._company_id_expense_category_id`; `ck_..._identity` (positive IDs and version) | One unambiguous mapping per company/category. MD category/account are scalar IDs with no FK. |
| gl_other_payment_account_map | Trigger `tr_gl_other_payment_account_map_guard` (SQL 51039) | No delete; company/category immutable; every update must increase the version so a mapping version names one account. |

The source has no AP payable, allocation, unapplied amount or supplier column (BR-FI-063). Excluding AP control, unapplied clearing and prepaid asset accounts from the map, and validating the account through MD, are service rules of WU-FI-008a3/008a4.
## WU-FI-009d statement projection (conceptual, no new table)

```mermaid
erDiagram
    AR_POSTED_RECEIVABLE ||--o{ AR_COLLECTION_ALLOCATION : reduced_by
    AR_POSTED_RECEIVABLE ||--o{ AR_CREDIT_ALLOCATION : reduced_by
    AP_PURCHASE_SOURCE ||--o| AP_POSTED_PAYABLE : creates
    AP_POSTED_PAYABLE ||--o{ AP_PAYMENT_ALLOCATION : reduced_by
```

FI projects saved positive AR/AP sources, signed credit sources and committed allocations into one ordered movement stream per company and partner. It is not a persisted statement or mutable balance table. WU-FI-009a must prove a durable posting cutoff across concurrent writes and indexes for `(company_id, partner_id, business_date, posting_sequence, source_id)` paging and historical opening aggregation. FI-owned FKs are indexed; cross-module IDs remain scalars. Existing source and allocation migrations own their actual REQ_DS43 IDs. If a cutoff needs new storage, 009a allocates an ID with a reversible migration and two-connection SQL proof. No schema is deployed here.

## WU-FI-010d cash-book design and WU-FI-010a1 foundation

WU-FI-010a1 foundation (2026-12-07T18:30:43+08:00): `REQ_DS43.149` is the FI-owned `fi_cash_book_line` table. It saves company, scalar MD fund-account ID, original GL account, journal, line and source-key IDs, business date, posting time, one debit or credit, and base currency. Composite FKs tie the saved source key to its journal and the account to that journal's original line; a permanent unique `(company_id, journal_line_id)` prevents duplicate projection. The `(company_id, fund_account_id, business_date, posted_at, journal_id, journal_line_id)` index supports ordered book reads. There is no mutable opening or current balance. The reversible migration is `Finance_CashBookLineFoundation`. This foundation did not yet register a posting writer or balance read; WU-FI-010a2/a3 own those behaviors.

WU-FI-010a2r (2026-12-07T18:48:02+08:00): the sales receipt posting adapter writes one `fi_cash_book_line` for its first GL line together with `ar_collection_receipt` inside the caller's transaction. `posted_at` uses the saved journal creation time. The fund-account ID is the validated posting snapshot, while the GL account, source key and line IDs come from the same newly posted journal. Other source adapters and balance reads remain separate slices.

WU-FI-010a2o1 (2026-12-07T19:01:37+08:00): the other payment posting adapter writes one `fi_cash_book_line` for its second GL line together with `ap_other_payment_source` and the Posted document inside the caller's transaction. The saved fund-account ID comes from the approved document; GL account, source key, journal/line IDs, date, currency and posting time come from the original journal. No schema or API change is required. Purchase payment and other collection adapters and balance reads remain separate slices.

```mermaid
erDiagram
    MD_FUND_ACCOUNT ||--o{ FI_CASH_BOOK_LINE : scalar_identity_only
    GL_JOURNAL ||--o{ GL_JOURNAL_LINE : contains
    GL_JOURNAL_LINE ||--o| FI_CASH_BOOK_LINE : identifies_cash_leg
    GL_SOURCE_KEY ||--|| GL_JOURNAL : identifies
```

`MD_FUND_ACCOUNT` is a conceptual cross-module reference: FI stores only its scalar ID and never adds an EF navigation or database FK to MD. The 010a1 projection schema saves the original GL account, source, journal and line plus business date, posting time and debit/credit; only 010a2 can begin writing it in the same posting transaction. FI-owned FK columns receive indexes and the permanent unique journal/line key prevents projection duplication. Opening balances and external bank rows are not placed in `md_fund_account`. WU-FI-010a3 must prove commit-order consistency before paging and may need separate durable cutoff storage. The current empty projection does not establish a usable book balance.

ADR-282 design checkpoint: WU-FI-010a3b1 needs an FI-owned opening source with company, scalar MD fund-account ID, base currency, effective date, signed opening amount, Draft/Pending/Posted state, SYS approval instance/version and permanent GL source/journal identity. The exact table, `REQ_DS43` ID, indexes, same-module FKs and reversible migration are allocated only when the schema is implemented and verified against real SQL; this checkpoint adds no table or ER edge. The Posted cash-side leg must reuse `fi_cash_book_line` and its unique journal-line identity. WU-FI-010a3b2 may add a separate immutable capture manifest after proving the SQL snapshot boundary.

## WU-FI-011d bank reconciliation (conceptual)

```mermaid
erDiagram
    %% undeveloped REQ_F4115.14
    FI_BANK_STATEMENT ||--|{ FI_BANK_ROW : contains
    FI_BANK_STATEMENT ||--o{ FI_RECON_REVISION : reviewed_as
    FI_RECON_REVISION ||--o{ FI_RECON_MATCH : decides
    FI_BANK_ROW ||--o{ FI_RECON_MATCH : evidence
    FI_CASH_LINE ||--o{ FI_RECON_MATCH : book_leg
```

All proposed tables are FI-owned. `FI_BANK_STATEMENT` keeps company, scalar MD fund-account ID, external statement ID, range, currency, opening/closing, original file digest, revision, import actor/time and state. `FI_BANK_ROW` keeps durable bank transaction ID, row number, date, description, debit/credit, running balance, canonical payload hash and import outcome/reason. `FI_RECON_REVISION` keeps version, status, frozen evidence digest and FI committed cutoff, bank/book totals, reviewer, audit and superseded revision. `FI_RECON_MATCH` records one bank row and optional FI cash leg, disposition, reason, actor/time and approval version. Same-module FK columns need indexes; MD fund-account ID stays scalar without FK/navigation. Permanent row identity includes rejected and superseded history, while a corrected bank revision preserves old evidence. Unique active match constraints and fund-account/date and row-identity indexes require two-connection SQL proof. All amounts use `decimal(19,4)`; dates use `date`, timestamps UTC+8 `datetime2(6)`, currency `char(3)`. WU-FI-011a chooses exact table names, checks, reversible migration and `REQ_DS43` IDs after real-SQL failing tests. No schema is deployed here.
## WU-FI-012d fixed asset model (conceptual)

### WU-FI-012a1 acquired Draft card foundation

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.159 | 1.1 | fa_asset | This table stores a company-scoped fixed asset acquisition card, its current SYS approval instance and permanently reserved asset code, including soft-deleted Draft history. It does not store a mutable book value. | Developer | REQ_F4115.15.1, REQ_F4115.15.2, REQ_F4115.15.3 |

`Finance_FixedAssetDraftFoundation` creates `fa_asset` with `bigint` identity, company and audit/version columns, acquisition and in-service dates, MD class scalar ID, cost/residual `decimal(19,4)`, life 1–600, base currency and decimals, source reference and Draft/workflow status. `ux_fa_asset_company_id_asset_code` is unfiltered so soft deletion does not free the code; company/status/date and company/class indexes support later scoped reads. SQL checks reject invalid code, blank description, class, date order, amount/currency scale, life, status and deletion state. `deleted_at` is required only for deleted Draft/Rejected cards. No FK or navigation points to MD. The acquisition source table is introduced below; depreciation/disposal tables remain 012b/c.

2026-12-09 變更：`Finance_FixedAssetApprovalRound` 增加可空 `approval_instance_id bigint` 與正數 CHECK；送審保存 SYS 實例，撤回清空，最終回呼須與卡上實例相同。零步核准與 Posted 卡保留實例供稽核，舊回呼不可操作新一輪。

### WU-FI-012a2 acquisition source storage checkpoint

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.160 | 1.0 | fa_acquisition_source | This table stores immutable, company-scoped evidence linking one capitalized asset and its permanent acquisition identity to one posted GL journal. | Developer | REQ_F4115.15.2 |

`Finance_FixedAssetAcquisitionSource` creates `fa_acquisition_source` with company/asset and company/journal composite FKs, unfiltered unique asset, typed source and journal keys, a 64-character uppercase hexadecimal fingerprint, source version and audit columns. UPDATE and DELETE are rejected by trigger. The source ID equals the saved asset ID; no new payable is created by this table. SQL schema and immutable-row tests pass, while final approval, MD account/class checks, actual GL capitalization and unknown-timeout replay remain in WU-FI-012a2.

| Requirement ID | Version | Table Name | Description | Author | Related REQ_F |
|---|---|---|---|---|---|
| REQ_DS43.161 | 1.0 | fa_asset_account_map | This table stores one permanent, versioned FI acquisition debit and clearing credit account mapping for each company and MD asset class. | Developer | REQ_F4115.15.2 |

`Finance_FixedAssetAccountMap` stores positive scalar IDs for the MD class and two distinct MD accounts. It does not create cross-module foreign keys. An unfiltered company/class unique index reserves the mapping identity; a trigger prevents deletion, company/class reassignment and version rollback. FI must recheck the MD class and account snapshots before posting. This checkpoint adds storage only; no approval path reads this mapping yet.

```mermaid
erDiagram
    %% undeveloped REQ_F4115.15
    FA_ASSET_ACCOUNT_MAP ||--o{ FA_ASSET : selects_accounts_for_class
    FA_ASSET ||--o| FA_ACQUISITION_SOURCE : capitalised_by
    GL_JOURNAL ||--o| FA_ACQUISITION_SOURCE : evidenced_by
    FA_ACQUISITION_SOURCE {
        bigint id PK
        bigint company_id
        bigint asset_id FK
        bigint gl_journal_id FK
        varchar source_type
        bigint source_id
        varchar fingerprint
    }
    FA_ASSET_ACCOUNT_MAP {
        bigint id PK
        bigint company_id
        bigint asset_class_id
        bigint asset_account_id
        bigint clearing_account_id
        int version
    }
```

```mermaid
erDiagram
    %% undeveloped REQ_F4115.15
    FA_ASSET {
        bigint id PK
        bigint company_id
        varchar asset_code
        bigint asset_class_id
        decimal cost
        decimal residual
        int useful_life_months
    }
    MD_ASSET_CLASS ||--o{ FA_ASSET : public_contract_scalar_id
```

```mermaid
erDiagram
    %% undeveloped REQ_F4115.16, REQ_F4115.17
    FA_ASSET ||--o{ FA_DEPRECIATION_ENTRY : accrues
    FA_ASSET ||--o| FA_DISPOSAL : disposed_by
    FA_ASSET ||--|| GL_SOURCE_KEY : acquisition_source
    FA_DEPRECIATION_ENTRY ||--|| GL_SOURCE_KEY : depreciation_source
    FA_DISPOSAL ||--|| GL_SOURCE_KEY : disposal_source
    GL_SOURCE_KEY ||--|| GL_JOURNAL : posts
```

All proposed `fa_` entities belong to FI. Asset and acquisition source storage are deployed as described above. Depreciation entry keeps asset, accounting period, amount, cumulative amount, source/fingerprint, journal and audit; disposal keeps asset, proceeds, saved pre-disposal cost/accumulated depreciation, gain/loss, source and journal. The card's net book value is calculated from committed entries, not directly updated as a GL balance. MD IDs remain scalar without FK/navigation. WU-FI-012b/c allocate actual depreciation and disposal table IDs, constraints, indexes and reversible migrations after failing real SQL tests. Their conceptual schemas are not deployed here.

## WU-FI-013d tax source and return model (conceptual)

```mermaid
erDiagram
    %% undeveloped REQ_F4115.18
    GL_SOURCE_KEY ||--o{ FI_TAX_DETAIL : establishes
    GL_JOURNAL_LINE ||--o| FI_TAX_DETAIL : reconciles
    FI_TAX_RETURN ||--o{ FI_TAX_RETURN_REVISION : preserves
    FI_TAX_RETURN_REVISION ||--o{ FI_TAX_RETURN_SOURCE : freezes
    FI_TAX_DETAIL ||--o{ FI_TAX_RETURN_SOURCE : included_by
```

All proposed tax records are FI-owned. Tax detail stores company/regime, scalar SD/PUR source and line IDs, saved tax code/treatment/policy versions, signed taxable base, gross and claimable tax, tax date/period, fingerprint and Posted GL links. A return identifies company/regime/period; its revisions retain committed cutoff, source manifest digest, output/input/adjustment/net totals, reconciliation, reviewer and distinct external filing evidence. Revision-source membership fixes included amounts. FI-owned FK and access indexes cover source, tax date/period and revision; external MD/SD/PUR IDs are scalar without FK/navigation. Permanent source uniqueness includes soft-deleted history. Amounts use decimal(19,4), dates date, UTC+8 audit datetime2(6), currency char(3). WU-FI-013a selects actual tables, reversible migration, cutoff mechanism and REQ_DS43 IDs after failing two-connection SQL tests. No schema is deployed here.

## WU-FI-014d conceptual FX structure (no migration)

FI-owned exposure records retain source module/type/ID/version, partner and side (AR/AP), original/base currency, original gross, historical base gross, transaction rate ID/value/date, precision, committed source/journal IDs and audit. FI-owned allocation difference records retain receipt/payment and exposure IDs, original amount discharged, historical base discharged, saved settlement rate/base, signed realized amount, overlay released, GL source/journal and immutable fingerprint. FI-owned valuation revision and per-exposure detail retain period, approved policy and closing rate snapshot, durable committed cutoff/manifest, open original amount, historical and current carrying base, target base, delta, status, reviewer and GL link. Same-module FKs are indexed; SD/PUR/MD IDs stay scalar with no cross-module FK/navigation. Permanent source uniqueness includes soft-deleted history, and active valuation per exposure/period has SQL-enforced uniqueness. Decimal amounts are `decimal(19,4)`, rates `decimal(19,8)`, dates `date`, audit times UTC+8 `datetime2(6)`, currency `char(3)`; versions protect draft/revision edits. WU-FI-014a selects exact schema, cutoff implementation, constraints and reversible migration after failing two-connection SQL tests; `REQ_DS43` IDs are not allocated here.

```mermaid
erDiagram
    %% undeveloped REQ_F4115.19
    FI_EXPOSURE ||--o{ FI_FX_ALLOCATION : discharged_by
    FI_EXPOSURE ||--o{ FI_FX_VALUATION_DETAIL : valued_by
    FI_FX_VALUATION_REVISION ||--o{ FI_FX_VALUATION_DETAIL : contains
    FI_FX_ALLOCATION }o--|| FI_GL_JOURNAL : posted_with
    FI_FX_VALUATION_DETAIL }o--|| FI_GL_JOURNAL : posted_with
```

## WU-FI-015d conceptual close structure (no migration)

```mermaid
erDiagram
    %% undeveloped REQ_F4115.20
    GL_FISCAL_YEAR ||--|{ GL_PERIOD : contains
    GL_PERIOD ||--o{ GL_CLOSE_REVISION : reviewed_as
    GL_CLOSE_REVISION ||--o{ GL_CLOSE_SOURCE : freezes
    GL_FISCAL_YEAR ||--o{ GL_YEAR_CLOSE_REVISION : reviewed_as
    GL_YEAR_CLOSE_REVISION ||--o{ GL_SOURCE_KEY : posts_close
    GL_ADJUSTMENT ||--o| GL_SOURCE_KEY : posts_once
    GL_SOURCE_KEY ||--|| GL_JOURNAL : identifies
```

FI-owned fiscal year/period stores company, inclusive dates, calendar policy ID/version, state/version and audit. Close revision stores company, period/year, committed cutoff and manifest digest, source-family counts, differences, blocker/waiver evidence, actor/reviewer, state transition and superseded revision. Manifest membership records immutable FI source key/journal and external module source ID/version/fingerprint as scalar values; it has no cross-module FK/navigation. Adjustment stores type, reason/evidence, saved date, policy/account mapping version, workflow/version and permanent posting identity. Year close retains linked close/carry-forward source and next-year identity. FI-owned FKs are indexed; SQL uniqueness protects company/year, company/period range, revision number, source membership and permanent `(company, fiscalYear, sourceType)` keys across soft deletion. Month/day and gapless-year checks require two-connection SQL verification; a check constraint alone cannot prevent overlapping periods. Dates use `date`, money `decimal(19,4)`, timestamps UTC+8 `datetime2(6)` via `IClock`. WU-FI-015a allocates `REQ_DS43` IDs, exact tables, indexes and reversible migration after failing real-SQL tests. No schema is deployed here.

WU-FI-003e2 schema checkpoint: `Finance_PurchaseCreditDraft` creates `ap_purchase_credit_doc` (REQ_DS43.162) and `ap_purchase_credit_doc_line` (REQ_DS43.163). `(company_id, document_no)` is unique across soft deletion; `(company_id, credit_document_id, payable_id)` and line number are unique. Both line foreign keys include company ID, so a line cannot attach an external-company payable. Header status, positive total, uppercase three-letter currency and soft-delete state have SQL CHECKs; line amount and 1–1000 line number have SQL CHECKs. Amounts use decimal(19,4). `BusinessEntity` provides version and audit fields. The pure `PurchaseCreditPayable` snapshot remains transient.

WU-FI-003e3a adds `ap_purchase_credit_source` (REQ_DS43.164) and `ap_purchase_credit_allocation` (REQ_DS43.165) through `Finance_PurchaseCreditPostedEvidence`. The source has a unique `(company_id, document_id)` permanent identity and a unique `(company_id, gl_journal_id)` journal link. Both foreign keys include company ID. Allocation foreign keys include company ID for the source and FI Posted payable, and `(company_id, source_id, payable_id)` is unique. The source's base total and each allocation are positive decimal(19,4); the source currency is an uppercase three-letter code. SQL triggers reject UPDATE and DELETE on both committed tables. The migration creates empty tables only: Draft, Pending and Rejected documents remain unposted and no API reads these tables until the 003e3b posting transaction is delivered.

```mermaid
erDiagram
    AP_PURCHASE_CREDIT_DOC ||--|{ AP_PURCHASE_CREDIT_DOC_LINE : contains
    AP_POSTED_PAYABLE ||--o{ AP_PURCHASE_CREDIT_DOC_LINE : target
    AP_PURCHASE_CREDIT_DOC ||--o| AP_PURCHASE_CREDIT_SOURCE : posted_as
    GL_JOURNAL ||--o| AP_PURCHASE_CREDIT_SOURCE : balances
    AP_PURCHASE_CREDIT_SOURCE ||--|{ AP_PURCHASE_CREDIT_ALLOCATION : contains
    AP_POSTED_PAYABLE ||--o{ AP_PURCHASE_CREDIT_ALLOCATION : reduced_by
```
