-- Approval gates both the API and SQL parent feed. Snapshot content is immutable.
CREATE OR REPLACE FUNCTION public.portal_check_daily_update()
RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog, public AS $$
DECLARE v_actor uuid; v_now timestamptz := clock_timestamp();
BEGIN
    IF TG_OP='INSERT' THEN
        v_actor:=NEW.created_by_user_id; NEW.updated_by_user_id:=v_actor;
        NEW.created_at:=v_now; NEW.version:=1; NEW.publication_epoch:=1;
        NEW.shared_at:=NULL; NEW.release_at:=NULL;
    ELSE
        v_actor:=NEW.updated_by_user_id;
        IF NEW.student_id IS DISTINCT FROM OLD.student_id OR NEW.update_date IS DISTINCT FROM OLD.update_date
            OR NEW.created_by_user_id IS DISTINCT FROM OLD.created_by_user_id THEN
            RAISE EXCEPTION 'A daily note cannot be moved' USING ERRCODE='23514';
        END IF;
        NEW.created_at:=OLD.created_at; NEW.version:=OLD.version+1;
        NEW.shared_at:=OLD.shared_at; NEW.release_at:=OLD.release_at;
        -- Before first publication, every saved change holds all earlier approvals.
        -- Once an approved snapshot is available, keep it during correction review.
        IF EXISTS(SELECT 1 FROM public.daily_update_revisions r WHERE r.daily_update_id=OLD.id
            AND r.publication_epoch=OLD.publication_epoch AND r.decision IN ('approved','legacy') AND r.release_at<=v_now) THEN
            NEW.publication_epoch:=OLD.publication_epoch;
        ELSE NEW.publication_epoch:=OLD.publication_epoch+1; END IF;
    END IF;
    PERFORM 1 FROM public.students WHERE id=NEW.student_id AND is_active FOR SHARE;
    IF NOT FOUND OR NOT EXISTS(SELECT 1 FROM public.student_teachers WHERE student_id=NEW.student_id AND teacher_user_id=v_actor)
        OR NOT public.portal_teacher_is_ready(v_actor) THEN
        RAISE EXCEPTION 'Only an active assigned teacher can write this note' USING ERRCODE='42501';
    END IF;
    NEW.updated_at:=v_now;
    IF NEW.status='shared' AND NEW.shared_at IS NULL THEN
        NEW.shared_at:=v_now; NEW.release_at:=public.portal_note_release_at(v_now);
    END IF;
    RETURN NEW;
END;
$$;

CREATE FUNCTION public.portal_capture_daily_submission()
RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog, public AS $$
BEGIN
    IF NEW.status='shared' THEN
        INSERT INTO public.daily_update_revisions(id,daily_update_id,source_version,publication_epoch,content_json,
            submitted_by_user_id,submitted_at,earliest_release_at,decision,feedback,version,is_baseline)
        VALUES(gen_random_uuid(),NEW.id,NEW.version,NEW.publication_epoch,to_jsonb(NEW),NEW.updated_by_user_id,
            NEW.updated_at,NEW.release_at,'pending','',1,false);
    END IF;
    RETURN NULL;
END;
$$;
CREATE TRIGGER daily_updates_capture_submission AFTER INSERT OR UPDATE ON public.daily_updates
FOR EACH ROW EXECUTE FUNCTION public.portal_capture_daily_submission();

