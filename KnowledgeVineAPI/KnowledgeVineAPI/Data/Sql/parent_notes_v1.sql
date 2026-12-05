-- Incoming parent messages are separate from teacher reports and their release rules.
CREATE FUNCTION public.portal_parent_note_target(p_now timestamptz)
RETURNS date LANGUAGE plpgsql IMMUTABLE SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE v_date date := timezone('Africa/Johannesburg',p_now)::date+1;
BEGIN
    WHILE extract(isodow FROM v_date)>5 LOOP v_date:=v_date+1; END LOOP;
    RETURN v_date;
END;
$$;
CREATE FUNCTION public.portal_check_parent_note()
RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE v_now timestamptz:=clock_timestamp(); v_actor uuid;
BEGIN
    IF TG_OP='DELETE' THEN
        RAISE EXCEPTION 'Retain parent message history' USING ERRCODE='23514';
    END IF;
    IF TG_OP='INSERT' THEN v_actor:=NEW.parent_user_id;
    ELSIF NEW.cancelled_at IS NOT NULL THEN v_actor:=OLD.parent_user_id;
    ELSE v_actor:=NEW.reviewed_by_user_id; END IF;
    PERFORM 1 FROM public.users WHERE id=v_actor FOR SHARE;
    PERFORM 1 FROM public.students WHERE id=NEW.student_id AND is_active FOR SHARE;
    IF NOT FOUND OR NOT public.portal_user_is_ready(v_actor) THEN
        RAISE EXCEPTION 'Active account and enrolled student required' USING ERRCODE='42501';
    END IF;
    IF TG_OP='INSERT' OR NEW.cancelled_at IS NOT NULL THEN
        IF NOT public.portal_user_has_role(v_actor,'Parent') THEN
            RAISE EXCEPTION 'Linked parent required' USING ERRCODE='42501';
        END IF;
        PERFORM 1 FROM public.parent_students WHERE parent_user_id=v_actor AND student_id=NEW.student_id FOR SHARE;
        IF NOT FOUND THEN RAISE EXCEPTION 'Linked parent required' USING ERRCODE='42501'; END IF;
    ELSE
        IF NOT public.portal_teacher_is_ready(v_actor) THEN
            RAISE EXCEPTION 'Assigned teacher required' USING ERRCODE='42501';
        END IF;
        PERFORM 1 FROM public.student_teachers WHERE teacher_user_id=v_actor AND student_id=NEW.student_id FOR SHARE;
        IF NOT FOUND THEN RAISE EXCEPTION 'Assigned teacher required' USING ERRCODE='42501'; END IF;
    END IF;
    IF TG_OP='INSERT' THEN
        NEW.target_date:=public.portal_parent_note_target(v_now); NEW.sent_at:=v_now; NEW.version:=1;
        IF NEW.reviewed_at IS NOT NULL OR NEW.reviewed_by_user_id IS NOT NULL OR NEW.cancelled_at IS NOT NULL THEN
            RAISE EXCEPTION 'New notes must be unreviewed' USING ERRCODE='23514';
        END IF;
    ELSE
        IF NEW.id<>OLD.id OR NEW.student_id<>OLD.student_id OR NEW.parent_user_id<>OLD.parent_user_id
           OR NEW.message<>OLD.message OR NEW.target_date<>OLD.target_date OR NEW.sent_at<>OLD.sent_at
           OR OLD.reviewed_at IS NOT NULL OR OLD.cancelled_at IS NOT NULL THEN
            RAISE EXCEPTION 'Message and final decisions are immutable' USING ERRCODE='23514';
        END IF;
        IF NEW.cancelled_at IS NOT NULL THEN
            IF NEW.reviewed_at IS NOT NULL OR NEW.reviewed_by_user_id IS NOT NULL THEN
                RAISE EXCEPTION 'Reviewed messages cannot be cancelled' USING ERRCODE='23514';
            END IF;
            NEW.cancelled_at:=v_now;
        ELSE
            IF NEW.reviewed_by_user_id IS NULL OR NEW.reviewed_at IS NULL
               OR OLD.target_date>timezone('Africa/Johannesburg',v_now)::date THEN
                RAISE EXCEPTION 'Only due messages can be reviewed' USING ERRCODE='23514';
            END IF;
            NEW.reviewed_at:=v_now;
        END IF;
        NEW.version:=OLD.version+1;
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER parent_notes_check_write BEFORE INSERT OR UPDATE OR DELETE ON public.parent_notes
FOR EACH ROW EXECUTE FUNCTION public.portal_check_parent_note();
REVOKE ALL ON public.parent_notes FROM PUBLIC;
GRANT SELECT,INSERT,UPDATE ON public.parent_notes TO knowledgevine_app;
REVOKE DELETE ON public.parent_notes FROM knowledgevine_app;
REVOKE ALL ON FUNCTION public.portal_parent_note_target(timestamptz),public.portal_check_parent_note() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.portal_parent_note_target(timestamptz),public.portal_check_parent_note() TO knowledgevine_app;
