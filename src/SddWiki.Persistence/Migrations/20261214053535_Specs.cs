using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214053535_Specs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "specs",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                space_id = table.Column<Guid>(type: "uuid", nullable: false),
                folder = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                folder_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                key = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                has_requirements = table.Column<bool>(type: "boolean", nullable: false),
                has_design = table.Column<bool>(type: "boolean", nullable: false),
                has_tasks = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_specs", x => x.id);
                table.ForeignKey(
                    name: "fk_specs_owner_id",
                    column: x => x.owner_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_specs_space_id",
                    column: x => x.space_id,
                    principalSchema: "wiki",
                    principalTable: "spaces",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_approvals",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                spec_version = table.Column<int>(type: "integer", nullable: false),
                approver_id = table.Column<Guid>(type: "uuid", nullable: false),
                requested_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_approvals", x => x.id);
                table.ForeignKey(
                    name: "fk_spec_approvals_approver_id",
                    column: x => x.approver_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_spec_approvals_requested_by_id",
                    column: x => x.requested_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_spec_approvals_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_phase_changes",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                to_phase = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                changed_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approval_id = table.Column<Guid>(type: "uuid", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_phase_changes", x => x.id);
                table.ForeignKey(
                    name: "fk_spec_phase_changes_changed_by_id",
                    column: x => x.changed_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_spec_phase_changes_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_requirements",
            schema: "wiki",
            columns: table => new
            {
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                story = table.Column<string>(type: "text", nullable: true),
                criteria = table.Column<List<string>>(type: "text[]", nullable: false),
                hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                approved_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                changed_in_version = table.Column<int>(type: "integer", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_requirements", x => new { x.spec_id, x.code });
                table.ForeignKey(
                    name: "fk_spec_requirements_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_tasks",
            schema: "wiki",
            columns: table => new
            {
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                owner_login = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                assignee_id = table.Column<Guid>(type: "uuid", nullable: true),
                estimate_hours = table.Column<int>(type: "integer", nullable: true),
                covers = table.Column<List<string>>(type: "text[]", nullable: false),
                pull_request = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_tasks", x => new { x.spec_id, x.code });
                table.ForeignKey(
                    name: "fk_spec_tasks_assignee_id",
                    column: x => x.assignee_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull
                );
                table.ForeignKey(
                    name: "fk_spec_tasks_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_approvals_approver_id_status",
            schema: "wiki",
            table: "spec_approvals",
            columns: new[] { "approver_id", "status" }
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_approvals_requested_by_id",
            schema: "wiki",
            table: "spec_approvals",
            column: "requested_by_id"
        );

        migrationBuilder.CreateIndex(name: "ix_spec_approvals_spec_id", schema: "wiki", table: "spec_approvals", column: "spec_id");

        migrationBuilder.CreateIndex(
            name: "ix_spec_phase_changes_changed_by_id",
            schema: "wiki",
            table: "spec_phase_changes",
            column: "changed_by_id"
        );

        migrationBuilder.CreateIndex(name: "ix_spec_phase_changes_spec_id", schema: "wiki", table: "spec_phase_changes", column: "spec_id");

        migrationBuilder.CreateIndex(name: "ix_spec_tasks_assignee_id", schema: "wiki", table: "spec_tasks", column: "assignee_id");

        migrationBuilder.CreateIndex(name: "ix_specs_owner_id", schema: "wiki", table: "specs", column: "owner_id");

        migrationBuilder.CreateIndex(
            name: "ix_specs_space_id_folder_key",
            schema: "wiki",
            table: "specs",
            columns: new[] { "space_id", "folder_key" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_specs_space_id_key",
            schema: "wiki",
            table: "specs",
            columns: new[] { "space_id", "key" },
            unique: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "spec_approvals", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_phase_changes", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_requirements", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_tasks", schema: "wiki");

        migrationBuilder.DropTable(name: "specs", schema: "wiki");
    }
}
