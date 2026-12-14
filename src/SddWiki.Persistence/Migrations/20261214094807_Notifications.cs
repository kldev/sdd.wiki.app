using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214094807_Notifications : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "notifications",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                recipient_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                body = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                link = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notifications", x => x.id);
                table.ForeignKey(
                    name: "fk_notifications_actor_id",
                    column: x => x.actor_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull
                );
                table.ForeignKey(
                    name: "fk_notifications_recipient_id",
                    column: x => x.recipient_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(name: "ix_notifications_actor_id", schema: "wiki", table: "notifications", column: "actor_id");

        migrationBuilder.CreateIndex(
            name: "ix_notifications_recipient_id_created_at",
            schema: "wiki",
            table: "notifications",
            columns: new[] { "recipient_id", "created_at" }
        );

        migrationBuilder.CreateIndex(
            name: "ix_notifications_unread",
            schema: "wiki",
            table: "notifications",
            column: "recipient_id",
            filter: "read_at IS NULL"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "notifications", schema: "wiki");
    }
}
