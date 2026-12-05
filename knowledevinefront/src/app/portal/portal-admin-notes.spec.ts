import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AdminNoteOverview, PortalAdminApi } from './portal-admin-api';
import { PortalAdminNotes } from './portal-admin-notes';
import { PortalAuth } from './portal-auth';
import { PortalReminderApi } from './portal-reminder-api';

describe('Admin daily note overview', () => {
  let api: jasmine.SpyObj<PortalAdminApi>; let data: AdminNoteOverview;
  beforeEach(async () => {
    api = jasmine.createSpyObj('PortalAdminApi', ['dailyNotes']);
    data = { today: '2026-10-19', date: '2026-10-19', serverTime: '2026-10-19T13:55:00Z', nextReleaseAt: '2026-10-19T14:00:00Z', total: 4, submitted: 2, outstanding: 2, released: 1, awaitingReview:1, approved:0, changesRequested:0,
      students: ['not_started', 'draft', 'awaiting_review', 'released'].map((status, i) => ({ studentId: `${i}`, firstName: `Child ${i}`, lastName: 'Fictional', teachers: i === 0 ? [] : [{ id: 'teacher', name: 'Fictional Teacher' }], status: status as any,
        submittedAt: i > 1 ? '2026-10-19T13:00:00Z' : null, releaseAt: i > 1 ? '2026-10-19T14:00:00Z' : null, updatedAt: null, updatedByName: null })) };
    api.dailyNotes.and.callFake(async () => structuredClone(data));
    await TestBed.configureTestingModule({ imports: [PortalAdminNotes], providers: [provideZonelessChangeDetection(), provideRouter([]), { provide: PortalAdminApi, useValue: api },{provide:PortalAuth,useValue:{session:signal({id:'admin',roles:['Admin']})}},{provide:PortalReminderApi,useValue:{current:async()=>({weekStart:'2026-10-19',weekEnd:'2026-10-25',expiresAt:'2026-10-25T22:00:00Z',serverTime:data.serverTime,reminder:null})}}] }).compileComponents();
  });
  async function render() { const f = TestBed.createComponent(PortalAdminNotes); f.detectChanges(); await f.whenStable(); f.detectChanges(); return f; }
  it('shows submission and release separately and includes students without assigned staff', async () => {
    const f = await render(); const text = f.nativeElement.textContent;
    expect(text).toContain('Awaiting review'); expect(text).toContain('Changes requested'); expect(text).toContain('Not assigned');
    expect(text).toContain('Not started'); expect(text).toContain('Draft'); expect(text).toContain('Approved · awaiting 16:00'); expect(text).toContain('Released to parents');
    expect(text).toContain('does not confirm that a parent has read it'); expect(f.componentInstance.date()).toBe('2026-10-19');
  });
  it('filters outstanding notes and searches teacher names without changing the overall counts', async () => {
    const f = await render(); const c = f.componentInstance;
    c.filter.set('outstanding'); expect(c.rows().map(s => s.studentId)).toEqual(['0', '1']);
    c.search.set('Fictional Teacher'); expect(c.rows().map(s => s.studentId)).toEqual(['1']);
    expect(c.data()?.submitted).toBe(2); expect(c.data()?.outstanding).toBe(2);
  });
  it('preserves search/filter on refresh and requests the selected school date', async () => {
    const f = await render(); const c = f.componentInstance;
    c.filter.set('awaiting_review'); c.search.set('Child'); await c.chooseDate('2026-10-18');
    expect(api.dailyNotes).toHaveBeenCalledWith('2026-10-18'); expect(c.filter()).toBe('awaiting_review'); expect(c.search()).toBe('Child');
    api.dailyNotes.and.rejectWith(new Error('Unavailable')); await c.load(); expect(c.data()).toBeNull(); expect(c.error()).toBeTruthy();
  });
});
