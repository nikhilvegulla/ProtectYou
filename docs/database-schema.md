# ProtectYou Database Schema

> **Documentation only.** The numbered scripts in `database/` are the source of truth; any schema change is a new numbered script, mirrored in the setup script and in this file.

This is the schema after `database/001`–`010` are applied in order. It was taken from the SQL Server catalog of a throwaway database built that way, and checked against a second throwaway database built from `database/setup/ProtectYou_Setup.sql`. The two catalogs match: same tables, columns, types, nullability, collations, defaults, CHECK constraints, foreign keys, indexes and snapshot setting.

All tables are in the `dbo` schema. Keys are `UNIQUEIDENTIFIER`, money is `DECIMAL(18,2)`, enums are `SMALLINT`, timestamps are `DATETIME2` in UTC, and date-only values are `DATE`. Every constraint has an explicit name. No foreign key has an `ON DELETE` or `ON UPDATE` action, so all use SQL Server's default, `NO ACTION`.

Database option: `ALLOW_SNAPSHOT_ISOLATION ON` (script 010). `READ_COMMITTED_SNAPSHOT` is off.

## Entity-relationship diagram

```mermaid
erDiagram
    User ||--o{ Policy : "holds (UserId)"
    User ||--o{ Claim : "claimant (ClaimedBy)"
    User ||--o{ Claim : "adjuster (AdjusterId)"
    Policy ||--o{ Claim : "covers (PolicyId)"
    Claim ||--o{ ClaimHistory : "audited by"
    User |o--o{ ClaimHistory : "acted (ActionTakenBy, nullable)"
    Claim ||--o{ ClaimPayment : "paid by"
    Claim ||--o{ ClaimPaymentIdempotency : "keys"
    ClaimPayment ||--o| ClaimPaymentIdempotency : "created by at most one key"
    Claim ||--o{ Document : "has"
    User ||--o{ Document : "uploaded (UploadedBy)"

    User {
        uniqueidentifier UserId PK
        nvarchar Name
        nvarchar Email UK
        nvarchar PhoneNumber "nullable"
        smallint UserType "UserType enum"
    }
    Policy {
        uniqueidentifier PolicyId PK
        date StartDate
        uniqueidentifier UserId FK
        nvarchar PolicyNumber UK
        nvarchar PolicyName
        decimal CoverageAmount
        date EndDate
        char CurrencyCode
        smallint PolicyStatus "PolicyStatus enum"
    }
    Claim {
        uniqueidentifier ClaimId PK
        nvarchar ClaimNumber UK
        uniqueidentifier ClaimedBy FK
        smallint Status "ClaimStatus enum"
        decimal ClaimedAmount
        uniqueidentifier PolicyId FK
        date IncidentDate
        nvarchar Description "nullable"
        datetime2 CreatedOn
        uniqueidentifier AdjusterId FK
        decimal EstimatedLiability
        datetime2 UpdatedOn "nullable"
        decimal ApprovedAmount "nullable"
        decimal RepairerEstimateAmount "nullable"
        rowversion RowVersion
    }
    ClaimHistory {
        uniqueidentifier ClaimHistoryId PK
        uniqueidentifier ClaimId FK
        uniqueidentifier ActionTakenBy FK "nullable"
        smallint FieldName "ClaimHistoryField enum"
        nvarchar OldValue "nullable"
        nvarchar NewValue "nullable"
        datetime2 ActionTakenOn
        nvarchar Reason "nullable"
    }
    ClaimPayment {
        uniqueidentifier PaymentId PK
        uniqueidentifier ClaimId FK
        decimal Amount
        smallint PaymentStatus "PaymentStatus enum"
        datetime2 PaymentDate "nullable"
        nvarchar PaymentReference "nullable"
        datetime2 CreatedOn
    }
    ClaimPaymentIdempotency {
        uniqueidentifier ClaimId PK, FK
        nvarchar IdempotencyKey PK
        uniqueidentifier PaymentId FK, UK
        nvarchar ResponseJson
        datetime2 CreatedOn
    }
    Document {
        uniqueidentifier DocumentId PK
        uniqueidentifier ClaimId FK
        nvarchar FileName
        nvarchar StoredFileName
        nvarchar ContentType
        bigint FileSize
        nvarchar StoragePath
        uniqueidentifier UploadedBy FK
        datetime2 UploadedOn
    }
```

