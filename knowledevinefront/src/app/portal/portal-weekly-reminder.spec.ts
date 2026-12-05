import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PortalAuth } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReminderApi, ReminderWindow, WeeklyReminder } from './portal-reminder-api';
import { PortalReloadSafety } from './portal-reload-safety';
import { PortalWeeklyReminder } from './portal-weekly-reminder';

describe('Weekly school reminder',()=> {
  let api:jasmine.SpyObj<PortalReminderApi>,auth:any,data:ReminderWindow;
  const reminder:WeeklyReminder={id:'reminder',weekStart:'2026-10-19',weekEnd:'2026-10-25',expiresAt:'2026-10-25T22:00:00Z',title:'Sun hats & water bottles',message:'Please bring a labelled hat.\nThank you!',postedAt:'2026-10-20T06:15:00Z',updatedAt:'2026-10-20T06:15:00Z',removedAt:null,version:1};
  beforeEach(async()=> {
    auth={session:signal({id:'person',roles:['Admin','Parent']})};
    data={weekStart:reminder.weekStart,weekEnd:reminder.weekEnd,expiresAt:reminder.expiresAt,serverTime:reminder.postedAt,reminder:structuredClone(reminder)};
    api=jasmine.createSpyObj('PortalReminderApi',['current','save','remove']);api.current.and.callFake(async()=>structuredClone(data));
    await TestBed.configureTestingModule({imports:[PortalWeeklyReminder],providers:[provideZonelessChangeDetection(),{provide:PortalReminderApi,useValue:api},{provide:PortalAuth,useValue:auth}]}).compileComponents();
  });
  async function render(admin=false) {const f=TestBed.createComponent(PortalWeeklyReminder);f.componentRef.setInput('admin',admin);f.detectChanges();await f.whenStable();f.detectChanges();return f;}
  function dirty(c:PortalWeeklyReminder) {c.form.setValue({title:'Updated hats',message:'A revised message.'});c.form.markAsDirty();c.form.controls.title.updateValueAndValidity();}
  it('shows one read-only parent card with the school week and SAST posted time',async()=> {
    const f=await render();expect(api.current).toHaveBeenCalledWith(false);const text=f.nativeElement.textContent;
    expect(text).toContain(reminder.title);expect(text).toContain('08:15 SAST');expect(text).toContain('23:59 SAST');
    expect(text).not.toContain('Updated ');expect(f.nativeElement.querySelector('form,input,textarea')).toBeNull();
  });
  it('shows edits separately and renders text literally instead of HTML',async()=> {
    data.reminder={...reminder,title:'<script>unsafe</script>',message:'<b>plain message</b>',updatedAt:'2026-10-20T07:15:00Z'};
    const f=await render();expect(f.nativeElement.textContent).toContain('<b>plain message</b>');expect(f.nativeElement.querySelector('script,b')).toBeNull();
    expect(f.nativeElement.textContent).toContain('Updated 20 October 2026, 09:15 SAST');
  });
  it('has no parent card when this week has no reminder',async()=> {data.reminder=null;const f=await render();expect(f.nativeElement.querySelector('article')).toBeNull();});
  it('publishes a new reminder with its original week and prevents PWA reload while editing or saving',async()=> {
    data.reminder=null;const f=await render(true),c=f.componentInstance;c.edit();dirty(c);
    expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();api.save.and.resolveTo({...data,reminder});
    await c.save();f.detectChanges();expect(api.save).toHaveBeenCalledWith({weekStart:'2026-10-19',title:'Updated hats',message:'A revised message.',expectedVersion:null});
    expect(c.editing()).toBeFalse();expect(c.notice()).toContain('visible to all parents');expect(TestBed.inject(PortalReloadSafety).canReload()).toBeTrue();
  });
  it('sends the saved version and retains a draft after a stale edit is rejected',async()=> {
    const f=await render(true),c=f.componentInstance;c.edit();dirty(c);api.save.and.rejectWith(new HttpErrorResponse({status:409,error:{message:'Reminder changed. Reload before saving.'}}));
    await c.save();expect(api.save.calls.mostRecent().args[0].expectedVersion).toBe(1);expect(c.form.controls.title.value).toBe('Updated hats');expect(c.editing()).toBeTrue();expect(c.error()).toContain('changed');
    const calls=api.current.calls.count();await c.refresh();expect(api.current.calls.count()).toBe(calls);
  });
  it('requires confirmation in the page before removal and keeps the removed state editable',async()=> {
    const f=await render(true),c=f.componentInstance;c.confirmRemoval();f.detectChanges();expect(f.nativeElement.textContent).toContain('Remove this reminder from all parent dashboards?');
    api.remove.and.resolveTo({...data,reminder:{...reminder,removedAt:'2026-10-20T07:00:00Z',version:2}});await c.remove();f.detectChanges();
    expect(api.remove).toHaveBeenCalledWith('2026-10-19',1);expect(f.nativeElement.querySelector('app-reminder-card')).toBeNull();expect(f.nativeElement.textContent).toContain('Edit and republish');
  });
  it('clears private content and unsaved fields after switching accounts',async()=> {
    const f=await render(true),c=f.componentInstance;c.edit();dirty(c);api.current.and.resolveTo({...data,reminder:null});
    auth.session.set({id:'another',roles:['Parent']});f.detectChanges();await f.whenStable();
    expect(c.editing()).toBeFalse();expect(c.form.controls.message.value).toBe('');expect(c.data()).toBeNull();
  });
  it('removes only the version the admin actually confirmed, even if another response changes the current card',async()=> {
    const f=await render(true),c=f.componentInstance;c.confirmRemoval();c.data.set({...data,reminder:{...reminder,version:2,title:'Another admin’s edit'}});
    api.remove.and.rejectWith(new HttpErrorResponse({status:409,error:{message:'Reminder changed.'}}));await c.remove();
    expect(api.remove).toHaveBeenCalledWith('2026-10-19',1);expect(c.data()?.reminder?.version).toBe(2);expect(c.error()).toContain('changed');
  });
  it('ignores an old in-flight response after sign-out',async()=> {
    const f=await render(),c=f.componentInstance;let resolve!:(data:ReminderWindow)=>void;
    api.current.and.returnValue(new Promise(r=>resolve=r));const loading=c.refresh();auth.session.set(null);f.detectChanges();resolve(data);await loading;
    expect(c.data()).toBeNull();expect(c.loading()).toBeFalse();
  });
  it('hides a reminder when disconnected and does not make background reads while offline',async()=> {
    const f=await render(),c=f.componentInstance;TestBed.inject(PortalConnection).online.set(false);f.detectChanges();
    expect(c.data()).toBeNull();const calls=api.current.calls.count();await c.refresh();expect(api.current.calls.count()).toBe(calls);
  });
  it('can retry after a backend outage while the browser still has a network connection',async()=> {
    const f=await render(),c=f.componentInstance,connection=TestBed.inject(PortalConnection);
    connection.unavailable.set(true);f.detectChanges();expect(c.data()).toBeNull();
    api.current.and.callFake(async()=>{connection.unavailable.set(false);return structuredClone(data);});
    await c.refresh();f.detectChanges();expect(c.data()?.reminder?.id).toBe('reminder');expect(c.error()).toBe('');
  });
  it('removes the visible card exactly at the server deadline even with the wrong device clock',async()=> {
    let now=0;spyOn(performance,'now').and.callFake(()=>now);jasmine.clock().install();
    const f=await render(),c=f.componentInstance;
    try {api.current.and.resolveTo({...data,serverTime:'2026-10-25T21:59:59.950Z'});await c.refresh();expect(c.data()?.reminder).not.toBeNull();now=51;jasmine.clock().tick(51);expect(c.data()).toBeNull();}
    finally {f.destroy();jasmine.clock().uninstall();}
  });
  it('keeps an expired editor draft for copying and blocks accidental next-week publication',async()=> {
    let now=0;spyOn(performance,'now').and.callFake(()=>now);jasmine.clock().install();data.serverTime='2026-10-25T21:59:59.950Z';
    const f=await render(true),c=f.componentInstance;
    try {c.edit();dirty(c);now=51;jasmine.clock().tick(51);expect(c.editExpired()).toBeTrue();expect(c.form.controls.title.value).toBe('Updated hats');await c.save();expect(api.save).not.toHaveBeenCalled();}
    finally {f.destroy();jasmine.clock().uninstall();}
  });
});
