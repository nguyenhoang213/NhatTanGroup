param([string]$Server = 'localhost')
$ErrorActionPreference = 'Stop'
# Read-only metadata. Never exports credentials, business rows, backup or database files.
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder['Data Source'] = $Server
$builder['Initial Catalog'] = 'HRM_DB'
$builder['Integrated Security'] = $true
$builder['Encrypt'] = $true
$builder['TrustServerCertificate'] = $true
$builder['Connect Timeout'] = 10
$connection = New-Object System.Data.SqlClient.SqlConnection $builder.ConnectionString
try {
    $connection.Open()
    $queries = [ordered]@{
        Server = @'
SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ProductVersion')) AS ProductVersion,
 CONVERT(nvarchar(128), SERVERPROPERTY('ProductLevel')) AS ProductLevel,
 CONVERT(nvarchar(128), SERVERPROPERTY('Edition')) AS Edition,
 CONVERT(int, SERVERPROPERTY('EngineEdition')) AS EngineEdition,
 CONVERT(nvarchar(128), SERVERPROPERTY('Collation')) AS ServerCollation;
'@
        Database = @'
SELECT name, compatibility_level, collation_name, recovery_model_desc, state_desc,
 is_encrypted, is_cdc_enabled, is_broker_enabled, is_published, is_merge_published,
 is_subscribed, containment_desc FROM sys.databases WHERE name = N'HRM_DB';
'@
        Storage = @'
SELECT type_desc, COUNT(*) AS FileCount,
 CONVERT(decimal(18,2), SUM(CONVERT(bigint,size)) * 8.0 / 1024) AS SizeMB
 FROM sys.database_files GROUP BY type_desc;
'@
        Compatibility = @'
SELECT
 (SELECT COUNT(*) FROM sys.tables WHERE is_filetable = 1) AS FileTables,
 (SELECT COUNT(*) FROM sys.database_files WHERE type = 2) AS FileStreamFiles,
 (SELECT COUNT(*) FROM sys.tables WHERE is_memory_optimized = 1) AS MemoryOptimizedTables,
 (SELECT COUNT(*) FROM sys.assemblies WHERE is_user_defined = 1) AS UserClrAssemblies,
 (SELECT COUNT(*) FROM sys.fulltext_indexes) AS FullTextIndexes,
 (SELECT COUNT(*) FROM sys.external_data_sources) AS ExternalDataSources,
 (SELECT COUNT(*) FROM sys.database_principals WHERE type IN ('U','G')) AS WindowsDatabasePrincipals,
 (SELECT COUNT(*) FROM sys.database_principals WHERE type = 'S' AND principal_id > 4) AS SqlDatabasePrincipals,
 (SELECT COUNT(*) FROM sys.triggers WHERE is_ms_shipped = 0) AS BusinessTriggers,
 (SELECT COUNT(*) FROM sys.sql_modules WHERE definition LIKE '%[A-Z]:\%') AS ModulesWithPossibleWindowsPaths;
'@
        PersistedSku = 'SELECT feature_name FROM sys.dm_db_persisted_sku_features;'
        Migrations = 'SELECT COUNT(*) AS HistoryCount, MAX(MigrationId) AS LatestMigration FROM dbo.__EFMigrationsHistory;'
    }
    $result = [ordered]@{}
    foreach ($entry in $queries.GetEnumerator()) {
        $command = $connection.CreateCommand()
        $command.CommandText = $entry.Value
        $command.CommandTimeout = 15
        $reader = $command.ExecuteReader()
        try {
            $rows = @()
            while ($reader.Read()) {
                $row = [ordered]@{}
                for ($index = 0; $index -lt $reader.FieldCount; $index++) {
                    $row[$reader.GetName($index)] = if ($reader.IsDBNull($index)) { $null } else { $reader.GetValue($index) }
                }
                $rows += [pscustomobject]$row
            }
            $result[$entry.Key] = $rows
        } finally { $reader.Dispose(); $command.Dispose() }
    }
    $result | ConvertTo-Json -Depth 6
} finally { $connection.Dispose() }
