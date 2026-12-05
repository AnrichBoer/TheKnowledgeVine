import { DatePipe, DOCUMENT } from '@angular/common';
import { A11yModule } from '@angular/cdk/a11y';
import { Component, computed, DestroyRef, effect, ElementRef, inject, OnInit, PendingTasks, signal, untracked, viewChild, ChangeDetectionStrategy } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { PortalAuth, portalError } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { PortalReportsApi, ReportCard, ReportWindow } from './portal-reports-api';

@Component({selector:'app-portal-reports',imports:[DatePipe,RouterLink,ReactiveFormsModule,A11yModule],templateUrl:'./portal-reports.html',changeDetection:ChangeDetectionStrategy.Eager})
export class PortalReports implements OnInit {
  readonly admin=inject(ActivatedRoute).snapshot.data['reportRole']==='Admin';
  readonly auth=inject(PortalAuth); readonly api=inject(PortalReportsApi);
  private readonly document=inject(DOCUMENT); private readonly destroy=inject(DestroyRef); private readonly pending=inject(PendingTasks); private readonly connection=inject(PortalConnection);
  readonly data=signal<ReportWindow|null>(null); readonly loading=signal(false); readonly busy=signal(false); readonly error=signal(''); readonly notice=signal('');
  readonly current=signal<ReportCard|null>(null); readonly replacement=signal<ReportCard|null>(null); readonly withdraw=signal<ReportCard|null>(null);
  readonly selectedChild=signal(''); readonly file=signal<File|null>(null); readonly confirmed=signal(false);
  private readonly initialYear=new Date().getUTCFullYear(); private readonly initialTerm=Math.floor(new Date().getUTCMonth()/3)+1;
  readonly form=new FormGroup({studentId:new FormControl('',{nonNullable:true,validators:[Validators.required]}),title:new FormControl(`Term ${this.initialTerm} report · ${this.initialYear}`,{nonNullable:true,validators:[Validators.required,Validators.maxLength(120)]}),
    academicYear:new FormControl(this.initialYear,{nonNullable:true,validators:[Validators.required,Validators.min(2000),Validators.max(2100)]}),term:new FormControl(this.initialTerm,{nonNullable:true,validators:[Validators.required,Validators.min(1),Validators.max(4)]})});
  readonly filterYear=new FormControl(this.initialYear,{nonNullable:true}); readonly filterTerm=new FormControl(this.initialTerm,{nonNullable:true});
  readonly visibleReports=computed(()=>this.data()?.reports.filter(r=>r.studentId===this.selectedChild())??[]);
  private sequence=0; private requestId=crypto.randomUUID(); private expiryTimer?:ReturnType<typeof setTimeout>; private first=true;
  private owner=this.auth.session()?.id;
  private readonly pdfInput = viewChild.required<ElementRef<HTMLInputElement>>('pdfInput');
  private pickerRequestId?: string;

