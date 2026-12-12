-- Creates dbo.ClaimPayment. Requires dbo.Claim.
-- PaymentStatus: 1 = Pending, 2 = Completed, 3 = Failed.
-- Only Completed payments count towards the settled amount. The cumulative limit
-- (completed payments <= approved amount) spans rows, so it is enforced transactionally
-- in the application rather than with a CHECK constraint.
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.ClaimPayment', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClaimPayment
    (
        PaymentId        UNIQUEIDENTIFIER NOT NULL,
        ClaimId          UNIQUEIDENTIFIER NOT NULL,
        Amount           DECIMAL(18,2)    NOT NULL,
        PaymentStatus    SMALLINT         NOT NULL,
        PaymentDate      DATETIME2        NULL,
        PaymentReference NVARCHAR(100)    NULL,
        CreatedOn        DATETIME2        NOT NULL CONSTRAINT DF_ClaimPayment_CreatedOn DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_ClaimPayment PRIMARY KEY CLUSTERED (PaymentId),
        CONSTRAINT FK_ClaimPayment_Claim FOREIGN KEY (ClaimId) REFERENCES dbo.Claim (ClaimId),
        CONSTRAINT CK_ClaimPayment_Amount CHECK (Amount > 0),
        CONSTRAINT CK_ClaimPayment_PaymentStatus CHECK (PaymentStatus IN (1, 2, 3))
    );
END;
GO

-- Covers both "payments for a claim" and "sum of completed payments for a claim".
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ClaimPayment_ClaimId' AND object_id = OBJECT_ID(N'dbo.ClaimPayment'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ClaimPayment_ClaimId ON dbo.ClaimPayment (ClaimId) INCLUDE (PaymentStatus, Amount);
END;
GO
