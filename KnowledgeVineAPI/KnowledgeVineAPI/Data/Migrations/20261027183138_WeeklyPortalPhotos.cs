using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class WeeklyPortalPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "photo_permissions",
                columns: table => new
                {
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    family_allowed = table.Column<bool>(type: "boolean", nullable: false),
                    group_allowed = table.Column<bool>(type: "boolean", nullable: false),
                    evidence = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    recorded_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_permissions", x => x.student_id);
                    table.CheckConstraint("ck_photo_permission", "version>0 AND char_length(evidence) BETWEEN 1 AND 500 AND evidence ~ '[^[:space:]]'");
                    table.ForeignKey(
                        name: "FK_photo_permissions_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_permissions_users_recorded_by_user_id",
                        column: x => x.recorded_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "photo_posts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    teacher_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    audience = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    subject_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    audience_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    caption = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    version = table.Column<int>(type: "integer", rowVersion: true, nullable: false, defaultValue: 1),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    submitted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    earliest_release_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    release_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    feedback = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_posts", x => x.id);
                    table.CheckConstraint("ck_photo_post_audience", "(audience='individual' AND student_id IS NOT NULL) OR (audience='group' AND student_id IS NULL)");
                    table.CheckConstraint("ck_photo_post_status", "status IN ('draft','pending','changes_requested','approved','withdrawn') AND version>0 AND char_length(caption)<=300 AND char_length(feedback)<=500 AND cardinality(subject_ids)<=20 AND cardinality(audience_ids)<=200 AND array_position(subject_ids,NULL) IS NULL AND array_position(audience_ids,NULL) IS NULL");
                    table.ForeignKey(
                        name: "FK_photo_posts_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_posts_users_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_posts_users_teacher_user_id",
                        column: x => x.teacher_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_posts_users_updated_by_user_id",
                        column: x => x.updated_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "photo_assets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    upload_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    bytes = table.Column<long>(type: "bigint", nullable: false),
                    removed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cleanup_error = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_assets", x => x.id);
                    table.CheckConstraint("ck_photo_asset", "width>0 AND height>0 AND width<=2560 AND height<=2560 AND bytes>0 AND upload_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "FK_photo_assets_photo_posts_post_id",
                        column: x => x.post_id,
                        principalTable: "photo_posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "photo_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: true),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()"),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    content_json = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_photo_events", x => x.id);
                    table.ForeignKey(
                        name: "FK_photo_events_photo_posts_post_id",
                        column: x => x.post_id,
                        principalTable: "photo_posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_events_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_photo_events_users_actor_id",
                        column: x => x.actor_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_photo_assets_expires_at",
                table: "photo_assets",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_photo_assets_post_id",
                table: "photo_assets",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_events_actor_id",
                table: "photo_events",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_events_post_id",
                table: "photo_events",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_events_student_id",
                table: "photo_events",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_permissions_recorded_by_user_id",
                table: "photo_permissions",
                column: "recorded_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_posts_expires_at",
                table: "photo_posts",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_photo_posts_reviewed_by_user_id",
                table: "photo_posts",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_posts_student_id",
                table: "photo_posts",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_photo_posts_teacher_user_id_week_start",
                table: "photo_posts",
                columns: new[] { "teacher_user_id", "week_start" });

            migrationBuilder.CreateIndex(
                name: "IX_photo_posts_updated_by_user_id",
                table: "photo_posts",
                column: "updated_by_user_id");
            migrationBuilder.Sql(PortalSql.ReadResource("photos_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM photo_posts) OR EXISTS(SELECT 1 FROM photo_permissions) THEN
                  RAISE EXCEPTION 'Photo or permission history exists; retain it and fix forward.'; END IF; END $$;
                DROP FUNCTION public.portal_photo_permissions_ok(uuid[],boolean);
                DROP FUNCTION public.portal_photo_permission_write() CASCADE;
                DROP FUNCTION public.portal_photo_post_write() CASCADE;
                DROP FUNCTION public.portal_photo_asset_write() CASCADE;
                DROP FUNCTION public.portal_photo_event_write() CASCADE;
                """);
            migrationBuilder.DropTable(
                name: "photo_assets");

            migrationBuilder.DropTable(
                name: "photo_events");

            migrationBuilder.DropTable(
                name: "photo_permissions");

            migrationBuilder.DropTable(
                name: "photo_posts");
        }
    }
}
