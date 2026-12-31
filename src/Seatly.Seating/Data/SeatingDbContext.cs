using Microsoft.EntityFrameworkCore;

namespace Seatly.Seating.Data;

internal sealed class SeatingDbContext(DbContextOptions<SeatingDbContext> options) : DbContext(options)
{
    public const string Schema = "seating";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
    }
}