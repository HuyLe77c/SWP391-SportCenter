using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Infrastructure.Persistence;

public sealed class SportsCenterDbContext(DbContextOptions<SportsCenterDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole, string>(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<CreditChange> CreditHistory => Set<CreditChange>();
    public DbSet<SportClass> Classes => Set<SportClass>();
    public DbSet<ClassSession> ClassSessions => Set<ClassSession>();
    public DbSet<ClassCoach> ClassCoaches => Set<ClassCoach>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<PTSession> PTSessions => Set<PTSession>();
    public DbSet<Attendance> Attendances => Set<Attendance>();
    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutResult> WorkoutResults => Set<WorkoutResult>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<SePayPaymentEvent> SePayPaymentEvents => Set<SePayPaymentEvent>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<ChangeRecord> ChangeHistory => Set<ChangeRecord>();
    public DbSet<RequestKeyRecord> RequestKeys => Set<RequestKeyRecord>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("Users", "dbo", table =>
                table.HasCheckConstraint("CK_Users_Status", "AccountStatus IN ('Pending','Active','Locked','Disabled','Archived')"));
            entity.HasKey(x => x.Id).HasName("PK_AspNetUsers");
            entity.Property(x => x.AccountStatus).HasColumnType("varchar(12)").HasDefaultValue("Active");
            entity.Property(x => x.CreatedAt).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(x => x.Version).IsRowVersion();
            entity.Property(x => x.LockoutEnd).HasColumnType("datetimeoffset(7)");
        });

        builder.Entity<IdentityRole>(entity =>
        {
            entity.ToTable("Roles", "dbo");
            entity.HasKey(x => x.Id).HasName("PK_AspNetRoles");
        });

        builder.Entity<IdentityUserRole<string>>(entity =>
        {
            entity.ToTable("UserRoles", "dbo");
            entity.HasKey(x => new { x.UserId, x.RoleId }).HasName("PK_AspNetUserRoles");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserRoles_User");
            entity.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserRoles_Role");
        });

        builder.Entity<IdentityUserClaim<string>>(entity =>
        {
            entity.ToTable("UserClaims", "dbo");
            entity.HasKey(x => x.Id).HasName("PK_AspNetUserClaims");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserClaims_User");
        });

        builder.Entity<IdentityUserLogin<string>>(entity =>
        {
            entity.ToTable("UserLogins", "dbo");
            entity.HasKey(x => new { x.LoginProvider, x.ProviderKey }).HasName("PK_AspNetUserLogins");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserLogins_User");
        });

        builder.Entity<IdentityUserToken<string>>(entity =>
        {
            entity.ToTable("UserTokens", "dbo");
            entity.HasKey(x => new { x.UserId, x.LoginProvider, x.Name }).HasName("PK_AspNetUserTokens");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_UserTokens_User");
        });

        builder.Entity<IdentityRoleClaim<string>>(entity =>
        {
            entity.ToTable("RoleClaims", "dbo");
            entity.HasKey(x => x.Id).HasName("PK_AspNetRoleClaims");
            entity.HasOne<IdentityRole>().WithMany().HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RoleClaims_Role");
        });

        builder.ApplyConfigurationsFromAssembly(typeof(SportsCenterDbContext).Assembly);
    }
}

