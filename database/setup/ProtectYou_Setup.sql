-- =====================================================================================
-- ProtectYou Claims Workbench: one-file local setup.
--
-- Creates the ProtectYou database (if missing), every table in its current shape
-- (the equivalent of database/001..010), and a small, consistent set of demo data.
--
-- Run with sqlcmd (LocalDB shown; it connects to master and creates the database):
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -b -i database\setup\ProtectYou_Setup.sql
-- or open it in SSMS / Azure Data Studio / Visual Studio and execute it.
--
-- Safe to re-run:
--   * the database, tables, indexes and columns are created only if they do not exist;
--   * every demo row has a fixed ID and is inserted only if that row (and its unique
--     natural key) is not already present. Existing rows are never updated or deleted,
--     so changes you make through the API survive a re-run.
--
-- To reset the demo data, drop the database first (this deletes everything in it):
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -Q "DROP DATABASE IF EXISTS ProtectYou"
--
-- Keep in step with database/0NN_*.sql: the numbered scripts are the source of truth
-- for the schema (the integration tests run those, not this file). When a new numbered
-- script is added, add the same change here.
--
-- Development user: the API acts as the user in DevelopmentUser:UserId
-- (src/ProtectYou.API/appsettings.Development.json). Use one of the adjusters below:
--   AD000000-0000-0000-0000-000000000001  Priya Raman      (adjuster)
--   AD000000-0000-0000-0000-000000000002  Daniel Okafor    (adjuster)
--   AD000000-0000-0000-0000-000000000003  Sofia Lindqvist  (adjuster)
-- =====================================================================================

SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- -------------------------------------------------------------------------------------
-- Database
-- -------------------------------------------------------------------------------------
USE master;
GO

IF DB_ID(N'ProtectYou') IS NULL
BEGIN
    CREATE DATABASE ProtectYou;
END;
GO

USE ProtectYou;
GO

-- 010: SNAPSHOT transactions (used by the claim details read; see database/010).
IF EXISTS (SELECT 1 FROM sys.databases WHERE database_id = DB_ID() AND snapshot_isolation_state = 0)
BEGIN
    ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON;
END;
GO

-- -------------------------------------------------------------------------------------
-- Schema (same definitions as database/001..010)
-- -------------------------------------------------------------------------------------

-- dbo.[User]. UserType: 1 = Claimant, 2 = Adjuster, 3 = PartnerRepairer.
IF OBJECT_ID(N'dbo.[User]', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.[User]
    (
        UserId      UNIQUEIDENTIFIER NOT NULL,
        Name        NVARCHAR(150)    NOT NULL,
        Email       NVARCHAR(256)    NOT NULL,
        PhoneNumber NVARCHAR(20)     NULL,
        UserType    SMALLINT         NOT NULL,

        CONSTRAINT PK_User PRIMARY KEY CLUSTERED (UserId),
        CONSTRAINT UQ_User_Email UNIQUE (Email),
        CONSTRAINT CK_User_UserType CHECK (UserType IN (1, 2, 3))
    );
END;
GO

-- dbo.Policy. PolicyStatus: 1 = Active, 2 = Expired, 3 = Cancelled.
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

-- dbo.Claim. Status: 1 = Submitted, 2 = UnderReview, 3 = PendingInformation, 4 = Approved,
--            5 = PartiallyApproved, 6 = Rejected, 7 = PartiallySettled, 8 = Settled.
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

-- dbo.ClaimHistory. FieldName: 1 = Status, 2 = AdjusterId, 3 = EstimatedLiability,
--                   4 = ApprovedAmount, 5 = RepairerEstimateAmount, 6 = Description, 7 = PaymentStatus.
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
        CONSTRAINT CK_ClaimHistory_FieldName CHECK (FieldName BETWEEN 1 AND 7)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ClaimHistory_ClaimId_ActionTakenOn' AND object_id = OBJECT_ID(N'dbo.ClaimHistory'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ClaimHistory_ClaimId_ActionTakenOn ON dbo.ClaimHistory (ClaimId, ActionTakenOn);
END;
GO

-- 009: FieldName 7 = PaymentStatus (for databases created before 009; new tables already allow it).
IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_ClaimHistory_FieldName' AND parent_object_id = OBJECT_ID(N'dbo.ClaimHistory')
             AND definition NOT LIKE N'%(7)%')
BEGIN
    ALTER TABLE dbo.ClaimHistory DROP CONSTRAINT CK_ClaimHistory_FieldName;
    ALTER TABLE dbo.ClaimHistory ADD CONSTRAINT CK_ClaimHistory_FieldName CHECK (FieldName BETWEEN 1 AND 7);
