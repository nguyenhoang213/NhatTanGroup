-- Scoped operator repair: retire MCCTEST 22 in favour of existing MCCTEST 23.
-- Default is a complete transactional dry run. No templates or event payloads are output.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 15000;
SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;
DECLARE @Apply bit = 0;
BEGIN TRANSACTION;
DECLARE @lock int;
EXEC @lock=sys.sp_getapplock @Resource='Biometrics.DeviceCommand.22',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'Old device busy.',1;
EXEC @lock=sys.sp_getapplock @Resource='Biometrics.DeviceCommand.23',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000;
IF @lock<0 THROW 51000,'New device busy.',1;
IF NOT EXISTS(SELECT 1 FROM AttendanceDevices WITH(UPDLOCK,HOLDLOCK) WHERE Id=22 AND Name='MCCTEST' AND IsActive=0 AND IsRegistered=0 AND IsupDeviceId IS NULL)
 THROW 51000,'Unexpected old device.',1;
IF NOT EXISTS(SELECT 1 FROM AttendanceDevices WITH(UPDLOCK,HOLDLOCK) WHERE Id=23 AND Name='MCCTEST' AND IsActive=1 AND IsRegistered=1 AND IsupDeviceId='MCCTEST2')
 THROW 51000,'Unexpected destination device.',1;
IF EXISTS(SELECT 1 FROM BiometricOperations WITH(UPDLOCK,HOLDLOCK) WHERE DeviceId IN(22,23) AND (State IN('Running','BatchRunning') OR LeaseDeviceId IS NOT NULL))
 THROW 51000,'Device has an active operation; retry after it finishes.',1;
IF EXISTS(SELECT 1 FROM AttendanceDeviceEmployeeMappings a JOIN AttendanceDeviceEmployeeMappings b ON b.DeviceId=23 AND (b.EmployeeId=a.EmployeeId OR b.NumericId=a.NumericId) WHERE a.DeviceId=22 AND (a.EmployeeId<>b.EmployeeId OR a.NumericId<>b.NumericId OR a.DeviceEmployeeCode<>b.DeviceEmployeeCode))
 THROW 51000,'Employee mapping conflict.',1;
IF EXISTS(SELECT 1 FROM BiometricDeviceSyncs a JOIN BiometricDeviceSyncs b ON b.DeviceId=23 AND b.TemplateId=a.TemplateId WHERE a.DeviceId=22 AND a.DeviceEmployeeCode<>b.DeviceEmployeeCode)
 THROW 51000,'Biometric mapping conflict.',1;
IF EXISTS(SELECT 1 FROM AttendanceCardDeviceSyncs WHERE DeviceId=22)
 THROW 51000,'Unexpected old card mappings; review before merging.',1;
DECLARE @changes TABLE(EntityName nvarchar(100),EntityID nvarchar(100),OldValues nvarchar(max),NewValues nvarchar(max));
INSERT @changes
SELECT 'AttendanceDeviceEmployeeMapping',CONVERT(nvarchar(100),a.Id),
 (SELECT a.Id,a.DeviceId,a.EmployeeId,a.DeviceEmployeeCode,a.State FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT 23 DeviceId,b.Id MergedIntoId FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)
FROM AttendanceDeviceEmployeeMappings a LEFT JOIN AttendanceDeviceEmployeeMappings b ON b.DeviceId=23 AND b.EmployeeId=a.EmployeeId WHERE a.DeviceId=22;
DELETE a FROM AttendanceDeviceEmployeeMappings a JOIN AttendanceDeviceEmployeeMappings b ON b.DeviceId=23 AND b.EmployeeId=a.EmployeeId WHERE a.DeviceId=22;
UPDATE AttendanceDeviceEmployeeMappings SET DeviceId=23 WHERE DeviceId=22;

