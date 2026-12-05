-- Private, short-lived document delivery. No prior school records are rewritten.
CREATE FUNCTION public.portal_report_write() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE at_time timestamptz := clock_timestamp(); predecessor public.student_report_cards; anchor timestamptz;
BEGIN
    IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain minimal report audit metadata' USING ERRCODE='23514'; END IF;
    IF TG_OP='INSERT' THEN
        IF (NOT public.portal_user_is_ready(NEW.uploaded_by_user_id) OR NOT public.portal_user_has_role(NEW.uploaded_by_user_id,'Admin')) OR NEW.action_by_user_id IS DISTINCT FROM NEW.uploaded_by_user_id
            OR NOT EXISTS(SELECT 1 FROM public.students WHERE id=NEW.student_id AND is_active)
            OR NEW.status<>'draft' OR NEW.published_at IS NOT NULL OR NEW.deleted_at IS NOT NULL OR NEW.withdrawn_at IS NOT NULL THEN
            RAISE EXCEPTION 'An active administrator must prepare an enrolled student report' USING ERRCODE='23514';
        END IF;
        NEW.uploaded_at:=at_time; NEW.expires_at:=at_time+interval '7 days'; NEW.version:=1;
        NEW.first_published_at:=NULL; NEW.published_by_user_id:=NULL;
        NEW.cleanup_last_attempt_at:=NULL; NEW.cleanup_error:='';
        IF NEW.replaces_report_id IS NOT NULL THEN
            SELECT * INTO predecessor FROM public.student_report_cards WHERE id=NEW.replaces_report_id;
            IF predecessor.id IS NULL OR predecessor.student_id<>NEW.student_id OR predecessor.academic_year<>NEW.academic_year OR predecessor.term<>NEW.term
                OR predecessor.first_published_at IS NULL OR predecessor.expires_at<=at_time OR predecessor.status NOT IN ('published','withdrawn') THEN
                RAISE EXCEPTION 'Choose a current report to replace' USING ERRCODE='23514';
            END IF;
            NEW.expires_at:=least(NEW.expires_at,predecessor.expires_at);
        END IF;
        RETURN NEW;
    END IF;
    IF (NEW.id,NEW.student_id,NEW.academic_year,NEW.term,NEW.original_filename,NEW.byte_size,NEW.sha256,NEW.page_count,NEW.uploaded_by_user_id,NEW.uploaded_at,NEW.replaces_report_id)
        IS DISTINCT FROM (OLD.id,OLD.student_id,OLD.academic_year,OLD.term,OLD.original_filename,OLD.byte_size,OLD.sha256,OLD.page_count,OLD.uploaded_by_user_id,OLD.uploaded_at,OLD.replaces_report_id) THEN
        RAISE EXCEPTION 'Report files, student and period are immutable' USING ERRCODE='23514';
    END IF;
    IF OLD.deleted_at IS NOT NULL THEN RAISE EXCEPTION 'Deleted report metadata is immutable' USING ERRCODE='23514'; END IF;
    IF NEW.status IS DISTINCT FROM OLD.status OR NEW.title IS DISTINCT FROM OLD.title THEN
        IF NEW.status='expired' THEN
            IF OLD.expires_at>at_time OR NEW.title IS DISTINCT FROM OLD.title THEN RAISE EXCEPTION 'Report is not due for expiry' USING ERRCODE='23514'; END IF;
        ELSE
            IF (NOT public.portal_user_is_ready(NEW.action_by_user_id) OR NOT public.portal_user_has_role(NEW.action_by_user_id,'Admin')) THEN RAISE EXCEPTION 'An active administrator must manage reports' USING ERRCODE='23514'; END IF;
            IF NEW.status='published' THEN
                IF OLD.status<>'draft' OR OLD.expires_at<=at_time OR NOT EXISTS(SELECT 1 FROM public.students WHERE id=NEW.student_id AND is_active) THEN
                    RAISE EXCEPTION 'Only an available draft can be published' USING ERRCODE='23514';
                END IF;
                IF NEW.replaces_report_id IS NULL THEN
                    IF EXISTS(SELECT 1 FROM public.student_report_cards WHERE student_id=NEW.student_id AND academic_year=NEW.academic_year AND term=NEW.term AND first_published_at IS NOT NULL) THEN
                        RAISE EXCEPTION 'Use the replacement workflow for this period' USING ERRCODE='23514';
                    END IF;
                    anchor:=at_time;
                ELSE
                    SELECT * INTO predecessor FROM public.student_report_cards WHERE id=NEW.replaces_report_id;
                    IF predecessor.status<>'withdrawn' OR predecessor.first_published_at IS NULL OR predecessor.expires_at<=at_time
                        OR EXISTS(SELECT 1 FROM public.student_report_cards WHERE replaces_report_id=predecessor.id AND first_published_at IS NOT NULL) THEN
                        RAISE EXCEPTION 'The replaced report changed or expired' USING ERRCODE='23514';
                    END IF;
                    anchor:=predecessor.first_published_at;
                END IF;
                NEW.published_at:=at_time; NEW.first_published_at:=anchor;
                NEW.published_by_user_id:=NEW.action_by_user_id; NEW.expires_at:=anchor+interval '30 days';
            ELSIF NEW.status='withdrawn' THEN
                IF OLD.status NOT IN ('draft','published') OR NEW.title IS DISTINCT FROM OLD.title THEN RAISE EXCEPTION 'Report cannot be withdrawn again' USING ERRCODE='23514'; END IF;
                NEW.withdrawn_at:=at_time;
            ELSIF NOT (NEW.status='draft' AND OLD.status='draft' AND OLD.expires_at>at_time) THEN
                RAISE EXCEPTION 'Invalid report transition' USING ERRCODE='23514';
            END IF;
        END IF;
    END IF;
    IF NOT (OLD.status='draft' AND NEW.status='published') AND
        (NEW.published_at,NEW.first_published_at,NEW.published_by_user_id,NEW.expires_at) IS DISTINCT FROM
        (OLD.published_at,OLD.first_published_at,OLD.published_by_user_id,OLD.expires_at) THEN
        RAISE EXCEPTION 'Report retention/publication cannot be extended' USING ERRCODE='23514';
    END IF;
    IF NOT (NEW.status='withdrawn' AND OLD.status<>'withdrawn') AND NEW.withdrawn_at IS DISTINCT FROM OLD.withdrawn_at THEN
        RAISE EXCEPTION 'Retain report withdrawal evidence' USING ERRCODE='23514';
    END IF;
    IF (NEW.deleted_at,NEW.cleanup_last_attempt_at,NEW.cleanup_error) IS DISTINCT FROM (OLD.deleted_at,OLD.cleanup_last_attempt_at,OLD.cleanup_error) THEN
        IF NOT (NEW.status IN ('withdrawn','expired') OR OLD.expires_at<=at_time) THEN RAISE EXCEPTION 'Report is not due for deletion' USING ERRCODE='23514'; END IF;
        NEW.cleanup_last_attempt_at:=at_time;
        IF NEW.deleted_at IS NOT NULL THEN NEW.deleted_at:=at_time; NEW.cleanup_error:=''; END IF;
    END IF;
    NEW.version:=OLD.version+1;
    RETURN NEW;
