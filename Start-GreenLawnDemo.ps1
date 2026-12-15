# Run from PowerShell. Use -CreateAdmin only on the first run.
param([switch]$CreateAdmin, [switch]$SetupOnly)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Final Project Code/Final Project.csproj'
$previousConnection = $env:ConnectionStrings__GreenLawn
$previousPassword = $env:GREENLAWN_ACCOUNT_PASSWORD
try {
    $env:ConnectionStrings__GreenLawn = 'Server=(localdb)\mssqllocaldb;Database=GreenLawnClassDemo;Trusted_Connection=True;TrustServerCertificate=True'
    $env:GREENLAWN_ACCOUNT_PASSWORD = $null
    dotnet run --project $project --no-launch-profile -- db-update
    if ($LASTEXITCODE -ne 0) { throw 'Demo database setup failed.' }
    if ($CreateAdmin) {
        $secret = Read-Host 'New demo password (6+ characters, uppercase, lowercase, number and symbol)' -AsSecureString
        try {
            $env:GREENLAWN_ACCOUNT_PASSWORD = [System.Net.NetworkCredential]::new('', $secret).Password
            dotnet run --project $project --no-build --no-launch-profile -- create-account Administrator admin@example.test 'Demo Administrator'
            if ($LASTEXITCODE -ne 0) { throw 'Check password rules. If the administrator already exists, omit -CreateAdmin.' }
        } finally {
            $env:GREENLAWN_ACCOUNT_PASSWORD = $null
            $secret.Dispose()
        }
    }
    if (!$SetupOnly) {
        Write-Host 'Using GreenLawnClassDemo. Open https://localhost:7219. Press Ctrl+C to stop.'
        dotnet run --project $project --no-build --launch-profile https
    }
} finally {
    $env:ConnectionStrings__GreenLawn = $previousConnection
    $env:GREENLAWN_ACCOUNT_PASSWORD = $previousPassword
}
