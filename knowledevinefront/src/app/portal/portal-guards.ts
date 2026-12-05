import { inject } from '@angular/core';
import { CanActivateFn, CanDeactivateFn, Router } from '@angular/router';
import type { PortalPhotos } from './portal-photos';
import type { PortalReports } from './portal-reports';
import type { PortalParentAlerts } from './portal-parent-alerts';
import type { PortalParent } from './portal-parent';
import type { PortalTeacher } from './portal-teacher';
import type { PortalAdminReview } from './portal-admin-review';
import type { PortalAdminNotes } from './portal-admin-notes';
import { PortalAuth, PortalRole } from './portal-auth';

export const alertUnsavedGuard: CanDeactivateFn<PortalParentAlerts> = component => component.mayLeave();
export const photoUnsavedGuard: CanDeactivateFn<PortalPhotos> = component => component.mayLeave();
export const reportUnsavedGuard: CanDeactivateFn<PortalReports> = component => component.mayLeave();
export const parentMessageUnsavedGuard: CanDeactivateFn<PortalParent> = component => component.mayLeave();
export const reviewUnsavedGuard: CanDeactivateFn<PortalAdminReview> = component => component.mayLeave();
export const teacherUnsavedGuard: CanDeactivateFn<PortalTeacher> = component => component.mayLeave();
export const reminderUnsavedGuard: CanDeactivateFn<PortalAdminNotes> = component => component.mayLeave();

export const portalGuard: CanActivateFn = async route => {
  const auth = inject(PortalAuth);
  const router = inject(Router);
  try {
    const session = await auth.loadSession();
    if (!session) return router.parseUrl('/portal/login');
    const role = route.data['role'] as PortalRole | undefined;
    if (role && !session.roles.includes(role)) return router.parseUrl(auth.destination(session));
    if (role) await auth.access(role);
    return true;
  } catch {
    return router.parseUrl('/portal/login?unavailable=1');
  }
};

export const portalEntryGuard: CanActivateFn = async () => {
  const auth = inject(PortalAuth);
  const router = inject(Router);
  try { return router.parseUrl(auth.destination(await auth.loadSession())); }
  catch { return router.parseUrl('/portal/login?unavailable=1'); }
};

export const portalLoginGuard: CanActivateFn = async () => {
  const auth = inject(PortalAuth);
  const router = inject(Router);
  try {
    const session = await auth.loadSession();
    return session ? router.parseUrl(auth.destination(session)) : true;
  } catch { return true; }
};
