using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParentNoteShareWatermark : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "parent_note_share_enabled",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    enabled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parent_note_share_enabled", x => x.id);
                    table.CheckConstraint("ck_parent_note_share_enabled_singleton", "id = 1");
                });

            migrationBuilder.Sql(PortalSql.ReadResource("parent_note_share_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "parent_note_share_enabled");
        }
    }
}
