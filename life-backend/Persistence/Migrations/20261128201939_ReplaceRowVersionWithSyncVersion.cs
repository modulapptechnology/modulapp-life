using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Life.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceRowVersionWithSyncVersion : Migration
    {
        private static readonly string[] _versionedTables =
        [
            "EmailVerificationTokens",
            "ExternalAccounts",
            "LoginAttempts",
            "PasswordResetTokens",
            "RefreshTokens",
            "SyncOperationLogs",
            "Users",
            "WorkspaceInvitations",
            "WorkspaceMembers",
            "Workspaces",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La concurrencia pasa a la columna de sistema xmin, que ya existe en cada tabla: no se crea.
            // EF genera aquí un renombrado de RowVersion a xmin que PostgreSQL no admite.
            migrationBuilder.Sql("""CREATE SEQUENCE "SyncVersionSequence" AS bigint;""");

            migrationBuilder.Sql(
                """
                CREATE FUNCTION "SetSyncVersion"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    NEW."SyncVersion" := nextval('"SyncVersionSequence"');
                    RETURN NEW;
                END;
                $$;
                """);

            foreach (var table in _versionedTables)
            {
                migrationBuilder.DropColumn(name: "RowVersion", table: table);

                migrationBuilder.AddColumn<long>(
                    name: "SyncVersion",
                    table: table,
                    type: "bigint",
                    nullable: false,
                    defaultValue: 0L);

                migrationBuilder.Sql(
                    $"""
                    CREATE TRIGGER "TR_{table}_SyncVersion" BEFORE INSERT OR UPDATE ON "{table}"
                    FOR EACH ROW EXECUTE FUNCTION "SetSyncVersion"();
                    """);

                // Las filas que ya existan reciben su versión al pasar por el trigger.
                migrationBuilder.Sql($"""UPDATE "{table}" SET "SyncVersion" = 0;""");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in _versionedTables)
            {
                migrationBuilder.Sql($"""DROP TRIGGER "TR_{table}_SyncVersion" ON "{table}";""");

                migrationBuilder.DropColumn(name: "SyncVersion", table: table);

                migrationBuilder.AddColumn<byte[]>(
                    name: "RowVersion",
                    table: table,
                    type: "bytea",
                    rowVersion: true,
                    nullable: false,
                    defaultValue: Array.Empty<byte>());
            }

            migrationBuilder.Sql("""DROP FUNCTION "SetSyncVersion"();""");
            migrationBuilder.Sql("""DROP SEQUENCE "SyncVersionSequence";""");
        }
    }
}
