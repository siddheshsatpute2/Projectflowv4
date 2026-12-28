/*
Backup and restore for ProjectFlowDb. Adjust paths to a folder the SQL Server service can write to.
Run in SSMS or sqlcmd with a login that has the backup rights.
*/

-- Full backup (run daily; keep 30 days)
BACKUP DATABASE [ProjectFlowDb]
TO DISK = N'D:\Backups\ProjectFlowDb_FULL.bak'
WITH INIT, COMPRESSION, STATS = 10,
     NAME = N'ProjectFlowDb - Full';

-- Verify the backup can be read
RESTORE VERIFYONLY FROM DISK = N'D:\Backups\ProjectFlowDb_FULL.bak';

-- Restore to a NEW database (never restore over the live one without a decision)
RESTORE FILELISTONLY FROM DISK = N'D:\Backups\ProjectFlowDb_FULL.bak';   -- note the logical names

RESTORE DATABASE [ProjectFlowDb_Restore]
FROM DISK = N'D:\Backups\ProjectFlowDb_FULL.bak'
WITH MOVE N'ProjectFlowDb'      TO N'D:\Data\ProjectFlowDb_Restore.mdf',
     MOVE N'ProjectFlowDb_log'  TO N'D:\Data\ProjectFlowDb_Restore_log.ldf',
     REPLACE, STATS = 10;

/* What is NOT in the database backup:
   the uploaded documents in Storage:Root (default: uploads beside the API binary).
   Copy that folder on the same schedule.
*/
