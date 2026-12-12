-- Creates dbo.Claim. Requires dbo.[User] and dbo.Policy.
-- Status: 1 = Submitted, 2 = UnderReview, 3 = PendingInformation, 4 = Approved,
--         5 = PartiallyApproved, 6 = Rejected, 7 = PartiallySettled, 8 = Settled.
-- Status transitions and payment totals are enforced in the application, not here.
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.Claim', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Claim
    (
        ClaimId                UNIQUEIDENTIFIER NOT NULL,
        ClaimNumber            NVARCHAR(50)     NOT NULL,
        ClaimedBy              UNIQUEIDENTIFIER NOT NULL,
        Status                 SMALLINT         NOT NULL,
        ClaimedAmount          DECIMAL(18,2)    NOT NULL,
        PolicyId               UNIQUEIDENTIFIER NOT NULL,
        IncidentDate           DATE             NOT NULL,
        Description            NVARCHAR(MAX)    NULL,
        CreatedOn              DATETIME2        NOT NULL,
        AdjusterId             UNIQUEIDENTIFIER NOT NULL,
        EstimatedLiability     DECIMAL(18,2)    NOT NULL,
        UpdatedOn              DATETIME2        NULL,
        ApprovedAmount         DECIMAL(18,2)    NULL,
        RepairerEstimateAmount DECIMAL(18,2)    NULL,
        RowVersion             ROWVERSION       NOT NULL,

        CONSTRAINT PK_Claim PRIMARY KEY CLUSTERED (ClaimId),
        CONSTRAINT UQ_Claim_ClaimNumber UNIQUE (ClaimNumber),
        CONSTRAINT FK_Claim_ClaimedBy_User FOREIGN KEY (ClaimedBy) REFERENCES dbo.[User] (UserId),
        CONSTRAINT FK_Claim_Policy FOREIGN KEY (PolicyId) REFERENCES dbo.Policy (PolicyId),
        CONSTRAINT FK_Claim_Adjuster_User FOREIGN KEY (AdjusterId) REFERENCES dbo.[User] (UserId),
        CONSTRAINT CK_Claim_Status CHECK (Status BETWEEN 1 AND 8),
        CONSTRAINT CK_Claim_ClaimedAmount CHECK (ClaimedAmount > 0),
        CONSTRAINT CK_Claim_EstimatedLiability CHECK (EstimatedLiability >= 0),
        CONSTRAINT CK_Claim_ApprovedAmount CHECK (ApprovedAmount IS NULL OR ApprovedAmount >= 0),
        CONSTRAINT CK_Claim_RepairerEstimateAmount CHECK (RepairerEstimateAmount IS NULL OR RepairerEstimateAmount >= 0),
        CONSTRAINT CK_Claim_ApprovedAmount_EstimatedLiability CHECK (ApprovedAmount IS NULL OR ApprovedAmount <= EstimatedLiability),
        CONSTRAINT CK_Claim_ApprovedAmount_ClaimedAmount CHECK (ApprovedAmount IS NULL OR ApprovedAmount <= ClaimedAmount)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Claim_PolicyId' AND object_id = OBJECT_ID(N'dbo.Claim'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Claim_PolicyId ON dbo.Claim (PolicyId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Claim_ClaimedBy' AND object_id = OBJECT_ID(N'dbo.Claim'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Claim_ClaimedBy ON dbo.Claim (ClaimedBy);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Claim_AdjusterId' AND object_id = OBJECT_ID(N'dbo.Claim'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Claim_AdjusterId ON dbo.Claim (AdjusterId);
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Claim_Status' AND object_id = OBJECT_ID(N'dbo.Claim'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Claim_Status ON dbo.Claim (Status);
END;
GO
