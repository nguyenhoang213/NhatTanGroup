using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace NhatTanHRM.Migrations;
// Archive first, verify counts/checksums, then remove inactive authorization storage atomically.
public partial class LegacyAuthorizationCleanup : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
            migrationBuilder.Sql("""
IF TRY_CONVERT(uniqueidentifier,SESSION_CONTEXT(N'AuthorizationV2.CleanupPermit')) IS NULL
 THROW 51190,'Verified in-memory cleanup permit required; plain database update is blocked.',1;
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2AuditLogs WHERE EntityKey=N'RuntimeBundle' AND JSON_VALUE(AfterJson,'$.Bundle')=N'AuthorizationV2')
 THROW 51191,'An activated V2 journal is required.',1;
IF EXISTS(SELECT 1 FROM dbo.AspNetUsers u WHERE (SELECT COUNT(*) FROM dbo.AspNetUserRoles ur WHERE ur.UserId=u.Id)<>1)
 THROW 51192,'Exactly one role per account is required.',1;
IF (SELECT COUNT(*) FROM dbo.AuthV2SuperAdmin)<>1 OR
 (SELECT COUNT(*) FROM dbo.AspNetUserRoles ur JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'SUPERADMIN')<>1
 THROW 51193,'SuperAdmin singleton invalid.',1;
IF EXISTS(SELECT 1 FROM dbo.AspNetUsers u WHERE NOT EXISTS(SELECT 1 FROM dbo.AuthV2SuperAdmin s WHERE s.UserId=u.Id)
 AND NOT EXISTS(SELECT 1 FROM dbo.AuthV2UserScopes s WHERE s.UserId=u.Id))
 THROW 51194,'Account scope is missing.',1;

IF EXISTS(SELECT 1 FROM sys.foreign_keys fk JOIN sys.tables t ON t.object_id=fk.referenced_object_id
 JOIN sys.tables p ON p.object_id=fk.parent_object_id WHERE t.name IN (N'PermissionAuditLogs',N'RoleDataScopeBranches',N'RolePermissions',N'UserDataScopeBranches',N'UserPermissions',N'RoleDataScopes',N'UserDataScopes',N'Permissions') AND p.name NOT IN (N'PermissionAuditLogs',N'RoleDataScopeBranches',N'RolePermissions',N'UserDataScopeBranches',N'UserPermissions',N'RoleDataScopes',N'UserDataScopes',N'Permissions'))
 THROW 51195,'External foreign key still references a retired authorization table.',1;
IF EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d JOIN sys.tables t ON t.object_id=d.referenced_id
 JOIN sys.objects o ON o.object_id=d.referencing_id WHERE t.name IN (N'PermissionAuditLogs',N'RoleDataScopeBranches',N'RolePermissions',N'UserDataScopeBranches',N'UserPermissions',N'RoleDataScopes',N'UserDataScopes',N'Permissions')
 AND o.parent_object_id NOT IN(SELECT object_id FROM sys.tables WHERE name IN (N'PermissionAuditLogs',N'RoleDataScopeBranches',N'RolePermissions',N'UserDataScopeBranches',N'UserPermissions',N'RoleDataScopes',N'UserDataScopes',N'Permissions')) AND o.type IN ('V','P','FN','IF','TF','TR'))
 THROW 51196,'SQL module still references a retired authorization table.',1;
""");
            migrationBuilder.CreateTable(
                name: "AuthV2LegacyArchives",
                columns: table => new
                {
                    SourceTable = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RowCount = table.Column<long>(type: "bigint", nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PayloadSha256 = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2LegacyArchives", x => x.SourceTable);
                });

            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[PermissionAuditLogs] ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[PermissionAuditLogs]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'PermissionAuditLogs',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'PermissionAuditLogs' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[RoleDataScopeBranches] ORDER BY [RoleId],[BranchId] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[RoleDataScopeBranches]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'RoleDataScopeBranches',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'RoleDataScopeBranches' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[RolePermissions] ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[RolePermissions]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'RolePermissions',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'RolePermissions' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[UserDataScopeBranches] ORDER BY [UserId],[BranchId] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[UserDataScopeBranches]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'UserDataScopeBranches',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'UserDataScopeBranches' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[UserPermissions] ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[UserPermissions]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'UserPermissions',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'UserPermissions' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[RoleDataScopes] ORDER BY [RoleId] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[RoleDataScopes]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'RoleDataScopes',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'RoleDataScopes' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[UserDataScopes] ORDER BY [UserId] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[UserDataScopes]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'UserDataScopes',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'UserDataScopes' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[Permissions] ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[Permissions]);
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'Permissions',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'Permissions' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[AspNetUserClaims] WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured') ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[AspNetUserClaims] WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured'));
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'AspNetUserClaims:LegacyModule',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'AspNetUserClaims:LegacyModule' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.Sql("""
DECLARE @payload nvarchar(max)=(SELECT * FROM dbo.[AspNetRoleClaims] WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured') ORDER BY [Id] FOR JSON PATH,INCLUDE_NULL_VALUES);
DECLARE @count bigint=(SELECT COUNT_BIG(*) FROM dbo.[AspNetRoleClaims] WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured'));
SET @payload=COALESCE(@payload,N'[]');
IF ISJSON(@payload)<>1 OR (SELECT COUNT_BIG(*) FROM OPENJSON(@payload))<>@count
 THROW 51197,'Archive JSON/count validation failed.',1;
INSERT INTO dbo.AuthV2LegacyArchives(SourceTable,[RowCount],PayloadJson,PayloadSha256,CapturedAtUtc)
 VALUES(N'AspNetRoleClaims:LegacyModule',@count,@payload,HASHBYTES('SHA2_256',CONVERT(varbinary(max),@payload)),SYSUTCDATETIME());
IF NOT EXISTS(SELECT 1 FROM dbo.AuthV2LegacyArchives WHERE SourceTable=N'AspNetRoleClaims:LegacyModule' AND [RowCount]=@count
 AND PayloadSha256=HASHBYTES('SHA2_256',CONVERT(varbinary(max),PayloadJson)))
 THROW 51198,'Archive persisted checksum mismatch.',1;
""");
            migrationBuilder.DropTable(name: "PermissionAuditLogs");
            migrationBuilder.DropTable(name: "RoleDataScopeBranches");
            migrationBuilder.DropTable(name: "RolePermissions");
            migrationBuilder.DropTable(name: "UserDataScopeBranches");
            migrationBuilder.DropTable(name: "UserPermissions");
            migrationBuilder.DropTable(name: "RoleDataScopes");
            migrationBuilder.DropTable(name: "UserDataScopes");
            migrationBuilder.DropTable(name: "Permissions");
            migrationBuilder.Sql("""
DELETE FROM dbo.AspNetUserClaims WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured');
DELETE FROM dbo.AspNetRoleClaims WHERE ClaimType IN (N'QuanLyNhanSu.Module',N'QuanLyNhanSu.ModuleAccessConfigured');
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.AspNetUserRoles') AND name=N'UX_AuthV2_OneRole')
 CREATE UNIQUE INDEX UX_AuthV2_OneRole ON dbo.AspNetUserRoles(UserId);
""");
            migrationBuilder.Sql("""
EXEC(N'CREATE OR ALTER TRIGGER dbo.TR_AuthV2LegacyArchives_Immutable ON dbo.AuthV2LegacyArchives
AFTER INSERT,UPDATE,DELETE AS BEGIN SET NOCOUNT ON; THROW 51199, ''Authorization legacy archives are immutable.'',1; END');
""");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new System.NotSupportedException("Cleanup is retention-preserving and forward-only. Export the immutable archive or restore a backup into a separate database; never restore over business transactions.");
    }
}
