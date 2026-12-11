-- Read-only PostgreSQL diagnostic. Run against the CONFIRMED deployment database.
-- No repair, migration, seeding, or application startup is performed here.
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL statement_timeout = '15s';

SELECT current_database() AS database_name, inet_server_addr() AS server_address,
       inet_server_port() AS server_port, current_timestamp AS observed_at;

-- This reproduces the settings API's inclusion predicate, without pagination.
SELECT "Kind", "Superseded", "Active", count(*) AS rules
FROM "CommissionRateVersions"
GROUP BY "Kind", "Superseded", "Active"
ORDER BY "Kind", "Superseded", "Active";

-- Inventory for comparison with the actual HTTP response and workbook A2:E31.
SELECT "Id", "FamilyId", "Version", "Kind", "BankId", "Company",
       "Collector", "Supervisor", "Owner", "Manager", "Active",
       "Superseded", "From", "To", NOT "Superseded" AS included_by_settings_api
FROM "CommissionRateVersions"
WHERE "Kind" = 'DISTRIBUTION'
ORDER BY "Company", "FamilyId", "Version";

-- Include every version of any 30% family, even if its kind/company changed.
WITH families AS (
    SELECT "FamilyId" FROM "CommissionRateVersions"
    WHERE ("Kind" = 'DISTRIBUTION' AND "Company" = 30)
       OR "Id" = 'c0000000-0000-0000-0000-000000000030'::uuid
    UNION SELECT 'c0000000-0000-0000-0000-000000000030'::uuid
)
SELECT r.* FROM "CommissionRateVersions" r
WHERE r."FamilyId" IN (SELECT "FamilyId" FROM families)
ORDER BY r."FamilyId", r."Version";

-- Include deletion/versioning evidence even when the row itself no longer exists.
SELECT "EntityId", "Action", "CreatedAt", "BeforeJson", "AfterJson", "Reason"
FROM finance.financial_audit_logs
WHERE "EntityType" = 'CommissionManagement'
  AND ("EntityId" = 'c0000000-0000-0000-0000-000000000030'::uuid
       OR "Action" IN ('CommissionRuleVersioned', 'CommissionRuleDeleted'))
ORDER BY "CreatedAt", "EntityId";

ROLLBACK;
