-- ADDITIVE migration for SQL Server 2016 SP1+ / .NET Framework 4.8.
-- Review and back up the database first. Run against the intended database.
-- No USE, DROP, DELETE, reseeding, historical backfill, or automatic archiving.
-- Safe to re-run. The application detects these objects; it never runs this file.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;

    IF COL_LENGTH(N'dbo.Elections', N'EligibilityCapturedAt') IS NULL
        ALTER TABLE dbo.Elections ADD EligibilityCapturedAt DATETIME2 NULL;

    IF OBJECT_ID(N'dbo.ElectionEligibleStudents', N'U') IS NULL
        CREATE TABLE dbo.ElectionEligibleStudents
        (
            ElectionID INT NOT NULL,
            StudentID NVARCHAR(40) NOT NULL,
            FullName NVARCHAR(300) NOT NULL,
            Program NVARCHAR(200) NULL,
            YearLevel NVARCHAR(40) NULL,
            CONSTRAINT PK_ElectionEligibleStudents PRIMARY KEY (ElectionID, StudentID),
            CONSTRAINT FK_ElectionEligibleStudents_Elections FOREIGN KEY (ElectionID)
                REFERENCES dbo.Elections(ElectionID)
        );

    IF OBJECT_ID(N'dbo.ElectionArchives', N'U') IS NULL
        CREATE TABLE dbo.ElectionArchives
        (
            ElectionID INT NOT NULL CONSTRAINT PK_ElectionArchives PRIMARY KEY,
            ElectionTitle NVARCHAR(400) NOT NULL,
            StartDateTime DATETIME NOT NULL,
            EndDateTime DATETIME NOT NULL,
            OriginalStatus NVARCHAR(40) NOT NULL,
            FinalStatus NVARCHAR(40) NOT NULL,
            ResultReleaseRule NVARCHAR(40) NOT NULL,
            OriginalIsActive BIT NOT NULL,
            ClosedAt DATETIME NULL,
            ArchivedAtUtc DATETIME2 NOT NULL,
            CloseReason NVARCHAR(30) NOT NULL,
            ClosedBy NVARCHAR(300) NULL,
            EligibilityCapturedAt DATETIME2 NULL,
            TotalEligible INT NULL,
            TotalVoted INT NOT NULL,
            TotalNotVoted INT NULL,
            ParticipationPercentage DECIMAL(5,2) NULL,
            HistoryNote NVARCHAR(1000) NOT NULL,
            CONSTRAINT FK_ElectionArchives_Elections FOREIGN KEY (ElectionID)
                REFERENCES dbo.Elections(ElectionID),
            CONSTRAINT CK_ElectionArchives_Counts CHECK
                (TotalVoted >= 0 AND (TotalEligible IS NULL OR TotalEligible >= TotalVoted)
                 AND (TotalNotVoted IS NULL OR TotalNotVoted = TotalEligible - TotalVoted))
        );

    IF OBJECT_ID(N'dbo.ElectionArchiveParticipation', N'U') IS NULL
        CREATE TABLE dbo.ElectionArchiveParticipation
        (
            ElectionID INT NOT NULL,
            StudentID NVARCHAR(40) NOT NULL,
            FullName NVARCHAR(300) NOT NULL,
            Program NVARCHAR(200) NULL,
            YearLevel NVARCHAR(40) NULL,
            HasVoted BIT NOT NULL,
            CONSTRAINT PK_ElectionArchiveParticipation PRIMARY KEY (ElectionID, StudentID),
            CONSTRAINT FK_ElectionArchiveParticipation_Archives FOREIGN KEY (ElectionID)
                REFERENCES dbo.ElectionArchives(ElectionID)
        );

    IF OBJECT_ID(N'dbo.ElectionArchiveResults', N'U') IS NULL
        CREATE TABLE dbo.ElectionArchiveResults
        (
            ElectionID INT NOT NULL,
            PositionID INT NOT NULL,
            PositionName NVARCHAR(200) NOT NULL,
            SortOrder INT NOT NULL,
            CandidateID INT NOT NULL,
            CandidateName NVARCHAR(300) NOT NULL,
            PartyName NVARCHAR(200) NULL,
            IsActive BIT NOT NULL,
            VoteCount INT NOT NULL,
            Outcome NVARCHAR(20) NOT NULL,
            CONSTRAINT PK_ElectionArchiveResults PRIMARY KEY (ElectionID, CandidateID),
            CONSTRAINT FK_ElectionArchiveResults_Archives FOREIGN KEY (ElectionID)
                REFERENCES dbo.ElectionArchives(ElectionID),
            CONSTRAINT CK_ElectionArchiveResults_Votes CHECK (VoteCount >= 0)
        );

    -- Defence in depth: application services also reject archived mutations.
    -- Shared Positions remain editable: their names/settings are copied into results.
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Elections_ArchiveReadOnly
        ON dbo.Elections AFTER UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM deleted d JOIN dbo.ElectionArchives a ON a.ElectionID=d.ElectionID)
                THROW 51000, ''Archived elections are read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Candidates_ArchiveReadOnly
        ON dbo.Candidates AFTER INSERT, UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Elections e ON e.ElectionID=i.ElectionID
                       WHERE e.Status=''Closed'' OR e.EndDateTime<GETDATE()
                          OR EXISTS (SELECT 1 FROM dbo.ElectionArchives a WHERE a.ElectionID=e.ElectionID))
               OR EXISTS (SELECT 1 FROM deleted d JOIN dbo.Elections e ON e.ElectionID=d.ElectionID
                          WHERE e.Status=''Closed'' OR e.EndDateTime<GETDATE()
                             OR EXISTS (SELECT 1 FROM dbo.ElectionArchives a WHERE a.ElectionID=e.ElectionID))
                THROW 51000, ''Finished or archived candidates are read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_Votes_ArchiveReadOnly
        ON dbo.Votes AFTER INSERT, UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.ElectionArchives a ON a.ElectionID=i.ElectionID)
               OR EXISTS (SELECT 1 FROM deleted d JOIN dbo.ElectionArchives a ON a.ElectionID=d.ElectionID)
                THROW 51000, ''Archived participation is read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_VoteDetails_ArchiveReadOnly
        ON dbo.VoteDetails AFTER INSERT, UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Votes v ON v.VoteID=i.VoteID
                       JOIN dbo.ElectionArchives a ON a.ElectionID=v.ElectionID)
               OR EXISTS (SELECT 1 FROM deleted d JOIN dbo.Votes v ON v.VoteID=d.VoteID
                          JOIN dbo.ElectionArchives a ON a.ElectionID=v.ElectionID)
                THROW 51000, ''Archived ballots are read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionEligibleStudents_Frozen
        ON dbo.ElectionEligibleStudents AFTER INSERT, UPDATE, DELETE AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Elections e ON e.ElectionID=i.ElectionID
                       WHERE e.EligibilityCapturedAt IS NOT NULL
                          OR EXISTS (SELECT 1 FROM dbo.ElectionArchives a WHERE a.ElectionID=e.ElectionID))
               OR EXISTS (SELECT 1 FROM deleted d JOIN dbo.Elections e ON e.ElectionID=d.ElectionID
                          WHERE e.EligibilityCapturedAt IS NOT NULL
                             OR EXISTS (SELECT 1 FROM dbo.ElectionArchives a WHERE a.ElectionID=e.ElectionID))
                THROW 51000, ''The election eligibility cutoff is frozen.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionArchives_Immutable
        ON dbo.ElectionArchives INSTEAD OF UPDATE, DELETE AS
        BEGIN
            THROW 51000, ''Election archive snapshots are read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionArchiveParticipation_Immutable
        ON dbo.ElectionArchiveParticipation INSTEAD OF UPDATE, DELETE AS
        BEGIN
            THROW 51000, ''Participation snapshots are read-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionArchiveResults_Immutable
        ON dbo.ElectionArchiveResults INSTEAD OF UPDATE, DELETE AS
        BEGIN
            THROW 51000, ''Result snapshots are read-only.'', 1;
        END');

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
