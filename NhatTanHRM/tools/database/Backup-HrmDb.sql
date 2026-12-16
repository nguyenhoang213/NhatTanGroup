-- Run only after operator approval, before migrations, with the connection explicitly on HRM_DB.
-- COPY_ONLY protects the existing backup chain. VERIFYONLY is NOT a tested restore.
SET NOCOUNT ON;
IF DB_NAME()<>N'HRM_DB' THROW 51201,N'Backup requires HRM_DB.',1;
DECLARE @folder nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'));
IF NULLIF(@folder,N'') IS NULL THROW 51202,N'SQL Server has no configured backup directory.',1;
DECLARE @separator nvarchar(1)=CASE WHEN RIGHT(@folder,1) IN(N'\',N'/') THEN N'' ELSE N'\' END;
DECLARE @path nvarchar(4000)=@folder+@separator+N'HRM_DB_before_workspace_'+CONVERT(nvarchar(8),GETUTCDATE(),112)+N'_'+REPLACE(CONVERT(nvarchar(36),NEWID()),N'-',N'')+N'.bak';
BACKUP DATABASE [HRM_DB] TO DISK=@path WITH COPY_ONLY,CHECKSUM;
RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM;
SELECT @path AS BackupPath,CAST(1 AS bit) AS VerifyOnlyPassed,CAST(0 AS bit) AS RestoreTested,
    N'Chưa kiểm chứng phục hồi backup; không tạo database phục hồi kiểm thử.' AS Limitation;
