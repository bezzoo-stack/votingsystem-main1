/* =========================================================================
   STI Student Voting System - Database Creation Script
   Target : SQL Server 2022, default instance (localhost)
   Purpose: Recreates the STIVotingSystem database with the exact schema
            that was inspected, plus the UNIQUE index required to prevent
            double voting at the database level.

   Run this in SSMS (or sqlcmd) as a sysadmin / dbcreator login.
   Safe to re-run: it drops the database first if it exists.
   ========================================================================= */

IF DB_ID('STIVotingSystem') IS NOT NULL
BEGIN
    ALTER DATABASE [STIVotingSystem] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [STIVotingSystem];
END
GO

CREATE DATABASE [STIVotingSystem];
GO

ALTER DATABASE [STIVotingSystem] SET RECOVERY SIMPLE;
GO

USE [STIVotingSystem];
GO

/* -------------------------------------------------------------------------
   Admins
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Admins
(
    AdminID       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Admins PRIMARY KEY,
    Username      NVARCHAR(100)  NOT NULL,
    PasswordHash  NVARCHAR(500)  NOT NULL,
    FullName      NVARCHAR(300)  NOT NULL,
    IsActive      BIT            NOT NULL CONSTRAINT DF_Admins_IsActive DEFAULT (1)
);
GO
CREATE UNIQUE INDEX UX_Admins_Username ON dbo.Admins(Username);
GO

/* -------------------------------------------------------------------------
   Students
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Students
(
    StudentID     NVARCHAR(40)   NOT NULL CONSTRAINT PK_Students PRIMARY KEY,
    FullName      NVARCHAR(300)  NOT NULL,
    PasswordHash  NVARCHAR(500)  NOT NULL,
    Program       NVARCHAR(200)  NULL,
    YearLevel     NVARCHAR(40)   NULL,
    Email         NVARCHAR(200)  NULL,
    IsActive      BIT            NOT NULL CONSTRAINT DF_Students_IsActive DEFAULT (1),
    CreatedAt     DATETIME       NOT NULL CONSTRAINT DF_Students_CreatedAt DEFAULT (GETDATE())
);
GO

/* -------------------------------------------------------------------------
   Elections
   Status           : Draft | Upcoming | Open | Closed
   ResultReleaseRule: AfterClose | Always | Never
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Elections
(
    ElectionID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Elections PRIMARY KEY,
    ElectionTitle      NVARCHAR(400) NOT NULL,
    StartDateTime      DATETIME      NOT NULL,
    EndDateTime        DATETIME      NOT NULL,
    Status             NVARCHAR(40)  NOT NULL CONSTRAINT DF_Elections_Status DEFAULT ('Draft'),
    ResultReleaseRule  NVARCHAR(40)  NOT NULL CONSTRAINT DF_Elections_ResultReleaseRule DEFAULT ('AfterClose'),
    IsActive           BIT           NOT NULL CONSTRAINT DF_Elections_IsActive DEFAULT (1),
    CreatedAt          DATETIME      NOT NULL CONSTRAINT DF_Elections_CreatedAt DEFAULT (GETDATE())
);
GO

/* -------------------------------------------------------------------------
   Positions
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Positions
(
    PositionID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Positions PRIMARY KEY,
    PositionName  NVARCHAR(200) NOT NULL,
    MaxVotes      INT           NOT NULL CONSTRAINT DF_Positions_MaxVotes DEFAULT (1),
    SortOrder     INT           NOT NULL CONSTRAINT DF_Positions_SortOrder DEFAULT (0),
    IsActive      BIT           NOT NULL CONSTRAINT DF_Positions_IsActive DEFAULT (1)
);
GO

/* -------------------------------------------------------------------------
   ElectionPositions (which positions belong to which election)
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.ElectionPositions
(
    ElectionID  INT NOT NULL,
    PositionID  INT NOT NULL,
    CONSTRAINT PK_ElectionPositions PRIMARY KEY (ElectionID, PositionID),
    CONSTRAINT FK_ElectionPositions_Elections FOREIGN KEY (ElectionID) REFERENCES dbo.Elections(ElectionID),
    CONSTRAINT FK_ElectionPositions_Positions FOREIGN KEY (PositionID) REFERENCES dbo.Positions(PositionID)
);
GO

/* -------------------------------------------------------------------------
   Candidates
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Candidates
(
    CandidateID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Candidates PRIMARY KEY,
    ElectionID     INT            NOT NULL,
    PositionID     INT            NOT NULL,
    StudentID      NVARCHAR(40)   NULL,
    CandidateName  NVARCHAR(300)  NOT NULL,
    Program        NVARCHAR(200)  NULL,
    YearLevel      NVARCHAR(40)   NULL,
    PartyName      NVARCHAR(200)  NULL,
    Platform       NVARCHAR(MAX)  NULL,
    PhotoPath      NVARCHAR(520)  NULL,
    IsActive       BIT            NOT NULL CONSTRAINT DF_Candidates_IsActive DEFAULT (1),
    SortOrder      INT            NOT NULL CONSTRAINT DF_Candidates_SortOrder DEFAULT (0),
    CONSTRAINT FK_Candidates_Elections FOREIGN KEY (ElectionID) REFERENCES dbo.Elections(ElectionID),
    CONSTRAINT FK_Candidates_Positions FOREIGN KEY (PositionID) REFERENCES dbo.Positions(PositionID),
    CONSTRAINT FK_Candidates_Students  FOREIGN KEY (StudentID)  REFERENCES dbo.Students(StudentID)
);
GO

/* -------------------------------------------------------------------------
   Votes  (one row = one student's completed ballot for one election)
   UNIQUE(StudentID, ElectionID) is the DATABASE-LEVEL guard against
   double voting. Do not remove it.
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.Votes
(
    VoteID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Votes PRIMARY KEY,
    StudentID      NVARCHAR(40) NOT NULL,
    ElectionID     INT          NOT NULL,
    VoteTimestamp  DATETIME     NOT NULL CONSTRAINT DF_Votes_VoteTimestamp DEFAULT (GETDATE()),
    CONSTRAINT FK_Votes_Students  FOREIGN KEY (StudentID)  REFERENCES dbo.Students(StudentID),
    CONSTRAINT FK_Votes_Elections FOREIGN KEY (ElectionID) REFERENCES dbo.Elections(ElectionID)
);
GO
CREATE UNIQUE INDEX UX_Votes_Student_Election ON dbo.Votes(StudentID, ElectionID);
GO

/* -------------------------------------------------------------------------
   VoteDetails  (one row per selected candidate on a ballot)
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.VoteDetails
(
    VoteDetailID  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_VoteDetails PRIMARY KEY,
    VoteID        INT NOT NULL,
    PositionID    INT NOT NULL,
    CandidateID   INT NOT NULL,
    CONSTRAINT FK_VoteDetails_Votes      FOREIGN KEY (VoteID)      REFERENCES dbo.Votes(VoteID),
    CONSTRAINT FK_VoteDetails_Candidates FOREIGN KEY (CandidateID) REFERENCES dbo.Candidates(CandidateID)
);
GO
CREATE UNIQUE INDEX UX_VoteDetails_Vote_Candidate ON dbo.VoteDetails(VoteID, CandidateID);
GO

/* -------------------------------------------------------------------------
   OTPRecords  (one-time codes issued during student login)
   ------------------------------------------------------------------------- */