END;
$$;
CREATE TRIGGER report_write BEFORE INSERT OR UPDATE OR DELETE ON public.student_report_cards
FOR EACH ROW EXECUTE FUNCTION public.portal_report_write();

CREATE FUNCTION public.portal_report_event_write() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP<>'INSERT' THEN RAISE EXCEPTION 'Report events are append-only' USING ERRCODE='23514'; END IF;
    IF NEW.actor_user_id IS NOT NULL AND (NOT public.portal_user_is_ready(NEW.actor_user_id) OR NOT public.portal_user_has_role(NEW.actor_user_id,'Admin')) THEN
        RAISE EXCEPTION 'Only administrators record report actions' USING ERRCODE='23514';
    END IF;
    IF NEW.actor_user_id IS NULL AND NEW.kind NOT IN ('expired','deleted','cleanup_failed') THEN
        RAISE EXCEPTION 'An administrator must be recorded for this event' USING ERRCODE='23514';
    END IF;
    IF NOT EXISTS(SELECT 1 FROM public.student_report_cards WHERE id=NEW.report_card_id AND version=NEW.source_version) THEN
        RAISE EXCEPTION 'Report event must match its saved version' USING ERRCODE='23514';
    END IF;
    NEW.occurred_at:=clock_timestamp(); RETURN NEW;
END;
$$;
CREATE TRIGGER report_event_write BEFORE INSERT OR UPDATE OR DELETE ON public.student_report_card_events
FOR EACH ROW EXECUTE FUNCTION public.portal_report_event_write();

DO $report_grants$
BEGIN
    IF EXISTS(SELECT 1 FROM pg_roles WHERE rolname='knowledgevine_app') THEN
        GRANT SELECT,INSERT,UPDATE ON public.student_report_cards TO knowledgevine_app;
        GRANT SELECT,INSERT ON public.student_report_card_events TO knowledgevine_app;
        REVOKE DELETE ON public.student_report_cards FROM knowledgevine_app;
        REVOKE UPDATE,DELETE ON public.student_report_card_events FROM knowledgevine_app;
    END IF;
END $report_grants$;
