-- Append-only history for administrator name corrections. No existing records are rewritten.
CREATE FUNCTION public.portal_check_profile_change() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE current_first text; current_last text;
BEGIN
    IF TG_OP <> 'INSERT' THEN
        RAISE EXCEPTION 'Retain profile correction history' USING ERRCODE='23514';
    END IF;
    IF NOT public.portal_user_has_role(NEW.actor_user_id, 'Admin') THEN
        RAISE EXCEPTION 'An active administrator must record name corrections' USING ERRCODE='23514';
    END IF;
    IF NEW.user_id IS NOT NULL THEN
        SELECT first_name,last_name INTO current_first,current_last FROM public.users WHERE id=NEW.user_id;
    ELSE
        SELECT first_name,last_name INTO current_first,current_last FROM public.students WHERE id=NEW.student_id;
    END IF;
    IF current_first IS DISTINCT FROM NEW.after_first_name OR current_last IS DISTINCT FROM NEW.after_last_name THEN
        RAISE EXCEPTION 'Profile correction must match the saved name' USING ERRCODE='23514';
    END IF;
    NEW.changed_at := clock_timestamp();
    RETURN NEW;
END;
$$;
CREATE TRIGGER check_profile_change BEFORE INSERT OR UPDATE OR DELETE ON public.profile_changes
FOR EACH ROW EXECUTE FUNCTION public.portal_check_profile_change();
