/*
Incremental script — owner-level company entitlements.

Adds to Companies:
  - SeatLimit                : maximum number of users (NULL = unlimited)
  - SubscriptionExpiresAtUtc : the company cannot sign in after this date
  - EnabledModules           : comma-separated modules the plan covers (NULL = all)
*/

IF COL_LENGTH('dbo.Companies', 'SeatLimit') IS NULL
    ALTER TABLE dbo.Companies ADD SeatLimit int NULL;

IF COL_LENGTH('dbo.Companies', 'SubscriptionExpiresAtUtc') IS NULL
    ALTER TABLE dbo.Companies ADD SubscriptionExpiresAtUtc datetime2 NULL;

IF COL_LENGTH('dbo.Companies', 'EnabledModules') IS NULL
    ALTER TABLE dbo.Companies ADD EnabledModules nvarchar(max) NULL;
GO
