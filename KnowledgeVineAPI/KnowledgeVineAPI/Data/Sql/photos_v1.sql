-- Private weekly photos. All clock/audience decisions are enforced in the school database.
CREATE FUNCTION public.portal_photo_permissions_ok(p_subjects uuid[], p_group boolean)
RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path=pg_catalog,public AS $$
 SELECT cardinality(p_subjects)>0 AND NOT EXISTS(SELECT 1 FROM unnest(p_subjects) x(id)
 LEFT JOIN public.students s ON s.id=x.id LEFT JOIN public.photo_permissions p ON p.student_id=s.id
 WHERE s.id IS NULL OR NOT s.is_active OR NOT coalesce(CASE WHEN p_group THEN p.group_allowed ELSE p.family_allowed END,false));
$$;
CREATE FUNCTION public.portal_photo_permission_write() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
BEGIN
 IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain photo permission audit' USING ERRCODE='23514';END IF;
 IF NOT public.portal_user_is_ready(NEW.recorded_by_user_id) OR NOT public.portal_user_has_role(NEW.recorded_by_user_id,'Admin') THEN RAISE EXCEPTION 'Administrator required' USING ERRCODE='42501';END IF;
 IF TG_OP='UPDATE' AND NEW.student_id<>OLD.student_id THEN RAISE EXCEPTION 'Student is immutable';END IF;
 NEW.recorded_at:=clock_timestamp();NEW.version:=CASE WHEN TG_OP='INSERT' THEN 1 ELSE OLD.version+1 END;RETURN NEW;
