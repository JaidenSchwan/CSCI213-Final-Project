using System.Net;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Final_Project.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: WebApplicationFactoryContentRoot("Final_Project, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", "../../../../Final Project Code", "Final Project.csproj", "0")]

var initialPassword = "Test1!" + Guid.NewGuid().ToString("N");
var newPassword = "Test2!" + Guid.NewGuid().ToString("N");
var dbName = "GreenLawnSmoke_" + Guid.NewGuid().ToString("N");
Environment.SetEnvironmentVariable("ConnectionStrings__GreenLawn",
    $@"Server=(localdb)\mssqllocaldb;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True");
Environment.SetEnvironmentVariable("Logging__LogLevel__Default", "Warning");
using var mailbox = args.Contains("--smtp") ? new LocalMailbox() : null;
using var factory = new WebApplicationFactory<ApplicationUser>();
await using var scope = factory.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

try
{
    Check(db.Database.GetDbConnection().Database == dbName, "scratch database identity");
    await AppCommand("db-update");
    await AppCommand("create-account", "Administrator", "cli-account@example.test", "CLI Test Account");
    Check(await users.FindByEmailAsync("cli-account@example.test") is not null, "provision account with CLI");
    foreach (var role in AccountRole.All)
        if (!await roles.RoleExistsAsync(role)) Check((await roles.CreateAsync(new IdentityRole(role))).Succeeded, "create role");

    var admin = await CreateAsync("admin@example.test", AccountRole.Administrator);
    var customer = await CreateAsync("customer@example.test", AccountRole.Customer);
    var worker = await CreateAsync("worker@example.test", AccountRole.Worker);
    var other = await CreateAsync("other@example.test", AccountRole.Worker);
    var today = DateOnly.FromDateTime(DateTime.Today);
    using var office = Client();
    Check(IsRedirect(await Login(office, admin.Email!, initialPassword), "/admin/dashboard"), "office login");
    await Counts(0, 0, 0, 0);

    // US-17: tomorrow's job, a closed request and a paid invoice should not count.
    var future = new LawnJob
    {
        Worker = other,
        Customer = customer,
        ServiceRequest = new() { IsOpen = false },
        ScheduledDate = today.AddDays(1)
    };
    db.Invoices.Add(new Invoice { LawnJob = future, Amount = 45m, AmountPaid = 45m, IsPaid = true, IssuedDate = today });
    await db.SaveChangesAsync();
    await Counts(0, 0, 0, 0);
    db.Remove(future.ServiceRequest);
    await db.SaveChangesAsync();

    // Confirm the new layout and its CSS are reachable from the site root.
    using var visitor = Client();
    var home = await visitor.GetStringAsync("/");
    Check(home.Contains("/account/register") && home.Contains("/account/login") && !home.Contains("/admin/jobs"), "guest navigation");
    var styles = Regex.Matches(home, @"rel=""stylesheet"" href=""([^""]+)""");
    Check(styles.Count >= 3, "Bootstrap, app and scoped stylesheets");
    foreach (Match style in styles)
        Check((await visitor.GetAsync(style.Groups[1].Value)).IsSuccessStatusCode, "load " + style.Groups[1].Value);
    Check((await office.GetStringAsync("/")).Contains("/admin/jobs"), "admin navigation");

    foreach (var path in new[] { "/admin/jobs", "/admin/services", "/admin/accounts", "/admin/invoices" })
        Check((await office.GetAsync(path)).IsSuccessStatusCode, path);
    var addedService = await Form(office, "/admin/services", new()
    {
        ["Input.Name"] = "Demo edging", ["Input.Description"] = "Edge front walk", ["Input.Price"] = "45.00"
    });
    Check(IsRedirect(addedService, "/admin/services?added=true") &&
        (await office.GetStringAsync("/admin/services")).Contains("Demo edging"), "admin creates service");
    var accountResult = await Form(office, "/admin/accounts", new()
    {
        ["Input.Role"] = "Worker",
        ["Input.FullName"] = "Field staff",
        ["Input.Email"] = "field@example.test",
        ["Input.Password"] = initialPassword
    });
    Check(IsRedirect(accountResult, "/admin/accounts?created"), "admin creates worker");
    var fieldUser = (await users.FindByEmailAsync("field@example.test"))!;
    using var field = Client();
    Check(IsRedirect(await Login(field, fieldUser.Email!, initialPassword), "/worker/jobs"), "new worker signs in");
    Check(IsRedirect(await field.GetAsync("/admin/dashboard"), "/account/access-denied"), "worker blocked from dashboard");
    Check((await field.GetStringAsync("/worker/jobs")).Contains("No jobs are assigned"), "empty job list");
    foreach (var path in new[] { "/admin/jobs", "/admin/services", "/admin/accounts", "/admin/invoices", "/customer/account" })
        Check(IsRedirect(await field.GetAsync(path), "/account/access-denied"), "worker restriction " + path);
    Check((await field.GetAsync("/worker/jobs/2147483647")).StatusCode == HttpStatusCode.NotFound, "unknown job");
    using var portal = Client();
    var registration = new Dictionary<string, string>
    {
        ["Input.FullName"] = "Client Sample",
        ["Input.Email"] = "portal@example.test",
        ["Input.Address"] = "7 Oak Lane",
        ["Input.Phone"] = "7015550133",
        ["Input.Password"] = initialPassword,
        ["Input.ConfirmPassword"] = initialPassword
    };
    Check(IsRedirect(await Form(portal, "/account/register", registration), "/account/login"), "register client");
    Check((await (await Form(portal, "/account/register", registration)).Content.ReadAsStringAsync()).Contains("already exists"), "duplicate email");
    Check(IsRedirect(await Login(portal, "portal@example.test", initialPassword), "/customer/dashboard"), "customer dashboard redirect");
    Check((await portal.GetStringAsync("/customer/services")).Contains("request?serviceId=1"), "catalog navigation");
    var requestForm = await portal.GetStringAsync("/customer/request?serviceId=1");
    Check(requestForm.Contains("7 Oak Lane") && requestForm.Contains("Lawn Mowing"), "prepopulation");
    var requestFields = new Dictionary<string, string>
    {
        ["Input.Address"] = "7 Oak Lane",
        ["Input.LawnServiceId"] = "1",
        ["Input.PropertyType"] = "Residential",
        ["Input.RequestedDate"] = today.ToString("yyyy-MM-dd"),
        ["Input.Notes"] = "Watch the sprinkler"
    };
    var response = await Form(portal, "/customer/request?serviceId=1", requestFields);
    Check(IsRedirect(response, "/customer/request?submitted=true"), "submit request");
    var request = await db.ServiceRequests.AsNoTracking().SingleAsync();
    Check((await portal.GetStringAsync("/customer/dashboard")).Contains("Awaiting scheduling"), "pending request");
    await Counts(1, 0, 0, 0);
    var lawnService = await db.LawnServices.SingleAsync(item => item.Id == 1);
    lawnService.Price = 77m;
    await db.SaveChangesAsync();
    var schedulePath = $"/admin/jobs?requestId={request.Id}";
    var scheduleFields = new Dictionary<string, string> { ["Input.WorkerId"] = fieldUser.Id, ["Input.ScheduledDate"] = today.ToString("yyyy-MM-dd") };
    Check(IsRedirect(await Form(office, schedulePath, scheduleFields), "/admin/jobs?scheduled=true"), "schedule pending request");
    await Counts(0, 1, 0, 0);
    Check(!IsRedirect(await Form(office, schedulePath, scheduleFields), "?scheduled=true"), "duplicate scheduling refused");
    var job = await db.LawnJobs.AsNoTracking().SingleAsync();
    Check(job.ServiceRequestId == request.Id && job.ServiceAddress == "7 Oak Lane", "single job from original request");
    Check((await portal.GetStringAsync("/customer/appointments")).Contains("7 Oak Lane"), "customer appointment");
    var pathToJob = $"/worker/jobs/{job.Id}";
    var visit = await field.GetStringAsync(pathToJob);
    Check(visit.Contains("Watch the sprinkler") && visit.Contains("Residential"), "customer instructions and property type");
    Check(IsRedirect(await Form(field, pathToJob, new() { ["Input.Description"] = "Clovers by the fence" }), pathToJob), "submit report");
    Check((await office.GetStringAsync("/admin/jobs")).Contains("Clovers by the fence"), "admin sees report");
    Check(IsRedirect(await Form(field, pathToJob, new() { ["Progress.Status"] = "InProgress" }), pathToJob), "worker starts job");
    Check((await portal.GetStringAsync("/customer/appointments")).Contains("In progress") &&
        (await field.GetStringAsync(pathToJob)).Contains("In progress"), "persisted progress");
    var invalidStatus = await Form(field, pathToJob, new() { ["Progress.Status"] = "Scheduled" });
    Check((await invalidStatus.Content.ReadAsStringAsync()).Contains("Choose a valid next status") &&
        (await db.LawnJobs.AsNoTracking().SingleAsync()).Status == LawnJobStatus.InProgress, "invalid transition rejected");
    var noProof = await Form(office, "/admin/jobs", new() { ["JobId"] = job.Id.ToString(), ["CompletionNotes"] = " " });
    Check((await noProof.Content.ReadAsStringAsync()).Contains("Enter completion notes") &&
        (await db.LawnJobs.AsNoTracking().SingleAsync()).Status == LawnJobStatus.InProgress, "administrator proof required");
    var missing = await Form(field, pathToJob, new() { ["Progress.Status"] = "Completed", ["Progress.Notes"] = " " });
    Check((await missing.Content.ReadAsStringAsync()).Contains("Enter work notes"), "completion proof required");
    Check(IsRedirect(await Form(field, pathToJob, new() { ["Progress.Status"] = "Completed", ["Progress.Notes"] = "Mowed and edged" }), pathToJob), "worker finishes");
    await Counts(0, 0, 1, 0);
    Check((await office.GetStringAsync("/admin/jobs")).Contains("Mowed and edged"), "administrator sees proof of completion");
    Check((await portal.GetStringAsync("/customer/appointments")).Contains("Completed"), "customer sees completion");
    Check(IsRedirect(await Form(office, "/admin/invoices", new() { ["Input.LawnJobId"] = job.Id.ToString() }), "/admin/invoices?created=true"), "create invoice");
    var bill = await db.Invoices.AsNoTracking().SingleAsync();
    Check(bill.Amount == 45m, "preserved quoted amount");
    await Counts(0, 0, 1, 1);
    Check((await portal.GetStringAsync("/customer/invoices")).Contains("Unpaid"), "unpaid customer invoice");
    var history = await db.Set<JobStatusUpdate>().AsNoTracking().Where(u => u.LawnJobId == job.Id).ToListAsync();
    Check(history.Count == 2 && history.All(u => u.RecordedBy == fieldUser.FullName && u.RecordedAt != default)
        && history.Any(u => u.Status == LawnJobStatus.Completed && u.Notes == "Mowed and edged"), "attributed, timed completion");
    var invoicePath = $"/admin/invoices/{bill.Id}";
    var excess = await Form(office, invoicePath, new() { ["Input.Amount"] = "46.00" });
    Check(!IsRedirect(excess, "?paid=true") && (await db.Invoices.AsNoTracking().SingleAsync()).AmountPaid == 0m, "overpayment rejected");
    Check(IsRedirect(await Form(office, invoicePath, new() { ["Input.Amount"] = "10.00" }), invoicePath + "?paid=true"), "partial payment");
    await Counts(0, 0, 1, 1);
    Check((await db.Invoices.AsNoTracking().SingleAsync()).Balance == 35m &&
        (await portal.GetStringAsync("/customer/invoices")).Contains(35m.ToString("C")), "customer sees $35 balance");
    var overBalance = await Form(office, invoicePath + "?paid=true", new() { ["Input.Amount"] = "36.00" });
    var rejected = await overBalance.Content.ReadAsStringAsync();
    Check(rejected.Contains("more than the balance") && !rejected.Contains("Payment recorded."), "no stale confirmation");
    Check(IsRedirect(await Form(office, invoicePath, new() { ["Input.Amount"] = "35.00" }), invoicePath + "?paid=true"), "remaining balance");
    await Counts(0, 0, 1, 0);
    Check((await portal.GetStringAsync("/customer/invoices")).Contains(">Paid<"), "customer sees payment");
    Console.WriteLine("PASS request to payment, original quote, duplicate scheduling, job progress, history and dashboard counts");
    async Task Counts(params int[] expected)
    {
        var page = await office.GetStringAsync("/admin/dashboard");
        var values = Regex.Matches(page, @"<dd[^>]*>([0-9]+)</dd>").Select(match => int.Parse(match.Groups[1].Value));
        Check(values.SequenceEqual(expected), "dashboard expected " + string.Join(",", expected) + " got " + string.Join(",", values));
    }
    // US-17: check the exact dashboard example with independent fixtures.
    var open = new[] { new ServiceRequest(), new ServiceRequest() };
    db.AddRange(open);
    var fixtures = Enumerable.Range(0, 4).Select(i => new Invoice
    {
        Amount = 45m,
        IssuedDate = today,
        LawnJob = new LawnJob
        {
            Worker = other,
            Customer = customer,
            ServiceRequest = new() { IsOpen = false },
            ScheduledDate = i == 3 ? today.AddDays(1) : today
        }
    }).ToList();
    db.AddRange(fixtures);
    await db.SaveChangesAsync();
    await Counts(2, 3, 1, 4);
    db.RemoveRange(open);
    db.RemoveRange(fixtures.Select(item => item.LawnJob.ServiceRequest));
    await db.SaveChangesAsync();

    var assigned = new LawnJob
    {
        Worker = worker,
        Customer = customer,
        ServiceName = "Assigned mowing",
        ServiceAddress = "20 Test Street",
        ScheduledDate = today,
        ServiceRequest = new()
    };
    var hidden = new LawnJob
    {
        Worker = other,
        Customer = customer,
        ServiceName = "Other worker job",
        ServiceAddress = "30 Test Street",
        ScheduledDate = today.AddDays(1),
        ServiceRequest = new() { IsOpen = false }
    };
    var completed = new LawnJob
    {
        Worker = other,
        Customer = customer,
        ServiceName = "Completed test job",
        ServiceAddress = "40 Test Street",
        ScheduledDate = today.AddDays(-1),
        Status = LawnJobStatus.Completed,
        ServiceRequest = new() { IsOpen = false }
    };
    db.AddRange(assigned, hidden, completed, new Invoice { LawnJob = completed });
    await db.SaveChangesAsync();

    using var anonymous = Client();
    var protectedResponse = await anonymous.GetAsync("/worker/jobs");
    Check(IsRedirect(protectedResponse, "/account/login"), "anonymous worker redirect");

    using var customerBrowser = Client();
    Check(IsRedirect(await Login(customerBrowser, customer.Email!, initialPassword), "/customer/dashboard"), "customer login");
    Check(IsRedirect(await customerBrowser.GetAsync("/admin/dashboard"), "/account/access-denied"), "customer admin access denied");
    var profile = new Dictionary<string, string>
    {
        ["Input.FullName"] = "Customer",
        ["Input.Email"] = customer.Email!,
        ["Input.Phone"] = "7015550102",
        ["Input.Address"] = "Updated address"
    };
    var update = await Form(customerBrowser, "/customer/account", profile);
    Check(IsRedirect(update, "/customer/account?saved=true"), $"save profile ({update.StatusCode})");
    var reopened = await customerBrowser.GetStringAsync("/customer/account");
    Check(reopened.Contains("Updated address") && reopened.Contains("7015550102"), "persisted customer contact details");
    profile["Input.Phone"] = "";
    var noPhone = await Form(customerBrowser, "/customer/account?saved=true", profile);
    var message = await noPhone.Content.ReadAsStringAsync();
    Check(message.Contains("required") && !message.Contains("Account information saved."), "missing phone");
    profile["Input.Phone"] = "7015550102";
    var client = await users.FindByEmailAsync("portal@example.test");
    profile["Input.UserId"] = client!.Id;
    await Form(customerBrowser, "/customer/account?userId=" + client.Id, profile);
    await db.Entry(client).ReloadAsync();
    Check(client.ServiceAddress == "7 Oak Lane", "other customer profile unchanged");
    profile["Input.Email"] = "invalid-email";
    profile["Input.Address"] = "Should never save";
    var invalid = await Form(customerBrowser, "/customer/account", profile);
    Check((await invalid.Content.ReadAsStringAsync()).Contains("valid e-mail address", StringComparison.OrdinalIgnoreCase)
        || (await invalid.Content.ReadAsStringAsync()).Contains("not a valid", StringComparison.OrdinalIgnoreCase), "invalid email message");
    Check((await customerBrowser.GetStringAsync("/customer/account")).Contains("Updated address"), "invalid profile update rejected");
    Check(IsRedirect(await Form(customerBrowser, "/account/logout", []), "/"), "logout form works");

    using var workerBrowser = Client();
    Check(IsRedirect(await Login(workerBrowser, worker.Email!, initialPassword), "/worker/jobs"), "worker login");
    var workerList = await workerBrowser.GetStringAsync("/worker/jobs");
    Check(workerList.Contains("Assigned mowing") && !workerList.Contains("Other worker job"), "worker job filtering");
    Check((await workerBrowser.GetAsync($"/worker/jobs/{hidden.Id}")).StatusCode == HttpStatusCode.NotFound, "unassigned job unavailable");
    var jobPath = $"/worker/jobs/{assigned.Id}";
    Check(workerList.Contains("20 Test Street") && workerList.Contains(today.ToString("d")), "job location and date");
    var details = await workerBrowser.GetStringAsync(jobPath);
    Check(details.Contains("20 Test Street") && details.Contains("7015550102") &&
        details.Contains("Assigned mowing") && details.Contains("Customer"), "worker customer details");
    var invalidJob = await Form(workerBrowser, jobPath, new() { ["Progress.Status"] = "InProgress" }, $"/worker/jobs/{hidden.Id}");
    Check(!invalidJob.IsSuccessStatusCode && (await db.LawnJobs.AsNoTracking().SingleAsync(j => j.Id == hidden.Id)).Status == LawnJobStatus.Scheduled, "unauthorized status rejected");
    var denied = await Form(workerBrowser, jobPath, new() { ["Input.Description"] = "Wrong job" }, $"/worker/jobs/{hidden.Id}");
    Check(!denied.IsSuccessStatusCode && !await db.JobConditionReports.AnyAsync(r => r.LawnJobId == hidden.Id), "other worker report denied");
    var empty = await Form(workerBrowser, jobPath, new() { ["Input.Description"] = "" });
    Check((await empty.Content.ReadAsStringAsync()).Contains("Enter a condition description"), "empty report rejected");
    var blank = await Form(workerBrowser, jobPath, new() { ["Input.Description"] = "  " });
    Check((await blank.Content.ReadAsStringAsync()).Contains("Enter a condition description"), "blank condition rejected");
    var report = await Form(workerBrowser, jobPath, new() { ["Input.Description"] = "Tall grass near the gate" });
    Check(IsRedirect(report, jobPath), "save condition report");
    Check((await workerBrowser.GetStringAsync(jobPath)).Contains("Tall grass near the gate"), "saved report visible");
    Check(await db.JobConditionReports.CountAsync(item => item.LawnJobId == assigned.Id) == 1, "only valid report written");

    var limit = new string('a', 1000);
    Check(IsRedirect(await Form(workerBrowser, jobPath, new() { ["Input.Description"] = limit }), jobPath), "1000 characters");
    var tooLong = await Form(workerBrowser, jobPath, new() { ["Input.Description"] = limit + "b" });
    Check(!IsRedirect(tooLong, jobPath) && (await workerBrowser.GetStringAsync(jobPath)).Contains(limit) &&
        await db.JobConditionReports.CountAsync(r => r.LawnJobId == assigned.Id) == 2, "no oversized report");
    using var adminBrowser = Client();
    Check(IsRedirect(await Login(adminBrowser, admin.Email!, initialPassword), "/admin/dashboard"), "admin login");
    await Counts(1, 1, 2, 1);
    Check(!(await customerBrowser.GetAsync("/customer/invoices")).IsSuccessStatusCode, "sign-out enforced");
    Check(!(await portal.GetStringAsync("/customer/appointments")).Contains("20 Test Street"), "appointment ownership");
    Check(!(await portal.GetStringAsync("/customer/invoices")).Contains("Completed test job"), "invoice ownership");
    var manual = new Dictionary<string, string> {
        ["Input.CustomerId"] = customer.Id, ["Input.ServiceId"] = "1",
        ["Input.ScheduledDate"] = today.AddDays(-1).ToString("yyyy-MM-dd")
    };
    var before = await db.LawnJobs.CountAsync();
    Check(!IsRedirect(await Form(office, "/admin/jobs", manual), "?scheduled"), "missing worker");
    manual["Input.WorkerId"] = worker.Id;
    Check(!IsRedirect(await Form(office, "/admin/jobs", manual), "?scheduled") &&
        await db.LawnJobs.CountAsync() == before, "past date");
    manual["Input.ScheduledDate"] = today.AddDays(1).ToString("yyyy-MM-dd");
    Check(IsRedirect(await Form(office, "/admin/jobs", manual), "?scheduled=true"), "manual booking");
    using var x = Client();
    await Login(x, customer.Email!, initialPassword);
    Check((await x.GetStringAsync("/customer/appointments")).Contains("Updated address") &&
        (await workerBrowser.GetStringAsync("/worker/jobs")).Contains("Updated address"), "manual booking visible");
    var blocked = await Form(workerBrowser, jobPath, new() { ["Progress.Status"] = "RescheduleRequested" });
    Check((await blocked.Content.ReadAsStringAsync()).Contains("Explain why"), "reschedule reason required");
    Check(IsRedirect(await Form(workerBrowser, jobPath, new() {
        ["Progress.Status"] = "RescheduleRequested", ["Progress.Notes"] = "Locked gate"
    }), jobPath), "request reschedule");
    var pending = await db.LawnJobs.AsNoTracking().SingleAsync(j => j.Id == assigned.Id);
    Check(pending.ScheduledDate == today && pending.WorkerId == worker.Id &&
        pending.Status == LawnJobStatus.RescheduleRequested && (await office.GetStringAsync("/admin/jobs")).Contains("Locked gate"), "pending approval");
    Check(IsRedirect(await workerBrowser.PostAsync("/admin/jobs", new FormUrlEncodedContent(new Dictionary<string, string>())),
        "/account/access-denied"), "worker cannot approve a date");
    var approval = new Dictionary<string, string> {
        ["JobId"] = assigned.Id.ToString(), ["NewWorker"] = other.Id, ["NewDate"] = today.AddDays(2).ToString("yyyy-MM-dd")
    };
    var past = new Dictionary<string, string>(approval) { ["NewDate"] = today.AddDays(-1).ToString("yyyy-MM-dd") };
    Check((await (await Form(office, "/admin/jobs", past)).Content.ReadAsStringAsync()).Contains("Choose an active worker"), "invalid approval date");
    Check(IsRedirect(await Form(office, "/admin/jobs", approval), "/admin/jobs"), "approve reschedule");
    var moved = await db.LawnJobs.AsNoTracking().Include(j => j.StatusUpdates).SingleAsync(j => j.Id == assigned.Id);
    Check(moved.ScheduledDate == today.AddDays(2) && moved.WorkerId == other.Id && moved.Status == LawnJobStatus.Scheduled &&
        moved.StatusUpdates.Count == 2 && (await workerBrowser.GetAsync(jobPath)).StatusCode == HttpStatusCode.NotFound, "approved assignment");
    var disable = await Form(office, "/admin/accounts/" + worker.Id, new() {
        ["Input.FullName"] = worker.FullName, ["Input.Email"] = worker.Email!, ["Input.IsDisabled"] = "true"
    });
    Check(IsRedirect(disable, "/admin/accounts?saved") && IsRedirect(await workerBrowser.GetAsync("/worker/jobs"), "/account/login"), "revoke active login");
    using var former = Client();
    Check(!IsRedirect(await Login(former, worker.Email!, initialPassword), "/worker/jobs") &&
        !(await office.GetStringAsync("/admin/jobs")).Contains($"value=\"{worker.Id}\"") &&
        (await office.GetStringAsync("/admin/jobs")).Contains("Tall grass near the gate"), "disabled worker history retained");
    Console.WriteLine("PASS UAT assignment boundaries, manual booking, rescheduling, history and disabled account access");
    using var recoveryBrowser = Client();
    for (var i = 0; i < 5; i++) await Login(recoveryBrowser, other.Email!, "wrong-password");
    Check(IsRedirect(await Login(recoveryBrowser, other.Email!, initialPassword), "/worker/jobs"), "five failures allow correct login");
    await Form(recoveryBrowser, "/account/logout", []); Client();
    for (var i = 0; i < 5; i++)
        Check((await Login(recoveryBrowser, other.Email!, "wrong-password")).StatusCode == HttpStatusCode.OK, "wrong password denied");
    await db.Entry(other).ReloadAsync();
    Check(other.AccessFailedCount == 5 && other.LockoutEnd is null, "not locked after five failures");
    await Login(recoveryBrowser, other.Email!, "wrong-password");
    await db.Entry(other).ReloadAsync();
    Check(other.LockoutEnd > DateTimeOffset.UtcNow, "locked at six failures");
    Check((await Login(recoveryBrowser, other.Email!, initialPassword)).StatusCode == HttpStatusCode.OK, "locked valid password denied");

    var fields = new Dictionary<string, string> { ["Input.Password"] = newPassword, ["Input.ConfirmPassword"] = newPassword };
    var badLink = $"/account/reset-password?userId={other.Id}&code=invalid";
    var badReset = await Form(recoveryBrowser, badLink, fields);
    var badResetText = await badReset.Content.ReadAsStringAsync();
    Check(badResetText.Contains("Invalid token", StringComparison.OrdinalIgnoreCase) ||
        badResetText.Contains("invalid or has expired", StringComparison.OrdinalIgnoreCase), $"invalid reset token rejected ({badReset.StatusCode})");
    Check(await users.CheckPasswordAsync(other, initialPassword), "invalid reset leaves password intact");
    Check(!badResetText.Contains(newPassword), "password is not echoed into HTML");
    string validLink;
    if (mailbox is not null)
    {
        var delivery = mailbox.ReceiveResetAsync(other.Email!);
        await Form(recoveryBrowser, "/account/forgot-password", new() { ["Input.Email"] = other.Email! });
        validLink = await delivery.WaitAsync(TimeSpan.FromSeconds(15));
        Console.WriteLine("PASS UAT-13 reset email received via loopback STARTTLS");
    }
    else
    {
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(other)));
        validLink = $"/account/reset-password?userId={other.Id}&code={code}";
    }
    var query = QueryHelpers.ParseQuery(new Uri("https://localhost" + validLink).Query);
    Check(query["userId"] == other.Id && query.ContainsKey("code"), "reset link for intended account");
    var reset = await Form(recoveryBrowser, validLink, fields);
    Check((await reset.Content.ReadAsStringAsync()).Contains("Password reset."), "valid token resets password and clears lockout");
    var reused = await Form(recoveryBrowser, validLink, new() { ["Input.Password"] = initialPassword, ["Input.ConfirmPassword"] = initialPassword });
    Check((await reused.Content.ReadAsStringAsync()).Contains("Invalid token", StringComparison.OrdinalIgnoreCase), "spent token rejected");
    Check((await Login(recoveryBrowser, other.Email!, initialPassword)).StatusCode == HttpStatusCode.OK, "old password rejected");
    Check(IsRedirect(await Login(recoveryBrowser, other.Email!, newPassword), "/worker/jobs"), "new password signs in");
    Console.WriteLine("PASS: database migration, role redirects, profile validation, logout, worker access and reports, dashboard counts, six-attempt lockout and token-based reset.");
}
finally
{
    Check(db.Database.GetDbConnection().Database == dbName, "scratch database identity");
    await db.Database.EnsureDeletedAsync();
}

