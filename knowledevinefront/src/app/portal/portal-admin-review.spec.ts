import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { PortalAdminReview } from './portal-admin-review';
import { AdminNoteReview, PortalAdminApi } from './portal-admin-api';
import { PortalAuth } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { copyCare } from './portal-daily-care';

describe('Admin daily update review',()=>{
 let api:jasmine.SpyObj<PortalAdminApi>;let data:AdminNoteReview;let session:ReturnType<typeof signal<any>>;
 beforeEach(async()=>{
  session=signal({id:'admin',roles:['Admin']});
  data={id:'note',studentId:'child',studentName:'Fictional Child',date:'2026-10-20',noteVersion:2,status:'awaiting_review',isEnrolled:true,isReleased:false,canReview:true,serverTime:'2026-10-20T13:00:00Z',history:[],submission:{id:'revision',sourceVersion:2,version:1,decision:'pending',noteText:'A careful discovery.\nA second paragraph.',care:{...copyCare(),lunch:'all',moods:['happy']},submittedByName:'Fictional Teacher',submittedAt:'2026-10-20T12:00:00Z',earliestReleaseAt:'2026-10-20T14:00:00Z',releaseAt:null,reviewedByName:null,reviewedAt:null,feedback:'',isBaseline:false}};
  data.history=[data.submission!];api=jasmine.createSpyObj('PortalAdminApi',['reviewDetail','reviewNote']);api.reviewDetail.and.callFake(async()=>structuredClone(data));api.reviewNote.and.callFake(async()=>({...structuredClone(data),canReview:false,status:'approved'}));
  await TestBed.configureTestingModule({imports:[PortalAdminReview],providers:[provideZonelessChangeDetection(),provideRouter([]),{provide:ActivatedRoute,useValue:{snapshot:{paramMap:convertToParamMap({id:'note'})}}},{provide:PortalAdminApi,useValue:api},{provide:PortalAuth,useValue:{session,expired:signal(false)}}]}).compileComponents();
 });
 async function render(){const f=TestBed.createComponent(PortalAdminReview);f.detectChanges();await f.whenStable();f.detectChanges();return f;}
 it('shows the complete read-only submitted version and its approval deadline',async()=>{const f=await render();expect(f.nativeElement.textContent).toContain('Fictional Child');expect(f.nativeElement.textContent).toContain('A careful discovery.');expect(f.nativeElement.textContent).toContain('Lunch');expect(f.nativeElement.textContent).toContain('16:00 SAST');expect(f.nativeElement.querySelector('input')).toBeNull();});
 it('requires feedback for changes and sends a decision bound to the displayed revision',async()=>{const f=await render(),c=f.componentInstance;await c.decide('changes_requested');expect(api.reviewNote).not.toHaveBeenCalled();c.feedback.set('Please check lunch.');await c.decide('changes_requested');expect(api.reviewNote).toHaveBeenCalledWith(jasmine.objectContaining({noteVersion:2,submission:jasmine.objectContaining({id:'revision',version:1})}),'changes_requested','Please check lunch.');expect(c.feedback()).toBe('');});
 it('approves only the submitted version and clears the review form',async()=>{const f=await render(),c=f.componentInstance;await c.decide('approved');expect(api.reviewNote).toHaveBeenCalledWith(jasmine.objectContaining({noteVersion:2}),'approved','');expect(c.data()?.canReview).toBeFalse();expect(c.notice()).toContain('16:00');});
 it('preserves feedback and blocks repeated decisions on conflict',async()=>{const f=await render(),c=f.componentInstance;c.feedback.set('Keep this message.');api.reviewNote.and.rejectWith(new HttpErrorResponse({status:409}));await c.decide('changes_requested');expect(c.feedback()).toBe('Keep this message.');expect(c.conflict()).toBeTrue();api.reviewNote.calls.reset();await c.decide('approved');expect(api.reviewNote).not.toHaveBeenCalled();});
 it('does not silently apply a saved feedback draft to a changed submission',async()=>{const f=await render(),c=f.componentInstance;c.feedback.set('Message for old version.');data={...data,noteVersion:3,submission:{...data.submission!,id:'new',sourceVersion:3}};await c.load();expect(c.conflict()).toBeTrue();expect(c.feedback()).toBe('Message for old version.');await c.decide('approved');expect(api.reviewNote).not.toHaveBeenCalled();});
 it('blocks navigation and PWA reload for an unsent message',async()=>{const f=await render(),c=f.componentInstance;c.feedback.set('Unsent explanation.');spyOn(window,'confirm').and.returnValue(false);expect(c.mayLeave()).toBeFalse();expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();});
 it('clears private report and feedback after an account change',async()=>{const f=await render(),c=f.componentInstance;c.feedback.set('Private message.');session.set({id:'another',roles:['Admin']});f.detectChanges();await f.whenStable();expect(c.data()).toBeNull();expect(c.feedback()).toBe('');});
 it('retries a server outage while online and blocks offline decisions',async()=>{const f=await render(),c=f.componentInstance;const conn=TestBed.inject(PortalConnection);conn.unavailable.set(true);await c.load();expect(api.reviewDetail.calls.count()).toBe(2);conn.online.set(false);await c.decide('approved');expect(api.reviewNote).not.toHaveBeenCalled();});
 it('explains immediate release for a late approval and preserves previously released correction context',async()=>{data={...data,serverTime:'2026-10-20T15:00:00Z',isReleased:true};const f=await render();expect(f.componentInstance.releaseText()).toContain('immediately');expect(f.nativeElement.textContent).toContain('previous approved version');});
 it('resynchronizes a decision completed after an offline/return transition without leaking stale content',async()=>{
   const f=await render(),c=f.componentInstance;let finish!:(data:AdminNoteReview)=>void;
   api.reviewNote.and.callFake(()=>new Promise<AdminNoteReview>(resolve=>finish=resolve));
   c.feedback.set('A private unsent message.');const pending=c.decide('approved');expect(c.busy()).toBeTrue();
   const connection=TestBed.inject(PortalConnection);connection.online.set(false);c.offline();expect(c.data()).toBeNull();
   connection.online.set(true);c.online();data={...data,canReview:false,status:'approved'};finish(structuredClone(data));
   await pending;await f.whenStable();expect(c.busy()).toBeFalse();expect(c.feedback()).toBe('');expect(api.reviewDetail.calls.count()).toBe(2);expect(c.data()?.status).toBe('approved');
 });

});
