import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PortalAdminApi, AdminToday } from './portal-admin-api';
import { PortalAdminToday } from './portal-admin-today';
import { PortalAuth } from './portal-auth';
import { PortalReminderApi } from './portal-reminder-api';

describe('Admin Today overview',()=>{
  let api:jasmine.SpyObj<PortalAdminApi>;let data:AdminToday;
  beforeEach(async()=>{
    data={date:'2026-11-02',serverTime:'2026-11-02T12:45:00Z',notesAwaitingReview:3,photosAwaitingReview:2,parentNotesOutstanding:23,parentsAwaitingSetup:1,teacherOutstanding:4,approved:2,released:0,students:9};
    api=jasmine.createSpyObj('PortalAdminApi',['today']);api.today.and.resolveTo(data);
    await TestBed.configureTestingModule({imports:[PortalAdminToday],providers:[provideZonelessChangeDetection(),provideRouter([]),{provide:PortalAdminApi,useValue:api},{provide:PortalAuth,useValue:{session:signal({id:'admin',roles:['Admin']})}},{provide:PortalReminderApi,useValue:{current:async()=>({weekStart:'2026-11-02',weekEnd:'2026-11-08',expiresAt:'2099-11-09T00:00:00Z',serverTime:data.serverTime,reminder:null})}}]}).compileComponents();
  });
  async function render(){const f=TestBed.createComponent(PortalAdminToday);f.detectChanges();await f.whenStable();f.detectChanges();return f;}
  it('links the complete task counts to the correct filtered screens without performing actions',async()=>{
    const f=await render();expect(f.nativeElement.textContent).toContain('Today at school');expect(f.nativeElement.textContent).toContain('23');
    const links=[...f.nativeElement.querySelectorAll('.task')].map((a:any)=>a.getAttribute('href'));
    expect(links[0]).toContain('status=awaiting_review');expect(links[1]).toContain('status=pending');expect(links[2]).toBe('/portal/admin/parent-notes');expect(links[3]).toContain('state=pending');expect(links[3]).toContain('role=Parent');
    expect(f.nativeElement.textContent).toContain('14:45');expect(api.today).toHaveBeenCalledTimes(1);
  });
  it('clears stale counts and shows an error rather than zero tasks after a failed refresh',async()=>{
    const f=await render();api.today.and.rejectWith({});await f.componentInstance.load();f.detectChanges();expect(f.componentInstance.data()).toBeNull();expect(f.nativeElement.querySelectorAll('.task').length).toBe(0);expect(f.nativeElement.querySelector('[role=alert]')).not.toBeNull();
  });
  it('opens outstanding notes for the overview date, including when the count is zero',async()=>{
    const f=await render();
    let link=f.nativeElement.querySelector('.attention-summary') as HTMLAnchorElement;
    expect(link.textContent).toContain('4');expect(link.textContent).toContain('Need teacher attention');
    expect(link.pathname).toBe('/portal/admin/daily-notes');
    expect(new URL(link.href).searchParams.get('status')).toBe('outstanding');
    expect(new URL(link.href).searchParams.get('date')).toBe(data.date);
    api.today.and.resolveTo({...data,date:'2026-11-03',teacherOutstanding:0});
    await f.componentInstance.load();f.detectChanges();link=f.nativeElement.querySelector('.attention-summary');
    expect(link.textContent).toContain('0');expect(new URL(link.href).searchParams.get('date')).toBe('2026-11-03');
  });
});
