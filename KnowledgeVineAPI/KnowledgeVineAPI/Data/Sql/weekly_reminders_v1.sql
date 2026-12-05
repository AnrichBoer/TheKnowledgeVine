-- Weekly reminder writes use the server clock and retain their original author/time.
CREATE FUNCTION public.portal_check_weekly_reminder()
RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path = pg_catalog, public AS $$
DECLARE v_now timestamptz := clock_timestamp();
BEGIN
    PERFORM 1 FROM public.users WHERE id=NEW.updated_by_user_id FOR SHARE;
    IF NOT public.portal_user_has_role(NEW.updated_by_user_id, 'Admin') OR NOT public.portal_user_is_ready(NEW.updated_by_user_id) THEN
        RAISE EXCEPTION 'Only an active configured admin can publish reminders' USING ERRCODE='42501';
    END IF;
    IF NEW.week_start <> date_trunc('week', timezone('Africa/Johannesburg', v_now))::date THEN
        RAISE EXCEPTION 'Only the current school week can be changed' USING ERRCODE='23514';
    END IF;
    IF TG_OP='INSERT' THEN
        NEW.created_by_user_id := NEW.updated_by_user_id;
        NEW.posted_at := v_now;
        NEW.version := 1;
    ELSE
        IF NEW.id IS DISTINCT FROM OLD.id OR NEW.week_start IS DISTINCT FROM OLD.week_start
           OR NEW.created_by_user_id IS DISTINCT FROM OLD.created_by_user_id OR NEW.posted_at IS DISTINCT FROM OLD.posted_at THEN
            RAISE EXCEPTION 'A reminder cannot be moved or its original author/time changed' USING ERRCODE='23514';
        END IF;
        NEW.version := OLD.version+1;
    END IF;
    NEW.updated_at := v_now;
    IF NEW.removed_at IS NOT NULL THEN
        IF TG_OP='UPDATE' AND OLD.removed_at IS NOT NULL THEN NEW.removed_at := OLD.removed_at;
        ELSE NEW.removed_at := v_now; END IF;
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER weekly_reminders_check_write BEFORE INSERT OR UPDATE ON public.weekly_reminders
FOR EACH ROW EXECUTE FUNCTION public.portal_check_weekly_reminder();
