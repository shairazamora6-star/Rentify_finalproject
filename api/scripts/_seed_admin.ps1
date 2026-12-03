[System.Reflection.Assembly]::LoadWithPartialName("System.Data") | Out-Null
$connStr = "Server=YURICHIEE;Database=RentifyDB;Trusted_Connection=True;Encrypt=False;"
$sqlConn = New-Object System.Data.SqlClient.SqlConnection($connStr)
try {
    $sqlConn.Open()

    # Check existing admin
    $cmd = $sqlConn.CreateCommand()
    $cmd.CommandText = "SELECT COUNT(1) FROM [dbo].[users] WHERE [email] = 'admin@rentify.com'"
    $count = [int]$cmd.ExecuteScalar()
    Write-Host ("Existing admin rows: " + $count)

    if ($count -eq 0) {
        # Use SHA2_256 hash of "Admin@1234" - ASP.NET Identity uses PBKDF2+SHA256 but we can use a known hash
        # For simplicity, generate via .NET interactive or just use a raw SQL approach
        # We'll create a small C# console app instead for proper hashing
        Write-Host "Will use C# seeder for proper password hashing"
    } else {
        Write-Host "Admin already seeded"
    }
} finally {
    $sqlConn.Close()
}