  constructor() {
    inject(PortalReloadSafety).protect(()=>this.busy()||this.dirty(),this.destroy,this.form.valueChanges);
    const change=this.form.valueChanges.subscribe(()=>this.confirmed.set(false));
    effect(()=>{const owner=this.auth.session()?.id;const allowed=this.auth.session()?.roles.includes(this.admin?'Admin':'Parent');const down=this.connection.disconnected();untracked(()=>{
      if(owner!==this.owner||!allowed){this.owner=owner;this.clear();this.resetEditor();}
      if(down){this.clear();this.error.set('Connect to the portal to read or manage report cards.');}
    });});
    const foreground=()=>{if(this.document.visibilityState==='visible'&&this.auth.session()&&!this.loading()&&!this.busy())this.pending.run(()=>this.load());};
    const visibility=()=>{if(this.document.visibilityState==='hidden')this.clear();else foreground();};
    const unload=(e:BeforeUnloadEvent)=>{if(this.busy()||this.dirty()){e.preventDefault();e.returnValue='';}};
    this.document.addEventListener('visibilitychange',visibility); this.document.defaultView?.addEventListener('focus',foreground); this.document.defaultView?.addEventListener('pageshow',foreground); this.document.defaultView?.addEventListener('beforeunload',unload);
    this.destroy.onDestroy(()=>{change.unsubscribe();this.clear();this.file.set(null);this.document.removeEventListener('visibilitychange',visibility);this.document.defaultView?.removeEventListener('focus',foreground);this.document.defaultView?.removeEventListener('pageshow',foreground);this.document.defaultView?.removeEventListener('beforeunload',unload);});
  }
  ngOnInit(){this.pending.run(()=>this.load());}
  private clear(){++this.sequence;clearTimeout(this.expiryTimer);this.data.set(null);this.loading.set(false);this.confirmed.set(false);this.withdraw.set(null);}
  private valid(sequence:number,owner:string|undefined){return !this.destroy.destroyed&&sequence===this.sequence&&!!owner&&owner===this.auth.session()?.id&&this.auth.session()?.roles.includes(this.admin?'Admin':'Parent')===true&&!this.connection.disconnected()&&this.document.visibilityState!=='hidden';}
  dirty(){const current=this.current();return this.admin&&(!!this.file()||(current?this.form.controls.title.value.trim()!==current.title:this.form.dirty));}
  mayLeave(){if(!this.auth.session())return true;return !this.busy()&&(!this.dirty()||this.document.defaultView?.confirm('Leave this report? Your unsaved selections will be lost. Saved drafts remain in the portal.')===true);}
  bytes(value:number){return value<1024*1024?`${Math.max(1,Math.round(value/1024))} KB`:`${(value/1024/1024).toFixed(1)} MB`;}
  label(card:ReportCard){return card.status==='published'?(card.fileAvailable?'Available':'File unavailable'):card.status==='draft'?(card.fileAvailable?'Draft':'Draft · file unavailable'):card.status==='expired'?'Expired':'Withdrawn';}
  activeStudents(){return this.data()?.children.filter(c=>c.isActive)??[];}
  latest(id:string){const cards=this.data()?.reports.filter(r=>r.studentId===id)??[];return cards.find(r=>r.status==='draft'&&r.fileAvailable)??cards.find(r=>r.status==='published')??cards[0];}
  previous(card:ReportCard){return this.data()?.reports.find(r=>r.id===card.replacesReportId);}
  titleDirty(){return !!this.current()&&this.form.controls.title.value.trim()!==this.current()!.title;}
  canPublish(){const card=this.current();return !!card&&card.status==='draft'&&card.fileAvailable&&this.confirmed()&&!this.titleDirty()&&!this.busy()&&!this.loading()&&!!this.data();}
  private freezeKeys(frozen:boolean){for(const control of [this.form.controls.studentId,this.form.controls.academicYear,this.form.controls.term]){if(frozen)control.disable({emitEvent:false});else control.enable({emitEvent:false});}}
  private setEditor(card:ReportCard){this.current.set(card);this.replacement.set(this.previous(card)??null);this.file.set(null);this.form.reset({studentId:card.studentId,title:card.title,academicYear:card.academicYear,term:card.term},{emitEvent:false});this.freezeKeys(true);this.confirmed.set(false);}
  resetEditor(){this.current.set(null);this.replacement.set(null);this.file.set(null);this.requestId=crypto.randomUUID();this.confirmed.set(false);this.freezeKeys(false);
    const year=this.data()?.academicYear??this.filterYear.value,term=this.data()?.term??this.filterTerm.value;
    this.form.reset({studentId:this.activeStudents()[0]?.id??'',title:`Term ${term} report · ${year}`,academicYear:year,term},{emitEvent:false});}
  async load(filters=false){
    if(filters&&!this.mayLeave())return;
    const preferred=this.selectedChild();const sequence=++this.sequence,owner=this.auth.session()?.id,started=performance.now();
    clearTimeout(this.expiryTimer);this.data.set(null);this.error.set('');this.loading.set(true);this.confirmed.set(false);
    if(this.connection.disconnected()){this.loading.set(false);this.error.set('Connect to the portal to read or manage report cards.');return;}
    try{
      const result=await this.api.list(this.admin,this.first?undefined:this.filterYear.value,this.first?undefined:this.filterTerm.value);
      if(!this.valid(sequence,owner))return;this.data.set(result);this.filterYear.setValue(result.academicYear,{emitEvent:false});this.filterTerm.setValue(result.term,{emitEvent:false});
      this.selectedChild.set(result.children.some(c=>c.id===preferred)?preferred:result.children[0]?.id??'');
      if(this.first||filters){this.resetEditor();this.first=false;}
      const current=this.current();if(current){const latest=result.reports.find(r=>r.id===current.id);if(latest&&latest.status==='draft'&&latest.fileAvailable){if(!this.titleDirty())this.setEditor(latest);else if(latest.version!==current.version)this.error.set('This draft changed while you were editing. Keep your title text, then reload the draft before saving.');}else this.resetEditor();}
      const student=this.form.controls.studentId.value;if(student&&!result.children.some(c=>c.id===student&&c.isActive)){this.resetEditor();this.notice.set('The selected student’s access changed. Check the student before continuing.');}
      const next=result.reports.filter(r=>r.status==='draft'||r.status==='published').map(r=>Date.parse(r.expiresAt)-Date.parse(result.serverTime)-(performance.now()-started)).filter(ms=>ms>0);
      if(next.length)this.expiryTimer=setTimeout(()=>{this.clear();if(this.auth.session())this.pending.run(()=>this.load());},Math.min(Math.min(...next)+1,3_600_000));
    }catch(e){if(this.valid(sequence,owner))this.error.set(portalError(e));}finally{if(sequence===this.sequence)this.loading.set(false);}
  }
  choosePdf() {
    this.pickerRequestId = this.requestId;
    this.pdfInput().nativeElement.click();
  }
  selectFile(event:Event){const input=event.target as HTMLInputElement;const file=input.files?.[0];input.value='';
    if (this.pickerRequestId !== this.requestId || this.current() || !file) return;
    this.error.set('');if(!/\.pdf$/i.test(file.name)||file.size===0||file.size>10*1024*1024){this.error.set('Choose a PDF up to 10 MB.');return;}
    this.file.set(file);this.requestId=crypto.randomUUID();this.confirmed.set(false);
  }
  edit(card:ReportCard){if(!this.mayLeave())return;this.setEditor(card);this.notice.set('Draft loaded. Confirm the student to publish.');}
  start(){if(this.mayLeave())this.resetEditor();}
  startFor(id:string){if(!this.mayLeave())return;this.resetEditor();this.form.controls.studentId.setValue(id);}
  replace(card:ReportCard){if(!card.canReplace||!this.mayLeave())return;this.resetEditor();this.replacement.set(card);this.form.reset({studentId:card.studentId,title:card.title,academicYear:card.academicYear,term:card.term},{emitEvent:false});this.freezeKeys(true);this.notice.set('The current report stays available until this correction is published. Its download deadline will stay the same.');}
  private update(card:ReportCard){const data=this.data();if(data)this.data.set({...data,reports:[card,...data.reports.filter(r=>r.id!==card.id)]});this.setEditor(card);}
  async save(){
    if(this.form.invalid||!this.form.controls.title.value.trim()||!this.file()||this.busy()||!this.data()) {this.form.markAllAsTouched();return;}
    const sequence=this.sequence,owner=this.auth.session()?.id;this.busy.set(true);this.error.set('');this.notice.set('');
    try{const raw=this.form.getRawValue(),previous=this.replacement();const result=await this.api.upload({requestId:this.requestId,...raw,title:raw.title.trim(),replacesReportId:previous?.id,expectedReplacedVersion:previous?.version},this.file()!);
      if(this.valid(sequence,owner)){this.update(result);this.notice.set('Draft saved privately. Confirm the student to publish.');}
    }catch(e){if(this.valid(sequence,owner))this.error.set(portalError(e));}finally{this.busy.set(false);}
  }
  async saveTitle(){const card=this.current();if(!card||!this.titleDirty()||this.form.controls.title.invalid||this.busy())return;const sequence=this.sequence,owner=this.auth.session()?.id;this.busy.set(true);this.error.set('');
    try{const result=await this.api.title(card,this.form.controls.title.value.trim());if(this.valid(sequence,owner)){this.update(result);this.notice.set('Title saved. Check the updated report details before publishing.');}}
    catch(e){if(this.valid(sequence,owner))this.error.set(portalError(e));}finally{this.busy.set(false);}}
  async publish(){const card=this.current();if(!card||!this.canPublish())return;const sequence=this.sequence,owner=this.auth.session()?.id;this.busy.set(true);this.error.set('');
    try{await this.api.publish(card,this.previous(card));if(this.valid(sequence,owner)){this.resetEditor();this.notice.set('Report published to this child’s linked parents. The download deadline is shown below.');await this.load();}}
    catch(e){if(this.valid(sequence,owner)){this.confirmed.set(false);this.error.set(portalError(e));}}finally{this.busy.set(false);}}
  async confirmWithdraw(){const card=this.withdraw();if(!card||this.busy())return;const sequence=this.sequence,owner=this.auth.session()?.id;this.busy.set(true);this.error.set('');
    try{await this.api.withdraw(card);if(this.valid(sequence,owner)){this.withdraw.set(null);if(this.current()?.id===card.id)this.resetEditor();this.notice.set('Further access is blocked. The PDF is queued for deletion.');await this.load();}}
    catch(e){if(this.valid(sequence,owner))this.error.set(portalError(e));}finally{this.busy.set(false);}}
  async logout(){if(!this.mayLeave())return;this.busy.set(true);this.clear();this.file.set(null);try{await this.auth.logout();}catch(e){this.error.set(portalError(e));}finally{this.busy.set(false);}}
}
