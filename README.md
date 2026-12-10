# CSCI213-Final-Project
Final group project repository from Maria Waller, Ellianna Becerra, and Jaiden Schwan

## Run GreenLawn Care locally

Use the latest serviced ASP.NET Core .NET 10 runtime and a .NET SDK that can
build the project. The default connection uses SQL Server LocalDB on Windows.
Set `ConnectionStrings__GreenLawn` to use a different SQL Server instance.

Run these commands from the repository root in PowerShell:

```powershell
$project = 'Final Project Code/Final Project.csproj'
dotnet run --project $project -- db-update

$env:GREENLAWN_ACCOUNT_PASSWORD = Read-Host 'Initial account password' -MaskInput
dotnet run --project $project -- create-account Worker worker@example.test 'Example Worker'
Remove-Item Env:GREENLAWN_ACCOUNT_PASSWORD

dotnet run --project $project --launch-profile https
```

Use `Customer`, `Worker`, or `Administrator` when provisioning an account.
Give each account its own password. The application sends each role to its
own page after sign-in. The worker job list and administrator counts use the
database. Service request entry, job assignment, and invoice management
screens are still pending.

### Password reset email

Set `GreenLawn__PublicBaseUrl` to the application's trusted HTTPS origin.
Set `GreenLawn__Smtp__Host` and `GreenLawn__Smtp__From` for an SMTP server
that accepts STARTTLS. The default port is 587. Override it with
`GreenLawn__Smtp__Port` if needed. Supply `GreenLawn__Smtp__Username` and
`GreenLawn__Smtp__Password` through local configuration or environment
variables if the mail server requires authentication.
