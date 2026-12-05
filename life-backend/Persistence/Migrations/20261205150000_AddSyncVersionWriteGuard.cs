using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Life.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSyncVersionWriteGuard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Toda escritura toma el candado compartido antes de pedir su versión y lo conserva hasta
            // confirmar o revertir. El candado exclusivo con la misma clave (SyncHorizonReader) solo se
            // concede cuando no queda ninguna transacción con una versión sin confirmar.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION "SetSyncVersion"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    PERFORM pg_advisory_xact_lock_shared(7000214);
                    NEW."SyncVersion" := nextval('"SyncVersionSequence"');
                    RETURN NEW;
                END;
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION "SetSyncVersion"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    NEW."SyncVersion" := nextval('"SyncVersionSequence"');
                    RETURN NEW;
                END;
                $$;
                """);
        }
    }
}