async Task AppCommand(params string[] arguments)
{
    var start = new ProcessStartInfo("dotnet") { WorkingDirectory = Path.GetFullPath("../../../../Final Project Code", AppContext.BaseDirectory), UseShellExecute = false };
    start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Final_Project.dll"));
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    start.Environment["GREENLAWN_ACCOUNT_PASSWORD"] = initialPassword;
    using var process = Process.Start(start)!;
    await process.WaitForExitAsync();
    Check(process.ExitCode == 0, string.Join(" ", arguments.Take(1)) + " CLI");
}
HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
{
    BaseAddress = new Uri("https://localhost"),
    AllowAutoRedirect = false
});
async Task<ApplicationUser> CreateAsync(string email, string role)
{
    var user = new ApplicationUser { UserName = Guid.NewGuid().ToString("N"), Email = email, FullName = role };
    Check((await users.CreateAsync(user, initialPassword)).Succeeded, "create test account");
    Check((await users.AddToRoleAsync(user, role)).Succeeded, "assign test role");
    return user;
}
static Task<HttpResponseMessage> Login(HttpClient browser, string email, string password) =>
    Form(browser, "/account/login", new() { ["Input.Email"] = email, ["Input.Password"] = password });
static async Task<HttpResponseMessage> Form(HttpClient browser, string url, Dictionary<string, string> fields, string? target = null)
{
    var html = await browser.GetStringAsync(url);

    foreach (var key in new[] { "_handler", "__RequestVerificationToken" })
    {
        var encoded = Regex.Match(html, $@"name=""{key}""\s+value=""([^""]+)""");
        Check(encoded.Success, $"form field {key} at {url.Split('?')[0]}");
        fields[key] = WebUtility.HtmlDecode(encoded.Groups[1].Value);
    }
    if (fields.ContainsKey("NewDate")) fields["_handler"] = "reschedule-" + fields["JobId"];
    if (fields.ContainsKey("CompletionNotes")) fields["_handler"] = "complete-" + fields["JobId"];
    if (url.StartsWith("/worker/") && fields.ContainsKey("Input.Description")) fields["_handler"] = "condition-report";
    var result = await browser.PostAsync(target ?? url, new FormUrlEncodedContent(fields));
    if (target is null && (int)result.StatusCode >= 400)
        Console.WriteLine($"POST {url.Split('?')[0]} returned {result.StatusCode}");
    return result;
}
static bool IsRedirect(HttpResponseMessage response, string path) =>
    (int)response.StatusCode is >= 300 and < 400 &&
    response.Headers.Location?.OriginalString.Contains(path, StringComparison.Ordinal) == true;
static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException($"Smoke check failed: {name}");
}
