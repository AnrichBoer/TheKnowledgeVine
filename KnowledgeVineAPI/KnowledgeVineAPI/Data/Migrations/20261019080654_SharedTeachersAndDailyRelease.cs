using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharedTeachersAndDailyRelease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.Sql("DROP TRIGGER students_check_teacher ON public.students; DROP TRIGGER daily_updates_check_write ON public.daily_updates;");
            migrationBuilder.AddColumn<DateTime>(
                name: "release_at",
                table: "daily_updates",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "student_teachers",
                columns: table => new
                {
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_teachers", x => new { x.student_id, x.teacher_user_id });
                    table.ForeignKey(
                        name: "FK_student_teachers_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_teachers_users_assigned_by_user_id",
                        column: x => x.assigned_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_teachers_users_teacher_user_id",
                        column: x => x.teacher_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("INSERT INTO public.student_teachers(student_id, teacher_user_id) SELECT id, teacher_user_id FROM public.students WHERE teacher_user_id IS NOT NULL;");
            migrationBuilder.DropForeignKey(
                name: "FK_students_users_teacher_user_id",
                table: "students");

            migrationBuilder.DropIndex(
                name: "IX_students_teacher_user_id",
                table: "students");

            migrationBuilder.DropColumn(
                name: "teacher_user_id",
                table: "students");

            // Preserve already-shared notes and all original audit/version fields.
            migrationBuilder.Sql("UPDATE public.daily_updates SET release_at = shared_at WHERE status = 'shared';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_release_at",
                table: "daily_updates",
                sql: "(status = 'draft' AND release_at IS NULL) OR (status = 'shared' AND release_at IS NOT NULL AND release_at >= shared_at)");

            migrationBuilder.CreateIndex(
                name: "IX_student_teachers_assigned_by_user_id",
                table: "student_teachers",
                column: "assigned_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_teachers_teacher_user_id",
                table: "student_teachers",
                column: "teacher_user_id");
            migrationBuilder.Sql(PortalSql.ReadResource("shared_teachers_release_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM public.student_teachers GROUP BY student_id HAVING count(*) > 1)
                       OR EXISTS (SELECT 1 FROM public.daily_updates WHERE release_at > CURRENT_TIMESTAMP) THEN
                        RAISE EXCEPTION 'Cannot roll back while multiple teacher assignments or unreleased notes exist';
                    END IF;
                END $$;
                """);
            migrationBuilder.AddColumn<Guid>(name: "teacher_user_id", table: "students", type: "uuid", nullable: true);
            migrationBuilder.Sql("""
                ALTER TABLE public.students DISABLE TRIGGER students_stamp_updated_at;
                UPDATE public.students s SET teacher_user_id = t.teacher_user_id FROM public.student_teachers t WHERE t.student_id = s.id;
                ALTER TABLE public.students ENABLE TRIGGER students_stamp_updated_at;
                """);
            migrationBuilder.Sql(PortalSql.ReadResource("shared_teachers_release_v1_down.sql"));
            migrationBuilder.DropTable(name: "student_teachers");
            migrationBuilder.DropCheckConstraint(name: "ck_daily_updates_release_at", table: "daily_updates");
            migrationBuilder.DropColumn(name: "release_at", table: "daily_updates");
            migrationBuilder.Sql("DROP FUNCTION public.portal_note_release_at(timestamptz);");
            migrationBuilder.CreateIndex(name: "IX_students_teacher_user_id", table: "students", column: "teacher_user_id");
            migrationBuilder.AddForeignKey(name: "FK_students_users_teacher_user_id", table: "students", column: "teacher_user_id", principalTable: "users", principalColumn: "id", onDelete: ReferentialAction.Restrict);
        }
    }
}
