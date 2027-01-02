using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seatly.Seating.Data.Migrations;

/// <inheritdoc />
public partial class _20270102015055_AllowEventEdits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // F4: what buyers were promised cannot change, not even with a direct update. A column that is added later cannot
        // change either, until this function allows it.
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION seating.refuse_event_change() RETURNS trigger LANGUAGE plpgsql AS
            $$
            BEGIN
                IF TG_OP = 'UPDATE'
                    AND to_jsonb(NEW) - 'name' - 'starts_at' = to_jsonb(OLD) - 'name' - 'starts_at' THEN
                    RETURN NEW;
                END IF;

                RAISE EXCEPTION 'Only the name and start time of a published event can change, and it cannot be deleted.';
            END
            $$;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION seating.refuse_event_change() RETURNS trigger LANGUAGE plpgsql AS
            $$
            BEGIN
                RAISE EXCEPTION 'A published event cannot be changed or deleted.';
            END
            $$;
            """);
    }
}