END;
$$;
CREATE FUNCTION public.portal_photo_post_write() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE v_now timestamptz:=clock_timestamp();v_admin boolean;v_count int;
BEGIN
 IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain photo audit' USING ERRCODE='23514';END IF;
 v_admin:=public.portal_user_is_ready(NEW.updated_by_user_id) AND public.portal_user_has_role(NEW.updated_by_user_id,'Admin');
 IF TG_OP='INSERT' THEN
  IF NEW.updated_by_user_id<>NEW.teacher_user_id OR NOT public.portal_teacher_is_ready(NEW.teacher_user_id) OR NEW.status<>'draft' THEN RAISE EXCEPTION 'Teacher draft required' USING ERRCODE='42501';END IF;
  NEW.created_at:=v_now;NEW.week_start:=date_trunc('week',timezone('Africa/Johannesburg',v_now))::date;
  NEW.expires_at:=timezone('Africa/Johannesburg',(NEW.week_start+7)::timestamp);NEW.version:=1;
  NEW.audience_ids:=ARRAY[]::uuid[];NEW.submitted_at:=NULL;NEW.earliest_release_at:=NULL;NEW.release_at:=NULL;NEW.reviewed_at:=NULL;NEW.reviewed_by_user_id:=NULL;NEW.feedback:='';
 ELSE
  IF NEW.id<>OLD.id OR NEW.teacher_user_id<>OLD.teacher_user_id OR NEW.created_at<>OLD.created_at OR NEW.week_start<>OLD.week_start OR NEW.expires_at<>OLD.expires_at THEN RAISE EXCEPTION 'Immutable photo identity' USING ERRCODE='23514';END IF;
  IF v_now>=OLD.expires_at THEN RAISE EXCEPTION 'Photo week expired' USING ERRCODE='23514';END IF;
  IF NEW.status='withdrawn' AND OLD.status<>'withdrawn' THEN
   IF NOT v_admin AND (NEW.updated_by_user_id<>OLD.teacher_user_id OR OLD.status NOT IN ('draft','changes_requested','pending')) THEN RAISE EXCEPTION 'Administrator withdrawal required' USING ERRCODE='42501';END IF;
  ELSIF OLD.status='pending' AND NEW.status IN ('approved','changes_requested') THEN
   IF NOT v_admin THEN RAISE EXCEPTION 'Administrator review required' USING ERRCODE='42501';END IF;
   IF NEW.caption<>OLD.caption OR NEW.audience<>OLD.audience OR NEW.student_id IS DISTINCT FROM OLD.student_id OR NEW.subject_ids<>OLD.subject_ids THEN RAISE EXCEPTION 'Review exact submitted content' USING ERRCODE='23514';END IF;
   NEW.reviewed_by_user_id:=NEW.updated_by_user_id;NEW.reviewed_at:=v_now;
   IF NEW.status='approved' THEN
    IF NOT public.portal_photo_permissions_ok(OLD.subject_ids,OLD.audience='group') THEN RAISE EXCEPTION 'Photo permissions missing or changed' USING ERRCODE='42501';END IF;
    NEW.release_at:=greatest(v_now,OLD.earliest_release_at);
    IF NEW.release_at>=OLD.expires_at THEN RAISE EXCEPTION 'Photo release outside week' USING ERRCODE='23514';END IF;
    IF OLD.audience='individual' THEN NEW.audience_ids:=ARRAY[OLD.student_id];
    ELSE SELECT coalesce(array_agg(id ORDER BY id),ARRAY[]::uuid[]) INTO NEW.audience_ids FROM public.students WHERE is_active;END IF;
    NEW.feedback:='';
   ELSE
    IF NEW.feedback !~ '[^[:space:]]' THEN RAISE EXCEPTION 'Explain changes requested' USING ERRCODE='23514';END IF;NEW.release_at:=NULL;
   END IF;
  ELSIF OLD.status IN ('draft','changes_requested') AND NEW.status IN ('draft','pending') THEN
   IF NEW.updated_by_user_id<>OLD.teacher_user_id OR NOT public.portal_teacher_is_ready(NEW.updated_by_user_id) THEN RAISE EXCEPTION 'Uploading teacher required' USING ERRCODE='42501';END IF;
   NEW.submitted_at:=NULL;NEW.earliest_release_at:=NULL;NEW.release_at:=NULL;NEW.reviewed_by_user_id:=NULL;NEW.reviewed_at:=NULL;NEW.feedback:='';NEW.audience_ids:=ARRAY[]::uuid[];
   IF NEW.status='pending' THEN
    SELECT count(*) INTO v_count FROM public.photo_assets WHERE post_id=NEW.id AND removed_at IS NULL AND deleted_at IS NULL;
    IF v_count NOT BETWEEN 1 AND 5 OR NOT public.portal_photo_permissions_ok(NEW.subject_ids,NEW.audience='group') THEN RAISE EXCEPTION 'Ready photos and recorded permissions required' USING ERRCODE='23514';END IF;
    NEW.submitted_at:=v_now;NEW.earliest_release_at:=greatest(v_now,timezone('Africa/Johannesburg',timezone('Africa/Johannesburg',v_now)::date+time '16:00'));
   END IF;
  ELSE RAISE EXCEPTION 'Photo post cannot be changed in this state' USING ERRCODE='23514';END IF;
  IF NEW.status NOT IN ('approved','changes_requested') AND (NEW.caption<>OLD.caption OR NEW.audience<>OLD.audience OR NEW.student_id IS DISTINCT FROM OLD.student_id OR NEW.subject_ids<>OLD.subject_ids) AND OLD.status NOT IN ('draft','changes_requested') THEN RAISE EXCEPTION 'Submitted content is immutable' USING ERRCODE='23514';END IF;
  NEW.version:=OLD.version+1;
 END IF;
 IF TG_OP='INSERT' OR NEW.status IN ('draft','pending') THEN
  IF (NEW.audience='individual' AND (NEW.subject_ids<>ARRAY[NEW.student_id] OR NEW.student_id IS NULL)) OR (NEW.audience='group' AND cardinality(NEW.subject_ids)=0) THEN RAISE EXCEPTION 'Identify visible children' USING ERRCODE='23514';END IF;
  IF EXISTS(SELECT 1 FROM unnest(NEW.subject_ids) x(id) WHERE NOT EXISTS(SELECT 1 FROM public.student_teachers t JOIN public.students s ON s.id=t.student_id WHERE t.student_id=x.id AND t.teacher_user_id=NEW.teacher_user_id AND s.is_active)) THEN RAISE EXCEPTION 'Current assigned students only' USING ERRCODE='42501';END IF;
 END IF;
 RETURN NEW;
