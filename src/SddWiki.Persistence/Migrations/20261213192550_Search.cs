using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace SddWiki.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213192550_Search : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "content",
            schema: "wiki",
            table: "pages",
            type: "text",
            nullable: false,
            defaultValue: ""
        );

        // pages saved before this migration: their newest text is in page_versions
        migrationBuilder.Sql(
            """
            UPDATE wiki.pages AS p SET content = v.content
            FROM wiki.page_versions AS v
            WHERE v.page_id = p.id AND v.number = p.current_version;
            """
        );

        migrationBuilder.AddColumn<NpgsqlTsVector>(
            name: "search_vector",
            schema: "wiki",
            table: "pages",
            type: "tsvector",
            nullable: true,
            computedColumnSql: "setweight(to_tsvector('simple', title), 'A')\n|| setweight(to_tsvector('simple', translate(path, '/-_.', '    ')), 'B')\n|| setweight(to_tsvector('simple', coalesce(summary, '')), 'B')\n|| setweight(to_tsvector('simple', left(content, 200000)), 'C')",
            stored: true
        );

        migrationBuilder
            .CreateIndex(name: "ix_pages_search_vector", schema: "wiki", table: "pages", column: "search_vector")
            .Annotation("Npgsql:IndexMethod", "GIN");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "ix_pages_search_vector", schema: "wiki", table: "pages");

        migrationBuilder.DropColumn(name: "search_vector", schema: "wiki", table: "pages");

        migrationBuilder.DropColumn(name: "content", schema: "wiki", table: "pages");
    }
}
