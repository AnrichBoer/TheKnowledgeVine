import { DatePipe, DOCUMENT } from '@angular/common';
import { Component, DestroyRef, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SwPush } from '@angular/service-worker';
import { PortalAlertsApi, ParentAlertSettings } from './portal-alerts-api';
import { PortalAuth, portalError } from './portal-auth';
import { PortalReloadSafety } from './portal-reload-safety';
import { PortalConnection } from './portal-connection';

@Component({selector:'app-portal-parent-alerts',imports:[DatePipe,RouterLink],templateUrl:'./portal-parent-alerts.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-parent-alerts.scss'})
export class PortalParentAlerts {
  readonly auth=inject(PortalAuth);readonly connection=inject(PortalConnection);
  private readonly api=inject(PortalAlertsApi);private readonly push=inject(SwPush);private readonly destroy=inject(DestroyRef);private readonly doc=inject(DOCUMENT);
  readonly data=signal<ParentAlertSettings|null>(null);readonly pushWanted=signal(false);readonly emailWanted=signal(false);
  readonly loading=signal(false);readonly busy=signal(false);readonly error=signal('');readonly notice=signal('');
  readonly phoneSupported=this.push.isEnabled&&!!this.doc.defaultView?.isSecureContext;
  private sequence=0;private readonly owner=this.auth.session()?.id;
  dirty(){const d=this.data();return !!d&&(d.pushEnabled!==this.pushWanted()||d.emailFallbackEnabled!==this.emailWanted());}
  constructor(){
    inject(PortalReloadSafety).protect(()=>this.busy()||this.dirty(),this.destroy);
    const visible=()=>{if(this.doc.visibilityState==='hidden'){this.sequence++;this.data.set(null);this.loading.set(false);this.pushWanted.set(false);this.emailWanted.set(false);}else if(this.auth.session()?.id===this.owner&&!this.busy())void this.load();};
    this.doc.addEventListener('visibilitychange',visible);this.destroy.onDestroy(()=>{this.sequence++;this.doc.removeEventListener('visibilitychange',visible);});void this.load();
  }
  mayLeave(){if(!this.auth.session())return true;if(this.busy())return false;return !this.dirty()||!!this.doc.defaultView?.confirm('Leave alert preferences? Unsaved choices will be discarded.');}
  private current(sequence:number){return !this.destroy.destroyed&&sequence===this.sequence&&this.auth.session()?.id===this.owner&&this.doc.visibilityState!=='hidden';}
  private accept(data:ParentAlertSettings){this.data.set(data);this.pushWanted.set(data.pushEnabled);this.emailWanted.set(data.emailFallbackEnabled);}
  async load(){const sequence=++this.sequence;this.loading.set(true);this.error.set('');this.data.set(null);
    try{const data=await this.api.settings();if(this.current(sequence))this.accept(data);}catch(e){if(this.current(sequence))this.error.set(portalError(e));}finally{if(sequence===this.sequence)this.loading.set(false);}}
  async save(){if(this.busy()||!this.data()||this.connection.disconnected())return;const sequence=this.sequence;this.busy.set(true);this.error.set('');this.notice.set('');
    try{const data=await this.api.save(this.pushWanted(),this.emailWanted(),this.data()!.version);if(this.current(sequence)){this.accept(data);this.notice.set(data.pushEnabled&&!data.currentDeviceRegistered?'Preferences saved. Enable alerts on this phone to finish phone setup.':'Your update alert preferences are saved.');}}
    catch(e){if(this.current(sequence))this.error.set(portalError(e));}finally{this.finishAction();}}
  async enablePhone(){const d=this.data();if(this.busy()||!d||!d.pushEnabled||!d.pushConfigured||this.connection.disconnected())return;
    if(d.mode==='Preview'){this.notice.set('This preview simulates alerts. Real phone registration will be tested separately over HTTPS.');return;}
    if(!this.phoneSupported){this.notice.set('Open the installed portal on a supported phone over HTTPS, or choose email fallback.');return;}
    const sequence=this.sequence;this.busy.set(true);this.error.set('');this.notice.set('');
    try{const subscription=await this.push.requestSubscription({serverPublicKey:d.publicKey});const data=await this.api.subscribe(subscription.toJSON());if(this.current(sequence)){this.accept(data);this.notice.set('This phone is ready for optional school update alerts.');}}
    catch{if(this.current(sequence))this.error.set('Phone alerts were not enabled. Check your browser notification permission, or choose email fallback.');}finally{this.finishAction();}}
  async disableAll(){if(this.busy()||this.connection.disconnected()||!this.doc.defaultView?.confirm('Turn off all update alerts, including every registered device and email fallback?'))return;
    const sequence=this.sequence;this.busy.set(true);this.error.set('');
    try{const data=await this.api.disableAll();if(this.current(sequence)){this.accept(data);this.notice.set('All update alerts are off for your account.');}
      // The server revocation is authoritative even if this browser cannot unsubscribe locally.
      if(this.push.isEnabled)await this.push.unsubscribe().catch(()=>undefined);
    }catch(e){if(this.current(sequence))this.error.set(portalError(e));}finally{this.finishAction();}}
  private finishAction(){this.busy.set(false);if(!this.destroy.destroyed&&!this.data()&&this.auth.session()?.id===this.owner&&this.doc.visibilityState!=='hidden')void this.load();}
  label(state:string){return ({pending:'Queued',processing:'Processing',sent:'Accepted by the delivery service',preview:'Simulated — nothing sent',uncertain:'Delivery could not be confirmed',failed:'Delivery unsuccessful',suppressed:'Not sent'} as Record<string,string>)[state]??'Not sent';}
  async logout(){if(!this.mayLeave())return;this.busy.set(true);try{await this.auth.logout();}catch(e){this.error.set(portalError(e));}finally{this.finishAction();}}
}
