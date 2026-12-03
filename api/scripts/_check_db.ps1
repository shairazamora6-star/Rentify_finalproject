$connStr = "Server=YURICHIEE;Database=RentifyDB;Trusted_Connection=True;Encrypt=False;"
$sqlConn = New-Object System.Data.SqlClient.SqlConnection($connStr)
try {
    $sqlConn.Open()
    $cmd = $sqlConn.CreateCommand()

    # rentify_api tables
    $cmd.CommandText = @"
SELECT t.name FROM sys.tables t
JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = 'rentify_api'
ORDER BY t.name;
"@
    Write-Host "rentify_api tables:"
    $r = $cmd.ExecuteReader()
    while ($r.Read()) { Write-Host "  $($r[0])" }
    $r.Close()

    # dbo tables (sanity check)
    $cmd2 = $sqlConn.CreateCommand()
    $cmd2.CommandText = @"
SELECT name FROM sys.tables
WHERE schema_id = SCHEMA_ID('dbo')
ORDER BY name;
"@
    Write-Host ""
    Write-Host "dbo tables:"
    $r2 = $cmd2.ExecuteReader()
    while ($r2.Read()) { Write-Host "  $($r2[0])" }
    $r2.Close()

    # applied migrations
    $cmd3 = $sqlConn.CreateCommand()
    $cmd3.CommandText = "SELECT MigrationId FROM [rentify_api].[__EFMigrationsHistory] ORDER BY MigrationId"
    Write-Host ""
    Write-Host "applied migrations:"
    $r3 = $cmd3.ExecuteReader()
    while ($r3.Read()) { Write-Host "  $($r3[0])" }
    $r3.Close()

    # admin user check
    $cmd4 = $sqlConn.CreateCommand()
    $cmd4.CommandText = "SELECT COUNT(1) FROM [dbo].[users] WHERE [email]=N'admin@rentify.com'"
    $count = [int]$cmd4.ExecuteScalar()
    Write-Host ""
    Write-Host "existing admin rows: $count"
} finally { $sqlConn.Close() }
