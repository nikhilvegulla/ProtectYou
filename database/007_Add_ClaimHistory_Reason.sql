-- Adds dbo.ClaimHistory.Reason: an optional explanation recorded with a change, for example
-- "Awaiting additional repair documentation" on a status transition. Requires dbo.ClaimHistory.
-- A separate script (rather than an edit to 004) so databases created from 001-006 are upgraded too.
-- Safe to re-run: the column is added only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.ClaimHistory', N'Reason') IS NULL
BEGIN
    ALTER TABLE dbo.ClaimHistory ADD Reason NVARCHAR(500) NULL;
END;
GO
