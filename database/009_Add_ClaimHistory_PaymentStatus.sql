-- Allows dbo.ClaimHistory.FieldName = 7 (PaymentStatus): a payment moving from Pending to Completed or
-- Failed is recorded in the claim's history, with the payment's amount and reference in Reason.
-- Requires dbo.ClaimHistory. A separate script (rather than an edit to 004) so existing databases are upgraded.
-- Safe to re-run: the constraint is replaced only while it does not yet allow 7.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_ClaimHistory_FieldName' AND parent_object_id = OBJECT_ID(N'dbo.ClaimHistory')
             AND definition NOT LIKE N'%(7)%')
BEGIN
    ALTER TABLE dbo.ClaimHistory DROP CONSTRAINT CK_ClaimHistory_FieldName;
    ALTER TABLE dbo.ClaimHistory ADD CONSTRAINT CK_ClaimHistory_FieldName CHECK (FieldName BETWEEN 1 AND 7);
END;
GO
