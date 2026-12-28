/*
Optional SQL-side direct-change audit example. Enable only after reviewing permissions,
retention and operational impact. It captures row snapshots and ORIGINAL_LOGIN().
Application writes also fire this trigger, so use SESSION_CONTEXT('ProjectFlowSource')
to distinguish app-originated writes when the app sets it on the connection.
*/
CREATE OR ALTER TRIGGER dbo.tr_Customers_Audit
ON dbo.Customers
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
 SET NOCOUNT ON;
 DECLARE @source nvarchar(40)=COALESCE(CONVERT(nvarchar(40),SESSION_CONTEXT(N'ProjectFlowSource')),N'DirectSQL');
 INSERT dbo.AuditLogs(TenantId,ActionType,EntityName,EntityId,OldValuesJson,NewValuesJson,TimestampUtc,Source,Result,DeviceInformation)
 SELECT COALESCE(i.TenantId,d.TenantId),
        CASE WHEN d.Id IS NULL THEN N'INSERT' WHEN i.Id IS NULL THEN N'DELETE' ELSE N'UPDATE' END,
        N'Customer',CONVERT(nvarchar(100),COALESCE(i.Id,d.Id)),
        CASE WHEN d.Id IS NULL THEN NULL ELSE (SELECT d.Id,d.TenantId,d.Code,d.Name,d.Email,d.Phone,d.Status,d.IsDeleted FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) END,
        CASE WHEN i.Id IS NULL THEN NULL ELSE (SELECT i.Id,i.TenantId,i.Code,i.Name,i.Email,i.Phone,i.Status,i.IsDeleted FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) END,
        SYSUTCDATETIME(),@source,N'Success',ORIGINAL_LOGIN()
 FROM inserted i FULL OUTER JOIN deleted d ON i.Id=d.Id;
END;
