using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeacherWorkingCopies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_update_working_copies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    update_date = table.Column<DateOnly>(type: "date", nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    note_text = table.Column<string>(type: "text", nullable: false),
                    care_json = table.Column<string>(type: "jsonb", nullable: false),
                    base_note_version = table.Column<int>(type: "integer", nullable: true),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_request_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    submitted_note_version = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_update_working_copies", x => x.id);
                    table.CheckConstraint("ck_working_copy_content", "char_length(note_text)<=2000 AND jsonb_typeof(care_json)='object' AND state IN ('active','submitted','discarded') AND (state='active' OR (note_text='' AND care_json='{}'::jsonb))");
                    table.CheckConstraint("ck_working_copy_version", "version>0 AND (base_note_version IS NULL OR base_note_version>0) AND (submitted_note_version IS NULL OR submitted_note_version>0) AND last_request_hash ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "FK_daily_update_working_copies_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_update_working_copies_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_update_working_copies_users_updated_by_user_id",
                        column: x => x.updated_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_working_copies_created_by_user_id",
                table: "daily_update_working_copies",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_working_copies_student_id_update_date",
                table: "daily_update_working_copies",
                columns: new[] { "student_id", "update_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_working_copies_updated_by_user_id",
                table: "daily_update_working_copies",
                column: "updated_by_user_id");
            migrationBuilder.Sql(PortalSql.ReadResource("working_copies_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM public.daily_update_working_copies) THEN
                    RAISE EXCEPTION 'Working draft generations exist. Retain them and fix forward.';
                END IF; END $$;
                DROP FUNCTION public.portal_protect_working_copy() CASCADE;
                DROP FUNCTION public.portal_check_working_copy() CASCADE;
                """);
            migrationBuilder.DropTable(
                name: "daily_update_working_copies");
        }
    }
}
