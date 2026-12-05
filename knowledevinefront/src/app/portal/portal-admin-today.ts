import { DatePipe, DOCUMENT } from '@angular/common';
import { Component, DestroyRef, inject, signal, viewChild, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AdminToday, PortalAdminApi } from './portal-admin-api';
import { PortalAuth, portalError } from './portal-auth';
import { PortalWeeklyReminder } from './portal-weekly-reminder';
import { PortalConnection } from './portal-connection';

@Component({selector:'app-portal-admin-today',imports:[DatePipe,RouterLink,PortalWeeklyReminder],templateUrl:'./portal-admin-today.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-admin-today.scss'})
export class PortalAdminToday {
  private readonly api=inject(PortalAdminApi);private readonly auth=inject(PortalAuth);private readonly doc=inject(DOCUMENT);
  private readonly destroy=inject(DestroyRef);private readonly connection=inject(PortalConnection);
  private readonly reminder=viewChild(PortalWeeklyReminder);private sequence=0;private timer?:ReturnType<typeof setTimeout>;
  readonly data=signal<AdminToday|null>(null);readonly loading=signal(false);readonly error=signal('');
  mayLeave(){return this.reminder()?.mayLeave()??true;}
  constructor(){
    const visible=()=>{if(this.doc.visibilityState==='hidden'){clearTimeout(this.timer);this.sequence++;this.data.set(null);this.loading.set(false);}else if(this.auth.session()&&!this.loading())void this.load();};
    this.doc.addEventListener('visibilitychange',visible);
    this.destroy.onDestroy(()=>{clearTimeout(this.timer);this.sequence++;this.doc.removeEventListener('visibilitychange',visible);});
    void this.load();
  }
  async load(){
    clearTimeout(this.timer);const sequence=++this.sequence;const owner=this.auth.session()?.id;this.data.set(null);this.error.set('');this.loading.set(true);
    if(this.connection.disconnected()){this.loading.set(false);this.error.set('Connect to the portal to check today’s tasks.');return;}
    try {const data=await this.api.today();if(!this.destroy.destroyed&&sequence===this.sequence&&this.auth.session()?.id===owner&&this.doc.visibilityState!=='hidden')this.data.set(data);}
    catch(e){if(sequence===this.sequence)this.error.set(portalError(e));}finally{if(sequence===this.sequence){this.loading.set(false);if(!this.destroy.destroyed&&this.auth.session()&&this.doc.visibilityState==='visible')this.timer=setTimeout(()=>void this.load(),60_000);}}
  }
}
