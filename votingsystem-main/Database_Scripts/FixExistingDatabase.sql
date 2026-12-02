-- ============================================================================
-- STIVotingSystem - NON-DESTRUCTIVE repair / seed script
-- ----------------------------------------------------------------------------
-- Purpose : Align the EXISTING STIVotingSystem database with the web app
--           WITHOUT dropping tables, resetting the database or deleting any
--           existing records. Every statement is guarded, so it is safe to
--           re-run.
--
-- It will ONLY fill in missing demo data:
--   * 5 student accounts (id 2024-0001 .. 2024-0005, password Student@123)
--   * council positions, one open election, election<->position mapping and
--     demo candidates (only when those tables are currently empty)
--
-- The existing "admin" account is left untouched. The application code now
-- understands both password-hash formats, so the current admin hash keeps
-- working.
--
-- Run in SSMS connected to the default instance (localhost), or:
--   sqlcmd -S localhost -E -C -i "Database_Scripts\FixExistingDatabase.sql"
-- ============================================================================

USE STIVotingSystem;
GO

SET NOCOUNT ON;
GO

-- ============================ STUDENTS ======================================
-- Insert each seed student only if that StudentID does not already exist.
INSERT INTO dbo.Students (StudentID, FullName, PasswordHash, Program, YearLevel, Email, IsActive)
SELECT v.StudentID, v.FullName, v.PasswordHash, v.Program, v.YearLevel, v.Email, 1
FROM (VALUES
    (N'2024-0001', N'Juan Dela Cruz',  N'20000$L2XveIFLbZgd7n9QM/WQMA==$3uulk11dpGip5W8fD93g69qVmzYfeX/IBv66bsD2Pjg=', N'BSIT', N'2nd Year', N'juan.delacruz@sti.edu.ph'),
    (N'2024-0002', N'Maria Santos',    N'20000$g4acIvYw0NUsG8ecvHcqMA==$hOGk2o0Vk+e8m48e3vB4rA6OKOur4PoFMOZh51J/AJc=', N'BSIT', N'2nd Year', N'maria.santos@sti.edu.ph'),
    (N'2024-0003', N'Pedro Reyes',     N'20000$aZSz93n5bglpux7AUYI7Mw==$FuPNbp+enWXlHc8DkpuPPwygcwak6dtuRwfhIuCZr+Y=', N'BSIT', N'3rd Year', N'pedro.reyes@sti.edu.ph'),
    (N'2024-0004', N'Ana Garcia',      N'20000$bMWMVCANtJpXbzZfUXmb8w==$eyh1Ex5NvOYOh6eM9egdERgW48q/PyT1K7efikYH3Ls=', N'BSHM', N'1st Year', N'ana.garcia@sti.edu.ph'),
    (N'2024-0005', N'Carlos Mendoza',  N'20000$G6IKsn2k5WuyOr00EIKTRQ==$yfmtgIbG4M9FNUWf4FCH/oVhE90mw1I2rT7K12MNplw=', N'BSCS', N'4th Year', N'carlos.mendoza@sti.edu.ph')
) AS v (StudentID, FullName, PasswordHash, Program, YearLevel, Email)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Students s WHERE s.StudentID = v.StudentID);
GO

-- ============================ POSITIONS =====================================
IF NOT EXISTS (SELECT 1 FROM dbo.Positions)
BEGIN
    INSERT INTO dbo.Positions (PositionName, MaxVotes, SortOrder, IsActive) VALUES
    (N'President', 1, 1, 1),
    (N'Vice President', 1, 2, 1),
    (N'Secretary', 1, 3, 1),
    (N'Treasurer', 1, 4, 1),
    (N'Auditor', 1, 5, 1),
    (N'PIO', 1, 6, 1),
    (N'Representative', 2, 7, 1);
    PRINT N'Seeded positions.';
END
ELSE
    PRINT N'Positions already present - skipped.';
GO

-- ============================ ELECTION ======================================
DECLARE @ElectionID INT;

IF NOT EXISTS (SELECT 1 FROM dbo.Elections)
BEGIN
    INSERT INTO dbo.Elections (ElectionTitle, StartDateTime, EndDateTime, Status, ResultReleaseRule, IsActive)
    VALUES (N'STI Student Council Election AY 2026-2027', '2026-09-15 08:00:00', '2026-09-30 17:00:00', N'Open', N'AfterClose', 1);

    SET @ElectionID = SCOPE_IDENTITY();

    INSERT INTO dbo.ElectionPositions (ElectionID, PositionID)
    SELECT @ElectionID, PositionID FROM dbo.Positions WHERE IsActive = 1;

    PRINT N'Seeded election and election/position mapping.';
END
ELSE
BEGIN
    SELECT TOP 1 @ElectionID = ElectionID FROM dbo.Elections ORDER BY ElectionID;
    PRINT N'Elections already present - skipped.';