END;
$$;
CREATE FUNCTION public.portal_photo_asset_write() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
DECLARE p public.photo_posts;v_now timestamptz:=clock_timestamp();
BEGIN
 IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retain file deletion evidence' USING ERRCODE='23514';END IF;
 SELECT * INTO p FROM public.photo_posts WHERE id=NEW.post_id FOR UPDATE;
 IF TG_OP='INSERT' THEN
  IF p.status NOT IN ('draft','changes_requested') OR p.expires_at<=v_now THEN RAISE EXCEPTION 'Editable unexpired draft required' USING ERRCODE='23514';END IF;
  IF (SELECT count(*) FROM public.photo_assets WHERE post_id=p.id AND removed_at IS NULL)>=5 OR (SELECT count(*) FROM public.photo_assets WHERE post_id=p.id)>=25 THEN RAISE EXCEPTION 'Photo upload limit reached' USING ERRCODE='23514';END IF;
  NEW.created_at:=v_now;NEW.expires_at:=p.expires_at;NEW.deleted_at:=NULL;NEW.removed_at:=NULL;
 ELSE
  IF NEW.id<>OLD.id OR NEW.post_id<>OLD.post_id OR NEW.created_at<>OLD.created_at OR NEW.expires_at<>OLD.expires_at OR NEW.upload_sha256<>OLD.upload_sha256 OR NEW.width<>OLD.width OR NEW.height<>OLD.height OR NEW.bytes<>OLD.bytes THEN RAISE EXCEPTION 'Immutable photo file' USING ERRCODE='23514';END IF;
  IF NEW.removed_at IS DISTINCT FROM OLD.removed_at THEN
   IF OLD.removed_at IS NOT NULL OR p.status NOT IN ('draft','changes_requested') THEN RAISE EXCEPTION 'Cannot remove submitted photo' USING ERRCODE='23514';END IF;NEW.removed_at:=v_now;
  END IF;
  IF NEW.deleted_at IS DISTINCT FROM OLD.deleted_at THEN
   IF OLD.deleted_at IS NOT NULL OR NOT (OLD.removed_at IS NOT NULL OR p.status='withdrawn' OR OLD.expires_at<=v_now OR (p.status IN ('draft','changes_requested') AND p.created_at+interval '24 hours'<=v_now)) THEN RAISE EXCEPTION 'Photo deletion is not due' USING ERRCODE='23514';END IF;NEW.deleted_at:=v_now;
  END IF;
 END IF;RETURN NEW;
END;
$$;
CREATE FUNCTION public.portal_photo_event_write() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog,public AS $$
BEGIN
 IF TG_OP<>'INSERT' THEN RAISE EXCEPTION 'Append-only photo evidence' USING ERRCODE='23514';END IF;
 NEW.at:=clock_timestamp();RETURN NEW;
END;
$$;
CREATE TRIGGER photo_permission_write BEFORE INSERT OR UPDATE OR DELETE ON public.photo_permissions FOR EACH ROW EXECUTE FUNCTION public.portal_photo_permission_write();
CREATE TRIGGER photo_post_write BEFORE INSERT OR UPDATE OR DELETE ON public.photo_posts FOR EACH ROW EXECUTE FUNCTION public.portal_photo_post_write();
CREATE TRIGGER photo_asset_write BEFORE INSERT OR UPDATE OR DELETE ON public.photo_assets FOR EACH ROW EXECUTE FUNCTION public.portal_photo_asset_write();
CREATE TRIGGER photo_event_write BEFORE INSERT OR UPDATE OR DELETE ON public.photo_events FOR EACH ROW EXECUTE FUNCTION public.portal_photo_event_write();
REVOKE ALL ON public.photo_posts,public.photo_assets,public.photo_permissions,public.photo_events FROM PUBLIC;
GRANT SELECT,INSERT,UPDATE ON public.photo_posts,public.photo_assets,public.photo_permissions TO knowledgevine_app;
GRANT SELECT,INSERT ON public.photo_events TO knowledgevine_app;
REVOKE DELETE ON public.photo_posts,public.photo_assets,public.photo_permissions FROM knowledgevine_app;
REVOKE UPDATE,DELETE ON public.photo_events FROM knowledgevine_app;
REVOKE ALL ON FUNCTION public.portal_photo_permissions_ok(uuid[],boolean),public.portal_photo_permission_write(),public.portal_photo_post_write(),public.portal_photo_asset_write(),public.portal_photo_event_write() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION public.portal_photo_permissions_ok(uuid[],boolean),public.portal_photo_permission_write(),public.portal_photo_post_write(),public.portal_photo_asset_write(),public.portal_photo_event_write() TO knowledgevine_app;
