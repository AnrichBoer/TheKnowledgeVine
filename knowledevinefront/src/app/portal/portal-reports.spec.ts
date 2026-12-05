import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { PortalAuth } from './portal-auth';
import { PortalConnection } from './portal-connection';
import { PortalReloadSafety } from './portal-reload-safety';
import { PortalReports } from './portal-reports';
import { PortalReportsApi, ReportCard, ReportWindow } from './portal-reports-api';

const draft:ReportCard={id:'draft',studentId:'avery',studentName:'Avery Fictional',title:'Term 4 report · 2026',academicYear:2026,term:4,status:'draft',version:1,filename:'report.pdf',byteSize:12345,pageCount:2,sha256:'a'.repeat(64),uploadedAt:'2026-11-23T08:00:00Z',publishedAt:null,firstPublishedAt:null,expiresAt:'2026-11-30T08:00:00Z',replacesReportId:null,fileAvailable:true,canReplace:false,cleanupError:''};
const published:ReportCard={...draft,id:'published',status:'published',publishedAt:'2026-11-23T08:00:00Z',firstPublishedAt:'2026-11-23T08:00:00Z',expiresAt:'2026-12-23T08:00:00Z',canReplace:true};
const windowData:ReportWindow={serverTime:'2026-11-23T08:00:00Z',academicYear:2026,term:4,children:[{id:'avery',name:'Avery Fictional',isActive:true},{id:'robin',name:'Robin Fictional',isActive:true}],reports:[],cleanupPending:0};
describe('Private report cards',()=>{
  let api:jasmine.SpyObj<PortalReportsApi>,auth:any,data:ReportWindow;
  beforeEach(async()=>{
    data=structuredClone(windowData);auth={session:signal({id:'admin',name:'Fictional',roles:['Admin','Parent']}),logout:jasmine.createSpy().and.resolveTo()};
    api=jasmine.createSpyObj('PortalReportsApi',['list','upload','publish','withdraw','title','url']);api.list.and.callFake(async()=>structuredClone(data));
    api.upload.and.callFake(async input=>({...draft,id:input.requestId,title:input.title}));api.publish.and.resolveTo(published);api.withdraw.and.resolveTo({...draft,status:'withdrawn'});api.title.and.resolveTo({...draft,title:'A new title',version:2});api.url.and.callFake((r,v)=>`/api/portal/reports/files/${r.id}/${v}?ngsw-bypass=true`);
    await TestBed.configureTestingModule({imports:[PortalReports],providers:[provideZonelessChangeDetection(),provideRouter([]),{provide:PortalAuth,useValue:auth},{provide:PortalReportsApi,useValue:api}]}).compileComponents();
  });
  async function render(admin=true){TestBed.inject(ActivatedRoute).snapshot.data['reportRole']=admin?'Admin':'Parent';const f=TestBed.createComponent(PortalReports);f.detectChanges();await f.whenStable();f.detectChanges();return f;}
  function openPicker(f: ComponentFixture<PortalReports>): HTMLInputElement {
    const input: HTMLInputElement = f.nativeElement.querySelector('input[type=file]');
    input.addEventListener('click', event => event.preventDefault(), { once: true });
    f.nativeElement.querySelector('button.file-picker').click();
    return input;
  }
  function choose(f: ComponentFixture<PortalReports>, file = new File(['fictional pdf'], 'report.pdf', { type: 'application/pdf' })) {
    const input = openPicker(f);
    const selection = new DataTransfer();
    selection.items.add(file);
    input.files = selection.files;
    input.dispatchEvent(new Event('change', { bubbles: true }));
  }
  it('keeps parent controls read-only and shows the precise South African download deadline',async()=>{
    data.reports=[published];const f=await render(false);expect(f.nativeElement.textContent).toContain('23 December 2026, 10:00');expect(f.nativeElement.textContent).toContain('Download PDF');expect(f.nativeElement.textContent).not.toContain('Publish report');expect(f.nativeElement.querySelector('input[type=file]')).toBeNull();
    const links=[...f.nativeElement.querySelectorAll('a[href*="/files/"]')] as HTMLAnchorElement[];expect(links.length).toBe(2);expect(links.every(a=>a.target==='_blank'&&a.rel.includes('noopener'))).toBeTrue();
  });
  it('filters reports by the selected child instead of mixing siblings',async()=>{
    data.reports=[published,{...published,id:'robin-report',studentId:'robin',studentName:'Robin Fictional'}];const f=await render(false),c=f.componentInstance;expect(c.visibleReports().map(r=>r.id)).toEqual(['published']);c.selectedChild.set('robin');f.detectChanges();expect(c.visibleReports().map(r=>r.id)).toEqual(['robin-report']);
  });
  it('offers a PDF-only file picker with a ten megabyte limit before upload',async()=>{
    const f=await render(),c=f.componentInstance;expect(f.nativeElement.querySelector('input[type=file]').accept).toContain('.pdf');choose(f,new File(['x'],'image.jpg'));expect(c.file()).toBeNull();expect(c.error()).toContain('PDF');choose(f,new File([new Uint8Array(10*1024*1024+1)],'too-large.pdf'));expect(c.file()).toBeNull();expect(api.upload).not.toHaveBeenCalled();
  });
  for (const mobile of [false, true]) {
    it(`keeps the PDF selection when the picker returns ${mobile ? 'from a hidden tab' : 'with window focus'}`, async () => {
      const f = await render();
      f.componentInstance.startFor('robin');
      const input = openPicker(f);
      const file = new File(['fictional report'], 'term-report.pdf', { type: 'application/pdf' });
      const selection = new DataTransfer();
      selection.items.add(file);
      let finishRefresh!: (result: ReportWindow) => void;
      api.list.and.returnValue(new Promise(resolve => finishRefresh = resolve));
      if (mobile) {
        const visibility = spyOnProperty(document, 'visibilityState', 'get').and.returnValue('hidden');
        document.dispatchEvent(new Event('visibilitychange'));
        f.detectChanges();
        visibility.and.returnValue('visible');
        document.dispatchEvent(new Event('visibilitychange'));
      } else {
        window.dispatchEvent(new Event('focus'));
      }
      f.detectChanges();
      input.files = selection.files;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      finishRefresh(data);
      await f.whenStable();
      f.detectChanges();
      const save: HTMLButtonElement = f.nativeElement.querySelector('button[type=submit]');
      expect(save.disabled).toBeFalse();
      save.click();
      await f.whenStable();
      expect(api.upload).toHaveBeenCalledOnceWith(jasmine.objectContaining({ studentId: 'robin' }), file);
    });
  }
  it('discards a late file selection if the refresh removed the chosen student', async () => {
    const f = await render();
    f.componentInstance.startFor('robin');
    const input = openPicker(f);
    data.children = data.children.filter(child => child.id !== 'robin');
    await f.componentInstance.load();
    const selection = new DataTransfer();
    selection.items.add(new File(['fictional report'], 'robin.pdf', { type: 'application/pdf' }));
    input.files = selection.files;
    input.dispatchEvent(new Event('change'));
    expect(f.componentInstance.form.controls.studentId.value).toBe('avery');
    expect(f.componentInstance.file()).toBeNull();
    expect(api.upload).not.toHaveBeenCalled();
  });
  it('saves the chosen file/student privately and retains a retry UUID after uncertain delivery',async()=>{
    const f=await render(),c=f.componentInstance;choose(f);api.upload.and.rejectWith(new HttpErrorResponse({status:0}));await c.save();expect(c.file()).not.toBeNull();const id=api.upload.calls.mostRecent().args[0].requestId;api.upload.and.resolveTo(draft);await c.save();expect(api.upload.calls.mostRecent().args[0].requestId).toBe(id);expect(api.upload.calls.mostRecent().args[0].studentId).toBe('avery');expect(c.notice()).toContain('privately');expect(c.dirty()).toBeFalse();
  });
  for (const existing of [false, true]) {
    it(`publishes a ${existing ? 'resumed' : 'new'} draft with just the student confirmation`, async () => {
      if (existing) data.reports = [draft];
      const f = await render();
      const c = f.componentInstance;
      if (existing) {
        c.edit(draft);
      } else {
        choose(f);
        await c.save();
      }
      f.detectChanges();
      const card = c.current()!;
      const checkbox: HTMLInputElement = f.nativeElement.querySelector('.check input');
      const publish: HTMLButtonElement = f.nativeElement.querySelector('.preview-panel button.primary');
      expect(checkbox.disabled).toBeFalse();
      expect(checkbox.checked).toBeFalse();
      expect(publish.disabled).toBeTrue();
      await c.publish();
      expect(api.publish).not.toHaveBeenCalled();
      checkbox.click();
      f.detectChanges();
      expect(publish.disabled).toBeFalse();
      publish.click();
      await f.whenStable();
      expect(api.publish).toHaveBeenCalledOnceWith(card, undefined);
    });
  }
  it('keeps correction publication tied to the previous current version and original deadline',async()=>{
    data.reports=[published];const f=await render(),c=f.componentInstance;c.replace(published);choose(f);await c.save();expect(api.upload.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({replacesReportId:'published',expectedReplacedVersion:1}));
  });
  it('clears confirmation when a draft title changes and does not publish unsaved metadata',async()=>{
    const f=await render(),c=f.componentInstance;c.edit(draft);c.confirmed.set(true);c.form.controls.title.setValue('A new title');expect(c.confirmed()).toBeFalse();expect(c.canPublish()).toBeFalse();await c.saveTitle();expect(api.title).toHaveBeenCalledWith(draft,'A new title');expect(c.current()?.version).toBe(2);
  });
  it('requires fresh confirmation when a refresh loads a newer draft version',async()=>{
    data.reports=[draft];const f=await render(),c=f.componentInstance;c.edit(draft);c.confirmed.set(true);data.reports=[{...draft,version:2,title:'Changed elsewhere'}];await c.load();expect(c.confirmed()).toBeFalse();
  });
  it('does not silently adopt a newer version while an admin has an unsaved title',async()=>{
    data.reports=[draft];const f=await render(),c=f.componentInstance;c.edit(draft);c.form.controls.title.setValue('My unsaved title');data.reports=[{...draft,version:2,title:'Other administrator title'}];await c.load();expect(c.form.controls.title.value).toBe('My unsaved title');expect(c.current()?.version).toBe(1);expect(c.error()).toContain('changed');
  });
  it('asks before discarding unsaved selections and prevents an accidental student switch',async()=>{
    const f=await render(),c=f.componentInstance;choose(f);spyOn(window,'confirm').and.returnValue(false);c.startFor('robin');expect(c.form.controls.studentId.value).toBe('avery');expect(c.file()).not.toBeNull();expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();
  });
  it('blocks application updates throughout upload and clears busy state after failure',async()=>{
    const f=await render(),c=f.componentInstance;choose(f);let reject!:(x:unknown)=>void;api.upload.and.returnValue(new Promise((_,r)=>reject=r));const saving=c.save();expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();reject(new HttpErrorResponse({status:400,error:{message:'Invalid PDF'}}));await saving;expect(c.busy()).toBeFalse();expect(c.file()).not.toBeNull();expect(c.error()).toContain('Invalid PDF');
  });
  it('withdraws only after deliberate confirmation and refreshes the list',async()=>{
    data.reports=[published];const f=await render(),c=f.componentInstance;c.withdraw.set(published);f.detectChanges();expect(f.nativeElement.textContent).toContain('Confirm withdrawal');expect(api.withdraw).not.toHaveBeenCalled();await c.confirmWithdraw();expect(api.withdraw).toHaveBeenCalledWith(published);expect(c.notice()).toContain('blocked');
  });
  it('clears rendered reports when offline and after a role change on the same account',async()=>{
    data.reports=[published];const f=await render(false),c=f.componentInstance;TestBed.inject(PortalConnection).online.set(false);f.detectChanges();expect(c.data()).toBeNull();TestBed.inject(PortalConnection).online.set(true);await c.load();auth.session.set({id:'admin',name:'Changed',roles:['Teacher']});f.detectChanges();expect(c.data()).toBeNull();
  });
  it('ignores a late response after logout or component destruction',async()=>{
    const f=await render(),c=f.componentInstance;let resolve!:(x:ReportWindow)=>void;api.list.and.returnValue(new Promise(r=>resolve=r));const loading=c.load();f.destroy();resolve({...windowData,reports:[published]});await loading;expect(c.data()).toBeNull();
  });
  it('allows sign-out navigation after the session clears while blocking navigation during active writes',async()=>{
    data.reports=[published];const f=await render(false),c=f.componentInstance;
    c.busy.set(true);expect(c.mayLeave()).toBeFalse();c.busy.set(false);
    auth.logout.and.callFake(async()=>{expect(c.busy()).toBeTrue();auth.session.set(null);expect(c.mayLeave()).toBeTrue();});
    await c.logout();expect(auth.logout).toHaveBeenCalled();expect(c.data()).toBeNull();expect(c.busy()).toBeFalse();
  });
  it('renders report titles as text and surfaces cleanup failures without raw server paths',async()=>{
    data.reports=[{...draft,title:'<img src=x onerror=alert(1)>',cleanupError:'File removal failed; automatic retry pending.'}];data.cleanupPending=1;const f=await render();expect(f.nativeElement.textContent).toContain('<img src=x');expect(f.nativeElement.querySelector('img[onerror]')).toBeNull();expect(f.nativeElement.textContent).toContain('automatic retry');
  });
});
