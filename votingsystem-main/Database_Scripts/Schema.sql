-- ============================================================================
-- STI Student Voting System - Database Schema & Seed Data
-- Target: SQL Server (SSMS), database: STIVotingSystem
-- Usage: run once against the "master" database on your server, then connect
--        the app to STIVotingSystem via the VotingDB connection string.
--
-- DEFAULT LOGINS (change these immediately in production):
--   Admin  : username = admin      password = Admin@123
--   Student: ID 2024-0001..2024-0005  password = Student@123
--
-- NOTE: Passwords below are salted PBKDF2 (SHA256) hashes. Re-run the included
--       DevSeedHashGen tool if you want to generate hashes for other accounts.
-- ============================================================================

IF DB_ID(N'STIVotingSystem') IS NULL
BEGIN
    CREATE DATABASE STIVotingSystem;
END
GO

USE STIVotingSystem;
GO

-- ============================ TABLES ========================================

IF OBJECT_ID(N'dbo.VoteDetails', N'U') IS NOT NULL DROP TABLE dbo.VoteDetails;
IF OBJECT_ID(N'dbo.Votes', N'U') IS NOT NULL DROP TABLE dbo.Votes;
IF OBJECT_ID(N'dbo.OTPRecords', N'U') IS NOT NULL DROP TABLE dbo.OTPRecords;
IF OBJECT_ID(N'dbo.Candidates', N'U') IS NOT NULL DROP TABLE dbo.Candidates;
IF OBJECT_ID(N'dbo.ElectionPositions', N'U') IS NOT NULL DROP TABLE dbo.ElectionPositions;
IF OBJECT_ID(N'dbo.Positions', N'U') IS NOT NULL DROP TABLE dbo.Positions;
IF OBJECT_ID(N'dbo.Elections', N'U') IS NOT NULL DROP TABLE dbo.Elections;
IF OBJECT_ID(N'dbo.Students', N'U') IS NOT NULL DROP TABLE dbo.Students;
IF OBJECT_ID(N'dbo.Admins', N'U') IS NOT NULL DROP TABLE dbo.Admins;
GO

CREATE TABLE dbo.Elections
(
    ElectionID         INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ElectionTitle      NVARCHAR(200)     NOT NULL,
    StartDateTime      DATETIME          NOT NULL,
    EndDateTime        DATETIME          NOT NULL,
    Status             NVARCHAR(20)      NOT NULL DEFAULT 'Draft',   -- Draft | Upcoming | Open | Closed
    ResultReleaseRule  NVARCHAR(20)      NOT NULL DEFAULT 'AfterClose', -- AfterClose | Live
    IsActive           BIT               NOT NULL DEFAULT 1,
    CreatedAt          DATETIME          NOT NULL DEFAULT GETDATE()
);

CREATE TABLE dbo.Positions
(
    PositionID   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    PositionName NVARCHAR(100)     NOT NULL,
    MaxVotes     INT               NOT NULL DEFAULT 1,
    SortOrder    INT               NOT NULL DEFAULT 0,
    IsActive     BIT               NOT NULL DEFAULT 1
);

CREATE TABLE dbo.ElectionPositions
(
    ElectionID INT NOT NULL,
    PositionID INT NOT NULL,
    CONSTRAINT PK_ElectionPositions PRIMARY KEY (ElectionID, PositionID),
    CONSTRAINT FK_ElectionPositions_Elections FOREIGN KEY (ElectionID)
        REFERENCES dbo.Elections (ElectionID) ON DELETE CASCADE,
    CONSTRAINT FK_ElectionPositions_Positions FOREIGN KEY (PositionID)
        REFERENCES dbo.Positions (PositionID)
);

CREATE TABLE dbo.Students
(
    StudentID    NVARCHAR(20)  NOT NULL PRIMARY KEY,
    FullName     NVARCHAR(150) NOT NULL,
    PasswordHash NVARCHAR(250) NOT NULL,
    Program      NVARCHAR(100) NULL,
    YearLevel    NVARCHAR(20)  NULL,
    Email        NVARCHAR(100) NULL,
    IsActive     BIT           NOT NULL DEFAULT 1,
    CreatedAt    DATETIME      NOT NULL DEFAULT GETDATE()
);

CREATE TABLE dbo.Admins
(
    AdminID      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    Username     NVARCHAR(50)      NOT NULL,
    PasswordHash NVARCHAR(250)     NOT NULL,
    FullName     NVARCHAR(150)     NOT NULL,
    IsActive     BIT               NOT NULL DEFAULT 1,
    CONSTRAINT UQ_Admins_Username UNIQUE (Username)
);

