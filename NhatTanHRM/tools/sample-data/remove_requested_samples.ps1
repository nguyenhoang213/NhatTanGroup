param([switch]$Apply)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$report = Get-Content -LiteralPath (Join-Path $repo 'artifacts/sample-data/created-20261213.json') -Raw -Encoding UTF8
$created = $report | ConvertFrom-Json
if ($created.Batch -ne 'TEST-20261213' -or $created.Database -ne 'HRM_DB') { throw 'Unexpected sample creation report.' }
$connection = New-Object System.Data.SqlClient.SqlConnection 'Server=localhost;Database=HRM_DB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=NhatTanHRM Requested Sample Removal'
$connection.Open()
$transaction = $connection.BeginTransaction([System.Data.IsolationLevel]::Serializable)
function Query([string]$sql) {
    $cmd = $connection.CreateCommand(); $cmd.Transaction = $transaction; $cmd.CommandTimeout = 60
    $cmd.CommandText = $sql
    if ($sql.Contains('@report')) {
        [void]$cmd.Parameters.Add('@report',[System.Data.SqlDbType]::NVarChar,-1); $cmd.Parameters['@report'].Value = $report
    }
    $adapter = New-Object System.Data.SqlClient.SqlDataAdapter $cmd
    $table = New-Object System.Data.DataTable
    [void]$adapter.Fill($table)
    return ,$table
}
try {
    [void](Query @'
CREATE TABLE #Targets (Entity nvarchar(100), Id int, Label nvarchar(255), TableName sysname NULL, KeyName sysname NULL);
CREATE TABLE #Refs(ChildTable sysname,ChildColumn sysname,ParentTable sysname,Rows bigint,DeleteAction nvarchar(60));
'@)
    [void](Query @'
IF DB_NAME()<>N'HRM_DB' OR NOT EXISTS(SELECT 1 FROM sys.dm_os_host_info WHERE host_platform=N'Windows') THROW 51000,'Unexpected source database.',1;
DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'NhatTanHRM.UserRequested.TestData.20261213',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000;
IF @r<0 THROW 51000,'Sample data operation is already active.',1;
INSERT #Targets(Entity,Id,Label)
SELECT Type,Id,Name FROM OPENJSON(@report,'$.Records') WITH(Type nvarchar(100),Id int,Name nvarchar(255)) WHERE Type<>'Department';
UPDATE #Targets SET TableName=CASE Entity
 WHEN 'ContractType' THEN 'ContractTypes' WHEN 'CandidateApplicant' THEN 'CandidateApplicants'
 WHEN 'EmployeeContract' THEN 'EmployeeContracts' WHEN 'WorkTask' THEN 'WorkTasks'
 WHEN 'NewsArticle' THEN 'NewsArticles' WHEN 'CompanyDocumentFolder' THEN 'CompanyDocumentFolders'
 WHEN 'CompanyDocument' THEN 'CompanyDocuments' END,
 KeyName=CASE Entity WHEN 'ContractType' THEN 'ContractTypeID' WHEN 'EmployeeContract' THEN 'ContractID' ELSE 'Id' END;
IF (SELECT COUNT(*) FROM #Targets)<>26 OR EXISTS(SELECT 1 FROM #Targets WHERE TableName IS NULL) THROW 51000,'Unexpected sample target list.',1;
IF EXISTS(SELECT 1 FROM #Targets t WHERE NOT EXISTS(SELECT 1 FROM AuditLogs a WHERE a.EntityName=t.Entity AND a.EntityID=CONVERT(nvarchar(20),t.Id) AND a.Action='CreateTestData' AND JSON_VALUE(a.NewValues,'$.Batch')='TEST-20261213')) THROW 51000,'Missing original sample creation audit.',1;
DECLARE @child sysname,@column sysname,@parent sysname,@pk sysname,@action nvarchar(60),@sql nvarchar(max);
DECLARE refs CURSOR LOCAL FAST_FORWARD FOR
 SELECT OBJECT_NAME(f.parent_object_id),c.name,OBJECT_NAME(f.referenced_object_id),rc.name,f.delete_referential_action_desc
 FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id=f.object_id
 JOIN sys.columns c ON c.object_id=k.parent_object_id AND c.column_id=k.parent_column_id
 JOIN sys.columns rc ON rc.object_id=k.referenced_object_id AND rc.column_id=k.referenced_column_id
 WHERE OBJECT_NAME(f.referenced_object_id) IN (SELECT TableName FROM #Targets);
OPEN refs; FETCH NEXT FROM refs INTO @child,@column,@parent,@pk,@action;
WHILE @@FETCH_STATUS=0 BEGIN
 SET @sql=N'INSERT #Refs SELECT @c,@col,@p,COUNT_BIG(*),@a FROM dbo.'+QUOTENAME(@child)+N' child JOIN #Targets t ON t.TableName=@p AND child.'+QUOTENAME(@column)+N'=t.Id';
 EXEC sys.sp_executesql @sql,N'@c sysname,@col sysname,@p sysname,@a nvarchar(60)',@child,@column,@parent,@action;
 FETCH NEXT FROM refs INTO @child,@column,@parent,@pk,@action;
END; CLOSE refs; DEALLOCATE refs;
'@)
    $references = Query 'SELECT * FROM #Refs WHERE Rows>0 ORDER BY ParentTable,ChildTable'
    $roots = Query @'
SELECT 'CandidateApplicant' Entity,c.Id,c.CandidateCode Code,c.FullName Label FROM CandidateApplicants c JOIN #Targets t ON t.Entity='CandidateApplicant' AND t.Id=c.Id
UNION ALL SELECT 'ContractType',c.ContractTypeID,c.ContractTypeCode,c.ContractTypeName FROM ContractTypes c JOIN #Targets t ON t.Entity='ContractType' AND t.Id=c.ContractTypeID
UNION ALL SELECT 'EmployeeContract',c.ContractID,c.ContractCode,c.ContractCode FROM EmployeeContracts c JOIN #Targets t ON t.Entity='EmployeeContract' AND t.Id=c.ContractID
UNION ALL SELECT 'WorkTask',c.Id,c.Code,c.Title FROM WorkTasks c JOIN #Targets t ON t.Entity='WorkTask' AND t.Id=c.Id
UNION ALL SELECT 'NewsArticle',c.Id,'',c.Title FROM NewsArticles c JOIN #Targets t ON t.Entity='NewsArticle' AND t.Id=c.Id
UNION ALL SELECT 'CompanyDocumentFolder',c.Id,'',c.Name FROM CompanyDocumentFolders c JOIN #Targets t ON t.Entity='CompanyDocumentFolder' AND t.Id=c.Id
UNION ALL SELECT 'CompanyDocument',c.Id,c.DocumentCode,c.Title FROM CompanyDocuments c JOIN #Targets t ON t.Entity='CompanyDocument' AND t.Id=c.Id
'@
    if ($roots.Rows.Count -ne 26) { throw 'Sample roots are missing; inspect database before retrying.' }
    foreach ($row in $roots.Rows) {
        $expected = @($created.Records | Where-Object { $_.Type -eq $row.Entity -and $_.Id -eq $row.Id })
        if ($expected.Count -ne 1 -or $expected[0].Name -cne $row.Label) { throw "Sample label was changed: $($row.Entity) $($row.Id)." }
    }
    $files = Query "SELECT v.Id,v.DocumentId,v.FileName,v.StoredName,v.Length FROM CompanyDocumentVersions v JOIN #Targets t ON t.Entity='CompanyDocument' AND t.Id=v.DocumentId ORDER BY v.Id"
    $before = Query @'
SELECT (SELECT COUNT(*) FROM Employees) Employees,(SELECT COUNT(*) FROM Branches) Branches,
 (SELECT COUNT(*) FROM Departments) Departments,(SELECT COUNT(*) FROM AspNetUsers) Accounts,
 (SELECT COUNT(*) FROM __EFMigrationsHistory) Migrations,(SELECT COUNT(*) FROM AuditLogs) AuditLogs
'@
    $references | Format-Table -AutoSize
    $before | Format-Table -AutoSize
    Write-Output "Confirmed sample roots: $($roots.Rows.Count); document files: $($files.Rows.Count). Departments are excluded."
    if (-not $Apply) { $transaction.Rollback(); return }
    # No unreviewed dependent business rows may be deleted by a cascade.
    $allowed = @('CandidateApplicantBranches','CandidateEducations','CompanyDocuments','CompanyDocumentVersions','EmployeeContracts','WorkTaskChecklists','WorkTaskHistories')
    foreach ($ref in $references.Rows) {
        if ($ref.ChildTable -notin $allowed) { throw "Dependent rows need review: $($ref.ChildTable) ($($ref.Rows))." }
    }
    if ($files.Rows.Count -ne 8) { throw 'Document versions changed since the sample run.' }
    $storage = [IO.Path]::GetFullPath($created.DocumentsStorage)
    $expectedStorage = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'NhatTanHRM/DevelopmentData/Documents'))
    if ($storage -ne $expectedStorage) { throw 'Unexpected sample document store.' }
    $paths = @()
    foreach ($file in $files.Rows) {
        if ($file.StoredName -notmatch '^[a-f0-9]{32}\.bin$') { throw 'Unexpected stored file name.' }
        $path = [IO.Path]::GetFullPath((Join-Path $storage $file.StoredName))
        if ([IO.Path]::GetDirectoryName($path) -ne $storage) { throw 'File is outside the sample store.' }
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -ne $file.Length) { throw 'Sample file missing or length changed.' }
        $paths += $path
    }
    $deleted = Query @'
IF EXISTS(SELECT 1 FROM CompanyDocuments d JOIN #Targets f ON f.Entity='CompanyDocumentFolder' AND f.Id=d.FolderId WHERE NOT EXISTS(SELECT 1 FROM #Targets t WHERE t.Entity='CompanyDocument' AND t.Id=d.Id)) THROW 51000,'A sample folder contains other documents.',1;
IF EXISTS(SELECT 1 FROM EmployeeContracts c JOIN #Targets f ON f.Entity='ContractType' AND f.Id=c.ContractTypeID WHERE NOT EXISTS(SELECT 1 FROM #Targets t WHERE t.Entity='EmployeeContract' AND t.Id=c.ContractID)) THROW 51000,'A sample contract type is used by another contract.',1;
IF EXISTS(SELECT 1 FROM CandidateApplicants c JOIN #Targets t ON t.Entity='CandidateApplicant' AND t.Id=c.Id WHERE c.AvatarFileName IS NOT NULL OR c.ResumeFileName IS NOT NULL) THROW 51000,'Candidate has added attachments.',1;
IF EXISTS(SELECT 1 FROM EmployeeContracts c JOIN #Targets t ON t.Entity='EmployeeContract' AND t.Id=c.ContractID WHERE c.FilePath IS NOT NULL) THROW 51000,'Contract has an added attachment.',1;
DECLARE @actor nvarchar(450)=(SELECT UserId FROM AuthV2SuperAdmin WHERE Slot=1);
INSERT AuditLogs(EntityName,EntityID,UserID,Action,Description,CreatedAt,OldValues)
SELECT Entity,CONVERT(nvarchar(20),Id),@actor,'DeleteTestData',N'TEST-20261213: xóa dữ liệu mẫu theo yêu cầu người dùng trước khi chuyển SQL lên VPS.',SYSUTCDATETIME(),
 (SELECT 'TEST-20261213' Batch,t.Label Label FOR JSON PATH,WITHOUT_ARRAY_WRAPPER) FROM #Targets t;
CREATE TABLE #Deleted(Entity nvarchar(100),Rows int);
DELETE v FROM CompanyDocumentVersions v JOIN #Targets t ON t.Entity='CompanyDocument' AND t.Id=v.DocumentId;
INSERT #Deleted VALUES('CompanyDocumentVersion',@@ROWCOUNT);
DELETE d FROM CompanyDocuments d JOIN #Targets t ON t.Entity='CompanyDocument' AND t.Id=d.Id;
INSERT #Deleted VALUES('CompanyDocument',@@ROWCOUNT);
DELETE f FROM CompanyDocumentFolders f JOIN #Targets t ON t.Entity='CompanyDocumentFolder' AND t.Id=f.Id;
INSERT #Deleted VALUES('CompanyDocumentFolder',@@ROWCOUNT);
DELETE c FROM EmployeeContracts c JOIN #Targets t ON t.Entity='EmployeeContract' AND t.Id=c.ContractID;
INSERT #Deleted VALUES('EmployeeContract',@@ROWCOUNT);
DELETE c FROM ContractTypes c JOIN #Targets t ON t.Entity='ContractType' AND t.Id=c.ContractTypeID;
INSERT #Deleted VALUES('ContractType',@@ROWCOUNT);
DELETE c FROM CandidateApplicants c JOIN #Targets t ON t.Entity='CandidateApplicant' AND t.Id=c.Id;
INSERT #Deleted VALUES('CandidateApplicant',@@ROWCOUNT);
DELETE w FROM WorkTasks w JOIN #Targets t ON t.Entity='WorkTask' AND t.Id=w.Id;
INSERT #Deleted VALUES('WorkTask',@@ROWCOUNT);
DELETE n FROM NewsArticles n JOIN #Targets t ON t.Entity='NewsArticle' AND t.Id=n.Id;
INSERT #Deleted VALUES('NewsArticle',@@ROWCOUNT);
SELECT * FROM #Deleted;
'@
    $after = Query @'
SELECT (SELECT COUNT(*) FROM Employees) Employees,(SELECT COUNT(*) FROM Branches) Branches,
 (SELECT COUNT(*) FROM Departments) Departments,(SELECT COUNT(*) FROM AspNetUsers) Accounts,
 (SELECT COUNT(*) FROM __EFMigrationsHistory) Migrations,(SELECT COUNT(*) FROM AuditLogs) AuditLogs
'@
    foreach ($column in @('Employees','Branches','Departments','Accounts','Migrations')) {
        if ($before.Rows[0][$column] -ne $after.Rows[0][$column]) { throw "Unexpected change to $column." }
    }
    if ($after.Rows[0].AuditLogs -ne $before.Rows[0].AuditLogs + 26) { throw 'Audit preservation check failed.' }
    $transaction.Commit()
    # Exact files only, after the database transaction commits. Never delete a directory.
    foreach ($path in $paths) { Remove-Item -LiteralPath $path -Force }
    $result = [ordered]@{ Batch=$created.Batch; Database='HRM_DB'; RemovedAtUtc=[DateTime]::UtcNow.ToString('o'); Deleted=@($deleted.Rows | ForEach-Object { @{Entity=$_.Entity; Rows=$_.Rows} }); FilesDeleted=$paths.Count; PreservedDepartments=@($created.Departments); Employees=$after.Rows[0].Employees; Branches=$after.Rows[0].Branches; Accounts=$after.Rows[0].Accounts; MigrationCount=$after.Rows[0].Migrations; AuditHistoryPreserved=$true }
    $json = $result | ConvertTo-Json -Depth 8
    [IO.File]::WriteAllText((Join-Path $repo 'artifacts/sample-data/removed-20261213.json'),$json,(New-Object Text.UTF8Encoding($false)))
    Write-Output $json
} catch {
    if ($transaction.Connection) { $transaction.Rollback() }
    throw
} finally { $connection.Dispose() }
