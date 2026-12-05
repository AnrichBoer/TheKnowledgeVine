using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdminDailyUpdateReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_release_at",
                table: "daily_updates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_shared_at",
                table: "daily_updates");

            migrationBuilder.AddColumn<int>(
                name: "publication_epoch",
                table: "daily_updates",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "daily_update_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    daily_update_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_version = table.Column<int>(type: "integer", nullable: false),
                    publication_epoch = table.Column<int>(type: "integer", nullable: false),
                    content_json = table.Column<string>(type: "jsonb", nullable: false),
                    submitted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    earliest_release_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    decision = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    release_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    feedback = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1),
                    is_baseline = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_update_revisions", x => x.id);
                    table.CheckConstraint("ck_note_revision_audit", "source_version>0 AND publication_epoch>0 AND version>0 AND jsonb_typeof(content_json)='object' AND ((decision='pending' AND reviewed_at IS NULL AND reviewed_by_user_id IS NULL AND release_at IS NULL AND feedback='') OR (decision='legacy' AND is_baseline AND reviewed_at IS NULL AND reviewed_by_user_id IS NULL AND release_at>=earliest_release_at AND feedback='') OR (decision IN ('approved','changes_requested') AND reviewed_at>=submitted_at AND reviewed_by_user_id IS NOT NULL AND ((decision='approved' AND release_at>=reviewed_at AND release_at>=earliest_release_at AND feedback='') OR (decision='changes_requested' AND release_at IS NULL AND feedback ~ '[^[:space:]]'))))");
                    table.CheckConstraint("ck_note_revision_decision", "decision IN ('pending','approved','changes_requested','legacy')");
                    table.ForeignKey(
                        name: "FK_daily_update_revisions_daily_updates_daily_update_id",
                        column: x => x.daily_update_id,
                        principalTable: "daily_updates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_update_revisions_users_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_update_revisions_users_submitted_by_user_id",
                        column: x => x.submitted_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_release_at",
                table: "daily_updates",
                sql: "(shared_at IS NULL AND release_at IS NULL) OR (shared_at IS NOT NULL AND release_at IS NOT NULL AND release_at >= shared_at)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_shared_at",
                table: "daily_updates",
                sql: "status = 'draft' OR shared_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_revisions_daily_update_id_source_version",
                table: "daily_update_revisions",
                columns: new[] { "daily_update_id", "source_version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_revisions_reviewed_by_user_id",
                table: "daily_update_revisions",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_update_revisions_submitted_by_user_id",
                table: "daily_update_revisions",
                column: "submitted_by_user_id");
            // Keep released historical content without fabricating an admin review. Unreleased
            // submissions become pending. No existing school/Identity row is rewritten.
            migrationBuilder.Sql("""
                INSERT INTO public.daily_update_revisions(id,daily_update_id,source_version,publication_epoch,content_json,
                    submitted_by_user_id,submitted_at,earliest_release_at,decision,release_at,feedback,version,is_baseline)
                SELECT gen_random_uuid(),n.id,n.version,n.publication_epoch,to_jsonb(n),n.updated_by_user_id,n.updated_at,n.release_at,
                    CASE WHEN n.release_at<=CURRENT_TIMESTAMP THEN 'legacy' ELSE 'pending' END,
                    CASE WHEN n.release_at<=CURRENT_TIMESTAMP THEN n.release_at ELSE NULL END,'',1,true
                FROM public.daily_updates n WHERE n.status='shared';
                """);
            migrationBuilder.Sql(PortalSql.ReadResource("daily_approval_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS(SELECT 1 FROM public.daily_update_revisions WHERE NOT is_baseline OR reviewed_at IS NOT NULL) THEN RAISE EXCEPTION 'Cannot roll back recorded submissions or reviews'; END IF; END $$;");
            migrationBuilder.Sql("DROP TRIGGER daily_updates_capture_submission ON public.daily_updates; DROP FUNCTION public.portal_capture_daily_submission(); DROP TRIGGER daily_update_revisions_check_write ON public.daily_update_revisions; DROP FUNCTION public.portal_check_note_review();");
            migrationBuilder.Sql(PortalSql.ReadResource("daily_approval_v1_down.sql"));
            migrationBuilder.DropTable(
                name: "daily_update_revisions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_release_at",
                table: "daily_updates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_shared_at",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "publication_epoch",
                table: "daily_updates");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_release_at",
                table: "daily_updates",
                sql: "(status = 'draft' AND release_at IS NULL) OR (status = 'shared' AND release_at IS NOT NULL AND release_at >= shared_at)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_shared_at",
                table: "daily_updates",
                sql: "(status = 'draft' AND shared_at IS NULL) OR (status = 'shared' AND shared_at IS NOT NULL)");
        }
    }
}
