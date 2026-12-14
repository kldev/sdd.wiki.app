using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214105141_Backups : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "backup_settings",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                endpoint = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                bucket = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                region = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                prefix = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                access_key_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                protected_secret = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                secret_saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                path_style = table.Column<bool>(type: "boolean", nullable: false),
                schedule_enabled = table.Column<bool>(type: "boolean", nullable: false),
                daily_at = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                keep_daily = table.Column<int>(type: "integer", nullable: false),
                keep_monthly = table.Column<int>(type: "integer", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_backup_settings", x => x.id);
            }
        );

        migrationBuilder.CreateTable(
            name: "backups",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                trigger = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                started_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                size = table.Column<long>(type: "bigint", nullable: true),
                files = table.Column<int>(type: "integer", nullable: true),
                spaces = table.Column<int>(type: "integer", nullable: true),
                pages = table.Column<int>(type: "integer", nullable: true),
                object_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                monthly = table.Column<bool>(type: "boolean", nullable: false),
                error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_backups", x => x.id);
                table.ForeignKey(
                    name: "fk_backups_started_by_id",
                    column: x => x.started_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "restore_runs",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                backup_id = table.Column<Guid>(type: "uuid", nullable: false),
                safety_backup_id = table.Column<Guid>(type: "uuid", nullable: true),
                space_key = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                started_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_restore_runs", x => x.id);
                table.ForeignKey(
                    name: "fk_restore_runs_started_by_id",
                    column: x => x.started_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_backups_single_running",
            schema: "wiki",
            table: "backups",
            column: "status",
            unique: true,
            filter: "status = 'Running'"
        );

        migrationBuilder.CreateIndex(name: "ix_backups_started_at", schema: "wiki", table: "backups", column: "started_at");

        migrationBuilder.CreateIndex(name: "ix_backups_started_by_id", schema: "wiki", table: "backups", column: "started_by_id");

        migrationBuilder.CreateIndex(name: "ix_restore_runs_started_at", schema: "wiki", table: "restore_runs", column: "started_at");

        migrationBuilder.CreateIndex(name: "ix_restore_runs_started_by_id", schema: "wiki", table: "restore_runs", column: "started_by_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "backup_settings", schema: "wiki");

        migrationBuilder.DropTable(name: "backups", schema: "wiki");

        migrationBuilder.DropTable(name: "restore_runs", schema: "wiki");
    }
}