END
GO

-- ============================ CANDIDATES ====================================
IF NOT EXISTS (SELECT 1 FROM dbo.Candidates)
BEGIN
    DECLARE @ElectionID INT;
    SELECT TOP 1 @ElectionID = ElectionID FROM dbo.Elections ORDER BY ElectionID;

    IF @ElectionID IS NOT NULL
    BEGIN
        DECLARE @President INT, @VicePresident INT, @Secretary INT, @Treasurer INT,
                @Auditor INT, @PIO INT, @Representative INT;

        SELECT @President      = MAX(CASE WHEN PositionName = N'President'      THEN PositionID END),
               @VicePresident  = MAX(CASE WHEN PositionName = N'Vice President' THEN PositionID END),
               @Secretary      = MAX(CASE WHEN PositionName = N'Secretary'      THEN PositionID END),
               @Treasurer      = MAX(CASE WHEN PositionName = N'Treasurer'      THEN PositionID END),
               @Auditor        = MAX(CASE WHEN PositionName = N'Auditor'        THEN PositionID END),
               @PIO            = MAX(CASE WHEN PositionName = N'PIO'            THEN PositionID END),
               @Representative = MAX(CASE WHEN PositionName = N'Representative' THEN PositionID END)
        FROM dbo.Positions;

        INSERT INTO dbo.Candidates (ElectionID, PositionID, CandidateName, Program, YearLevel, PartyName, Platform, IsActive, SortOrder) VALUES
        (@ElectionID, @President, N'Candidate A', N'BSIT', N'4th Year', N'Party of Progress', N'Transparent governance and improved campus facilities.', 1, 1),
        (@ElectionID, @President, N'Candidate B', N'BSCS', N'4th Year', N'Unity Party',       N'Student-first programs and academic support.', 1, 2),
        (@ElectionID, @President, N'Candidate C', N'BSHM', N'3rd Year', N'Future Alliance',   N'Collaboration across all programs.', 1, 3),
        (@ElectionID, @VicePresident, N'Candidate D', N'BSIT', N'3rd Year', N'Party of Progress', N'Strong student representation in college councils.', 1, 1),
        (@ElectionID, @VicePresident, N'Candidate E', N'BSIT', N'4th Year', N'Unity Party',       N'Leadership training for student officers.', 1, 2),
        (@ElectionID, @Secretary, N'Candidate F', N'BSHM', N'2nd Year', N'Party of Progress', N'Accurate and transparent documentation.', 1, 1),
        (@ElectionID, @Secretary, N'Candidate G', N'BSCS', N'3rd Year', N'Unity Party',       N'Efficient communication among officers.', 1, 2),
        (@ElectionID, @Secretary, N'Candidate H', N'BSIT', N'2nd Year', N'Future Alliance',   N'Digital record-keeping initiatives.', 1, 3),
        (@ElectionID, @Treasurer, N'Candidate I', N'BSIT', N'3rd Year', N'Unity Party',       N'Honest management of student funds.', 1, 1),
        (@ElectionID, @Treasurer, N'Candidate J', N'BSCS', N'4th Year', N'Party of Progress', N'Clear financial reports for all students.', 1, 2),
        (@ElectionID, @Auditor, N'Candidate K', N'BSCS', N'3rd Year', N'Unity Party',       N'Regular audits of council spending.', 1, 1),
        (@ElectionID, @Auditor, N'Candidate L', N'BSHM', N'2nd Year', N'Future Alliance',   N'Transparency in financial audits.', 1, 2),
        (@ElectionID, @PIO, N'Candidate M', N'BSIT', N'2nd Year', N'Party of Progress', N'Fresh content for student publications.', 1, 1),
        (@ElectionID, @PIO, N'Candidate N', N'BSCS', N'3rd Year', N'Unity Party',       N'Social media engagement for events.', 1, 2),
        (@ElectionID, @Representative, N'Candidate O', N'BSIT', N'2nd Year', N'Unity Party',       N'Voice of BSIT students.', 1, 1),
        (@ElectionID, @Representative, N'Candidate P', N'BSHM', N'1st Year', N'Party of Progress', N'Voice of BSHM students.', 1, 2),
        (@ElectionID, @Representative, N'Candidate Q', N'BSCS', N'3rd Year', N'Future Alliance',   N'Voice of CS students in the council.', 1, 3),
        (@ElectionID, @Representative, N'Candidate R', N'BSIT', N'4th Year', N'Unity Party',       N'Representative for graduating students.', 1, 4);

        PRINT N'Seeded demo candidates.';
    END
END
ELSE
    PRINT N'Candidates already present - skipped.';
GO

PRINT N'STIVotingSystem repair script completed. Existing data was preserved.';
GO
