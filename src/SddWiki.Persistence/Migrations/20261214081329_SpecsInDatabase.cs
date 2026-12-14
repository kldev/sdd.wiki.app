using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214081329_SpecsInDatabase : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // specs were read from pages until now: they are made again (demo seed, MCP), not moved; the children go by cascade
        migrationBuilder.Sql("DELETE FROM wiki.specs;");

        migrationBuilder.DropIndex(name: "ix_specs_space_id_folder_key", schema: "wiki", table: "specs");

        migrationBuilder.DropIndex(name: "ix_specs_space_id_key", schema: "wiki", table: "specs");

        migrationBuilder.DropPrimaryKey(name: "pk_spec_tasks", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropPrimaryKey(name: "pk_spec_requirements", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "folder", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "folder_key", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "has_design", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "has_requirements", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "has_tasks", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "key", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "code", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "covers", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "owner_login", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "code", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "criteria", schema: "wiki", table: "spec_requirements");

        migrationBuilder.AddColumn<int>(
            name: "approved_version",
            schema: "wiki",
            table: "specs",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<string>(name: "design_body", schema: "wiki", table: "specs", type: "text", nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "design_number",
            schema: "wiki",
            table: "specs",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<int>(
            name: "next_requirement_number",
            schema: "wiki",
            table: "specs",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<int>(
            name: "next_task_number",
            schema: "wiki",
            table: "specs",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<int>(name: "number", schema: "wiki", table: "specs", type: "integer", nullable: false, defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "revision",
            schema: "wiki",
            table: "specs",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<string>(
            name: "summary",
            schema: "wiki",
            table: "specs",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true
        );

        migrationBuilder.AlterColumn<string>(
            name: "title",
            schema: "wiki",
            table: "spec_tasks",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(500)",
            oldMaxLength: 500
        );

        migrationBuilder.AddColumn<Guid>(
            name: "id",
            schema: "wiki",
            table: "spec_tasks",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
        );

        migrationBuilder.AddColumn<List<Guid>>(
            name: "covered_requirement_ids",
            schema: "wiki",
            table: "spec_tasks",
            type: "uuid[]",
            nullable: false
        );

        migrationBuilder.AddColumn<string>(
            name: "notes",
            schema: "wiki",
            table: "spec_tasks",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true
        );

        migrationBuilder.AddColumn<int>(
            name: "number",
            schema: "wiki",
            table: "spec_tasks",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AlterColumn<string>(
            name: "title",
            schema: "wiki",
            table: "spec_requirements",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(500)",
            oldMaxLength: 500
        );

        migrationBuilder.AlterColumn<string>(
            name: "story",
            schema: "wiki",
            table: "spec_requirements",
            type: "character varying(2000)",
            maxLength: 2000,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "text",
            oldNullable: true
        );

        migrationBuilder.AddColumn<Guid>(
            name: "id",
            schema: "wiki",
            table: "spec_requirements",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
        );

        migrationBuilder.AddColumn<int>(
            name: "next_criterion_number",
            schema: "wiki",
            table: "spec_requirements",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<int>(
            name: "number",
            schema: "wiki",
            table: "spec_requirements",
            type: "integer",
            nullable: false,
            defaultValue: 0
        );

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "updated_at",
            schema: "wiki",
            table: "spec_requirements",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0))
        );

        migrationBuilder.AddColumn<int>(name: "design_number", schema: "wiki", table: "spec_approvals", type: "integer", nullable: true);

        migrationBuilder.AddPrimaryKey(name: "pk_spec_tasks", schema: "wiki", table: "spec_tasks", column: "id");

        migrationBuilder.AddPrimaryKey(name: "pk_spec_requirements", schema: "wiki", table: "spec_requirements", column: "id");

        migrationBuilder.CreateTable(
            name: "spec_changes",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                target = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                summary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                source = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                changed_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_changes", x => x.id);
                table.ForeignKey(
                    name: "fk_spec_changes_changed_by_id",
                    column: x => x.changed_by_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_spec_changes_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_counters",
            schema: "wiki",
            columns: table => new
            {
                space_id = table.Column<Guid>(type: "uuid", nullable: false),
                last = table.Column<int>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_counters", x => x.space_id);
                table.ForeignKey(
                    name: "fk_spec_counters_space_id",
                    column: x => x.space_id,
                    principalSchema: "wiki",
                    principalTable: "spaces",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_criteria",
            schema: "wiki",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_criteria", x => x.id);
                table.ForeignKey(
                    name: "fk_spec_criteria_requirement_id",
                    column: x => x.requirement_id,
                    principalSchema: "wiki",
                    principalTable: "spec_requirements",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateTable(
            name: "spec_design_versions",
            schema: "wiki",
            columns: table => new
            {
                spec_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                body = table.Column<string>(type: "text", nullable: false),
                note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_spec_design_versions", x => new { x.spec_id, x.number });
                table.ForeignKey(
                    name: "fk_spec_design_versions_author_id",
                    column: x => x.author_id,
                    principalSchema: "wiki",
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict
                );
                table.ForeignKey(
                    name: "fk_spec_design_versions_spec_id",
                    column: x => x.spec_id,
                    principalSchema: "wiki",
                    principalTable: "specs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );

        migrationBuilder.CreateIndex(
            name: "ix_specs_space_id_number",
            schema: "wiki",
            table: "specs",
            columns: new[] { "space_id", "number" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_tasks_spec_id_number",
            schema: "wiki",
            table: "spec_tasks",
            columns: new[] { "spec_id", "number" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_requirements_spec_id_number",
            schema: "wiki",
            table: "spec_requirements",
            columns: new[] { "spec_id", "number" },
            unique: true
        );

        migrationBuilder.CreateIndex(name: "ix_spec_changes_changed_by_id", schema: "wiki", table: "spec_changes", column: "changed_by_id");

        migrationBuilder.CreateIndex(
            name: "ix_spec_changes_spec_id_changed_at",
            schema: "wiki",
            table: "spec_changes",
            columns: new[] { "spec_id", "changed_at" }
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_criteria_requirement_id_number",
            schema: "wiki",
            table: "spec_criteria",
            columns: new[] { "requirement_id", "number" },
            unique: true
        );

        migrationBuilder.CreateIndex(
            name: "ix_spec_design_versions_author_id",
            schema: "wiki",
            table: "spec_design_versions",
            column: "author_id"
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM wiki.specs;");

        migrationBuilder.DropTable(name: "spec_changes", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_counters", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_criteria", schema: "wiki");

        migrationBuilder.DropTable(name: "spec_design_versions", schema: "wiki");

        migrationBuilder.DropIndex(name: "ix_specs_space_id_number", schema: "wiki", table: "specs");

        migrationBuilder.DropPrimaryKey(name: "pk_spec_tasks", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropIndex(name: "ix_spec_tasks_spec_id_number", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropPrimaryKey(name: "pk_spec_requirements", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropIndex(name: "ix_spec_requirements_spec_id_number", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "approved_version", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "design_body", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "design_number", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "next_requirement_number", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "next_task_number", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "number", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "revision", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "summary", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "id", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "covered_requirement_ids", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "notes", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "number", schema: "wiki", table: "spec_tasks");

        migrationBuilder.DropColumn(name: "id", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "next_criterion_number", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "number", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "updated_at", schema: "wiki", table: "spec_requirements");

        migrationBuilder.DropColumn(name: "design_number", schema: "wiki", table: "spec_approvals");

        migrationBuilder.AddColumn<string>(
            name: "folder",
            schema: "wiki",
            table: "specs",
            type: "character varying(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<string>(
            name: "folder_key",
            schema: "wiki",
            table: "specs",
            type: "character varying(300)",
            maxLength: 300,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<bool>(
            name: "has_design",
            schema: "wiki",
            table: "specs",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );

        migrationBuilder.AddColumn<bool>(
            name: "has_requirements",
            schema: "wiki",
            table: "specs",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );

        migrationBuilder.AddColumn<bool>(
            name: "has_tasks",
            schema: "wiki",
            table: "specs",
            type: "boolean",
            nullable: false,
            defaultValue: false
        );

        migrationBuilder.AddColumn<string>(
            name: "key",
            schema: "wiki",
            table: "specs",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AlterColumn<string>(
            name: "title",
            schema: "wiki",
            table: "spec_tasks",
            type: "character varying(500)",
            maxLength: 500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200
        );

        migrationBuilder.AddColumn<string>(
            name: "code",
            schema: "wiki",
            table: "spec_tasks",
            type: "character varying(8)",
            maxLength: 8,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<List<string>>(name: "covers", schema: "wiki", table: "spec_tasks", type: "text[]", nullable: false);

        migrationBuilder.AddColumn<string>(
            name: "owner_login",
            schema: "wiki",
            table: "spec_tasks",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true
        );

        migrationBuilder.AlterColumn<string>(
            name: "title",
            schema: "wiki",
            table: "spec_requirements",
            type: "character varying(500)",
            maxLength: 500,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200
        );

        migrationBuilder.AlterColumn<string>(
            name: "story",
            schema: "wiki",
            table: "spec_requirements",
            type: "text",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(2000)",
            oldMaxLength: 2000,
            oldNullable: true
        );

        migrationBuilder.AddColumn<string>(
            name: "code",
            schema: "wiki",
            table: "spec_requirements",
            type: "character varying(8)",
            maxLength: 8,
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<List<string>>(
            name: "criteria",
            schema: "wiki",
            table: "spec_requirements",
            type: "text[]",
            nullable: false
        );

        migrationBuilder.AddPrimaryKey(name: "pk_spec_tasks", schema: "wiki", table: "spec_tasks", columns: new[] { "spec_id", "code" });

        migrationBuilder.AddPrimaryKey(
            name: "pk_spec_requirements",
            schema: "wiki",
            table: "spec_requirements",
            columns: new[] { "spec_id", "code" }
        );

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
}
