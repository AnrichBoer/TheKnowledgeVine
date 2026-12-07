-- Watermark and backfill for parent "new note" mail.
-- Safe when parent_note_share_mail already has rows: existing sent_at values stay.
INSERT INTO public.parent_note_share_enabled (id, enabled_at)
VALUES (1, clock_timestamp())
ON CONFLICT (id) DO NOTHING;

INSERT INTO public.parent_note_share_mail (daily_update_id, sent_at)
SELECT note.id, enabled.enabled_at
FROM public.daily_updates AS note
CROSS JOIN public.parent_note_share_enabled AS enabled
WHERE enabled.id = 1
    AND EXISTS (
        SELECT 1
        FROM public.daily_update_revisions AS revision
        WHERE revision.daily_update_id = note.id
            AND revision.publication_epoch = note.publication_epoch
            AND revision.decision IN ('approved', 'legacy')
            AND revision.release_at IS NOT NULL
            AND revision.release_at <= enabled.enabled_at)
ON CONFLICT (daily_update_id) DO NOTHING;

-- Roles are absent in some dev/CI databases. Skip ownership and grants there.
DO $parent_note_share_grants$
DECLARE
    sequence_name text;
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'knowledgevine_migrator') THEN
        ALTER TABLE public.parent_feed_seen OWNER TO knowledgevine_migrator;
        ALTER TABLE public.parent_note_share_mail OWNER TO knowledgevine_migrator;
        ALTER TABLE public.parent_note_share_enabled OWNER TO knowledgevine_migrator;
    END IF;

    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'knowledgevine_app') THEN
        GRANT SELECT, INSERT, UPDATE ON TABLE
            public.parent_feed_seen,
            public.parent_note_share_mail,
            public.parent_note_share_enabled
            TO knowledgevine_app;
        REVOKE DELETE ON TABLE
            public.parent_feed_seen,
            public.parent_note_share_mail,
            public.parent_note_share_enabled
            FROM knowledgevine_app;

        FOR sequence_name IN
            SELECT pg_get_serial_sequence(format('%I.%I', 'public', columns.table_name), columns.column_name)
            FROM information_schema.columns AS columns
            WHERE columns.table_schema = 'public'
                AND columns.table_name IN ('parent_feed_seen', 'parent_note_share_mail', 'parent_note_share_enabled')
                AND pg_get_serial_sequence(format('%I.%I', 'public', columns.table_name), columns.column_name) IS NOT NULL
        LOOP
            EXECUTE format('GRANT USAGE, SELECT ON SEQUENCE %s TO knowledgevine_app', sequence_name);
        END LOOP;
    END IF;
END
$parent_note_share_grants$;
