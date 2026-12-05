import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, HostListener, computed, effect, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PortalAdminApi, AdminNoteReview } from './portal-admin-api';
import { PortalAuth, portalError } from './portal-auth';
import { PortalDailyCareSummary } from './portal-daily-care-summary';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';

@Component({selector:'app-portal-admin-review',imports:[DatePipe,RouterLink,PortalDailyCareSummary],templateUrl:'./portal-admin-review.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-admin-review.scss'})
export class PortalAdminReview {
  private readonly api=inject(PortalAdminApi); private readonly route=inject(ActivatedRoute);
  readonly auth=inject(PortalAuth); readonly connection=inject(PortalConnection);
  private readonly destroy=inject(DestroyRef); private readonly owner=this.auth.session()?.id;
  readonly data=signal<AdminNoteReview|null>(null); readonly feedback=signal(''); readonly error=signal(''); readonly notice=signal('');
  readonly busy=signal(false); readonly loading=signal(false); readonly conflict=signal(false);
  private sequence=0; private disposed=false; private heldVersion='';
  readonly releaseText=computed(()=> {const data=this.data(); if(!data?.submission)return '';
    return Date.parse(data.submission.earliestReleaseAt)>Date.parse(data.serverTime)
      ? 'Approve this version for release at 16:00 SAST on submission day.' : 'Approval will make this version available to parents immediately.';});
  constructor(){
    inject(PortalReloadSafety).protect(()=>this.busy()||!!this.feedback(),this.destroy);
    this.destroy.onDestroy(()=>{this.disposed=true;this.sequence++;});
    effect(()=>{
      const session=this.auth.session();
      if(!session || session.id!==this.owner || !session.roles.includes('Admin') || this.auth.expired()){
        this.sequence++;this.data.set(null);this.feedback.set('');this.heldVersion='';
      }
    });
    void this.load();
  }
  private key(data:AdminNoteReview){return `${data.noteVersion}:${data.submission?.id}:${data.submission?.version}`;}
  async load(){
    if(this.busy() || !this.connection.online())return;
    const sequence=++this.sequence;this.loading.set(true);this.error.set('');this.data.set(null);
    try{
      const data=await this.api.reviewDetail(this.route.snapshot.paramMap.get('id')!);
      if(this.disposed || sequence!==this.sequence || this.auth.session()?.id!==this.owner || !this.auth.session()?.roles.includes('Admin'))return;
      const stale=!!this.feedback() && !!this.heldVersion && this.heldVersion!==this.key(data);
      this.data.set(data);this.conflict.set(stale);
      if(!stale)this.heldVersion=this.key(data);
      else this.error.set('The submission changed. Your message is kept below. Check the new report, then start a fresh review.');
    }catch(error){if(sequence===this.sequence && !this.disposed)this.error.set(portalError(error));}
    finally{if(sequence===this.sequence && !this.disposed)this.loading.set(false);}
  }
  freshReview(){
    if(this.busy())return;
    if(this.feedback() && !window.confirm('Discard your unsent message and start reviewing the latest submission?'))return;
    this.feedback.set('');this.heldVersion='';this.conflict.set(false);void this.load();
  }
  async decide(decision:'approved'|'changes_requested'){
    const data=this.data();
    if(!data?.canReview || this.busy() || this.conflict() || this.connection.disconnected() || this.feedback().length>500)return;
    if(decision==='changes_requested' && !this.feedback().trim()){this.error.set('Add a short message explaining what needs to change.');return;}
    this.busy.set(true);this.error.set('');this.notice.set('');const sequence=++this.sequence;
    try{
      const saved=await this.api.reviewNote(data,decision,decision==='approved'?'':this.feedback());
      if(this.disposed || this.auth.session()?.id!==this.owner || !this.auth.session()?.roles.includes('Admin'))return;
      if(sequence!==this.sequence){this.feedback.set('');this.heldVersion='';return;}
      this.data.set(saved);this.feedback.set('');this.heldVersion=this.key(saved);
      this.notice.set(decision==='approved' ? saved.status==='released' ? 'Approved. This version is available to parents.' : 'Approved. This version will be available at 16:00 SAST.' : 'Changes requested. The teacher can correct and resubmit.');
    }catch(error){
      if(!this.disposed && sequence===this.sequence){this.error.set(portalError(error));if(error instanceof HttpErrorResponse && error.status===409)this.conflict.set(true);}
    }finally{
      this.busy.set(false);
      // Returning to the tab while a decision was in flight must reload the actual
      // saved state, without rendering a response received while the view was hidden.
      if(!this.disposed && sequence!==this.sequence && !document.hidden && this.connection.online()
          && this.auth.session()?.id===this.owner && this.auth.session()?.roles.includes('Admin'))void this.load();
    }
  }
  mayLeave(){return this.auth.expired() || !this.auth.session() || (!this.busy() && (!this.feedback() || window.confirm('Leave this review? Your unsent message will be discarded.')));}
  @HostListener('window:beforeunload',['$event']) beforeUnload(event:BeforeUnloadEvent){if(this.busy()||this.feedback()){event.preventDefault();event.returnValue='';}}
  @HostListener('window:offline') offline(){this.sequence++;this.data.set(null);this.loading.set(false);}
  @HostListener('document:visibilitychange') visibility(){if(document.hidden){this.sequence++;this.data.set(null);this.loading.set(false);}else if(!this.busy())void this.load();}
  @HostListener('window:online') online(){if(!document.hidden)void this.load();}
}
