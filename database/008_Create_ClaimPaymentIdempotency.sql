-- Creates dbo.ClaimPaymentIdempotency: one row per Idempotency-Key used to record a payment.
-- Requires dbo.Claim and dbo.ClaimPayment.
--
-- POST /api/v1/claims/{claimId}/payments accepts an optional Idempotency-Key header. The first successful
-- request stores the key, the payment it created and a snapshot of its response, in the same transaction
-- as the payment. A retry with the same key returns that snapshot instead of creating another payment.
--
-- * The primary key (ClaimId, IdempotencyKey) means a key can create at most one payment per claim, even
--   if two requests with the same key were ever processed at the same time.
-- * The binary collation makes keys case-sensitive and compared exactly ("abc" and "ABC" are different).
-- * PaymentId is unique: a payment is created by at most one key.
-- * Payment references are deliberately not made unique: they come from external payment systems and
--   may repeat or be missing.
-- Safe to re-run: the table is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.ClaimPaymentIdempotency', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClaimPaymentIdempotency
    (
        ClaimId        UNIQUEIDENTIFIER NOT NULL,
        IdempotencyKey NVARCHAR(100)    COLLATE Latin1_General_BIN2 NOT NULL,
        PaymentId      UNIQUEIDENTIFIER NOT NULL,
        ResponseJson   NVARCHAR(MAX)    NOT NULL,
        CreatedOn      DATETIME2        NOT NULL CONSTRAINT DF_ClaimPaymentIdempotency_CreatedOn DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_ClaimPaymentIdempotency PRIMARY KEY CLUSTERED (ClaimId, IdempotencyKey),
        CONSTRAINT UQ_ClaimPaymentIdempotency_PaymentId UNIQUE (PaymentId),
        CONSTRAINT FK_ClaimPaymentIdempotency_Claim FOREIGN KEY (ClaimId) REFERENCES dbo.Claim (ClaimId),
        CONSTRAINT FK_ClaimPaymentIdempotency_ClaimPayment FOREIGN KEY (PaymentId) REFERENCES dbo.ClaimPayment (PaymentId)
    );
END;
GO
