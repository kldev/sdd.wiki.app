using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213183703_Oidc : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "roles_reviewed_at",
            schema: "wiki",
            table: "users",
            type: "timestamp with time zone",
            nullable: true
        );

        migrationBuilder.CreateTable(
            name: "account_link_requests",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                issuer = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_account_link_requests", x => x.id);
                table.ForeignKey(
                    name: "fk_account_link_requests_decided_by_id",
                    column: x => x.decided_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_account_link_requests_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "external_identities",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                issuer = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                email_from_token = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_external_identities", x => x.id);
                table.ForeignKey(
                    name: "fk_external_identities_user_id",
                    column: x => x.user_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "oidc_settings",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                display_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                authority = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                client_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                client_secret_protected = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                client_secret_saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                scopes = table.Column<List<string>>(type: "text[]", nullable: false),
                allowed_domains = table.Column<List<string>>(type: "text[]", nullable: false),
                auto_provision = table.Column<bool>(type: "boolean", nullable: false),
                last_tested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_oidc_settings", x => x.id);
                table.CheckConstraint("ck_oidc_settings_single_row", "id = '0193d2a0-0000-7000-8000-000000000001'");
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_account_link_requests_decided_by_id",
            schema: "wiki",
            table: "account_link_requests",
            column: "decided_by_id"
        );

        migrationBuilder.CreateIndex(
            name: "ix_account_link_requests_pending_identity",
            schema: "wiki",
            table: "account_link_requests",
            columns: new[] { "issuer", "subject" },
            unique: true,
            filter: "status = 'Pending'"
        );

        migrationBuilder.CreateIndex(
            name: "ix_account_link_requests_user_id",
            schema: "wiki",
            table: "account_link_requests",
            column: "user_id"
        );

        migrationBuilder.CreateIndex(
            name: "ix_external_identities_issuer_subject",
            schema: "wiki",
            table: "external_identities",
            columns: new[] { "issuer", "subject" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_external_identities_user_id_issuer",
            schema: "wiki",
            table: "external_identities",
            columns: new[] { "user_id", "issuer" },
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "account_link_requests", schema: "wiki");

        migrationBuilder.DropTable(name: "external_identities", schema: "wiki");

        migrationBuilder.DropTable(name: "oidc_settings", schema: "wiki");

        migrationBuilder.DropColumn(name: "roles_reviewed_at", schema: "wiki", table: "users");
    }
}
