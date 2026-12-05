using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParentPortalAgreement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "portal_agreements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    terms_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    terms_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    terms_text = table.Column<string>(type: "text", nullable: false),
                    privacy_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    privacy_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    privacy_text = table.Column<string>(type: "text", nullable: false),
                    accepted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portal_agreements", x => x.id);
                    table.CheckConstraint("ck_portal_agreement_documents", "terms_version ~ '[^[:space:]]' AND privacy_version ~ '[^[:space:]]' AND terms_sha256 ~ '^[0-9a-f]{64}$' AND privacy_sha256 ~ '^[0-9a-f]{64}$' AND char_length(terms_text)>0 AND char_length(privacy_text)>0");
                    table.ForeignKey(
                        name: "FK_portal_agreements_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_portal_agreements_user_id_terms_version_privacy_version",
                table: "portal_agreements",
                columns: new[] { "user_id", "terms_version", "privacy_version" },
                unique: true);

            migrationBuilder.Sql(PortalSql.ReadResource("parent_agreements_v1.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS (SELECT 1 FROM public.portal_agreements) THEN
                    RAISE EXCEPTION 'Acceptance evidence exists; retain it and fix forward or review an authorised retention/rollback procedure.';
                  END IF;
                END $$;
                DROP FUNCTION public.portal_protect_agreement() CASCADE;
                """);
            migrationBuilder.DropTable(
                name: "portal_agreements");
        }
    }
}