CREATE FUNCTION public.portal_check_note_review()
RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog, public AS $$
DECLARE v_note public.daily_updates%ROWTYPE; v_now timestamptz:=clock_timestamp();
BEGIN
    IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain submission and review history' USING ERRCODE='23514'; END IF;
    IF TG_OP='INSERT' THEN
        SELECT * INTO v_note FROM public.daily_updates WHERE id=NEW.daily_update_id;
        IF pg_trigger_depth()<2 OR NOT FOUND OR NEW.content_json IS DISTINCT FROM to_jsonb(v_note)
            OR NEW.source_version<>v_note.version OR NEW.publication_epoch<>v_note.publication_epoch
            OR NEW.submitted_by_user_id<>v_note.updated_by_user_id OR NEW.submitted_at<>v_note.updated_at
            OR NEW.earliest_release_at IS DISTINCT FROM v_note.release_at
            OR NEW.decision<>'pending' OR NEW.reviewed_at IS NOT NULL OR NEW.reviewed_by_user_id IS NOT NULL
            OR NEW.release_at IS NOT NULL OR NEW.feedback<>'' OR NEW.version<>1 OR NEW.is_baseline THEN
            RAISE EXCEPTION 'Submissions are captured by the note trigger only' USING ERRCODE='42501';
        END IF;
        RETURN NEW;
    END IF;
    IF NEW.id IS DISTINCT FROM OLD.id OR NEW.daily_update_id IS DISTINCT FROM OLD.daily_update_id
        OR NEW.source_version IS DISTINCT FROM OLD.source_version OR NEW.publication_epoch IS DISTINCT FROM OLD.publication_epoch
        OR NEW.content_json IS DISTINCT FROM OLD.content_json OR NEW.submitted_by_user_id IS DISTINCT FROM OLD.submitted_by_user_id
        OR NEW.submitted_at IS DISTINCT FROM OLD.submitted_at OR NEW.earliest_release_at IS DISTINCT FROM OLD.earliest_release_at
        OR NEW.is_baseline IS DISTINCT FROM OLD.is_baseline THEN
        RAISE EXCEPTION 'Submitted content and original metadata are immutable' USING ERRCODE='23514';
    END IF;
    PERFORM 1 FROM public.users WHERE id=NEW.reviewed_by_user_id FOR SHARE;
    IF NOT public.portal_user_has_role(NEW.reviewed_by_user_id,'Admin') OR NOT public.portal_user_is_ready(NEW.reviewed_by_user_id) THEN
        RAISE EXCEPTION 'Active configured admin required' USING ERRCODE='42501';
    END IF;
    -- Serialize decisions with teacher saves and enrollment changes.
    PERFORM 1 FROM public.students s JOIN public.daily_updates n ON n.student_id=s.id
        WHERE n.id=NEW.daily_update_id AND s.is_active FOR UPDATE OF s;
    IF NOT FOUND THEN RAISE EXCEPTION 'Student is no longer enrolled' USING ERRCODE='42501'; END IF;
    SELECT * INTO v_note FROM public.daily_updates WHERE id=NEW.daily_update_id;
    IF OLD.decision<>'pending' OR v_note.version<>OLD.source_version OR v_note.status<>'shared'
        OR v_note.publication_epoch<>OLD.publication_epoch THEN
        RAISE EXCEPTION 'This submission changed or was already reviewed' USING ERRCODE='40001';
    END IF;
    IF NEW.decision NOT IN ('approved','changes_requested') OR char_length(NEW.feedback)>500
        OR (NEW.decision='changes_requested' AND NEW.feedback !~ '[^[:space:]]') THEN
        RAISE EXCEPTION 'Choose approval or explain the requested changes' USING ERRCODE='23514';
    END IF;
    NEW.reviewed_at:=v_now; NEW.version:=OLD.version+1;
    NEW.release_at:=CASE WHEN NEW.decision='approved' THEN greatest(v_now,NEW.earliest_release_at) ELSE NULL END;
    NEW.feedback:=CASE WHEN NEW.decision='approved' THEN '' ELSE btrim(NEW.feedback) END;
    RETURN NEW;
END;
$$;
CREATE TRIGGER daily_update_revisions_check_write BEFORE INSERT OR UPDATE OR DELETE ON public.daily_update_revisions
FOR EACH ROW EXECUTE FUNCTION public.portal_check_note_review();

CREATE OR REPLACE FUNCTION public.portal_save_daily_update(
    p_teacher_user_id uuid, p_student_id uuid, p_update_date date, p_note_text text,
    p_share boolean DEFAULT false, p_expected_version integer DEFAULT NULL)
RETURNS public.daily_updates LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog, public AS $$
DECLARE
    v_student public.students%ROWTYPE;
    v_note public.daily_updates%ROWTYPE;
    v_result public.daily_updates%ROWTYPE;
BEGIN
    IF p_update_date IS NULL OR p_note_text IS NULL OR p_share IS NULL THEN
        RAISE EXCEPTION 'A school date, note text and share choice are required' USING ERRCODE = '22023';
    END IF;
    PERFORM 1 FROM public.users WHERE id = p_teacher_user_id FOR SHARE;
    SELECT * INTO v_student FROM public.students WHERE id = p_student_id FOR UPDATE;
    IF NOT FOUND OR NOT v_student.is_active OR NOT EXISTS (SELECT 1 FROM public.student_teachers st WHERE st.student_id = p_student_id AND st.teacher_user_id = p_teacher_user_id)
       OR NOT public.portal_teacher_is_ready(p_teacher_user_id) THEN
        RAISE EXCEPTION 'Only the active assigned teacher can write this note' USING ERRCODE = '42501';
    END IF;
    SELECT * INTO v_note FROM public.daily_updates
    WHERE student_id = p_student_id AND update_date = p_update_date FOR UPDATE;
    IF FOUND THEN
        IF p_expected_version IS NULL OR p_expected_version <> v_note.version THEN
            RAISE EXCEPTION 'The note changed; reload before saving' USING ERRCODE = '40001';
        END IF;
        UPDATE public.daily_updates SET note_text = p_note_text,
            status = CASE WHEN p_share THEN 'shared' ELSE 'draft' END,
            updated_by_user_id = p_teacher_user_id
        WHERE id = v_note.id RETURNING * INTO v_result;
    ELSE
        IF p_expected_version IS NOT NULL THEN
            RAISE EXCEPTION 'The note no longer exists; reload before saving' USING ERRCODE = '40001';
        END IF;
        INSERT INTO public.daily_updates(id, student_id, update_date, note_text, status, created_by_user_id, updated_by_user_id)
        VALUES(gen_random_uuid(), p_student_id, p_update_date, p_note_text,
            CASE WHEN p_share THEN 'shared' ELSE 'draft' END, p_teacher_user_id, p_teacher_user_id)
        RETURNING * INTO v_result;
    END IF;
    RETURN v_result;
