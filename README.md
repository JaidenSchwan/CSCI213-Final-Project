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
dotnet run --project $project -- create-account Administrator admin@example.test 'Example Administrator'
Remove-Item Env:GREENLAWN_ACCOUNT_PASSWORD

dotnet run --project $project --launch-profile https
```

Use `Customer`, `Worker`, or `Administrator` when provisioning an account.
Give each account its own password. The application sends each role to its
own page after sign-in. Run db-update again after pulling new migrations.

For an end-to-end review, create a worker under Accounts, register a customer
from the sign-in page, and submit a service request. In the administrator's
Jobs page, choose Schedule on the open request and assign the worker. As that
worker, open the job, report a condition, and complete it with work notes.
Create an invoice under Invoices and check the customer's appointments and
invoice balance. The dashboard counts change as requests close and invoices
are paid.

### Password reset email

Set `GreenLawn__PublicBaseUrl` to the application's trusted HTTPS origin.
Set `GreenLawn__Smtp__Host` and `GreenLawn__Smtp__From` for an SMTP server
that accepts STARTTLS. The default port is 587. Override it with
`GreenLawn__Smtp__Port` if needed. Supply `GreenLawn__Smtp__Username` and
`GreenLawn__Smtp__Password` through local configuration or environment
variables if the mail server requires authentication.

### Integration checks

From the repository root on Windows with LocalDB, run
`dotnet run --project GreenLawn.SmokeTests`. The checks use a temporary
database with a unique name, create sample accounts, and remove the database
when finished. They submit the app's forms through ASP.NET Core's test server.
By default the suite verifies recovery with a generated Identity token.
To test delivery as well, run `dotnet run --project GreenLawn.SmokeTests -- --smtp`.
This uses a trusted localhost certificate from the current user's certificate
store and a disposable loopback STARTTLS mailbox. No external mail is sent.

### Rescheduling and account access

Run `db-update` before launching this version to add the IsDisabled column.
Accounts remain enabled on upgrade. In Accounts, edit a worker or customer
and select Disable sign-in to revoke access while keeping their history.
The next authenticated request checks the security stamp.

Workers can select Unable to complete and supply a reason. The original
date and worker stay in place until an administrator approves a different
date and active worker in Jobs. The job history records both actions.
