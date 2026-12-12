-- Creates dbo.[User].
-- UserType: 1 = Claimant, 2 = Adjuster, 3 = PartnerRepairer.
-- Safe to re-run: each object is created only if it does not already exist.

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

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
