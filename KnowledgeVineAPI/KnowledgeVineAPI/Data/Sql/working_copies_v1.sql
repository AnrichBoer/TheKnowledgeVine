-- Preserve old saved drafts without rewriting a daily note, approval or release.
INSERT INTO public.daily_update_working_copies(id,student_id,update_date,state,note_text,care_json,
    base_note_version,version,created_by_user_id,updated_by_user_id,created_at,updated_at,last_request_id,last_request_hash)
SELECT gen_random_uuid(),student_id,update_date,'active',note_text,
    jsonb_build_object('potty',potty_checks,'changesVisits',changes_visits,'pottyNotes',potty_notes,
    'breakfast',breakfast,'snack',snack,'lunch',lunch,'moods',moods,'moodOther',mood_other,
    'nap',nap_status,'napStart',nap_start,'napEnd',nap_end),version,1,
    created_by_user_id,updated_by_user_id,created_at,updated_at,gen_random_uuid(),repeat('0',64)
FROM public.daily_updates WHERE status='draft';

CREATE FUNCTION public.portal_check_working_copy() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain the draft generation; discard its content instead' USING ERRCODE='23514'; END IF;
    IF NOT public.portal_teacher_is_ready(NEW.updated_by_user_id)
        OR NOT EXISTS(SELECT 1 FROM public.students WHERE id=NEW.student_id AND is_active)
        OR NOT EXISTS(SELECT 1 FROM public.student_teachers WHERE student_id=NEW.student_id AND teacher_user_id=NEW.updated_by_user_id)
    THEN RAISE EXCEPTION 'An active assigned teacher is required' USING ERRCODE='42501'; END IF;
    IF TG_OP='UPDATE' THEN
        IF NEW.id<>OLD.id OR NEW.student_id<>OLD.student_id OR NEW.update_date<>OLD.update_date OR NEW.created_by_user_id<>OLD.created_by_user_id
        THEN RAISE EXCEPTION 'The working copy cannot be moved' USING ERRCODE='23514'; END IF;
        NEW.created_at:=OLD.created_at;NEW.version:=OLD.version+1;
    ELSE NEW.created_at:=clock_timestamp();NEW.version:=1; END IF;
    NEW.updated_at:=clock_timestamp();RETURN NEW;
END;
$$;
CREATE TRIGGER check_working_copy BEFORE INSERT OR UPDATE OR DELETE ON public.daily_update_working_copies
FOR EACH ROW EXECUTE FUNCTION public.portal_check_working_copy();

CREATE FUNCTION public.portal_protect_working_copy() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS(SELECT 1 FROM public.daily_update_working_copies WHERE student_id=NEW.student_id AND update_date=NEW.update_date AND state='active')
    THEN RAISE EXCEPTION 'Use the current working copy and its version' USING ERRCODE='40001'; END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER protect_working_copy BEFORE INSERT OR UPDATE ON public.daily_updates
FOR EACH ROW EXECUTE FUNCTION public.portal_protect_working_copy();
