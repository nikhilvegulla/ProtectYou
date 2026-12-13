-- Allows SNAPSHOT transactions in the current database (ALLOW_SNAPSHOT_ISOLATION ON).
--
-- GET /api/v1/claims/{claimId} reads the claim, its parties, policy, payments, documents and history with
-- several queries in one SNAPSHOT transaction, so they all see one point in time without taking shared locks
-- (readers and writers do not block each other). Only transactions that ask for SNAPSHOT use it; every other
-- query keeps READ COMMITTED with locking, so the payment endpoints' UPDLOCK strategy is unchanged.
-- Cost: SQL Server keeps previous row versions in tempdb for every write while the option is on.
--
-- The script targets the current database (no USE statement), like the other numbered scripts.
-- Safe to re-run: the option is set only while it is off.

IF EXISTS (SELECT 1 FROM sys.databases WHERE database_id = DB_ID() AND snapshot_isolation_state = 0)
BEGIN
    ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON;
END;
GO
