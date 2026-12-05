-- Normal application writes may append evidence but cannot rewrite or erase it.
-- Authorised retention operations require a separately reviewed owner-level procedure.
CREATE FUNCTION public.portal_protect_agreement() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog, public AS $$
BEGIN
    RAISE EXCEPTION 'Portal acceptance evidence cannot be changed by ordinary application operations.' USING ERRCODE='23514';
END;
$$;
CREATE TRIGGER protect_portal_agreement BEFORE UPDATE OR DELETE ON public.portal_agreements
FOR EACH ROW EXECUTE FUNCTION public.portal_protect_agreement();
REVOKE ALL ON public.portal_agreements FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION public.portal_protect_agreement() FROM PUBLIC;
GRANT SELECT, INSERT ON public.portal_agreements TO knowledgevine_app;
REVOKE UPDATE, DELETE ON public.portal_agreements FROM knowledgevine_app;
