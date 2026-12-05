import { DatePipe, DOCUMENT } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, Input, OnInit, signal, untracked, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { PortalAuth, portalError } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { PortalReminderApi, ReminderWindow, WeeklyReminder } from './portal-reminder-api';
import { PortalReminderCard } from './portal-reminder-card';

@Component({selector:'app-weekly-reminder',imports:[DatePipe,ReactiveFormsModule,PortalReminderCard],templateUrl:'./portal-weekly-reminder.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-weekly-reminder.scss'})
export class PortalWeeklyReminder implements OnInit {
  @Input() admin=false;
  private readonly api=inject(PortalReminderApi); private readonly auth=inject(PortalAuth);
  private readonly document=inject(DOCUMENT); private readonly destroy=inject(DestroyRef);
  private readonly connection=inject(PortalConnection);
  readonly data=signal<ReminderWindow|null>(null); readonly editing=signal(false); readonly loading=signal(false);
  readonly busy=signal(false); readonly error=signal(''); readonly notice=signal(''); readonly removing=signal(false);
  readonly editExpired=signal(false); private readonly revision=signal(0);
  readonly form=inject(FormBuilder).nonNullable.group({title:['',[Validators.required,Validators.maxLength(120)]],message:['',[Validators.required,Validators.maxLength(1000)]]});
  readonly dirty=computed(() => { this.revision(); return this.editing() && this.form.dirty; });
  readonly preview=computed<WeeklyReminder>(() => {
    this.revision(); const data=this.editing() ? this.editWindow() : this.data(); const old=data?.reminder; const fields=this.form.getRawValue();
    return {id:old?.id ?? '',weekStart:data?.weekStart ?? '',weekEnd:data?.weekEnd ?? '',expiresAt:data?.expiresAt ?? '',
      title:fields.title || 'Your reminder title',message:fields.message || 'Your message to parents will appear here.',
      postedAt:old?.postedAt ?? data?.serverTime ?? '',updatedAt:old?.updatedAt ?? data?.serverTime ?? '',removedAt:null,version:old?.version ?? 0};
  });
  private serial=0; private disposed=false; private owner=this.auth.session()?.id;
  private expiryTimer?:ReturnType<typeof setTimeout>; private poll?:ReturnType<typeof setInterval>;
  private editWeek=''; private expectedVersion:number|null=null;
  private removalTarget:{weekStart:string;version:number}|null=null;
  private readonly editWindow=signal<ReminderWindow|null>(null);
  constructor() {
    const safety=inject(PortalReloadSafety); safety.protect(() => this.busy() || this.dirty(),this.destroy,this.form.valueChanges);
    const subscription=this.form.valueChanges.subscribe(() => this.revision.update(n=>n+1));
    effect(() => {
      const session=this.auth.session(); const id=session?.roles.includes(this.admin ? 'Admin' : 'Parent') ? session.id : undefined; const down=this.connection.disconnected();
      untracked(() => {
        if(id!==this.owner) { this.owner=id; this.reset(); if(id && !down) void this.refresh(); }
        if(down) { ++this.serial; this.data.set(null); this.loading.set(false); this.busy.set(false); this.removing.set(false); this.removalTarget=null; clearTimeout(this.expiryTimer); this.error.set('Connect to the portal, then try again. Your unpublished edits are still in this tab.'); }
      });
    });
    const foreground=() => { if(this.document.visibilityState!=='hidden' && !this.dirty()) void this.refresh(); };
    const visibility=() => {
      if(this.document.visibilityState==='hidden' && !this.admin) { ++this.serial; this.data.set(null); this.loading.set(false); }
      else foreground();
    };
    const unload=(event:BeforeUnloadEvent) => { if(this.dirty() || this.busy()) { event.preventDefault(); event.returnValue=''; } };
    this.document.addEventListener('visibilitychange',visibility); this.document.defaultView?.addEventListener('focus',foreground);
    this.document.defaultView?.addEventListener('pageshow',foreground); this.document.defaultView?.addEventListener('beforeunload',unload);
    this.poll=setInterval(foreground,60_000);
    this.destroy.onDestroy(() => { this.disposed=true; this.reset(); clearInterval(this.poll); subscription.unsubscribe();
      this.document.removeEventListener('visibilitychange',visibility); this.document.defaultView?.removeEventListener('focus',foreground);
      this.document.defaultView?.removeEventListener('pageshow',foreground); this.document.defaultView?.removeEventListener('beforeunload',unload); });
  }
  ngOnInit() { void this.refresh(); }
  expectedPublishLabel() { return this.data()?.reminder && !this.data()?.reminder?.removedAt ? 'Save changes' : 'Publish reminder'; }
  private reset() { ++this.serial; clearTimeout(this.expiryTimer); this.data.set(null); this.editWindow.set(null); this.editing.set(false); this.removing.set(false); this.removalTarget=null; this.busy.set(false); this.loading.set(false); this.form.reset(); this.revision.update(n=>n+1); this.error.set(''); this.notice.set(''); }
  private valid(serial:number,owner:string|undefined) { return !this.disposed && this.serial===serial && !!owner && this.auth.session()?.id===owner && !!this.auth.session()?.roles.includes(this.admin ? 'Admin' : 'Parent') && !this.connection.disconnected(); }
  private apply(data:ReminderWindow,requestedAt:number) {
    clearTimeout(this.expiryTimer);
    const deadline=requestedAt+Math.max(0,Date.parse(data.expiresAt)-Date.parse(data.serverTime));
    const tick=() => {
      const remaining=deadline-performance.now();
      if(remaining<=0) {
        this.removing.set(false); this.removalTarget=null;
        this.data.set(null);
        if(this.editing()) { this.editExpired.set(true); this.error.set('The week ended. Copy your draft, then cancel to start this week’s reminder.'); }
        else this.expiryTimer=setTimeout(() => void this.refresh(),1000);
      } else this.expiryTimer=setTimeout(tick,Math.min(remaining,3_600_000));
    };
    this.data.set(data); tick();
  }
  async refresh() {
    if(this.disposed || this.busy() || this.loading() || this.dirty() || this.removing() || !this.auth.session()?.roles.includes(this.admin ? 'Admin' : 'Parent') || !this.connection.online() || (!this.admin && this.document.visibilityState==='hidden')) return;
    const serial=++this.serial,owner=this.auth.session()?.id; this.loading.set(true); this.error.set('');
    try { const at=performance.now(); const data=await this.api.current(this.admin); if(this.valid(serial,owner)) this.apply(data,at); }
    catch(error) { if(this.valid(serial,owner)) { this.data.set(null); this.error.set(portalError(error)); } }
    finally { if(!this.disposed && serial===this.serial) this.loading.set(false); }
  }
  edit() {
    const data=this.data(); if(!data || this.busy()) return;
    this.editWindow.set(data);
    this.editWeek=data.weekStart; this.expectedVersion=data.reminder?.version ?? null;
    this.form.reset({title:data.reminder?.title ?? '',message:data.reminder?.message ?? ''}); this.revision.update(n=>n+1);
    this.editing.set(true); this.editExpired.set(false); this.removing.set(false); this.error.set(''); this.notice.set('');
  }
  cancel() { this.editing.set(false); this.editExpired.set(false); this.removing.set(false); this.form.reset(); this.revision.update(n=>n+1); this.error.set(''); void this.refresh(); }
  async save() {
    if(this.busy() || this.editExpired()) return;
    const fields=this.form.getRawValue();
    if(this.form.invalid || !fields.title.trim() || !fields.message.trim()) { this.form.markAllAsTouched(); this.error.set('Add a title and message before publishing.'); return; }
    await this.mutate(() => this.api.save({weekStart:this.editWeek,...fields,expectedVersion:this.expectedVersion}),'Your reminder is now visible to all parents.');
  }
  async remove() {
    const target=this.removalTarget; if(!target || this.busy()) return;
    await this.mutate(() => this.api.remove(target.weekStart,target.version),'The reminder was removed from parent dashboards. Its history is retained.');
  }
  confirmRemoval() { const data=this.data(); if(!data?.reminder || this.busy()) return; this.removalTarget={weekStart:data.weekStart,version:data.reminder.version}; this.removing.set(true); }
  keepReminder() { this.removing.set(false); this.removalTarget=null; void this.refresh(); }
  private async mutate(action:()=>Promise<ReminderWindow>,message:string) {
    const serial=++this.serial,owner=this.auth.session()?.id; this.busy.set(true); this.error.set(''); this.notice.set('');
    try {
      const at=performance.now(); const data=await action(); if(!this.valid(serial,owner)) return;
      this.editing.set(false); this.removing.set(false); this.form.reset(); this.revision.update(n=>n+1); this.apply(data,at); this.notice.set(message);
    } catch(error) { if(this.valid(serial,owner)) { this.error.set(portalError(error)); this.removing.set(false); this.removalTarget=null; } }
    finally { if(!this.disposed && serial===this.serial) this.busy.set(false); }
  }
  mayLeave() { return !this.busy() && (!this.dirty() || !!this.document.defaultView?.confirm('Leave this reminder? Your unpublished changes will be lost.')); }
}
