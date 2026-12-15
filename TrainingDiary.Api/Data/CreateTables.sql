-- Run against an empty SQL Server database for Training Diary.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE dbo.Users
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Login nvarchar(100) NOT NULL CONSTRAINT UQ_Users_Login UNIQUE,
    PasswordHash nvarchar(512) NOT NULL,
    CONSTRAINT CK_Users_LoginLength CHECK (LEN(Login) >= 4)
);

CREATE TABLE dbo.Trainings
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Trainings PRIMARY KEY,
    UserId int NOT NULL,
    [Date] date NOT NULL,
    CONSTRAINT FK_Trainings_Users
        FOREIGN KEY (UserId) REFERENCES dbo.Users(Id)
);

CREATE INDEX IX_Trainings_UserId_Date ON dbo.Trainings (UserId, [Date] DESC);

CREATE TABLE dbo.Sessions (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_Sessions PRIMARY KEY,
    UserId int NOT NULL REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    ExpiresAt datetimeoffset NOT NULL
);
CREATE INDEX IX_Sessions_UserId ON dbo.Sessions(UserId);
CREATE INDEX IX_Sessions_ExpiresAt ON dbo.Sessions(ExpiresAt);

CREATE TABLE dbo.Exercises
(
    Id int IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Exercises PRIMARY KEY,
    TrainingId int NOT NULL,
    [Name] nvarchar(150) NOT NULL,
    Sets int NOT NULL,
    Repetitions int NOT NULL,
    WeightKg decimal(9, 2) NOT NULL,
    CONSTRAINT FK_Exercises_Trainings
        FOREIGN KEY (TrainingId) REFERENCES dbo.Trainings(Id) ON DELETE CASCADE,
    CONSTRAINT CK_Exercises_Name CHECK (LEN(LTRIM([Name])) > 0),
    CONSTRAINT CK_Exercises_Sets CHECK (Sets > 0),
    CONSTRAINT CK_Exercises_Repetitions CHECK (Repetitions > 0),
    CONSTRAINT CK_Exercises_WeightKg CHECK (WeightKg > 0)
);

CREATE INDEX IX_Exercises_TrainingId ON dbo.Exercises (TrainingId);

COMMIT TRANSACTION;
