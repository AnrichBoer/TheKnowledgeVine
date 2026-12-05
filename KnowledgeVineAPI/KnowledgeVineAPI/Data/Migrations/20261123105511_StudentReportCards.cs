using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class StudentReportCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.CreateTable(
                name: "student_report_cards",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    academic_year = table.Column<int>(type: "integer", nullable: false),
                    term = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    original_filename = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    byte_size = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    page_count = table.Column<int>(type: "integer", nullable: false),
                    uploaded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    uploaded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    first_published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    replaces_report_id = table.Column<Guid>(type: "uuid", nullable: true),
                    withdrawn_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cleanup_last_attempt_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cleanup_error = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_report_cards", x => x.id);
                    table.CheckConstraint("ck_report_content", "char_length(title) BETWEEN 1 AND 120 AND title ~ '[^[:space:]]' AND academic_year BETWEEN 2000 AND 2100 AND term BETWEEN 1 AND 4 AND byte_size BETWEEN 1 AND 10485760 AND page_count BETWEEN 1 AND 50 AND sha256 ~ '^[0-9a-f]{64}$' AND version>0");
                    table.CheckConstraint("ck_report_state", "status IN ('draft','published','withdrawn','expired') AND expires_at>uploaded_at AND ((published_at IS NULL AND first_published_at IS NULL AND published_by_user_id IS NULL) OR (published_at IS NOT NULL AND first_published_at IS NOT NULL AND published_by_user_id IS NOT NULL AND first_published_at<=published_at AND expires_at=first_published_at+interval '30 days')) AND (status<>'published' OR published_at IS NOT NULL) AND (status<>'withdrawn' OR withdrawn_at IS NOT NULL) AND (deleted_at IS NULL OR (status IN ('withdrawn','expired') AND cleanup_last_attempt_at IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_student_report_cards_student_report_cards_replaces_report_id",
                        column: x => x.replaces_report_id,
                        principalTable: "student_report_cards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_report_cards_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_report_cards_users_action_by_user_id",
                        column: x => x.action_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_report_cards_users_published_by_user_id",
                        column: x => x.published_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_report_cards_users_uploaded_by_user_id",
                        column: x => x.uploaded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "student_report_card_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_card_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source_version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_report_card_events", x => x.id);
                    table.CheckConstraint("ck_report_event", "kind IN ('uploaded','published','withdrawn','replaced','title_changed','expired','deleted','cleanup_failed') AND source_version>0");
                    table.ForeignKey(
                        name: "FK_student_report_card_events_student_report_cards_report_card~",
                        column: x => x.report_card_id,
                        principalTable: "student_report_cards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_report_card_events_users_actor_user_id",
                        column: x => x.actor_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_student_report_card_events_actor_user_id",
                table: "student_report_card_events",
                column: "actor_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_report_card_events_report_card_id_occurred_at",
                table: "student_report_card_events",
                columns: new[] { "report_card_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_action_by_user_id",
                table: "student_report_cards",
                column: "action_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_expires_at",
                table: "student_report_cards",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_published_by_user_id",
                table: "student_report_cards",
                column: "published_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_replaces_report_id",
                table: "student_report_cards",
                column: "replaces_report_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_student_id_uploaded_at",
                table: "student_report_cards",
                columns: new[] { "student_id", "uploaded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_student_report_cards_uploaded_by_user_id",
                table: "student_report_cards",
                column: "uploaded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_report_published_period",
                table: "student_report_cards",
                columns: new[] { "student_id", "academic_year", "term" },
                unique: true,
                filter: "status='published'");
            migrationBuilder.Sql(PortalSql.ReadResource("report_cards_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS(SELECT 1 FROM public.student_report_cards) THEN
                        RAISE EXCEPTION 'Retain report files and audit history; use a forward fix instead';
                    END IF;
                END $$;
                DROP TRIGGER report_event_write ON public.student_report_card_events;
                DROP TRIGGER report_write ON public.student_report_cards;
                DROP FUNCTION public.portal_report_event_write();
                DROP FUNCTION public.portal_report_write();
                """);
            migrationBuilder.DropTable(
                name: "student_report_card_events");

            migrationBuilder.DropTable(
                name: "student_report_cards");
        }
    }
}
