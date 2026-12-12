-- Creates dbo.Document (document metadata only; file contents are stored outside the database).
-- Requires dbo.Claim and dbo.[User].
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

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
