using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261214100307_SpecSearch : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "search_details",
            schema: "wiki",
            table: "specs",
            type: "text",
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<string>(
            name: "search_requirements",
            schema: "wiki",
            table: "specs",
            type: "text",
            nullable: false,
            defaultValue: ""
        );

        migrationBuilder.AddColumn<NpgsqlTsVector>(
            name: "search_vector",
            schema: "wiki",
            table: "specs",
            type: "tsvector",
            nullable: true,
            computedColumnSql: "setweight(to_tsvector('simple', 'SPEC ' || CASE WHEN number < 10 THEN '0' ELSE '' END || number::text || ' ' || title), 'A')\n|| setweight(to_tsvector('simple', coalesce(summary, '') || ' ' || left(search_requirements, 200000)), 'B')\n|| setweight(to_tsvector('simple', left(search_details, 200000)), 'C')",
            stored: true
        );

        migrationBuilder
            .CreateIndex(name: "ix_specs_search_vector", schema: "wiki", table: "specs", column: "search_vector")
            .Annotation("Npgsql:IndexMethod", "GIN");

        // specs written before this migration: the same text Spec.IndexForSearch keeps from now on
        migrationBuilder.Sql(
            """
            UPDATE wiki.specs s SET
                search_requirements = coalesce((
                    SELECT string_agg(
                        concat_ws(E'\n', 'R' || r.number || ' ' || r.title, r.story, (
                            SELECT string_agg('R' || r.number || '.' || c.number || ' ' || c.text, E'\n' ORDER BY c.position)
                            FROM wiki.spec_criteria c WHERE c.requirement_id = r.id)),
                        E'\n' ORDER BY r.position)
                    FROM wiki.spec_requirements r WHERE r.spec_id = s.id), ''),
                search_details = concat_ws(E'\n', (
                    SELECT string_agg(concat_ws(E'\n', 'T' || t.number || ' ' || t.title, t.notes), E'\n' ORDER BY t.number)
                    FROM wiki.spec_tasks t WHERE t.spec_id = s.id), s.design_body);
            """
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "ix_specs_search_vector", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "search_vector", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "search_details", schema: "wiki", table: "specs");

        migrationBuilder.DropColumn(name: "search_requirements", schema: "wiki", table: "specs");
    }
}
