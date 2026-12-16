-- Read-only inventory. No business content, credentials, DDL or DML.
SET NOCOUNT ON;
SET LOCK_TIMEOUT 10000;
IF DB_NAME()<>N'HRM_DB' THROW 51200,N'Preflight requires HRM_DB.',1;
SELECT CONVERT(nvarchar(128),@@SERVERNAME) AS ServerName,DB_NAME() AS DatabaseName,SYSUTCDATETIME() AS CapturedAtUtc;
SELECT COUNT(*) AS AppliedHistoryRows,MAX(MigrationId) AS LatestMigration FROM dbo.__EFMigrationsHistory;
SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT COUNT_BIG(*) AS TaskCount,SUM(CASE WHEN IsArchived=1 THEN 1 ELSE 0 END) AS ArchivedTaskCount FROM dbo.WorkTasks;
SELECT COUNT_BIG(*) AS PersonalGroups FROM dbo.WorkPersonalGroups;
SELECT COUNT_BIG(*) AS PersonalLinks FROM dbo.WorkPersonalGroupTasks;
SELECT COUNT_BIG(*) AS TaskHistoryRows FROM dbo.WorkTaskHistories;
SELECT COUNT_BIG(*) AS ReviewRows,
    COALESCE(SUM(CASE WHEN Rating IS NOT NULL AND (Rating<1 OR Rating>5) THEN 1 ELSE 0 END),0) AS InvalidRatings,
    COALESCE(SUM(CASE WHEN ReviewedByEmployeeId=SubmittedByEmployeeId THEN 1 ELSE 0 END),0) AS SelfReviewedRows
  FROM dbo.WorkTaskReviews;
SELECT COUNT_BIG(*) AS OrphanParents FROM dbo.WorkTasks t LEFT JOIN dbo.WorkTasks p ON p.Id=t.ParentTaskId WHERE t.ParentTaskId IS NOT NULL AND p.Id IS NULL;
SELECT COUNT(*) AS CurrentPermissionRows,COALESCE(SUM(CASE WHEN Id BETWEEN 149 AND 174 THEN 1 ELSE 0 END),0) AS WorkspacePermissionRows FROM dbo.AuthV2Permissions;
SELECT COUNT_BIG(*) AS ExistingDefaults FROM dbo.DefaultPermissions;
SELECT COUNT_BIG(*) AS ExistingRoleGrants FROM dbo.AuthV2RoleGrants;
SELECT COUNT_BIG(*) AS ExistingUserOverrides FROM dbo.AuthV2UserOverrides;
SELECT COUNT_BIG(*) AS AuditRows FROM dbo.AuthV2AuditLogs;
SELECT name,OBJECT_NAME(parent_id) AS ParentTable,is_disabled FROM sys.triggers WHERE is_ms_shipped=0 ORDER BY name;
SELECT RequestTypeCode,Status,COUNT_BIG(*) AS Instances FROM dbo.ApprovalInstances GROUP BY RequestTypeCode,Status ORDER BY RequestTypeCode,Status;
SELECT COUNT_BIG(*) AS LegacyWorkRequests FROM dbo.WorkRequests r WHERE NOT EXISTS(SELECT 1 FROM dbo.ApprovalInstances i WHERE i.WorkRequestId=r.Id);
SELECT COUNT_BIG(*) AS LegacyProfileRequests FROM dbo.EmployeeChangeRequests r WHERE NOT EXISTS(SELECT 1 FROM dbo.ApprovalInstances i WHERE i.EmployeeChangeRequestId=r.RequestID);
