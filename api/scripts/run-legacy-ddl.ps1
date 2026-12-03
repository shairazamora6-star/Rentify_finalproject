# Legacy DDL executor for RentifyDB dbo schema
$connStr = "Server=YURICHIEE;Database=RentifyDB;Trusted_Connection=True;Encrypt=False;"
$scriptPath = "c:\Users\Xander\Rentify_finalproject\Rentify_finalproject\api\scripts\_legacy_ddl.sql"
$ddl = [System.IO.File]::ReadAllText($scriptPath, [System.Text.Encoding]::UTF8)

# Batch-split on GO lines (SQLClient does not handle GO natively)
$batches = $ddl -split "`r?`n" | ForEach-Object { $_.TrimEnd() }
$current = New-Object System.Text.StringBuilder
$batchCount = 0

$sqlConn = New-Object System.Data.SqlClient.SqlConnection($connStr)
try {
    $sqlConn.Open()
    foreach ($line in $batches) {
        if ($line -eq "GO") {
            $batchCount++
            $sql = $current.ToString().Trim()
            if ($sql.Length -gt 0 -and $sql -notmatch "^\s*/\*.*?\*/\s*$") {
                $cmd = $sqlConn.CreateCommand()
                $cmd.CommandText = $sql
                $cmd.CommandTimeout = 60
                try {
                    $cmd.ExecuteNonQuery() | Out-Null
                    Write-Host "Batch $batchCount OK"
                } catch {
                    Write-Host "Batch $batchCount FAILED : $($_.Exception.Message)"
                    exit 1
                }
            }
            $current = New-Object System.Text.StringBuilder
        } else {
            $null = $current.AppendLine($line)
        }
    }
    # flush final batch if any (no trailing GO)
    if ($current.ToString().Trim().Length -gt 0) {
        $batchCount++
        $sql = $current.ToString().Trim()
        $cmd = $sqlConn.CreateCommand()
        $cmd.CommandText = $sql
        $cmd.CommandTimeout = 60
        $cmd.ExecuteNonQuery() | Out-Null
        Write-Host "Batch $batchCount OK (final)"
    }
    Write-Host "Legacy dbo DDL complete."
} finally {
    $sqlConn.Close()
}