CREATE TABLE dbo.OTPRecords
(
    OTPID             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OTPRecords PRIMARY KEY,
    StudentID         NVARCHAR(40)  NOT NULL,
    OTPHash           NVARCHAR(500) NOT NULL,
    ExpiresAt         DATETIME      NOT NULL,
    IsUsed            BIT           NOT NULL CONSTRAINT DF_OTPRecords_IsUsed DEFAULT (0),
    AttemptCount      INT           NOT NULL CONSTRAINT DF_OTPRecords_AttemptCount DEFAULT (0),
    CreatedAt         DATETIME      NOT NULL CONSTRAINT DF_OTPRecords_CreatedAt DEFAULT (GETDATE()),
    ResendLockUntil   DATETIME      NULL,
    CONSTRAINT FK_OTPRecords_Students FOREIGN KEY (StudentID) REFERENCES dbo.Students(StudentID)
);
GO
CREATE INDEX IX_OTPRecords_Student ON dbo.OTPRecords(StudentID, IsUsed);
GO

/* =========================================================================
   Seed: default administrator
   Username: admin
   Password: Admin@123   <-- change immediately after first login
   Hash format: PBKDF2$iterations$saltBase64$hashBase64 (SHA256, 32-byte key)
   ========================================================================= */
INSERT INTO dbo.Admins (Username, PasswordHash, FullName, IsActive)
VALUES (
    N'admin',
    N'PBKDF2$100000$jaq1kzb7E8Qrnpv9AOjoxg==$dHiV2PI6pJZ7lXlg95X0YWIdecUKql8lr3LYexYc/70=',
    N'System Administrator',
    1
);
GO

PRINT 'STIVotingSystem database created successfully.';
GO