END;
GO

-- 007: optional reason recorded with a change.
IF COL_LENGTH(N'dbo.ClaimHistory', N'Reason') IS NULL
BEGIN
    ALTER TABLE dbo.ClaimHistory ADD Reason NVARCHAR(500) NULL;
END;
GO

-- dbo.ClaimPayment. PaymentStatus: 1 = Pending, 2 = Completed, 3 = Failed.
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

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ClaimPayment_ClaimId' AND object_id = OBJECT_ID(N'dbo.ClaimPayment'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ClaimPayment_ClaimId ON dbo.ClaimPayment (ClaimId) INCLUDE (PaymentStatus, Amount);
END;
GO

-- 008: idempotency keys for POST .../payments (one payment per key and claim; response snapshot for retries).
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

-- dbo.Document (metadata only; file contents live outside the database).
IF OBJECT_ID(N'dbo.Document', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Document
    (
        DocumentId     UNIQUEIDENTIFIER NOT NULL,
        ClaimId        UNIQUEIDENTIFIER NOT NULL,
        FileName       NVARCHAR(255)    NOT NULL,
        StoredFileName NVARCHAR(255)    NOT NULL,
        ContentType    NVARCHAR(100)    NOT NULL,
        FileSize       BIGINT           NOT NULL,
        StoragePath    NVARCHAR(500)    NOT NULL,
        UploadedBy     UNIQUEIDENTIFIER NOT NULL,
        UploadedOn     DATETIME2        NOT NULL CONSTRAINT DF_Document_UploadedOn DEFAULT SYSUTCDATETIME(),

        CONSTRAINT PK_Document PRIMARY KEY CLUSTERED (DocumentId),
        CONSTRAINT FK_Document_Claim FOREIGN KEY (ClaimId) REFERENCES dbo.Claim (ClaimId),
        CONSTRAINT FK_Document_UploadedBy_User FOREIGN KEY (UploadedBy) REFERENCES dbo.[User] (UserId),
        CONSTRAINT CK_Document_FileSize CHECK (FileSize >= 0)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Document_ClaimId' AND object_id = OBJECT_ID(N'dbo.Document'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Document_ClaimId ON dbo.Document (ClaimId);
END;
GO

-- -------------------------------------------------------------------------------------
-- Demo data
--
-- Twelve claims across six markets (UK, Ireland, US, Singapore, Australia, India), one or
-- more in every status. The amounts and payments are consistent with the API's status
-- rules, and several claims are set up so that a particular action can be tried.
-- POST .../status accepts only UnderReview, PendingInformation and Rejected; approval
-- statuses come from POST .../approval and settlement statuses from POST .../payments.
--
--   CLM-2026-0001  Submitted           status -> UnderReview works.
--   CLM-2026-0003  UnderReview         approval of 7,000 (= liability) -> Approved.
--   CLM-2026-0004  UnderReview         approval of 16,500 (< liability 22,000) -> PartiallyApproved.
--   CLM-2026-0005  UnderReview         no approved amount yet: assess, then approve up to 2,900.
--   CLM-2026-0006  PendingInformation  status -> UnderReview works.
--   CLM-2026-0007  Approved            nothing paid: a completed payment below 5,400 -> PartiallySettled,
--                                      of 5,400 -> Settled.
--   CLM-2026-0008  Approved            already paid in full: another completed payment returns 409.
--   CLM-2026-0009  PartiallyApproved   10,000 of 30,000 paid: a completed payment -> PartiallySettled.
--   CLM-2026-0010  PartiallySettled    5,000 of 8,000 paid: a completed payment of 3,000 -> Settled.
--   CLM-2026-0011  Settled             (terminal: status changes and payments return 409).
--   CLM-2026-0012  Rejected            (terminal: status changes and payments return 409).
--
-- Payments with status Pending or Failed are included on purpose: only Completed payments
-- count towards the settled amount. Document rows are metadata only; no files exist at
-- their StoragePath.
-- -------------------------------------------------------------------------------------
SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- Users ------------------------------------------------------------------------------
INSERT INTO dbo.[User] (UserId, Name, Email, PhoneNumber, UserType)
SELECT v.UserId, v.Name, v.Email, v.PhoneNumber, v.UserType
FROM (VALUES
    -- Adjusters
    (CAST('AD000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), N'Priya Raman',      N'priya.raman@protectyou.example',      N'+44 20 7946 0101', CAST(2 AS SMALLINT)),
    ('AD000000-0000-0000-0000-000000000002', N'Daniel Okafor',    N'daniel.okafor@protectyou.example',    N'+1 212 555 0102',  2),
    ('AD000000-0000-0000-0000-000000000003', N'Sofia Lindqvist',  N'sofia.lindqvist@protectyou.example',  N'+65 6123 0103',    2),
    -- Claimants
    ('C1000000-0000-0000-0000-000000000001', N'Oliver Bennett',   N'oliver.bennett@mail.example',         N'+44 7700 900101',  1),
    ('C1000000-0000-0000-0000-000000000002', N'Aoife Murphy',     N'aoife.murphy@mail.example',           N'+353 85 555 0102', 1),
    ('C1000000-0000-0000-0000-000000000003', N'Marcus Hill',      N'marcus.hill@mail.example',            N'+1 415 555 0103',  1),
    ('C1000000-0000-0000-0000-000000000004', N'Mei Ling Tan',     N'meiling.tan@mail.example',            N'+65 9123 0104',    1),
    ('C1000000-0000-0000-0000-000000000005', N'Jack Thompson',    N'jack.thompson@mail.example',          N'+61 412 555 105',  1),
    ('C1000000-0000-0000-0000-000000000006', N'Ananya Iyer',      N'ananya.iyer@mail.example',            N'+91 98450 00106',  1),
    -- Partner repairers
    ('E0000000-0000-0000-0000-000000000001', N'Northside Auto Body Ltd',     N'claims@northside-autobody.example', N'+44 161 496 0201', 3),
    ('E0000000-0000-0000-0000-000000000002', N'Harbour Property Restoration', N'jobs@harbour-restoration.example',  N'+61 2 5550 0202',  3)
) AS v (UserId, Name, Email, PhoneNumber, UserType)
WHERE NOT EXISTS (SELECT 1 FROM dbo.[User] u WHERE u.UserId = v.UserId OR u.Email = v.Email);

-- Policies ---------------------------------------------------------------------------
INSERT INTO dbo.Policy (PolicyId, StartDate, UserId, PolicyNumber, PolicyName, CoverageAmount, EndDate, CurrencyCode, PolicyStatus)
SELECT v.PolicyId, v.StartDate, v.UserId, v.PolicyNumber, v.PolicyName, v.CoverageAmount, v.EndDate, v.CurrencyCode, v.PolicyStatus
FROM (VALUES
    (CAST('B0000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), CAST('2026-01-01' AS DATE), CAST('C1000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), N'UK-MOT-2026-0001', N'Motor Comprehensive (UK)',          CAST(25000.00 AS DECIMAL(18,2)),  CAST('2026-12-31' AS DATE), CAST('GBP' AS CHAR(3)), CAST(1 AS SMALLINT)),
    ('B0000000-0000-0000-0000-000000000002', '2026-03-01', 'C1000000-0000-0000-0000-000000000001', N'UK-HOM-2026-0002', N'Home Buildings and Contents (UK)', 350000.00, '2027-02-28', 'GBP', 1),
    ('B0000000-0000-0000-0000-000000000003', '2026-02-15', 'C1000000-0000-0000-0000-000000000002', N'IE-MOT-2026-0003', N'Motor Comprehensive (Ireland)',      30000.00, '2027-02-14', 'EUR', 1),
    ('B0000000-0000-0000-0000-000000000004', '2026-01-10', 'C1000000-0000-0000-0000-000000000003', N'US-HOM-2026-0004', N'Homeowners HO-3 (US)',              500000.00, '2027-01-09', 'USD', 1),
    ('B0000000-0000-0000-0000-000000000005', '2026-04-01', 'C1000000-0000-0000-0000-000000000004', N'SG-MOT-2026-0005', N'Private Car Comprehensive (Singapore)', 60000.00, '2027-03-31', 'SGD', 1),
    ('B0000000-0000-0000-0000-000000000006', '2026-01-01', 'C1000000-0000-0000-0000-000000000005', N'AU-HOM-2026-0006', N'Home and Contents (Australia)',     800000.00, '2026-12-31', 'AUD', 1),
    ('B0000000-0000-0000-0000-000000000007', '2026-05-01', 'C1000000-0000-0000-0000-000000000006', N'IN-MOT-2026-0007', N'Private Car Package (India)',      1500000.00, '2027-04-30', 'INR', 1),
    ('B0000000-0000-0000-0000-000000000008', '2025-01-01', 'C1000000-0000-0000-0000-000000000003', N'US-MOT-2025-0008', N'Personal Auto (US)',                 50000.00, '2025-12-31', 'USD', 2)
) AS v (PolicyId, StartDate, UserId, PolicyNumber, PolicyName, CoverageAmount, EndDate, CurrencyCode, PolicyStatus)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Policy p WHERE p.PolicyId = v.PolicyId OR p.PolicyNumber = v.PolicyNumber)
  AND EXISTS (SELECT 1 FROM dbo.[User] u WHERE u.UserId = v.UserId);

-- Claims -----------------------------------------------------------------------------
INSERT INTO dbo.Claim (ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
                       CreatedOn, AdjusterId, EstimatedLiability, UpdatedOn, ApprovedAmount, RepairerEstimateAmount)
SELECT v.ClaimId, v.ClaimNumber, v.ClaimedBy, v.Status, v.ClaimedAmount, v.PolicyId, v.IncidentDate, v.Description,
       v.CreatedOn, v.AdjusterId, v.EstimatedLiability, v.UpdatedOn, v.ApprovedAmount, v.RepairerEstimateAmount
FROM (VALUES
    (CAST('CA000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), N'CLM-2026-0001', CAST('C1000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), CAST(1 AS SMALLINT),
        CAST(4200.00 AS DECIMAL(18,2)), CAST('B0000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), CAST('2026-12-08' AS DATE),
        N'Rear-ended at a junction on the A40; rear bumper, boot lid and tail lights damaged.',
        CAST('2026-12-09T09:15:00' AS DATETIME2), CAST('AD000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), CAST(3800.00 AS DECIMAL(18,2)), CAST(NULL AS DATETIME2), CAST(NULL AS DECIMAL(18,2)), CAST(NULL AS DECIMAL(18,2))),
    ('CA000000-0000-0000-0000-000000000002', N'CLM-2026-0002', 'C1000000-0000-0000-0000-000000000005', 1,
        18500.00, 'B0000000-0000-0000-0000-000000000006', '2026-12-05',
        N'Storm damage: roof tiles lifted and water entered the main bedroom ceiling.',
        '2026-12-06T22:40:00', 'AD000000-0000-0000-0000-000000000002', 15000.00, NULL, NULL, NULL),
    ('CA000000-0000-0000-0000-000000000003', N'CLM-2026-0003', 'C1000000-0000-0000-0000-000000000002', 2,
        7600.00, 'B0000000-0000-0000-0000-000000000003', '2026-11-20',
        N'Collision with a parked van while reversing; front-left wing and headlamp replaced.',
        '2026-11-21T10:05:00', 'AD000000-0000-0000-0000-000000000001', 7000.00, '2026-11-24T14:30:00', 7000.00, 7150.00),
    ('CA000000-0000-0000-0000-000000000004', N'CLM-2026-0004', 'C1000000-0000-0000-0000-000000000003', 2,
        25000.00, 'B0000000-0000-0000-0000-000000000004', '2026-11-12',
        N'Burst pipe in the upstairs bathroom; kitchen ceiling and flooring damaged. Older flooring excluded under wear and tear.',
        '2026-11-13T08:20:00', 'AD000000-0000-0000-0000-000000000002', 22000.00, '2026-11-25T11:00:00', 16500.00, 21400.00),
    ('CA000000-0000-0000-0000-000000000005', N'CLM-2026-0005', 'C1000000-0000-0000-0000-000000000004', 2,
        3100.00, 'B0000000-0000-0000-0000-000000000005', '2026-11-28',
        N'Side mirror and driver door scraped in a multi-storey car park.',
        '2026-11-29T16:45:00', 'AD000000-0000-0000-0000-000000000003', 2900.00, '2026-12-01T09:10:00', NULL, NULL),
    ('CA000000-0000-0000-0000-000000000006', N'CLM-2026-0006', 'C1000000-0000-0000-0000-000000000006', 3,
        185000.00, 'B0000000-0000-0000-0000-000000000007', '2026-11-02',
        N'Vehicle damaged by flood water during monsoon rains; engine hydrostatic lock suspected.',
        '2026-11-03T07:30:00', 'AD000000-0000-0000-0000-000000000003', 160000.00, '2026-11-10T12:00:00', NULL, 172000.00),
    ('CA000000-0000-0000-0000-000000000007', N'CLM-2026-0007', 'C1000000-0000-0000-0000-000000000001', 4,
        6000.00, 'B0000000-0000-0000-0000-000000000002', '2026-10-18',
        N'Kitchen fire contained to the hob area; cabinets and extractor replaced.',
        '2026-10-19T19:00:00', 'AD000000-0000-0000-0000-000000000001', 5400.00, '2026-11-05T15:20:00', 5400.00, 5600.00),
    ('CA000000-0000-0000-0000-000000000008', N'CLM-2026-0008', 'C1000000-0000-0000-0000-000000000004', 4,
        12500.00, 'B0000000-0000-0000-0000-000000000005', '2026-10-01',
        N'Hit by a taxi at a signalised junction; third party admitted liability.',
        '2026-10-02T08:50:00', 'AD000000-0000-0000-0000-000000000003', 12000.00, '2026-10-28T11:45:00', 12000.00, 12200.00),
    ('CA000000-0000-0000-0000-000000000009', N'CLM-2026-0009', 'C1000000-0000-0000-0000-000000000003', 5,
        42000.00, 'B0000000-0000-0000-0000-000000000004', '2026-09-14',
        N'Hail damage to roof and skylights; detached garage not covered by the policy.',
        '2026-09-15T13:10:00', 'AD000000-0000-0000-0000-000000000002', 40000.00, '2026-10-30T09:45:00', 30000.00, 39500.00),
    ('CA000000-0000-0000-0000-000000000010', N'CLM-2026-0010', 'C1000000-0000-0000-0000-000000000005', 7,
        8500.00, 'B0000000-0000-0000-0000-000000000006', '2026-08-22',
        N'Fallen tree branch broke the rear fence and part of the pergola.',
        '2026-08-23T11:25:00', 'AD000000-0000-0000-0000-000000000002', 8000.00, '2026-10-12T16:00:00', 8000.00, 8300.00),
    ('CA000000-0000-0000-0000-000000000011', N'CLM-2026-0011', 'C1000000-0000-0000-0000-000000000002', 8,
        2600.00, 'B0000000-0000-0000-0000-000000000003', '2026-07-03',
        N'Windscreen cracked by a stone chip on the M50.',
        '2026-07-03T18:00:00', 'AD000000-0000-0000-0000-000000000003', 2500.00, '2026-08-01T10:30:00', 2500.00, 2450.00),
    ('CA000000-0000-0000-0000-000000000012', N'CLM-2026-0012', 'C1000000-0000-0000-0000-000000000001', 6,
        9000.00, 'B0000000-0000-0000-0000-000000000001', '2026-09-30',
        N'Engine failure reported after a long motorway journey; inspection found mechanical wear, not accidental damage.',
        '2026-10-01T09:00:00', 'AD000000-0000-0000-0000-000000000001', 0.00, '2026-10-20T14:15:00', NULL, NULL)
) AS v (ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
        CreatedOn, AdjusterId, EstimatedLiability, UpdatedOn, ApprovedAmount, RepairerEstimateAmount)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Claim c WHERE c.ClaimId = v.ClaimId OR c.ClaimNumber = v.ClaimNumber)
  AND EXISTS (SELECT 1 FROM dbo.Policy p WHERE p.PolicyId = v.PolicyId)
  AND EXISTS (SELECT 1 FROM dbo.[User] u WHERE u.UserId = v.ClaimedBy)
  AND EXISTS (SELECT 1 FROM dbo.[User] u WHERE u.UserId = v.AdjusterId);

-- Claim history (status values are stored as names, as the API writes them) ----------
INSERT INTO dbo.ClaimHistory (ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue, ActionTakenOn, Reason)
SELECT v.ClaimHistoryId, v.ClaimId, v.ActionTakenBy, v.FieldName, v.OldValue, v.NewValue, v.ActionTakenOn, v.Reason
FROM (VALUES
    -- CLM-2026-0003: Submitted -> UnderReview
    (CAST('1A000000-0000-0000-0000-000000000301' AS UNIQUEIDENTIFIER), CAST('CA000000-0000-0000-0000-000000000003' AS UNIQUEIDENTIFIER), CAST('AD000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER),
        CAST(1 AS SMALLINT), N'Submitted', N'UnderReview', CAST('2026-11-24T14:30:00' AS DATETIME2), CAST(N'Repairer estimate received; assessment started.' AS NVARCHAR(500))),
    -- CLM-2026-0004: Submitted -> UnderReview, liability revised
    ('1A000000-0000-0000-0000-000000000401', 'CA000000-0000-0000-0000-000000000004', 'AD000000-0000-0000-0000-000000000002',
        1, N'Submitted', N'UnderReview', '2026-11-14T10:00:00', NULL),
    ('1A000000-0000-0000-0000-000000000402', 'CA000000-0000-0000-0000-000000000004', 'AD000000-0000-0000-0000-000000000002',
        3, N'20000.00', N'22000.00', '2026-11-25T11:00:00', N'Loss adjuster report added subfloor drying costs.'),
    -- CLM-2026-0005: Submitted -> UnderReview
    ('1A000000-0000-0000-0000-000000000501', 'CA000000-0000-0000-0000-000000000005', 'AD000000-0000-0000-0000-000000000003',
        1, N'Submitted', N'UnderReview', '2026-12-01T09:10:00', NULL),
    -- CLM-2026-0006: Submitted -> UnderReview -> PendingInformation
    ('1A000000-0000-0000-0000-000000000601', 'CA000000-0000-0000-0000-000000000006', 'AD000000-0000-0000-0000-000000000003',
        1, N'Submitted', N'UnderReview', '2026-11-04T09:00:00', NULL),
    ('1A000000-0000-0000-0000-000000000602', 'CA000000-0000-0000-0000-000000000006', 'AD000000-0000-0000-0000-000000000003',
        1, N'UnderReview', N'PendingInformation', '2026-11-10T12:00:00', N'Awaiting workshop strip-down report and flood photographs.'),
    -- CLM-2026-0007: Submitted -> UnderReview -> Approved
    ('1A000000-0000-0000-0000-000000000701', 'CA000000-0000-0000-0000-000000000007', 'AD000000-0000-0000-0000-000000000001',
        1, N'Submitted', N'UnderReview', '2026-10-21T09:30:00', NULL),
    ('1A000000-0000-0000-0000-000000000702', 'CA000000-0000-0000-0000-000000000007', 'AD000000-0000-0000-0000-000000000001',
        1, N'UnderReview', N'Approved', '2026-11-05T15:20:00', N'Cause confirmed by fire brigade report; full liability accepted.'),
    -- CLM-2026-0008: Submitted -> UnderReview -> Approved
    ('1A000000-0000-0000-0000-000000000801', 'CA000000-0000-0000-0000-000000000008', 'AD000000-0000-0000-0000-000000000003',
        1, N'Submitted', N'UnderReview', '2026-10-03T10:00:00', NULL),
    ('1A000000-0000-0000-0000-000000000802', 'CA000000-0000-0000-0000-000000000008', 'AD000000-0000-0000-0000-000000000003',
        1, N'UnderReview', N'Approved', '2026-10-28T11:45:00', N'Third-party liability admitted; repair estimate agreed.'),
    -- CLM-2026-0009: Submitted -> UnderReview -> PartiallyApproved
    ('1A000000-0000-0000-0000-000000000901', 'CA000000-0000-0000-0000-000000000009', 'AD000000-0000-0000-0000-000000000002',
        1, N'Submitted', N'UnderReview', '2026-09-16T09:00:00', NULL),
    ('1A000000-0000-0000-0000-000000000902', 'CA000000-0000-0000-0000-000000000009', 'AD000000-0000-0000-0000-000000000002',
        1, N'UnderReview', N'PartiallyApproved', '2026-10-30T09:45:00', N'Detached garage excluded under the policy schedule.'),
    -- CLM-2026-0010: Submitted -> UnderReview -> Approved -> PartiallySettled
    ('1A000000-0000-0000-0000-000000001001', 'CA000000-0000-0000-0000-000000000010', 'AD000000-0000-0000-0000-000000000002',
        1, N'Submitted', N'UnderReview', '2026-08-24T10:00:00', NULL),
    ('1A000000-0000-0000-0000-000000001002', 'CA000000-0000-0000-0000-000000000010', 'AD000000-0000-0000-0000-000000000002',
        1, N'UnderReview', N'Approved', '2026-09-10T14:00:00', NULL),
    ('1A000000-0000-0000-0000-000000001003', 'CA000000-0000-0000-0000-000000000010', 'AD000000-0000-0000-0000-000000000002',
        1, N'Approved', N'PartiallySettled', '2026-10-12T16:00:00', N'First instalment paid to the repairer.'),
    -- CLM-2026-0011: Submitted -> UnderReview -> Approved -> Settled
    ('1A000000-0000-0000-0000-000000001101', 'CA000000-0000-0000-0000-000000000011', 'AD000000-0000-0000-0000-000000000003',
        1, N'Submitted', N'UnderReview', '2026-07-04T09:00:00', NULL),
    ('1A000000-0000-0000-0000-000000001102', 'CA000000-0000-0000-0000-000000000011', 'AD000000-0000-0000-0000-000000000003',
        1, N'UnderReview', N'Approved', '2026-07-10T13:00:00', NULL),
    ('1A000000-0000-0000-0000-000000001103', 'CA000000-0000-0000-0000-000000000011', 'AD000000-0000-0000-0000-000000000003',
        1, N'Approved', N'Settled', '2026-08-01T10:30:00', N'Windscreen replaced; invoice paid in full.'),
    -- CLM-2026-0012: Submitted -> UnderReview -> Rejected
    ('1A000000-0000-0000-0000-000000001201', 'CA000000-0000-0000-0000-000000000012', 'AD000000-0000-0000-0000-000000000001',
        1, N'Submitted', N'UnderReview', '2026-10-02T09:30:00', NULL),
    ('1A000000-0000-0000-0000-000000001202', 'CA000000-0000-0000-0000-000000000012', 'AD000000-0000-0000-0000-000000000001',
        1, N'UnderReview', N'Rejected', '2026-10-20T14:15:00', N'Mechanical wear and tear is excluded; no insured event.')
) AS v (ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue, ActionTakenOn, Reason)
WHERE NOT EXISTS (SELECT 1 FROM dbo.ClaimHistory h WHERE h.ClaimHistoryId = v.ClaimHistoryId)
  AND EXISTS (SELECT 1 FROM dbo.Claim c WHERE c.ClaimId = v.ClaimId);

-- Payments ---------------------------------------------------------------------------
INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference, CreatedOn)
SELECT v.PaymentId, v.ClaimId, v.Amount, v.PaymentStatus, v.PaymentDate, v.PaymentReference, v.CreatedOn
FROM (VALUES
    -- CLM-2026-0008 (Approved 12,000 SGD): a failed attempt, then paid in full.
    (CAST('FA000000-0000-0000-0000-000000000801' AS UNIQUEIDENTIFIER), CAST('CA000000-0000-0000-0000-000000000008' AS UNIQUEIDENTIFIER), CAST(12000.00 AS DECIMAL(18,2)), CAST(3 AS SMALLINT),
        CAST(NULL AS DATETIME2), CAST(N'PAY-SG-0008-01' AS NVARCHAR(100)), CAST('2026-11-15T09:00:00' AS DATETIME2)),
    ('FA000000-0000-0000-0000-000000000802', 'CA000000-0000-0000-0000-000000000008', 12000.00, 2, '2026-11-20T10:00:00', N'PAY-SG-0008-02', '2026-11-18T09:00:00'),
    -- CLM-2026-0009 (PartiallyApproved 30,000 USD): 10,000 paid, 5,000 pending.
    ('FA000000-0000-0000-0000-000000000901', 'CA000000-0000-0000-0000-000000000009', 10000.00, 2, '2026-11-12T12:00:00', N'PAY-US-0009-01', '2026-11-10T12:00:00'),
    ('FA000000-0000-0000-0000-000000000902', 'CA000000-0000-0000-0000-000000000009', 5000.00, 1, NULL, N'PAY-US-0009-02', '2026-12-01T12:00:00'),
    -- CLM-2026-0010 (PartiallySettled, approved 8,000 AUD): 5,000 paid, 3,000 pending.
    ('FA000000-0000-0000-0000-000000001001', 'CA000000-0000-0000-0000-000000000010', 5000.00, 2, '2026-10-12T15:30:00', N'PAY-AU-0010-01', '2026-10-10T09:00:00'),
    ('FA000000-0000-0000-0000-000000001002', 'CA000000-0000-0000-0000-000000000010', 3000.00, 1, NULL, N'PAY-AU-0010-02', '2026-12-02T09:00:00'),
    -- CLM-2026-0011 (Settled, approved 2,500 EUR): paid in full.
    ('FA000000-0000-0000-0000-000000001101', 'CA000000-0000-0000-0000-000000000011', 2500.00, 2, '2026-07-31T11:00:00', N'PAY-IE-0011-01', '2026-07-28T11:00:00')
) AS v (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference, CreatedOn)
WHERE NOT EXISTS (SELECT 1 FROM dbo.ClaimPayment p WHERE p.PaymentId = v.PaymentId)
  AND EXISTS (SELECT 1 FROM dbo.Claim c WHERE c.ClaimId = v.ClaimId);

-- Documents (metadata only) ----------------------------------------------------------
INSERT INTO dbo.Document (DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy, UploadedOn)
SELECT v.DocumentId, v.ClaimId, v.FileName, v.StoredFileName, v.ContentType, v.FileSize, v.StoragePath, v.UploadedBy, v.UploadedOn
FROM (VALUES
    (CAST('D0000000-0000-0000-0000-000000000101' AS UNIQUEIDENTIFIER), CAST('CA000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), N'rear-damage-photo.jpg',
        N'd0000000-0101.jpg', N'image/jpeg', CAST(482133 AS BIGINT), N'claims/CLM-2026-0001/d0000000-0101.jpg', CAST('C1000000-0000-0000-0000-000000000001' AS UNIQUEIDENTIFIER), CAST('2026-12-09T09:20:00' AS DATETIME2)),
    ('D0000000-0000-0000-0000-000000000301', 'CA000000-0000-0000-0000-000000000003', N'repair-estimate.pdf',
        N'd0000000-0301.pdf', N'application/pdf', 154220, N'claims/CLM-2026-0003/d0000000-0301.pdf', 'E0000000-0000-0000-0000-000000000001', '2026-11-23T16:00:00'),
    ('D0000000-0000-0000-0000-000000000302', 'CA000000-0000-0000-0000-000000000003', N'front-left-damage.jpg',
        N'd0000000-0302.jpg', N'image/jpeg', 611904, N'claims/CLM-2026-0003/d0000000-0302.jpg', 'C1000000-0000-0000-0000-000000000002', '2026-11-21T10:10:00'),
    ('D0000000-0000-0000-0000-000000000401', 'CA000000-0000-0000-0000-000000000004', N'loss-adjuster-report.pdf',
        N'd0000000-0401.pdf', N'application/pdf', 932118, N'claims/CLM-2026-0004/d0000000-0401.pdf', 'AD000000-0000-0000-0000-000000000002', '2026-11-25T10:30:00'),
    ('D0000000-0000-0000-0000-000000000601', 'CA000000-0000-0000-0000-000000000006', N'tow-receipt.pdf',
        N'd0000000-0601.pdf', N'application/pdf', 88412, N'claims/CLM-2026-0006/d0000000-0601.pdf', 'C1000000-0000-0000-0000-000000000006', '2026-11-03T08:00:00'),
    ('D0000000-0000-0000-0000-000000000701', 'CA000000-0000-0000-0000-000000000007', N'fire-brigade-report.pdf',
        N'd0000000-0701.pdf', N'application/pdf', 240765, N'claims/CLM-2026-0007/d0000000-0701.pdf', 'C1000000-0000-0000-0000-000000000001', '2026-10-25T12:00:00'),
    ('D0000000-0000-0000-0000-000000000901', 'CA000000-0000-0000-0000-000000000009', N'roof-inspection.pdf',
        N'd0000000-0901.pdf', N'application/pdf', 1288450, N'claims/CLM-2026-0009/d0000000-0901.pdf', 'AD000000-0000-0000-0000-000000000002', '2026-10-05T15:00:00'),
    ('D0000000-0000-0000-0000-000000001001', 'CA000000-0000-0000-0000-000000000010', N'fence-repair-quote.pdf',
        N'd0000000-1001.pdf', N'application/pdf', 102330, N'claims/CLM-2026-0010/d0000000-1001.pdf', 'E0000000-0000-0000-0000-000000000002', '2026-09-02T09:00:00'),
    ('D0000000-0000-0000-0000-000000001101', 'CA000000-0000-0000-0000-000000000011', N'windscreen-invoice.pdf',
        N'd0000000-1101.pdf', N'application/pdf', 64210, N'claims/CLM-2026-0011/d0000000-1101.pdf', 'C1000000-0000-0000-0000-000000000002', '2026-07-30T17:00:00')
) AS v (DocumentId, ClaimId, FileName, StoredFileName, ContentType, FileSize, StoragePath, UploadedBy, UploadedOn)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Document d WHERE d.DocumentId = v.DocumentId)
  AND EXISTS (SELECT 1 FROM dbo.Claim c WHERE c.ClaimId = v.ClaimId)
  AND EXISTS (SELECT 1 FROM dbo.[User] u WHERE u.UserId = v.UploadedBy);

COMMIT TRANSACTION;
GO

-- Summary ----------------------------------------------------------------------------
SELECT 'User' AS [Table], COUNT(*) AS [Rows] FROM dbo.[User]
UNION ALL SELECT 'Policy', COUNT(*) FROM dbo.Policy
UNION ALL SELECT 'Claim', COUNT(*) FROM dbo.Claim
UNION ALL SELECT 'ClaimHistory', COUNT(*) FROM dbo.ClaimHistory
UNION ALL SELECT 'ClaimPayment', COUNT(*) FROM dbo.ClaimPayment
UNION ALL SELECT 'Document', COUNT(*) FROM dbo.Document;
GO
