using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seatly.Seating.Data.Migrations;

/// <inheritdoc />
public partial class _20261231141600_ProtectPublishedEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "country",
            schema: "seating",
            table: "events",
            type: "text",
            nullable: false,
            defaultValue: "Sweden");

        // Only for events that already existed, whose prices were in kronor. A new one must name its country.
        migrationBuilder.Sql("ALTER TABLE seating.events ALTER COLUMN country DROP DEFAULT;");

        migrationBuilder.AddCheckConstraint(
            name: "ck_events_country",
            schema: "seating",
            table: "events",
            sql: "country IN ('SriLanka', 'Sweden')");

        // F4: nobody can change what buyers were promised, not even with a direct update.
        migrationBuilder.Sql(
            """
            CREATE FUNCTION seating.refuse_event_change() RETURNS trigger LANGUAGE plpgsql AS
            $$
            BEGIN
                RAISE EXCEPTION 'A published event cannot be changed or deleted.';
            END
            $$;

            CREATE TRIGGER events_cannot_change BEFORE UPDATE OR DELETE ON seating.events
            FOR EACH ROW EXECUTE FUNCTION seating.refuse_event_change();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TRIGGER events_cannot_change ON seating.events;
            DROP FUNCTION seating.refuse_event_change();
            """);

        migrationBuilder.DropCheckConstraint(
            name: "ck_events_country",
            schema: "seating",
            table: "events");

        migrationBuilder.DropColumn(
            name: "country",
            schema: "seating",
            table: "events");
    }
}