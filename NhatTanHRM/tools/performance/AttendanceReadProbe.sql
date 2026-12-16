-- Read-only representative monthly punch predicate. No personnel identifiers are printed.
-- Exploratory smoke only: discovery is in this batch. For isolated logical reads and
-- old-index/automatic-plan comparison use WorkspaceTests --read-only-index-checks.
SET NOCOUNT ON;
DECLARE @employee int = (SELECT TOP (1) EmployeeId FROM dbo.AttendanceEvents
    WHERE EmployeeId IS NOT NULL AND OccurredAt IS NOT NULL AND Kind = 1
    GROUP BY EmployeeId ORDER BY COUNT_BIG(*) DESC, EmployeeId);
DECLARE @latest datetimeoffset = (SELECT MAX(OccurredAt) FROM dbo.AttendanceEvents WHERE EmployeeId = @employee AND Kind = 1);
DECLARE @from datetimeoffset = DATEFROMPARTS(YEAR(@latest), MONTH(@latest), 1);
DECLARE @until datetimeoffset = DATEADD(month, 1, @from);
SET STATISTICS IO ON;
SET STATISTICS TIME ON;
SELECT COUNT_BIG(*) AS MonthlyMappedPunchCount
FROM dbo.AttendanceEvents
WHERE EmployeeId = @employee AND Kind = 1 AND Status IN (2, 3)
    AND OccurredAt >= @from AND OccurredAt < @until
OPTION (RECOMPILE);
SET STATISTICS TIME OFF;
SET STATISTICS IO OFF;

GO
