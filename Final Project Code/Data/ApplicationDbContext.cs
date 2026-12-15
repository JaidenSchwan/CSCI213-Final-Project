using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Final_Project.Data;

public sealed class ApplicationUser : IdentityUser
{
    public bool IsDisabled { get; set; }
    public string FullName { get; set; } = "";
    public string ServiceAddress { get; set; } = "";
}

public static class AccountRole
{
    public const string Customer = "Customer";
    public const string Worker = "Worker";
    public const string Administrator = "Administrator";

    public static readonly string[] All = [Customer, Worker, Administrator];
}

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<LawnJob> LawnJobs => Set<LawnJob>();
    public DbSet<JobConditionReport> JobConditionReports => Set<JobConditionReport>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<LawnService> LawnServices => Set<LawnService>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>().HasIndex(user => user.NormalizedEmail).IsUnique()
            .HasFilter("[NormalizedEmail] IS NOT NULL");

        builder.Entity<LawnJob>().HasIndex(job => job.ServiceRequestId).IsUnique();
        builder.Entity<Invoice>().HasIndex(invoice => invoice.LawnJobId).IsUnique();
        builder.Entity<LawnJob>().HasOne(job => job.Worker).WithMany()
            .HasForeignKey(job => job.WorkerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<LawnJob>().HasOne(job => job.Customer).WithMany()
            .HasForeignKey(job => job.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<JobConditionReport>().HasOne(report => report.Worker).WithMany()
            .HasForeignKey(report => report.WorkerId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<LawnService>().HasData(LawnService.StartingServices);
    }
}

public sealed class ServiceRequest
{
    public int Id { get; set; }

    public string? CustomerId { get; set; }
    public ApplicationUser? Customer { get; set; }

    public int? LawnServiceId { get; set; }
    public LawnService? LawnService { get; set; }

    public DateOnly? RequestedDate { get; set; }

    public string? PropertyType { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? Notes { get; set; }

    // Keep the original quote and location even if the catalog or profile changes.
    [System.ComponentModel.DataAnnotations.MaxLength(250)]
    public string? ServiceAddress { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string? ServiceName { get; set; }

    [Precision(10, 2)]
    public decimal? QuotedPrice { get; set; }

    [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
    public bool IsOpen { get; set; } = true;
}

public sealed class LawnJob
{
    public int Id { get; set; }
    public string WorkerId { get; set; } = "";
    public ApplicationUser Worker { get; set; } = null!;
    public string CustomerId { get; set; } = "";
    public ApplicationUser Customer { get; set; } = null!;
    public string ServiceName { get; set; } = "";
    public string ServiceAddress { get; set; } = "";
    public DateOnly ScheduledDate { get; set; }
    [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
    public LawnJobStatus Status { get; set; } = LawnJobStatus.Scheduled;
    public int ServiceRequestId { get; set; }
    public ServiceRequest ServiceRequest { get; set; } = null!;
    public List<JobConditionReport> ConditionReports { get; set; } = [];
    public List<JobStatusUpdate> StatusUpdates { get; set; } = [];
}

public sealed class JobStatusUpdate
{
    public int Id { get; set; }
    public int LawnJobId { get; set; }
    public LawnJobStatus Status { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public string RecordedBy { get; set; } = "";
    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string? Notes { get; set; }
}

public enum LawnJobStatus { Scheduled, InProgress, Completed, Cancelled, RescheduleRequested }

public static class JobStatusLabels
{
    public static string DisplayName(this LawnJobStatus status) => status switch
    {
        LawnJobStatus.InProgress => "In progress",
        LawnJobStatus.RescheduleRequested => "Reschedule requested",
        _ => status.ToString()
    };
}

public sealed class JobConditionReport
{
    public int Id { get; set; }
    public int LawnJobId { get; set; }
    public LawnJob LawnJob { get; set; } = null!;
    public string WorkerId { get; set; } = "";
    public ApplicationUser Worker { get; set; } = null!;
    public DateTimeOffset ReportedAt { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string Description { get; set; } = "";
}

public sealed class Invoice
{
    public int Id { get; set; }
    public int LawnJobId { get; set; }
    public LawnJob LawnJob { get; set; } = null!;

    [Precision(10, 2)]
    public decimal Amount { get; set; }

    [Precision(10, 2)]
    [System.ComponentModel.DataAnnotations.ConcurrencyCheck]
    public decimal AmountPaid { get; set; }

    public DateOnly IssuedDate { get; set; }
    public DateOnly? PaidDate { get; set; }
    public bool IsPaid { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public decimal Balance => Amount - AmountPaid;
}