CREATE TABLE dbo.Candidates
(
    CandidateID   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ElectionID    INT               NOT NULL,
    PositionID    INT               NOT NULL,
    StudentID     NVARCHAR(20)      NULL,
    CandidateName NVARCHAR(150)     NOT NULL,
    Program       NVARCHAR(100)     NULL,
    YearLevel     NVARCHAR(20)      NULL,
    PartyName     NVARCHAR(100)     NULL,
    Platform      NVARCHAR(MAX)     NULL,
    PhotoPath     NVARCHAR(260)     NULL,
    IsActive      BIT               NOT NULL DEFAULT 1,
    SortOrder     INT               NOT NULL DEFAULT 0,
    CONSTRAINT FK_Candidates_Elections FOREIGN KEY (ElectionID)
        REFERENCES dbo.Elections (ElectionID) ON DELETE CASCADE,
    CONSTRAINT FK_Candidates_Positions FOREIGN KEY (PositionID)
        REFERENCES dbo.Positions (PositionID),
    CONSTRAINT FK_Candidates_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students (StudentID)
);

CREATE TABLE dbo.OTPRecords
(
    OTPID           INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StudentID       NVARCHAR(20)      NOT NULL,
    OTPHash         NVARCHAR(250)     NOT NULL,
    ExpiresAt       DATETIME          NOT NULL,
    IsUsed          BIT               NOT NULL DEFAULT 0,
    AttemptCount    INT               NOT NULL DEFAULT 0,
    CreatedAt       DATETIME          NOT NULL DEFAULT GETDATE(),
    ResendLockUntil DATETIME          NULL,
    CONSTRAINT FK_OTPRecords_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students (StudentID)
);

CREATE TABLE dbo.Votes
(
    VoteID        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    StudentID     NVARCHAR(20)      NOT NULL,
    ElectionID    INT               NOT NULL,
    VoteTimestamp DATETIME          NOT NULL DEFAULT GETDATE(),
    CONSTRAINT UQ_Votes_StudentElection UNIQUE (StudentID, ElectionID),
    CONSTRAINT FK_Votes_Students FOREIGN KEY (StudentID)
        REFERENCES dbo.Students (StudentID),
    CONSTRAINT FK_Votes_Elections FOREIGN KEY (ElectionID)
        REFERENCES dbo.Elections (ElectionID)
);

CREATE TABLE dbo.VoteDetails
(
    VoteDetailID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    VoteID       INT               NOT NULL,
    PositionID   INT               NOT NULL,
    CandidateID  INT               NOT NULL,
    CONSTRAINT UQ_VoteDetails_CandidateOnce UNIQUE (VoteID, CandidateID),
    CONSTRAINT FK_VoteDetails_Votes FOREIGN KEY (VoteID)
        REFERENCES dbo.Votes (VoteID) ON DELETE CASCADE,
    CONSTRAINT FK_VoteDetails_Candidates FOREIGN KEY (CandidateID)
        REFERENCES dbo.Candidates (CandidateID)
);

CREATE INDEX IX_VoteDetails_CandidateID ON dbo.VoteDetails (CandidateID);
CREATE INDEX IX_Candidates_ElectionPosition ON dbo.Candidates (ElectionID, PositionID);
CREATE INDEX IX_OTPRecords_StudentID ON dbo.OTPRecords (StudentID, CreatedAt DESC);
CREATE INDEX IX_Votes_ElectionID ON dbo.Votes (ElectionID);
GO

-- ============================ SEED DATA =====================================

INSERT INTO dbo.Admins (Username, PasswordHash, FullName) VALUES
(N'admin', N'20000$Vjq8wfoYHoozNSfWrFdrow==$hqQ0+bagkEj5m0Lh5m0Lo0iiTv08/tvKegPgqmhZimA=', N'System Administrator');
GO

INSERT INTO dbo.Students (StudentID, FullName, PasswordHash, Program, YearLevel, Email) VALUES
(N'2024-0001', N'Juan Dela Cruz',    N'20000$L2XveIFLbZgd7n9QM/WQMA==$3uulk11dpGip5W8fD93g69qVmzYfeX/IBv66bsD2Pjg=', N'BSIT',    N'2nd Year', N'juan.delacruz@sti.edu.ph'),
(N'2024-0002', N'Maria Santos',      N'20000$g4acIvYw0NUsG8ecvHcqMA==$hOGk2o0Vk+e8m48e3vB4rA6OKOur4PoFMOZh51J/AJc=', N'BSIT',    N'2nd Year', N'maria.santos@sti.edu.ph'),
(N'2024-0003', N'Pedro Reyes',       N'20000$aZSz93n5bglpux7AUYI7Mw==$FuPNbp+enWXlHc8DkpuPPwygcwak6dtuRwfhIuCZr+Y=', N'BSIT',    N'3rd Year', N'pedro.reyes@sti.edu.ph'),
(N'2024-0004', N'Ana Garcia',        N'20000$bMWMVCANtJpXbzZfUXmb8w==$eyh1Ex5NvOYOh6eM9egdERgW48q/PyT1K7efikYH3Ls=', N'BSHM',    N'1st Year', N'ana.garcia@sti.edu.ph'),
(N'2024-0005', N'Carlos Mendoza',    N'20000$G6IKsn2k5WuyOr00EIKTRQ==$yfmtgIbG4M9FNUWf4FCH/oVhE90mw1I2rT7K12MNplw=', N'BSCS',    N'4th Year', N'carlos.mendoza@sti.edu.ph');
GO

