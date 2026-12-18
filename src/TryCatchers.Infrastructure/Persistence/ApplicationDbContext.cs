using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TryCatchers.Infrastructure.Persistence.Entities;

namespace TryCatchers.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<BusinessSettingsRecord> BusinessSettings => Set<BusinessSettingsRecord>();

    public DbSet<BusinessDayScheduleRecord> BusinessDaySchedules => Set<BusinessDayScheduleRecord>();

    public DbSet<BusinessShiftRecord> BusinessShifts => Set<BusinessShiftRecord>();

    public DbSet<ServiceCategoryRecord> ServiceCategories => Set<ServiceCategoryRecord>();

    public DbSet<ServiceRecord> Services => Set<ServiceRecord>();

    public DbSet<ProfessionalRecord> Professionals => Set<ProfessionalRecord>();

    public DbSet<AppointmentRecord> Appointments => Set<AppointmentRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureIdentity(builder);
        ConfigureBusinessSettings(builder);
        ConfigureServices(builder);
        ConfigureProfessionals(builder);
        ConfigureAppointments(builder);
    }

    private static void ConfigureIdentity(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("users");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Email).IsRequired().HasMaxLength(256);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.CreatedAt).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique().HasDatabaseName("ux_users_email");
        });

        builder.Entity<IdentityRole>().ToTable("roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("user_roles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<string>>().ToTable("user_tokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("role_claims");
    }

    private static void ConfigureBusinessSettings(ModelBuilder builder)
    {
        builder.Entity<BusinessSettingsRecord>(entity =>
        {
            entity.ToTable("business_settings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(64);
            entity.Property(x => x.BusinessName).IsRequired().HasMaxLength(120);
            entity.Property(x => x.Timezone).IsRequired().HasMaxLength(100);

            entity.HasMany(x => x.Schedule)
                .WithOne(x => x.BusinessSettings)
                .HasForeignKey(x => x.BusinessSettingsId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BusinessDayScheduleRecord>(entity =>
        {
            entity.ToTable("business_day_schedules");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.BusinessSettingsId).IsRequired().HasMaxLength(64);
            entity.HasIndex(x => new { x.BusinessSettingsId, x.DayOfWeek })
                .IsUnique()
                .HasDatabaseName("ux_business_day_schedules_settings_day");

            entity.HasMany(x => x.Shifts)
                .WithOne(x => x.DaySchedule)
                .HasForeignKey(x => x.BusinessDayScheduleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<BusinessShiftRecord>(entity =>
        {
            entity.ToTable("business_shifts");
            entity.HasKey(x => x.Id);
        });
    }

    private static void ConfigureServices(ModelBuilder builder)
    {
        builder.Entity<ServiceCategoryRecord>(entity =>
        {
            entity.ToTable("service_categories");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(64);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("ux_service_categories_name");
        });

        builder.Entity<ServiceRecord>(entity =>
        {
            entity.ToTable("services");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(64);
            entity.Property(x => x.CategoryId).IsRequired().HasMaxLength(64);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120);
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.Price).HasPrecision(18, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);

            entity.HasOne(x => x.Category)
                .WithMany(x => x.Services)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.CategoryId, x.IsActive })
                .HasDatabaseName("ix_services_category_active");
        });
    }

    private static void ConfigureProfessionals(ModelBuilder builder)
    {
        builder.Entity<ProfessionalRecord>(entity =>
        {
            entity.ToTable("professionals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(64);
            entity.Property(x => x.Name).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Specialty).IsRequired().HasMaxLength(100);
            entity.Property(x => x.Phone).IsRequired().HasMaxLength(30);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasIndex(x => x.IsActive).HasDatabaseName("ix_professionals_active");
        });
    }

    private static void ConfigureAppointments(ModelBuilder builder)
    {
        builder.Entity<AppointmentRecord>(entity =>
        {
            entity.ToTable("appointments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(64);
            entity.Property(x => x.ServiceId).IsRequired().HasMaxLength(64);
            entity.Property(x => x.ServiceName).IsRequired().HasMaxLength(120);
            entity.Property(x => x.ServicePrice).HasPrecision(18, 2);
            entity.Property(x => x.ProfessionalId).IsRequired().HasMaxLength(64);
            entity.Property(x => x.ProfessionalName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.ClientUserId).HasMaxLength(450);
            entity.Property(x => x.ClientName).IsRequired().HasMaxLength(100);
            entity.Property(x => x.ClientPhone).IsRequired().HasMaxLength(30);
            entity.Property(x => x.ClientEmail).HasMaxLength(256);
            entity.Property(x => x.CreatedByUserId).IsRequired().HasMaxLength(450);
            entity.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.PaymentMethod).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.CompletedByUserId).HasMaxLength(450);
            entity.Property(x => x.CancelledByUserId).HasMaxLength(450);

            entity.HasOne(x => x.Service)
                .WithMany()
                .HasForeignKey(x => x.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.Professional)
                .WithMany()
                .HasForeignKey(x => x.ProfessionalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.ClientUser)
                .WithMany()
                .HasForeignKey(x => x.ClientUserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.CreatedByUser)
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.ProfessionalId, x.Date, x.Status })
                .HasDatabaseName("ix_appointments_professional_date_status");
            entity.HasIndex(x => new { x.ClientUserId, x.Date })
                .HasDatabaseName("ix_appointments_client_date");
            entity.HasIndex(x => new { x.CreatedByUserId, x.Date })
                .HasDatabaseName("ix_appointments_created_by_date");
            entity.HasIndex(x => new { x.Date, x.Status })
                .HasDatabaseName("ix_appointments_date_status");
        });
    }
}