INSERT @changes
SELECT 'BiometricDeviceSync',CONVERT(nvarchar(100),a.Id),
 (SELECT a.Id,a.DeviceId,a.TemplateId,a.State,a.Revision FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 (SELECT 23 DeviceId,b.Id MergedIntoId,b.State DestinationState FOR JSON PATH,WITHOUT_ARRAY_WRAPPER)
FROM BiometricDeviceSyncs a LEFT JOIN BiometricDeviceSyncs b ON b.DeviceId=23 AND b.TemplateId=a.TemplateId WHERE a.DeviceId=22;
-- Current device acknowledgements take precedence; never transplant verified bytes.
DELETE a FROM BiometricDeviceSyncs a JOIN BiometricDeviceSyncs b ON b.DeviceId=23 AND b.TemplateId=a.TemplateId WHERE a.DeviceId=22;
UPDATE BiometricDeviceSyncs SET DeviceId=23,State='VerificationRequired',VerifiedAt=NULL,EncryptedVerifiedTemplate=NULL,
 Message=N'Chuyển liên kết từ MCCTEST 22 sang 23 theo yêu cầu vận hành; cần xác minh lại trên máy mới.' WHERE DeviceId=22;

INSERT @changes
SELECT 'EmployeeBiometricTemplate',CONVERT(nvarchar(100),Id),
 (SELECT Id,SourceDeviceId,EmployeeId,FingerSlot FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),N'{"sourceDeviceId":23}'
FROM EmployeeBiometricTemplates WHERE SourceDeviceId=22;
UPDATE EmployeeBiometricTemplates SET SourceDeviceId=23 WHERE SourceDeviceId=22;

SELECT o.Id,o.ParentOperationId,o.DeviceId,o.State,o.EmployeeId,o.FingerSlot,o.Kind INTO #pending
FROM BiometricOperations o WITH(UPDLOCK,HOLDLOCK)
WHERE o.DeviceId=22 AND o.State IN('Queued','WaitingForDevice','VerificationRequired','OverwriteConfirmationRequired');
IF EXISTS(SELECT 1 FROM #pending p JOIN BiometricOperations o ON o.Id=p.Id WHERE o.NativeMutationStarted=1)
 THROW 51000,'A pending command already started a native mutation.',1;
IF EXISTS(SELECT 1 FROM #pending p LEFT JOIN AttendanceDeviceEmployeeMappings m ON m.DeviceId=23 AND m.EmployeeId=p.EmployeeId WHERE m.Id IS NULL)
 THROW 51000,'Missing destination employee mapping.',1;
INSERT @changes
SELECT 'BiometricOperation',CONVERT(nvarchar(100),Id),
 (SELECT p.Id,p.ParentOperationId,p.DeviceId,p.State,p.EmployeeId,p.FingerSlot,p.Kind FOR JSON PATH,WITHOUT_ARRAY_WRAPPER),
 N'{"deviceId":23,"reason":"Operator-requested device consolidation; overwrite confirmation remains required"}' FROM #pending p;
-- A parent may already have a completed child at 23. Keep both histories without a duplicate unique key.
UPDATE o SET ParentOperationId=NULL FROM BiometricOperations o JOIN #pending p ON p.Id=o.Id
WHERE EXISTS(SELECT 1 FROM BiometricOperations n WHERE n.DeviceId=23 AND n.ParentOperationId=o.ParentOperationId AND n.Kind=o.Kind);
UPDATE o SET DeviceId=23,DeviceEmployeeCode=m.DeviceEmployeeCode,
 State=CASE WHEN o.State='WaitingForDevice' THEN 'Queued' ELSE o.State END,
 NextAttemptAt=SYSDATETIMEOFFSET(),UpdatedAt=SYSDATETIMEOFFSET(),
 Message=N'Chuyển yêu cầu từ MCCTEST 22 sang 23 theo chỉ đạo vận hành; Worker vẫn kiểm tra quyền và đúng mẫu trước khi xử lý.'
FROM BiometricOperations o JOIN #pending p ON p.Id=o.Id JOIN AttendanceDeviceEmployeeMappings m ON m.DeviceId=23 AND m.EmployeeId=o.EmployeeId;
INSERT BiometricAudits(OperationId,EmployeeId,DeviceId,FingerSlot,ActorUserId,Action,State,Message,At)
SELECT o.Id,o.EmployeeId,23,o.FingerSlot,'production-operator','DeviceRedirect',o.State,
 N'Người vận hành yêu cầu chuyển MCCTEST cũ 22 sang máy mới 23; lưu nguyên nhật ký và lượt chấm quá khứ.',SYSDATETIMEOFFSET()
FROM BiometricOperations o JOIN #pending p ON p.Id=o.Id;

IF EXISTS(SELECT 1 FROM BiometricDeviceCapabilities WHERE DeviceId=22)
 INSERT @changes VALUES('BiometricDeviceCapability','22',N'{"deviceId":22}',N'{"useCurrentCapabilityFrom":23}');
DELETE FROM BiometricDeviceCapabilities WHERE DeviceId=22;
INSERT AuditLogs(UserID,UserName,Action,EntityName,EntityID,OldValues,NewValues,Description,CreatedAt)
SELECT NULL,N'Vận hành Production','DeviceRedirect',EntityName,EntityID,OldValues,NewValues,
 N'Theo yêu cầu người dùng: hợp nhất MCCTEST 22 sang 23, giữ lịch sử; không chuyển xác nhận ghi đè sang tự động.',GETUTCDATE() FROM @changes;
SELECT @Apply ApplyChanges,EntityName,COUNT(*) RowsChanged FROM @changes GROUP BY EntityName;
IF EXISTS(SELECT 1 FROM AttendanceDeviceEmployeeMappings WHERE DeviceId=22) OR
 EXISTS(SELECT 1 FROM BiometricDeviceSyncs WHERE DeviceId=22) OR
 EXISTS(SELECT 1 FROM EmployeeBiometricTemplates WHERE SourceDeviceId=22) OR
 EXISTS(SELECT 1 FROM BiometricOperations WHERE DeviceId=22 AND State IN('Queued','WaitingForDevice','VerificationRequired','OverwriteConfirmationRequired'))
 THROW 51000,'Live references remain.',1;
IF @Apply=1 COMMIT; ELSE ROLLBACK;
GO
