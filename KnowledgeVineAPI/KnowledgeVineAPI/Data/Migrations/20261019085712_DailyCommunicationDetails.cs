using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KnowledgeVineAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class DailyCommunicationDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_note",
                table: "daily_updates");

            migrationBuilder.AddColumn<string>(
                name: "breakfast",
                table: "daily_updates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "changes_visits",
                table: "daily_updates",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lunch",
                table: "daily_updates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mood_other",
                table: "daily_updates",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string[]>(
                name: "moods",
                table: "daily_updates",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<string>(
                name: "nap_end",
                table: "daily_updates",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nap_start",
                table: "daily_updates",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nap_status",
                table: "daily_updates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "potty_checks",
                table: "daily_updates",
                type: "text[]",
                nullable: false,
                defaultValueSql: "ARRAY[]::text[]");

            migrationBuilder.AddColumn<string>(
                name: "potty_notes",
                table: "daily_updates",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "snack",
                table: "daily_updates",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_care",
                table: "daily_updates",
                sql: "cardinality(potty_checks)<=4 AND coalesce(array_ndims(potty_checks),1)=1\nAND potty_checks <@ ARRAY['dry','wet','bm','toilet']::text[] AND array_position(potty_checks,NULL) IS NULL\nAND (changes_visits IS NULL OR changes_visits BETWEEN 0 AND 99)\nAND char_length(potty_notes)<=300\nAND (breakfast IS NULL OR breakfast IN ('all','some','little_none'))\nAND (snack IS NULL OR snack IN ('all','some','little_none'))\nAND (lunch IS NULL OR lunch IN ('all','some','little_none'))\nAND cardinality(moods)<=5 AND coalesce(array_ndims(moods),1)=1\nAND moods <@ ARRAY['happy','calm','tired','upset','other']::text[] AND array_position(moods,NULL) IS NULL\nAND char_length(mood_other)<=120 AND ('other'=ANY(moods) OR mood_other !~ '[^[:space:]]')\nAND (nap_status IS NULL OR nap_status IN ('no_nap','slept'))\nAND (nap_start IS NULL OR nap_start ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$')\nAND (nap_end IS NULL OR nap_end ~ '^([01][0-9]|2[0-3]):[0-5][0-9]$')\nAND (nap_status IS NOT DISTINCT FROM 'slept' OR (nap_start IS NULL AND nap_end IS NULL))\nAND (nap_start IS NULL OR nap_end IS NULL OR nap_end>nap_start)\nAND (status='draft' OR ((nap_start IS NULL)=(nap_end IS NULL)))");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_note",
                table: "daily_updates",
                sql: "char_length(note_text) <= 2000 AND (status = 'draft' OR note_text ~ '[^[:space:]]' OR cardinality(potty_checks)>0 OR changes_visits IS NOT NULL OR potty_notes ~ '[^[:space:]]' OR breakfast IS NOT NULL OR snack IS NOT NULL OR lunch IS NOT NULL OR cardinality(moods)>0 OR nap_status IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(PortalSql.ReadResource("portal_target_v1.sql"));
            // Refuse to silently discard the children's recorded care information.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM public.daily_updates WHERE cardinality(potty_checks)>0
                        OR changes_visits IS NOT NULL OR potty_notes ~ '[^[:space:]]'
                        OR breakfast IS NOT NULL OR snack IS NOT NULL OR lunch IS NOT NULL
                        OR cardinality(moods)>0 OR mood_other ~ '[^[:space:]]' OR nap_status IS NOT NULL
                        OR nap_start IS NOT NULL OR nap_end IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back while recorded daily care details exist';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_care",
                table: "daily_updates");

            migrationBuilder.DropCheckConstraint(
                name: "ck_daily_updates_note",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "breakfast",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "changes_visits",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "lunch",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "mood_other",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "moods",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "nap_end",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "nap_start",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "nap_status",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "potty_checks",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "potty_notes",
                table: "daily_updates");

            migrationBuilder.DropColumn(
                name: "snack",
                table: "daily_updates");

            migrationBuilder.AddCheckConstraint(
                name: "ck_daily_updates_note",
                table: "daily_updates",
                sql: "char_length(note_text) <= 2000 AND (status = 'draft' OR note_text ~ '[^[:space:]]')");
        }
    }
}