END;
$$;

CREATE OR REPLACE FUNCTION public.portal_parent_updates(
    p_parent_user_id uuid, p_student_id uuid DEFAULT NULL, p_limit integer DEFAULT 50, p_offset integer DEFAULT 0)
RETURNS TABLE(update_id uuid, student_id uuid, student_first_name text, student_last_name text,
    update_date date, note_text text, teacher_name text, shared_at timestamptz, updated_at timestamptz, edited_by_name text)
LANGUAGE plpgsql STABLE SECURITY INVOKER SET search_path = pg_catalog, public AS $$
BEGIN
    IF NOT public.portal_user_has_role(p_parent_user_id, 'Parent') OR NOT public.portal_user_is_ready(p_parent_user_id) THEN
        RAISE EXCEPTION 'Configured parent account required' USING ERRCODE = '42501';
    END IF;
    IF p_limit IS NULL OR p_limit NOT BETWEEN 1 AND 100 OR p_offset IS NULL OR p_offset < 0 THEN
        RAISE EXCEPTION 'Invalid feed pagination' USING ERRCODE = '22023';
    END IF;
    IF p_student_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM public.parent_students ps JOIN public.students s ON s.id = ps.student_id AND s.is_active WHERE ps.parent_user_id = p_parent_user_id AND ps.student_id = p_student_id
    ) THEN RAISE EXCEPTION 'Student access denied' USING ERRCODE = '42501'; END IF;
    RETURN QUERY
    SELECT d.id, s.id, s.first_name::text, s.last_name::text, d.update_date, (r.content_json->>'note_text')::text,
        (u.first_name || ' ' || u.last_name)::text, (SELECT min(r0.release_at) FROM public.daily_update_revisions r0 WHERE r0.daily_update_id=d.id AND r0.publication_epoch=r.publication_epoch AND r0.decision IN ('approved','legacy') AND r0.release_at<=CURRENT_TIMESTAMP), (r.content_json->>'updated_at')::timestamptz,
        CASE WHEN (r.decision='legacy' AND (r.content_json->>'updated_at')::timestamptz>r.release_at) OR r.source_version > (SELECT min(r0.source_version) FROM public.daily_update_revisions r0 WHERE r0.daily_update_id=d.id AND r0.publication_epoch=r.publication_epoch AND r0.decision IN ('approved','legacy')) THEN (editor.first_name || ' ' || editor.last_name)::text ELSE NULL END
    FROM public.daily_updates d
    JOIN LATERAL (SELECT * FROM public.daily_update_revisions x WHERE x.daily_update_id=d.id
        AND x.publication_epoch=d.publication_epoch AND x.decision IN ('approved','legacy') AND x.release_at<=CURRENT_TIMESTAMP
        ORDER BY x.source_version DESC LIMIT 1) r ON true
    JOIN public.students s ON s.id = d.student_id
    JOIN public.parent_students ps ON ps.student_id = s.id AND ps.parent_user_id = p_parent_user_id
    JOIN public.users u ON u.id = d.created_by_user_id
    JOIN public.users editor ON editor.id = (r.content_json->>'updated_by_user_id')::uuid
    WHERE s.is_active
        AND d.update_date >= make_date(extract(year FROM timezone('Africa/Johannesburg', CURRENT_TIMESTAMP))::integer, 1, 1)
        AND d.update_date < make_date(extract(year FROM timezone('Africa/Johannesburg', CURRENT_TIMESTAMP))::integer + 1, 1, 1)
        AND (p_student_id IS NULL OR s.id = p_student_id)
    ORDER BY d.update_date DESC, d.shared_at DESC, d.id LIMIT p_limit OFFSET p_offset;
END;
$$;
REVOKE EXECUTE ON ALL FUNCTIONS IN SCHEMA public FROM PUBLIC;
