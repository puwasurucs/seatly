using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Seatly.Events.Data;

internal sealed class EventsDbContext(DbContextOptions<EventsDbContext> options)
    : IdentityDbContext<UserRecord, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "events";

    public DbSet<EventRecord> Events => Set<EventRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        // First, because the names of foreign keys are made from the table names.
        NameIdentityTables(modelBuilder);

        modelBuilder.Entity<EventRecord>(entity =>
        {
            entity.ToTable("events", table =>
            {
                table.HasCheckConstraint("ck_events_name", "name <> ''");
                table.HasCheckConstraint("ck_events_sale_times", "on_sale_at < starts_at");
                table.HasCheckConstraint(
                    "ck_events_seats",
                    $"row_count > 0 AND seats_per_row > 0 AND row_count::bigint * seats_per_row <= {NewEvent.MaxSeats}");
                table.HasCheckConstraint(
                    "ck_events_price",
                    $"price >= 1 AND ((country = 'SriLanka' AND price <= {NewEvent.MaxPriceInRupees})"
                    + $" OR (country = 'Sweden' AND price <= {NewEvent.MaxPriceInKronor}))");
            });
            entity.Property(e => e.Name).HasMaxLength(NewEvent.MaxNameLength);
            entity.Property(e => e.Country).HasConversion<string>();
            entity.Property(e => e.Price).HasPrecision(10, 2);
            entity.Property(e => e.PublishedAt).HasDefaultValueSql("now()");
            entity.HasOne<UserRecord>().WithMany().HasForeignKey(e => e.OrganizerId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    /// <summary>Identity sets its own names, such as AspNetUsers, which the naming convention does not replace.</summary>
    private static void NameIdentityTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserRecord>(entity =>
        {
            entity.ToTable("users");
            entity.HasIndex(user => user.NormalizedUserName).HasDatabaseName("ix_users_normalized_user_name");
            entity.HasIndex(user => user.NormalizedEmail).HasDatabaseName("ix_users_normalized_email");
        });
        modelBuilder.Entity<IdentityRole<Guid>>(entity =>
        {
            entity.ToTable("roles");
            entity.HasIndex(role => role.NormalizedName).HasDatabaseName("ix_roles_normalized_name");
            entity.HasData(
                CreateRole(UserRole.Organizer, "019b7000-0000-7000-8000-000000000001"),
                CreateRole(UserRole.Admin, "019b7000-0000-7000-8000-000000000002"));
        });
        modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
    }

    private static IdentityRole<Guid> CreateRole(UserRole role, string id)
    {
        // A random stamp, which is the default, would look like a model change every time.
        return new IdentityRole<Guid>(role.ToString())
        {
            Id = Guid.Parse(id),
            NormalizedName = role.ToString().ToUpperInvariant(),
            ConcurrencyStamp = id,
        };
    }
}