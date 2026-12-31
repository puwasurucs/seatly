using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seatly.Payments.Data.Migrations;

/// <inheritdoc />
public partial class _20261231105142_CreateSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("payments");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The schema stays, because it also holds the migration history.
    }
}