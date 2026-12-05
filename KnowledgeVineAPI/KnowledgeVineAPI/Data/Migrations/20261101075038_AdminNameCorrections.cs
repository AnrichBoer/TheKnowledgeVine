using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdminNameCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "profile_changes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    before_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    before_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    after_first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    after_last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_changes", x => x.id);
                    table.CheckConstraint("ck_profile_change_names", "before_first_name ~ '[^[:space:]]' AND before_last_name ~ '[^[:space:]]' AND after_first_name ~ '[^[:space:]]' AND after_last_name ~ '[^[:space:]]' AND (before_first_name <> after_first_name OR before_last_name <> after_last_name)");
                    table.CheckConstraint("ck_profile_change_target", "(user_id IS NOT NULL) <> (student_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_profile_changes_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_profile_changes_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_profile_changes_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_profile_changes_actor_user_id",
                table: "profile_changes",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_profile_changes_student_id",
                table: "profile_changes",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_profile_changes_user_id",
                table: "profile_changes",
                column: "user_id");
            migrationBuilder.Sql(PortalSql.ReadResource("profile_changes_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM public.profile_changes) THEN
                    RAISE EXCEPTION 'Profile correction history exists; retain it and fix forward.';
                END IF; END $$;
                DROP FUNCTION public.portal_check_profile_change() CASCADE;
                """);
            migrationBuilder.DropTable(
                name: "profile_changes");
        }
    }
}
