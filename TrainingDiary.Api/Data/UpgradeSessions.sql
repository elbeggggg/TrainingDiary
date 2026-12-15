SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource = 'TrainingDiary.Sessions',
    @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
IF @result < 0 THROW 50000, 'Could not lock session schema.', 1;

IF OBJECT_ID(N'dbo.Sessions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Sessions (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_Sessions PRIMARY KEY,
        UserId int NOT NULL REFERENCES dbo.Users(Id) ON DELETE CASCADE,
        ExpiresAt datetimeoffset NOT NULL
    );
    CREATE INDEX IX_Sessions_UserId ON dbo.Sessions(UserId);
    CREATE INDEX IX_Sessions_ExpiresAt ON dbo.Sessions(ExpiresAt);
END;
COMMIT TRANSACTION;
