using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214103339_Audit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "audit_entries",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                login = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                target = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                result = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                details = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                via = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_entries", x => x.id);
                table.ForeignKey(
                    name: "fk_audit_entries_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull
                );
            }
        );

        migrationBuilder.CreateIndex(name: "ix_audit_entries_at", schema: "wiki", table: "audit_entries", column: "at");

        migrationBuilder.CreateIndex(
            name: "ix_audit_entries_kind_at",
            schema: "wiki",
            table: "audit_entries",
            columns: new[] { "kind", "at" }
        );

        migrationBuilder.CreateIndex(
            name: "ix_audit_entries_user_id_at",
            schema: "wiki",
            table: "audit_entries",
            columns: new[] { "user_id", "at" }
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "audit_entries", schema: "wiki");
    }
}
