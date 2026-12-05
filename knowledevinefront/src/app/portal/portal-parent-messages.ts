import { DatePipe, DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked, ChangeDetectionStrategy } from '@angular/core';
import { MatDialog, MatDialogRef } from '@angular/material/dialog';
import { PortalAuth, portalError } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { ParentMessage, ParentMessageRole, ParentMessagesWindow, PortalParentMessagesApi } from './portal-parent-messages-api';
import { PortalParentMessageCompose } from './portal-parent-message-compose';

@Component({selector:'app-parent-messages',imports:[DatePipe],templateUrl:'./portal-parent-messages.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-parent-messages.scss'})
export class PortalParentMessages {
  readonly role=input<ParentMessageRole>('teacher');readonly childId=input('');readonly childName=input('');
  private readonly api=inject(PortalParentMessagesApi);private readonly auth=inject(PortalAuth);
  private readonly document=inject(DOCUMENT);private readonly destroy=inject(DestroyRef);private readonly dialog=inject(MatDialog);
  private readonly connection=inject(PortalConnection);private serial=0;private disposed=false;
  private owner=this.auth.session()?.id;private child='';private timer?:ReturnType<typeof setTimeout>;private dayDeadline=0;
  private composer?:MatDialogRef<PortalParentMessageCompose>;
  readonly data=signal<ParentMessagesWindow|null>(null);readonly loading=signal(false);readonly busy=signal(false);
  readonly error=signal('');readonly notice=signal('');readonly view=signal('outstanding');readonly cancelling=signal<ParentMessage|null>(null);
  readonly expanded=signal(false);
  constructor(){
    inject(PortalReloadSafety).protect(()=>this.busy(),this.destroy);
    effect(()=>{const role=this.role(),id=this.childId(),owner=this.auth.session()?.id,down=this.connection.disconnected();
      untracked(()=>{
        if(owner!==this.owner){this.owner=owner;this.composer?.close();this.clear();this.expanded.set(false);}
        if(id!==this.child){this.child=id;this.clear();this.cancelling.set(null);if(id)this.expanded.set(false);}
        if(down){this.clear();return;}
        if(owner && (role!=='parent' || id))void this.refresh();
      });
    });
    const foreground=()=>{if(this.document.visibilityState!=='hidden')void this.refresh();};
    const visibility=()=>{if(this.document.visibilityState==='hidden')this.clear();else foreground();};
    this.document.addEventListener('visibilitychange',visibility);this.document.defaultView?.addEventListener('focus',foreground);this.document.defaultView?.addEventListener('pageshow',foreground);
    const poll=setInterval(foreground,60_000);
    this.destroy.onDestroy(()=>{this.disposed=true;this.clear();this.composer?.close();clearInterval(poll);this.document.removeEventListener('visibilitychange',visibility);this.document.defaultView?.removeEventListener('focus',foreground);this.document.defaultView?.removeEventListener('pageshow',foreground);});
  }
  private clear(){++this.serial;this.data.set(null);this.loading.set(false);this.error.set('');this.cancelling.set(null);clearTimeout(this.timer);}
  private current(seq:number,owner:string|undefined){return !this.disposed && seq===this.serial && !!owner && owner===this.auth.session()?.id && !this.connection.disconnected() && this.document.visibilityState!=='hidden';}
  readonly hasReview=(note:ParentMessage)=>!!note.reviewedAt;
  label(note:ParentMessage){return note.isOverdue ? 'Overdue · awaiting review' : ({scheduled:'Scheduled',awaiting_review:'Awaiting review',reviewed:'Reviewed',cancelled:'Cancelled'})[note.status];}
  async refresh(more=false){
    if(this.disposed || this.busy() || this.loading() || !this.auth.session() || !this.connection.online() || this.document.visibilityState==='hidden' || (this.role()==='parent' && !this.childId()))return;
    const offset=more ? this.data()?.nextOffset : 0;if(offset===null || offset===undefined)return;
    const seq=++this.serial,owner=this.auth.session()?.id,previous=this.data();this.loading.set(true);this.error.set('');
    const at=performance.now();
    try{const data=await this.api.list(this.role(),this.childId(),this.view(),offset);if(!this.current(seq,owner))return;
      if(more && previous?.today===data.today)data.notes=[...previous.notes,...data.notes.filter(n=>!previous.notes.some(p=>p.id===n.id))];
      this.data.set(data);clearTimeout(this.timer);this.dayDeadline=at+Math.max(0,Date.parse(data.nextDayAt)-Date.parse(data.serverTime));this.scheduleDay();
    }catch(e){if(!this.disposed && seq===this.serial && owner===this.auth.session()?.id){this.data.set(null);this.error.set(portalError(e));}}
    finally{if(!this.disposed && seq===this.serial)this.loading.set(false);}
  }
  private scheduleDay(){const wait=this.dayDeadline-performance.now();if(wait<=0){this.data.set(null);this.timer=setTimeout(()=>void this.refresh(),1000);}else this.timer=setTimeout(()=>this.scheduleDay(),Math.min(wait,3_600_000));}
  setView(value:string){if(this.busy())return;this.view.set(value);this.clear();void this.refresh();}
  compose(){if(!this.childId() || this.busy() || this.composer || !this.connection.online())return;
    this.composer=this.dialog.open(PortalParentMessageCompose,{data:{id:this.childId(),name:this.childName()},width:'540px',maxWidth:'calc(100vw - 24px)',maxHeight:'90dvh',disableClose:true,autoFocus:'#parent-message-text',ariaLabelledBy:'parent-message-title',closeOnNavigation:false});
    this.composer.afterClosed().subscribe(sent=>{this.composer=undefined;this.expanded.set(true);if(sent)this.notice.set('Your note is saved. You can check here when a teacher has reviewed it.');void this.refresh();});
  }
  mayLeave(){return !this.composer || this.composer.componentInstance.mayLeave();}
  confirmCancel(note:ParentMessage){if(!this.busy())this.cancelling.set(note);}
  async decide(note:ParentMessage){
    if(this.busy() || this.loading() || !this.connection.online() || this.role()==='admin')return;
    if(this.role()==='parent' && this.cancelling()?.id!==note.id)return;
    const owner=this.auth.session()?.id;this.busy.set(true);this.error.set('');this.notice.set('');
    try{await this.api.decide(this.role()==='parent' ? 'parent':'teacher',note);if(!this.disposed && owner===this.auth.session()?.id){this.cancelling.set(null);this.notice.set(this.role()==='parent' ? 'Note cancelled. Its history is retained.':'Marked reviewed. The parent can see your acknowledgement in their portal.');}}
    catch(e){if(!this.disposed && owner===this.auth.session()?.id){this.cancelling.set(null);this.error.set(portalError(e));if(e instanceof HttpErrorResponse && [403,404].includes(e.status))this.data.set(null);}}
    finally{this.busy.set(false);if(!this.disposed && owner===this.auth.session()?.id){const error=this.error();await this.refresh();if(error)this.error.set(error);}}
  }
}

@Component({selector:'app-admin-parent-messages',imports:[PortalParentMessages],template:'<h1>Parent notes</h1><app-parent-messages role="admin" />',changeDetection: ChangeDetectionStrategy.Eager,
styles:'h1{font-family: Cormorant Garamond,Georgia,serif;font-size:42px;font-weight:500;color:#184f36;margin:0 0 24px}'})
export class PortalAdminParentMessages {}
