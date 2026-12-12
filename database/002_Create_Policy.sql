-- Creates dbo.Policy. Requires dbo.[User].
-- PolicyStatus: 1 = Active, 2 = Expired, 3 = Cancelled.
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.Policy', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Policy
    (
        PolicyId       UNIQUEIDENTIFIER NOT NULL,
        StartDate      DATE             NOT NULL,
        UserId         UNIQUEIDENTIFIER NOT NULL,
        PolicyNumber   NVARCHAR(50)     NOT NULL,
        PolicyName     NVARCHAR(256)    NOT NULL,
        CoverageAmount DECIMAL(18,2)    NOT NULL,
        EndDate        DATE             NOT NULL,
        CurrencyCode   CHAR(3)          NOT NULL,
        PolicyStatus   SMALLINT         NOT NULL,

        CONSTRAINT PK_Policy PRIMARY KEY CLUSTERED (PolicyId),
        CONSTRAINT UQ_Policy_PolicyNumber UNIQUE (PolicyNumber),
        CONSTRAINT FK_Policy_User FOREIGN KEY (UserId) REFERENCES dbo.[User] (UserId),
        CONSTRAINT CK_Policy_CoverageAmount CHECK (CoverageAmount >= 0),
        CONSTRAINT CK_Policy_EndDate CHECK (EndDate >= StartDate),
        CONSTRAINT CK_Policy_PolicyStatus CHECK (PolicyStatus IN (1, 2, 3))
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Policy_UserId' AND object_id = OBJECT_ID(N'dbo.Policy'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Policy_UserId ON dbo.Policy (UserId);
END;
GO
