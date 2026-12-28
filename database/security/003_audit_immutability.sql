/*
Makes the audit trail append-only for the application's SQL login.

Run this as a DBA after the database and the application login exist.

IMPORTANT
- Replace ProjectFlowApp with the SQL login the API connects as.
- The login must NOT be a member of db_owner, db_ddladmin or sysadmin: those roles
  (and the server role sysadmin) bypass DENY, so the audit rows would still be editable.
- The application only INSERTs into AuditLogs and LoginHistory, so those stay allowed.
*/
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'ProjectFlowApp')
    CREATE USER [ProjectFlowApp] FOR LOGIN [ProjectFlowApp];

GRANT SELECT, INSERT ON dbo.AuditLogs TO [ProjectFlowApp];
GRANT SELECT, INSERT ON dbo.LoginHistory TO [ProjectFlowApp];
DENY UPDATE, DELETE ON dbo.AuditLogs TO [ProjectFlowApp];
DENY UPDATE, DELETE ON dbo.LoginHistory TO [ProjectFlowApp];

/* Verify:
SELECT dp.name, p.permission_name, p.state_desc, p.class_desc
FROM sys.database_permissions p
JOIN sys.database_principals dp ON dp.principal_id = p.grantee_principal_id
WHERE dp.name = N'ProjectFlowApp' AND p.major_id IN (OBJECT_ID('dbo.AuditLogs'), OBJECT_ID('dbo.LoginHistory'));
*/
