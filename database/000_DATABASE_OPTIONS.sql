/* Next Queue database prerequisites. Run from master as a database owner. */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_ID(N'NextQueue') IS NULL
    CREATE DATABASE [NextQueue];
GO

IF CAST(DATABASEPROPERTYEX(N'NextQueue', 'Updateability') AS nvarchar(60)) <> N'READ_WRITE'
    THROW 51000, 'Next Queue database must be writable.', 1;

IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE [name] = N'NextQueue') = 0
    ALTER DATABASE [NextQueue] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO

USE [NextQueue];
GO
