# Missing 30% commission distribution

## Verified evidence

Original workbook: `C:/Users/I Seven/Downloads/العمولات.xlsx`, sheet
`جدول النسب`, row 31. SHA-256:
`bbdda7eda7ebafae27b5b85bcf4359e8ecac2d629989ce642bc6af451a0fe879`.

| Cell | Meaning | Stored Excel value | Percentage points |
| --- | --- | --- | --- |
| A31 | Company | 0.3 | 30 |
| B31 | Collector | 0.0575 | 5.75 |
| C31 | Supervisor | 0.02875 | 2.875 |
| D31 | Owner | 0.014375 | 1.4375 |
| E31 | Collection manager | 0.0071875 | 0.71875 |

Excel display formatting rounds B:E to two decimal places; the underlying values
above are the source values. All 30 workbook distributions match the repository
seed, allowing only Excel floating-point serialization tolerance of 1e-10
percentage points. The initial migration also contains the 30% row.

A read-only inspection of the configured LOCAL MIS database found all 30
distribution rules. Its 30% rule has the exact values above, ID and family ID
`c0000000-0000-0000-0000-000000000030`, version 1, Active=true,
Superseded=false, From=2000-01-01, To=null. This is NOT production evidence.

Current source: CommissionSettingsContent filters only by kind and renders all
matching rows. RulesAsync excludes Superseded=true only. Neither applies active
status, effective-date filters, pagination, nor a 29-row limit. EffectiveRules
is a separate calculation resolver: it chooses the highest version in each family
whose From date is on/before the calculation date, then checks active/end date.

## Outstanding production diagnosis

The production URL/session/API response has not been provided. The reported
missing percentage is 30%; the production database cause remains unverified.
Do not label it a seeding failure, deletion, or supersession without evidence.

1. Obtain GET `/api/accounting/commissions/rules` from the affected authenticated
   session. Preserve status, response body, observed time, and deployment identity;
   exclude credentials and authorization headers from shared artifacts.
2. Run `backend/scripts/commission-30-diagnose.sql` on the confirmed database
   used by that API. The script is transactionally read-only and ends in rollback.
3. Compare all 30 workbook percentages with HTTP response and database rows.
   Inspect all versions and deletion/version audit events for the 30% family.
4. If DB has the unsuperseded distribution but HTTP omits it, investigate deployed
   API version, actual database connection, and response caching. If HTTP includes
   it but UI omits it, inspect deployed frontend code/state and cache.
5. If only superseded versions exist, find the successor and audit event. A
   successor may have a different company percentage or kind. Missing rows with
   no audit evidence require migration/deployment/backup evidence; absence alone
   does not prove a deletion or incomplete migration.

## Safe repair plan — conditional, not authorized for execution

Select the repair only after the above evidence is available. No unconditional
INSERT, seed rerun, or Superseded=false update is prepared or recommended.

- Existing correct unsuperseded DB row: repair the proven API/frontend deployment
  defect. Do not create any database rule.
- Existing superseded family: preserve old versions and establish the intended
  successor from audit evidence. Do not reactivate an old version blindly; the
  calculation resolver does not use the settings API's superseded predicate.
- Confirmed absent rule with no legitimate successor: prepare a single audited,
  transactional creation using the exact five percentages above, only after
  reviewing all scopes, families, effective periods, and deletion history. Choose
  an explicitly approved effective date; do not silently backdate to 2000-01-01.
  Recheck inside the transaction under the service's serializable/advisory-lock
  discipline. Abort on an existing equivalent rule or active overlapping scope;
  do not update any other rule. Repeated execution must not add a duplicate.

Before production approval, test the selected repair on an isolated copy: compare
all rules before/after, ensure only the approved addition/version is present,
verify duplicate/conflict handling and the 30% response/UI row, and verify all
historical CommissionRecords, SnapshotJson, totals, journals, source and advance
uses are unchanged. Test calculation dates before/on/after the approved effective
date. Do not recalculate, reimport, or rewrite historical commissions. Capture a
backup and audit evidence; do not remove a newly referenced rule as a rollback.

No production changes, migrations, commits, pushes, or deployments have been made
for this investigation. Production evidence is required before a concrete repair
can safely be finalized and submitted for approval.
