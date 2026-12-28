/*
Run this once in SSMS (or sqlcmd) against your SQL Server.
Change the password before running.

After the schema exists (see docs/SETUP_SQL.md) remove db_ddladmin again:
    ALTER ROLE [db_ddladmin] DROP MEMBER [ProjectFlowApp];
*/

CREATE DATABASE [ProjectFlowDb];
GO

-- The login the API connects with (server level)
CREATE LOGIN [ProjectFlowApp] WITH PASSWORD = N'ChangeThisPassword#1';
GO

USE [ProjectFlowDb];
GO

CREATE USER [ProjectFlowApp] FOR LOGIN [ProjectFlowApp];
GO

ALTER ROLE [db_datareader] ADD MEMBER [ProjectFlowApp];
ALTER ROLE [db_datawriter] ADD MEMBER [ProjectFlowApp];
-- needed only while the schema is created; drop it afterwards
ALTER ROLE [db_ddladmin]   ADD MEMBER [ProjectFlowApp];
GO