INSERT INTO dbo.Positions (PositionName, MaxVotes, SortOrder) VALUES
(N'President', 1, 1),
(N'Vice President', 1, 2),
(N'Secretary', 1, 3),
(N'Treasurer', 1, 4),
(N'Auditor', 1, 5),
(N'PIO', 1, 6),
(N'Representative', 2, 7);
GO

INSERT INTO dbo.Elections (ElectionTitle, StartDateTime, EndDateTime, Status, ResultReleaseRule)
VALUES (N'STI Student Council Election AY 2026-2027', '2026-09-15 08:00:00', '2026-09-30 17:00:00', N'Open', N'AfterClose');
GO

INSERT INTO dbo.ElectionPositions (ElectionID, PositionID)
SELECT 1, PositionID FROM dbo.Positions WHERE IsActive = 1;
GO

-- Candidates for Election 1
INSERT INTO dbo.Candidates (ElectionID, PositionID, CandidateName, Program, YearLevel, PartyName, Platform, IsActive, SortOrder) VALUES
-- President
(1, 1, N'Candidate A', N'BSIT', N'4th Year', N'Party of Progress', N'Transparent governance and improved campus facilities.', 1, 1),
(1, 1, N'Candidate B', N'BSCS', N'4th Year', N'Unity Party',      N'Student-first programs and academic support.', 1, 2),
(1, 1, N'Candidate C', N'BSHM', N'3rd Year', N'Future Alliance',  N'Collaboration across all programs.', 1, 3),
-- Vice President
(1, 2, N'Candidate D', N'BSIT', N'3rd Year', N'Party of Progress', N'Strong student representation in college councils.', 1, 1),
(1, 2, N'Candidate E', N'BSIT', N'4th Year', N'Unity Party',      N'Leadership training for student officers.', 1, 2),
-- Secretary
(1, 3, N'Candidate F', N'BSHM', N'2nd Year', N'Party of Progress', N'Accurate and transparent documentation.', 1, 1),
(1, 3, N'Candidate G', N'BSCS', N'3rd Year', N'Unity Party',      N'Efficient communication among officers.', 1, 2),
(1, 3, N'Candidate H', N'BSIT', N'2nd Year', N'Future Alliance',  N'Digital record-keeping initiatives.', 1, 3),
-- Treasurer
(1, 4, N'Candidate I', N'BSIT', N'3rd Year', N'Unity Party',      N'Honest management of student funds.', 1, 1),
(1, 4, N'Candidate J', N'BSCS', N'4th Year', N'Party of Progress', N'Clear financial reports for all students.', 1, 2),
-- Auditor
(1, 5, N'Candidate K', N'BSCS', N'3rd Year', N'Unity Party',      N'Regular audits of council spending.', 1, 1),
(1, 5, N'Candidate L', N'BSHM', N'2nd Year', N'Future Alliance',  N'Transparency in financial audits.', 1, 2),
-- PIO
(1, 6, N'Candidate M', N'BSIT', N'2nd Year', N'Party of Progress', N'Fresh content for student publications.', 1, 1),
(1, 6, N'Candidate N', N'BSCS', N'3rd Year', N'Unity Party',      N'Social media engagement for events.', 1, 2),
-- Representative
(1, 7, N'Candidate O', N'BSIT', N'2nd Year', N'Unity Party',      N'Voice of BSIT students.', 1, 1),
(1, 7, N'Candidate P', N'BSHM', N'1st Year', N'Party of Progress', N'Voice of BSHM students.', 1, 2),
(1, 7, N'Candidate Q', N'BSCS', N'3rd Year', N'Future Alliance',  N'Voice of CS students in the council.', 1, 3),
(1, 7, N'Candidate R', N'BSIT', N'4th Year', N'Unity Party',      N'Representative for graduating students.', 1, 4);
GO

PRINT N'STIVotingSystem database created and seeded successfully.';
GO