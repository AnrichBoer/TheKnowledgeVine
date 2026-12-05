using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParentTeacherMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "parent_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    target_date = table.Column<DateOnly>(type: "date", nullable: false),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parent_notes", x => x.id);
                    table.CheckConstraint("ck_parent_notes_message", "char_length(message) BETWEEN 1 AND 500 AND message ~ '[^[:space:]]'");
                    table.CheckConstraint("ck_parent_notes_state", "version>0 AND ((reviewed_at IS NULL AND reviewed_by_user_id IS NULL) OR (reviewed_at>=sent_at AND reviewed_by_user_id IS NOT NULL AND cancelled_at IS NULL)) AND (cancelled_at IS NULL OR cancelled_at>=sent_at)");
                    table.ForeignKey(
                        name: "FK_parent_notes_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_parent_notes_users_parent_user_id",
                        column: x => x.parent_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_parent_notes_users_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_parent_notes_parent_user_id_sent_at",
                table: "parent_notes",
                columns: new[] { "parent_user_id", "sent_at" });

            migrationBuilder.CreateIndex(
                name: "IX_parent_notes_reviewed_by_user_id",
                table: "parent_notes",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_parent_notes_student_id_target_date",
                table: "parent_notes",
                columns: new[] { "student_id", "target_date" });
            migrationBuilder.Sql(PortalSql.ReadResource("parent_notes_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM public.parent_notes) THEN
                    RAISE EXCEPTION 'Parent message history exists; retain it and fix forward.';
                  END IF;
                END $$;
                DROP FUNCTION public.portal_check_parent_note() CASCADE;
                DROP FUNCTION public.portal_parent_note_target(timestamptz);
                """);
            migrationBuilder.DropTable(
                name: "parent_notes");
        }
    }
}
