using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seatly.Seating.Data.Migrations;

/// <inheritdoc />
public partial class _20261231120833_AddHolds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "seating");

        migrationBuilder.CreateTable(
            name: "events",
            schema: "seating",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                on_sale_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_events", x => x.id);
                table.CheckConstraint("ck_events_price", "price > 0");
                table.CheckConstraint("ck_events_sale_times", "on_sale_at < starts_at");
            });

        migrationBuilder.CreateTable(
            name: "holds",
            schema: "seating",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                secret_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_holds", x => x.id);
                table.ForeignKey(
                    name: "fk_holds_events_event_id",
                    column: x => x.event_id,
                    principalSchema: "seating",
                    principalTable: "events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "seats",
            schema: "seating",
            columns: table => new
            {
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                row_number = table.Column<int>(type: "integer", nullable: false),
                seat_number = table.Column<int>(type: "integer", nullable: false),
                hold_id = table.Column<Guid>(type: "uuid", nullable: true),
                hold_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_seats", x => new { x.event_id, x.row_number, x.seat_number });
                table.CheckConstraint("ck_seats_expiry_needs_hold", "hold_id IS NOT NULL OR hold_expires_at IS NULL");
                table.ForeignKey(
                    name: "fk_seats_events_event_id",
                    column: x => x.event_id,
                    principalSchema: "seating",
                    principalTable: "events",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_seats_holds_hold_id",
                    column: x => x.hold_id,
                    principalSchema: "seating",
                    principalTable: "holds",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "seats",
            schema: "seating");

        migrationBuilder.DropTable(
            name: "holds",
            schema: "seating");

        migrationBuilder.DropTable(
            name: "events",
            schema: "seating");
    }
}