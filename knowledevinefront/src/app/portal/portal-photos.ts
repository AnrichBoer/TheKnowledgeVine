import { DatePipe, DOCUMENT } from '@angular/common';
import { CdkTrapFocus } from '@angular/cdk/a11y';
import { Component, computed, DestroyRef, effect, inject, signal, untracked, ChangeDetectionStrategy } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PortalAuth, portalError } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { PhotoChild, PhotoFile, PhotoPost, PhotoRole, PhotoWindow, PortalPhotosApi } from './portal-photos-api';
@Component({selector:'app-portal-photos',imports:[DatePipe,RouterLink,CdkTrapFocus],templateUrl:'./portal-photos.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrls:['./portal-photos.scss','./portal-photos-media.scss']})
export class PortalPhotos {
 readonly auth=inject(PortalAuth);readonly api=inject(PortalPhotosApi);readonly connection=inject(PortalConnection);
 private readonly doc=inject(DOCUMENT);private readonly destroy=inject(DestroyRef);
 readonly role:PhotoRole=inject(ActivatedRoute).snapshot.data['photoRole']??'Admin';
 readonly data=signal<PhotoWindow|null>(null);readonly busy=signal(false);readonly loading=signal(false);readonly error=signal('');readonly notice=signal('');readonly progress=signal('');
 readonly draft=signal<PhotoPost|null>(null);readonly audience=signal('individual');readonly student=signal('');readonly subjects=signal<string[]>([]);readonly caption=signal('');readonly confirmed=signal(false);
 readonly child=signal('');readonly filter=signal('all');readonly review=signal<PhotoPost|null>(null);readonly feedback=signal('');readonly inspected=signal(false);readonly withdraw=signal<PhotoPost|null>(null);
 readonly permissionChild=signal('');readonly familyAllowed=signal(false);readonly groupAllowed=signal(false);readonly evidence=signal('');readonly verified=signal(false);readonly permissionDirty=signal(false);
 readonly viewer=signal<PhotoFile|null>(null);readonly queue=signal<{id:string;file:File}[]>([]);private requestId:string=crypto.randomUUID();private sequence=0;private timer?:ReturnType<typeof setTimeout>;private viewerFocus?:HTMLElement;private owner=this.auth.session()?.id;
 private readonly downloadUrls=new Set<string>();
 readonly dirty=computed(()=>this.queue().length>0||this.permissionDirty()||this.caption()!==(this.draft()?.caption??'')||(this.draft()!=null&&(this.audience()!==this.draft()!.audience||this.student()!==(this.draft()!.studentId??'')||[...this.subjects()].sort().join()!==[...this.draft()!.subjectIds].sort().join())));
 readonly canSend=computed(()=>{const ids=this.subjects();return ids.length>0&&ids.every(id=>{const c=this.data()?.children.find(c=>c.id===id);return this.audience()==='group'?c?.groupAllowed:c?.familyAllowed;});});
 readonly individual=computed(()=>this.data()?.posts.filter(p=>p.audience==='individual'&&p.studentId===this.child())??[]);
 readonly group=computed(()=>this.data()?.posts.filter(p=>p.audience==='group')??[]);
 readonly staffPosts=computed(()=>this.data()?.posts.filter(p=>this.filter()==='all'||p.status===this.filter())??[]);
 constructor(){
  const status=inject(ActivatedRoute).snapshot.queryParamMap?.get('status');if(status&&['pending','draft','changes_requested','approved','shared','withdrawn'].includes(status))this.filter.set(status);
  inject(PortalReloadSafety).protect(()=>this.busy()||this.dirty(),this.destroy);
  effect(()=>{const owner=this.auth.session()?.id;untracked(()=>{if(owner!==this.owner){this.owner=owner;this.clear();}});});
  effect(()=>{const offline=this.connection.disconnected();untracked(()=>{if(offline){this.viewer.set(null);this.data.set(null);this.revoke();}});});
  const visible=()=>{if(this.doc.visibilityState==='hidden'){++this.sequence;this.loading.set(false);this.data.set(null);this.viewer.set(null);this.review.set(null);this.revoke();}else if(this.auth.session()&&!this.busy())void this.load();};
  this.doc.addEventListener('visibilitychange',visible);this.doc.defaultView?.addEventListener('pageshow',visible);
  const interval=setInterval(()=>{if(this.doc.visibilityState==='visible'&&!this.busy()&&this.auth.session())void this.load();},60000);
  this.destroy.onDestroy(()=>{++this.sequence;clearInterval(interval);clearTimeout(this.timer);this.doc.removeEventListener('visibilitychange',visible);this.doc.defaultView?.removeEventListener('pageshow',visible);this.clear();});
  void this.load();
 }
 mayLeave(){if(!this.auth.session())return true;return !this.busy()&&(!this.dirty()||this.doc.defaultView?.confirm('Leave this page? Unsaved photo details and remaining uploads will be discarded. Saved drafts stay private.'))||false;}
 private revoke(){for(const url of this.downloadUrls)URL.revokeObjectURL(url);this.downloadUrls.clear();}
 private clear(){++this.sequence;this.loading.set(false);this.data.set(null);this.draft.set(null);this.viewer.set(null);this.review.set(null);this.withdraw.set(null);this.queue.set([]);this.caption.set('');this.permissionDirty.set(false);this.revoke();}
 async load(more=false){
  if(this.connection.disconnected()||this.loading())return;const serial=++this.sequence;const owner=this.auth.session()?.id;this.loading.set(true);
  try{const result=await this.api.list(this.role,more?(this.data()?.nextOffset??0):0,this.role==='Parent'?'all':this.filter());if(serial!==this.sequence||!this.auth.session()||this.auth.session()?.id!==owner||this.doc.visibilityState==='hidden')return;
   if(more)result.posts=[...(this.data()?.posts??[]),...result.posts];this.data.set(result);
   if(!result.children.some(c=>c.id===this.child()))this.child.set(result.children[0]?.id??'');
   if(!this.student()&&this.role==='Teacher'){this.student.set(result.children[0]?.id??'');this.subjects.set(this.student()?[this.student()]:[]);}
   clearTimeout(this.timer);const ms=Date.parse(result.expiresAt)-Date.parse(result.serverTime);
   this.timer=setTimeout(()=>{this.data.set(null);this.draft.set(null);this.viewer.set(null);this.review.set(null);this.queue.set([]);this.caption.set('');this.revoke();this.notice.set('The school week ended. Last week’s photos are no longer available.');void this.load();},Math.max(0,ms));
  }catch(e){if(serial===this.sequence)this.error.set(portalError(e));}finally{if(serial===this.sequence)this.loading.set(false);}
 }
 chooseFilter(value:string){this.filter.set(value);void this.load();}
 deadline(expires:string){return new Date(Date.parse(expires)-1).toISOString();}
 label(status:string){return ({draft:'Draft',pending:'Awaiting admin review',changes_requested:'Changes requested',approved:'Approved · awaiting 16:00',shared:'Shared with parents',withdrawn:'Withdrawn',expired:'Draft expired'} as Record<string,string>)[status]??status;}
 changeAudience(value:string){this.audience.set(value);this.subjects.set(value==='individual'&&this.student()?[this.student()]:[]);this.confirmed.set(false);}
 chooseStudent(value:string){this.student.set(value);if(this.audience()==='individual')this.subjects.set([value]);this.confirmed.set(false);}
 toggleSubject(id:string){this.subjects.update(ids=>ids.includes(id)?ids.filter(x=>x!==id):[...ids,id]);this.confirmed.set(false);}
 private async action(work:()=>Promise<void>){if(this.busy()||this.connection.disconnected())return;this.busy.set(true);this.error.set('');this.notice.set('');try{await work();}catch(e){this.error.set(portalError(e));}finally{this.busy.set(false);this.progress.set('');}}
 private async save(){
  const saved=await this.api.save({requestId:this.draft()?.id??this.requestId,audience:this.audience(),studentId:this.audience()==='individual'?this.student():null,subjectIds:[...this.subjects()].sort(),caption:this.caption(),expectedVersion:this.draft()?.version??0});this.draft.set(saved);this.caption.set(saved.caption);this.requestId=saved.id;return saved;
 }
 async saveDraft(){await this.action(async()=>{await this.save();this.notice.set('Draft saved. Nothing has been shared with parents.');await this.load();});}
 async files(event:Event){const input=event.target as HTMLInputElement;const files=Array.from(input.files??[]);input.value='';if(!files.length)return;
  if(files.some(f=>f.size>15*1024*1024)||files.length+(this.draft()?.photos.length??0)>5){this.error.set('Choose up to five photos per post, each smaller than 15 MB.');return;}
  this.queue.set(files.map(file=>({file,id:crypto.randomUUID()})));await this.retry();
 }
 async retry(){await this.action(async()=>{if(!this.draft()||this.dirtyForm())await this.save();const total=this.queue().length;let done=0;
  while(this.queue().length){const item=this.queue()[0];this.progress.set(`Uploading and preparing photo ${++done} of ${total}…`);const saved=await this.api.upload(this.draft()!,item.id,item.file);this.draft.set(saved);this.queue.update(q=>q.slice(1));}
  this.notice.set('Photos uploaded to your private draft. Check the audience before submitting.');await this.load();
 });}
 private dirtyForm(){const p=this.draft();return !p||p.caption!==this.caption()||p.audience!==this.audience()||p.studentId!==(this.audience()==='individual'?this.student():null)||[...p.subjectIds].sort().join()!==[...this.subjects()].sort().join();}
 async discardQueue(){if(this.doc.defaultView?.confirm('Discard remaining uploads from this tab? Photos already saved to the private draft will remain.')){this.queue.set([]);await this.load();const saved=this.data()?.posts.find(p=>p.id===this.draft()?.id);if(saved)this.setDraft(saved);}}
 async remove(id:string){await this.action(async()=>{this.draft.set(await this.api.remove(this.draft()!,id));await this.load();});}
 async submit(){await this.action(async()=>{if(this.dirtyForm())await this.save();this.draft.set(await this.api.act(this.draft()!,'submit','',this.confirmed()));this.notice.set('Submitted for admin review. Parents will see approved photos from 16:00, until Sunday night.');this.reset();await this.load();});}
 reset(){this.draft.set(null);this.requestId=crypto.randomUUID();this.caption.set('');this.audience.set('individual');this.subjects.set(this.student()?[this.student()]:[]);this.confirmed.set(false);this.queue.set([]);}
 edit(p:PhotoPost){if(this.dirty()&&!this.doc.defaultView?.confirm('Discard unsaved changes and open this draft?'))return;this.setDraft(p);}
 private setDraft(p:PhotoPost){this.draft.set(p);this.requestId=p.id;this.caption.set(p.caption);this.audience.set(p.audience);this.student.set(p.studentId??'');this.subjects.set([...p.subjectIds]);this.confirmed.set(false);}
 openReview(p:PhotoPost){this.review.set(p);this.feedback.set('');this.inspected.set(false);}
 async decide(decision:string){await this.action(async()=>{await this.api.act(this.review()!,decision,this.feedback(),this.inspected());this.review.set(null);this.notice.set(decision==='approve'?'Photo post approved. The release time and Sunday expiry still apply.':'Changes requested. This post is not visible to parents.');await this.load();});}
 async confirmWithdraw(){await this.action(async()=>{await this.api.act(this.withdraw()!,'withdraw');this.withdraw.set(null);this.review.set(null);this.notice.set('Photo post withdrawn. Further parent viewing/downloads are blocked; cleanup will remove its files.');await this.load();});}
 choosePermission(id:string){const c=this.data()?.children.find(x=>x.id===id);if(!c)return;this.permissionChild.set(id);this.familyAllowed.set(c.familyAllowed);this.groupAllowed.set(c.groupAllowed);this.evidence.set(c.evidence);this.verified.set(false);this.permissionDirty.set(false);}
 async savePermission(){await this.action(async()=>{const c=this.data()!.children.find(c=>c.id===this.permissionChild())!;await this.api.permission(c,this.familyAllowed(),this.groupAllowed(),this.evidence(),this.verified());this.permissionDirty.set(false);this.verified.set(false);this.notice.set('Verified photo-sharing permission recorded. Existing photo access reflects this change.');await this.load();});}
 openPhoto(photo:PhotoFile,event:Event){this.viewerFocus=event.currentTarget as HTMLElement;this.viewer.set(photo);}
 closePhoto(){this.viewer.set(null);this.viewerFocus?.focus();}
 async download(photo:PhotoFile){await this.action(async()=>{const blob=await this.api.download(photo.id);const url=URL.createObjectURL(blob);this.downloadUrls.add(url);const a=this.doc.createElement('a');a.href=url;a.download=`KnowledgeVine-${photo.id}.jpg`;a.click();setTimeout(()=>{URL.revokeObjectURL(url);this.downloadUrls.delete(url);},60000);});}
 async logout(){if(this.mayLeave())await this.action(async()=>{await this.auth.logout();this.clear();});}
}
