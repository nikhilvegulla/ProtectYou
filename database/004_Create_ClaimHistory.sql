-- Creates dbo.ClaimHistory. Requires dbo.Claim and dbo.[User].
-- FieldName: 1 = Status, 2 = AdjusterId, 3 = EstimatedLiability, 4 = ApprovedAmount,
--            5 = RepairerEstimateAmount, 6 = Description.
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.ClaimHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClaimHistory
    (
        ClaimHistoryId UNIQUEIDENTIFIER NOT NULL,
        ClaimId        UNIQUEIDENTIFIER NOT NULL,
        ActionTakenBy  UNIQUEIDENTIFIER NULL,
        FieldName      SMALLINT         NOT NULL,
        OldValue       NVARCHAR(MAX)    NULL,
        NewValue       NVARCHAR(MAX)    NULL,
        ActionTakenOn  DATETIME2        NOT NULL CONSTRAINT DF_ClaimHistory_ActionTakenOn DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_ClaimHistory PRIMARY KEY CLUSTERED (ClaimHistoryId),
        CONSTRAINT FK_ClaimHistory_Claim FOREIGN KEY (ClaimId) REFERENCES dbo.Claim (ClaimId),
        CONSTRAINT FK_ClaimHistory_ActionTakenBy_User FOREIGN KEY (ActionTakenBy) REFERENCES dbo.[User] (UserId),
        CONSTRAINT CK_ClaimHistory_FieldName CHECK (FieldName BETWEEN 1 AND 6)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ClaimHistory_ClaimId_ActionTakenOn' AND object_id = OBJECT_ID(N'dbo.ClaimHistory'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ClaimHistory_ClaimId_ActionTakenOn ON dbo.ClaimHistory (ClaimId, ActionTakenOn);
END;
GO