## Tables

### User (`dbo.[User]`, script 001)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `UserId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_User`, clustered) | |
| `Name` | `NVARCHAR(150)` | Yes | | |
| `Email` | `NVARCHAR(256)` | Yes | Unique (`UQ_User_Email`) | |
| `PhoneNumber` | `NVARCHAR(20)` | No | | |
| `UserType` | `SMALLINT` | Yes | | `CK_User_UserType`: 1, 2 or 3 ([UserType](#usertype)) |

Indexes: `PK_User` (clustered, `UserId`); `UQ_User_Email` (unique, `Email`).

Every person the system knows: claimants, adjusters and partner repairers, told apart by `UserType`.

### Policy (`dbo.Policy`, script 002)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `PolicyId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_Policy`, clustered) | |
| `StartDate` | `DATE` | Yes | | |
| `UserId` | `UNIQUEIDENTIFIER` | Yes | FK → `User.UserId` (`FK_Policy_User`) | |
| `PolicyNumber` | `NVARCHAR(50)` | Yes | Unique (`UQ_Policy_PolicyNumber`) | |
| `PolicyName` | `NVARCHAR(256)` | Yes | | |
| `CoverageAmount` | `DECIMAL(18,2)` | Yes | | `CK_Policy_CoverageAmount`: `>= 0` |
| `EndDate` | `DATE` | Yes | | `CK_Policy_EndDate`: `EndDate >= StartDate` |
| `CurrencyCode` | `CHAR(3)` | Yes | | No format check (any three characters) |
| `PolicyStatus` | `SMALLINT` | Yes | | `CK_Policy_PolicyStatus`: 1, 2 or 3 ([PolicyStatus](#policystatus)) |

Indexes: `PK_Policy` (clustered, `PolicyId`); `UQ_Policy_PolicyNumber` (unique, `PolicyNumber`); `IX_Policy_UserId` (`UserId`).

A policyholder's cover. Its `CurrencyCode` is the currency of every amount on the claims made under it.

### Claim (`dbo.Claim`, script 003)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `ClaimId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_Claim`, clustered) | |
| `ClaimNumber` | `NVARCHAR(50)` | Yes | Unique (`UQ_Claim_ClaimNumber`) | |
| `ClaimedBy` | `UNIQUEIDENTIFIER` | Yes | FK → `User.UserId` (`FK_Claim_ClaimedBy_User`) | The claimant |
| `Status` | `SMALLINT` | Yes | | `CK_Claim_Status`: 1 to 8 ([ClaimStatus](#claimstatus)) |
| `ClaimedAmount` | `DECIMAL(18,2)` | Yes | | `CK_Claim_ClaimedAmount`: `> 0` |
| `PolicyId` | `UNIQUEIDENTIFIER` | Yes | FK → `Policy.PolicyId` (`FK_Claim_Policy`) | |
| `IncidentDate` | `DATE` | Yes | | |
| `Description` | `NVARCHAR(MAX)` | No | | |
| `CreatedOn` | `DATETIME2` | Yes | | No default; set by the application |
| `AdjusterId` | `UNIQUEIDENTIFIER` | Yes | FK → `User.UserId` (`FK_Claim_Adjuster_User`) | The assigned adjuster |
| `EstimatedLiability` | `DECIMAL(18,2)` | Yes | | `CK_Claim_EstimatedLiability`: `>= 0` |
| `UpdatedOn` | `DATETIME2` | No | | |
| `ApprovedAmount` | `DECIMAL(18,2)` | No | | `CK_Claim_ApprovedAmount`: null or `>= 0`. `CK_Claim_ApprovedAmount_EstimatedLiability`: null or `<= EstimatedLiability`. `CK_Claim_ApprovedAmount_ClaimedAmount`: null or `<= ClaimedAmount` |
| `RepairerEstimateAmount` | `DECIMAL(18,2)` | No | | `CK_Claim_RepairerEstimateAmount`: null or `>= 0` |
| `RowVersion` | `ROWVERSION` | Yes | | Set by SQL Server on every update; used for optimistic concurrency |

Indexes: `PK_Claim` (clustered, `ClaimId`); `UQ_Claim_ClaimNumber` (unique, `ClaimNumber`); `IX_Claim_PolicyId`; `IX_Claim_ClaimedBy`; `IX_Claim_AdjusterId`; `IX_Claim_Status`.

One insurance claim: who made it, under which policy, who handles it, its status and its amounts. Status transitions and payment totals are enforced in the application, not by the database.

### ClaimHistory (`dbo.ClaimHistory`, scripts 004, 007, 009)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `ClaimHistoryId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_ClaimHistory`, clustered) | |
| `ClaimId` | `UNIQUEIDENTIFIER` | Yes | FK → `Claim.ClaimId` (`FK_ClaimHistory_Claim`) | |
| `ActionTakenBy` | `UNIQUEIDENTIFIER` | No | FK → `User.UserId` (`FK_ClaimHistory_ActionTakenBy_User`) | |
| `FieldName` | `SMALLINT` | Yes | | `CK_ClaimHistory_FieldName`: 1 to 7 ([ClaimHistoryField](#claimhistoryfield)); script 009 widened it from 1–6 |
| `OldValue` | `NVARCHAR(MAX)` | No | | |
| `NewValue` | `NVARCHAR(MAX)` | No | | |
| `ActionTakenOn` | `DATETIME2` | Yes | | Default `SYSUTCDATETIME()` (`DF_ClaimHistory_ActionTakenOn`) |
| `Reason` | `NVARCHAR(500)` | No | | Added by script 007 |

Indexes: `PK_ClaimHistory` (clustered, `ClaimHistoryId`); `IX_ClaimHistory_ClaimId_ActionTakenOn` (`ClaimId`, `ActionTakenOn`).

The claim's audit trail: one row per changed field, with old and new values, who made the change, when, and why.

### ClaimPayment (`dbo.ClaimPayment`, script 005)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `PaymentId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_ClaimPayment`, clustered) | |
| `ClaimId` | `UNIQUEIDENTIFIER` | Yes | FK → `Claim.ClaimId` (`FK_ClaimPayment_Claim`) | |
| `Amount` | `DECIMAL(18,2)` | Yes | | `CK_ClaimPayment_Amount`: `> 0` |
| `PaymentStatus` | `SMALLINT` | Yes | | `CK_ClaimPayment_PaymentStatus`: 1, 2 or 3 ([PaymentStatus](#paymentstatus)) |
| `PaymentDate` | `DATETIME2` | No | | |
| `PaymentReference` | `NVARCHAR(100)` | No | | Not unique: external references may repeat or be missing |
| `CreatedOn` | `DATETIME2` | Yes | | Default `SYSUTCDATETIME()` (`DF_ClaimPayment_CreatedOn`) |

Indexes: `PK_ClaimPayment` (clustered, `PaymentId`); `IX_ClaimPayment_ClaimId` (`ClaimId`, including `PaymentStatus` and `Amount`, so one claim's payments and its completed total come from the index).

Payments made against a claim's approved amount. Only Completed payments count towards the settled amount. The cumulative limit (completed payments no more than the approved amount) spans rows, so the application enforces it inside a transaction instead of a CHECK constraint.

### ClaimPaymentIdempotency (`dbo.ClaimPaymentIdempotency`, script 008)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `ClaimId` | `UNIQUEIDENTIFIER` | Yes | PK part 1; FK → `Claim.ClaimId` (`FK_ClaimPaymentIdempotency_Claim`) | |
| `IdempotencyKey` | `NVARCHAR(100)` | Yes | PK part 2 | Collation `Latin1_General_BIN2`: case-sensitive, exact comparison |
| `PaymentId` | `UNIQUEIDENTIFIER` | Yes | FK → `ClaimPayment.PaymentId` (`FK_ClaimPaymentIdempotency_ClaimPayment`); unique (`UQ_ClaimPaymentIdempotency_PaymentId`) | |
| `ResponseJson` | `NVARCHAR(MAX)` | Yes | | |
| `CreatedOn` | `DATETIME2` | Yes | | Default `SYSUTCDATETIME()` (`DF_ClaimPaymentIdempotency_CreatedOn`) |

Indexes: `PK_ClaimPaymentIdempotency` (clustered, `ClaimId`, `IdempotencyKey`); `UQ_ClaimPaymentIdempotency_PaymentId` (unique, `PaymentId`).

One row per `Idempotency-Key` that recorded a payment. It is written in the same transaction as the payment and holds a snapshot of the original response, so a retry with the same key returns that response instead of creating a second payment. No code deletes these rows, so stored keys are kept indefinitely.

### Document (`dbo.Document`, script 006)

| Column | Type | Required | Key / Foreign key | Rules |
|---|---|---|---|---|
| `DocumentId` | `UNIQUEIDENTIFIER` | Yes | PK (`PK_Document`, clustered) | |
| `ClaimId` | `UNIQUEIDENTIFIER` | Yes | FK → `Claim.ClaimId` (`FK_Document_Claim`) | |
| `FileName` | `NVARCHAR(255)` | Yes | | The original file name (metadata only) |
| `StoredFileName` | `NVARCHAR(255)` | Yes | | The server-generated name on disk |
| `ContentType` | `NVARCHAR(100)` | Yes | | |
| `FileSize` | `BIGINT` | Yes | | `CK_Document_FileSize`: `>= 0` |
| `StoragePath` | `NVARCHAR(500)` | Yes | | Never returned by the API |
| `UploadedBy` | `UNIQUEIDENTIFIER` | Yes | FK → `User.UserId` (`FK_Document_UploadedBy_User`) | |
| `UploadedOn` | `DATETIME2` | Yes | | Default `SYSUTCDATETIME()` (`DF_Document_UploadedOn`) |

Indexes: `PK_Document` (clustered, `DocumentId`); `IX_Document_ClaimId` (`ClaimId`).

Metadata for files attached to a claim. The file contents are stored outside the database, in the configured document storage folder.

## Enum values stored as SMALLINT

The names are the C# enums in `src/ProtectYou.Core/Enums/`; the CHECK constraints above limit each column to these values.

### ClaimStatus

`Claim.Status`

| Value | Name |
|---|---|
| 1 | Submitted |
| 2 | UnderReview |
| 3 | PendingInformation |
| 4 | Approved |
| 5 | PartiallyApproved |
| 6 | Rejected |
| 7 | PartiallySettled |
| 8 | Settled |

### PaymentStatus

`ClaimPayment.PaymentStatus`

| Value | Name |
|---|---|
| 1 | Pending |
| 2 | Completed |
| 3 | Failed |

### PolicyStatus

`Policy.PolicyStatus`

| Value | Name |
|---|---|
| 1 | Active |
| 2 | Expired |
| 3 | Cancelled |

### UserType

`User.UserType`

| Value | Name |
|---|---|
| 1 | Claimant |
| 2 | Adjuster |
| 3 | PartnerRepairer |

### ClaimHistoryField

`ClaimHistory.FieldName`

| Value | Name |
|---|---|
| 1 | Status |
| 2 | AdjusterId |
| 3 | EstimatedLiability |
| 4 | ApprovedAmount |
| 5 | RepairerEstimateAmount |
| 6 | Description |
| 7 | PaymentStatus (script 009) |
