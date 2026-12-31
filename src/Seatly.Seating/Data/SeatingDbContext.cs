using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace Seatly.Seating.Data;

internal sealed class SeatingDbContext(DbContextOptions<SeatingDbContext> options) : DbContext(options)
{
    public const string Schema = "seating";

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // An index on seats.hold_id would make every claim write to it and rule out PostgreSQL's in-place updates.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<EventRecord>(entity =>
        {
            entity.ToTable("events", table =>
            {
                table.HasCheckConstraint("ck_events_country", "country IN ('SriLanka', 'Sweden')");
                table.HasCheckConstraint("ck_events_price", "price > 0");
                table.HasCheckConstraint("ck_events_sale_times", "on_sale_at < starts_at");
            });
            entity.Property(e => e.Country).HasConversion<string>();
            entity.Property(e => e.Price).HasPrecision(10, 2);
        });

        modelBuilder.Entity<HoldRecord>(entity =>
        {
            entity.ToTable("holds");
            entity.HasOne<EventRecord>().WithMany().HasForeignKey(hold => hold.EventId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SeatRecord>(entity =>
        {
            entity.ToTable("seats", table => table.HasCheckConstraint(
                "ck_seats_expiry_needs_hold", "hold_id IS NOT NULL OR hold_expires_at IS NULL"));
            entity.HasKey(seat => new { seat.EventId, seat.RowNumber, seat.SeatNumber });
            entity.HasOne<EventRecord>().WithMany().HasForeignKey(seat => seat.EventId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<HoldRecord>().WithMany().HasForeignKey(seat => seat.HoldId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}