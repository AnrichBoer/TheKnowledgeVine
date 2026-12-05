using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class WeeklyParentReminder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.CreateTable(
                name: "weekly_reminders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    posted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    removed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_weekly_reminders", x => x.id);
                    table.CheckConstraint("ck_weekly_reminders_audit", "version>0 AND updated_at>=posted_at AND (removed_at IS NULL OR (removed_at>=posted_at AND removed_at<=updated_at))");
                    table.CheckConstraint("ck_weekly_reminders_content", "title ~ '[^[:space:]]' AND message ~ '[^[:space:]]'");
                    table.CheckConstraint("ck_weekly_reminders_week", "extract(isodow FROM week_start)=1 AND week_start=(date_trunc('week', timezone('Africa/Johannesburg', posted_at)))::date");
                    table.ForeignKey(
                        name: "FK_weekly_reminders_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_weekly_reminders_users_updated_by_user_id",
                        column: x => x.updated_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_weekly_reminders_created_by_user_id",
                table: "weekly_reminders",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_weekly_reminders_updated_by_user_id",
                table: "weekly_reminders",
                column: "updated_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_weekly_reminders_week_start",
                table: "weekly_reminders",
                column: "week_start",
                unique: true);
            migrationBuilder.Sql(PortalSql.ReadResource("weekly_reminders_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS(SELECT 1 FROM public.weekly_reminders) THEN RAISE EXCEPTION 'Cannot roll back while reminder history exists'; END IF; END $$;");
            migrationBuilder.Sql("DROP TRIGGER weekly_reminders_check_write ON public.weekly_reminders; DROP FUNCTION public.portal_check_weekly_reminder();");
            migrationBuilder.DropTable(
                name: "weekly_reminders");
        }
    }
}
