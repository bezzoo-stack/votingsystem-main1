-- Approved additive soft-deletion migration. Back up the intended database first.
-- No existing records are updated, deleted or backfilled. No cascade or original
-- archive/election/ballot protection trigger is changed. Safe to re-run.
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.ElectionArchives',N'U') IS NULL
        THROW 51000, 'Install the reviewed election archive migration first.', 1;

    IF OBJECT_ID(N'dbo.ElectionArchiveDeletions',N'U') IS NULL
        CREATE TABLE dbo.ElectionArchiveDeletions
        (
            ElectionID INT NOT NULL CONSTRAINT PK_ElectionArchiveDeletions PRIMARY KEY,
            DeletedAtUtc DATETIME2 NOT NULL
                CONSTRAINT DF_ElectionArchiveDeletions_DeletedAtUtc DEFAULT SYSUTCDATETIME(),
            DeletedByAdminID INT NOT NULL,
            DeletedByUsername NVARCHAR(100) NOT NULL,
            DeletedByName NVARCHAR(300) NOT NULL,
            CONSTRAINT FK_ElectionArchiveDeletions_Archive FOREIGN KEY (ElectionID)
                REFERENCES dbo.ElectionArchives(ElectionID),
            CONSTRAINT FK_ElectionArchiveDeletions_Admin FOREIGN KEY (DeletedByAdminID)
                REFERENCES dbo.Admins(AdminID)
        );

    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionArchiveDeletions_AppendOnly
        ON dbo.ElectionArchiveDeletions INSTEAD OF UPDATE, DELETE AS
        BEGIN
            THROW 51000, ''Archive deletion audit records are append-only.'', 1;
        END');
    EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_ElectionArchiveDeletions_ClosedOnly
        ON dbo.ElectionArchiveDeletions AFTER INSERT AS
        BEGIN
            SET NOCOUNT ON;
            IF EXISTS (SELECT 1 FROM inserted i
                LEFT JOIN dbo.Elections e ON e.ElectionID=i.ElectionID
                LEFT JOIN dbo.ElectionArchives a ON a.ElectionID=i.ElectionID
                WHERE e.ElectionID IS NULL OR a.ElectionID IS NULL
                   OR e.Status<>''Closed'' OR a.FinalStatus<>''Closed'')
                THROW 51000, ''Only closed, archived elections may be soft-deleted.'', 1;
            IF EXISTS (SELECT 1 FROM inserted i LEFT JOIN dbo.Admins a ON a.AdminID=i.DeletedByAdminID
                WHERE a.AdminID IS NULL OR a.IsActive<>1 OR a.Username<>i.DeletedByUsername
                   OR a.FullName<>i.DeletedByName)
                THROW 51000, ''A current active administrator identity is required.'', 1;
        END');
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
