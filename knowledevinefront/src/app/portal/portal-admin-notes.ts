import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, OnInit, signal, viewChild, ChangeDetectionStrategy } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AdminDailyNote, AdminNoteOverview, DailyNoteStatus, PortalAdminApi } from './portal-admin-api';
import { portalError } from './portal-auth';
import { PortalWeeklyReminder } from './portal-weekly-reminder';

@Component({ selector: 'app-portal-admin-notes', imports: [DatePipe, RouterLink, PortalWeeklyReminder],
  templateUrl: './portal-admin-notes.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-admin-notes.scss' })
export class PortalAdminNotes implements OnInit {
  private readonly reminder=viewChild(PortalWeeklyReminder);
  mayLeave() { return this.reminder()?.mayLeave() ?? true; }
  private readonly api = inject(PortalAdminApi);private readonly route=inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  readonly data = signal<AdminNoteOverview | null>(null);
  readonly date = signal(''); readonly search = signal(''); readonly filter = signal('all');
  readonly loading = signal(false); readonly error = signal('');
  readonly rows = computed(() => (this.data()?.students ?? []).filter(s =>
    `${s.firstName} ${s.lastName} ${s.teachers.map(t => t.name).join(' ')}`.toLocaleLowerCase().includes(this.search().trim().toLocaleLowerCase())
    && (this.filter() === 'all' || (this.filter() === 'outstanding' ? ['not_started', 'draft', 'changes_requested'].includes(s.status) : s.status === this.filter()))));
  private sequence = 0; private disposed = false; private timer?: ReturnType<typeof setTimeout>;
  constructor() { this.destroy.onDestroy(() => { this.disposed = true; this.sequence++; clearTimeout(this.timer); }); }
  ngOnInit() {const q=this.route.snapshot.queryParamMap;this.date.set(q.get('date')??'');const status=q.get('status');if(status&&['all','outstanding','not_started','draft','awaiting_review','changes_requested','approved','released'].includes(status))this.filter.set(status);void this.load(); }
  label(status: DailyNoteStatus) { return ({ not_started: 'Not started', draft: 'Draft', awaiting_review: 'Awaiting review', changes_requested: 'Changes requested', approved: 'Approved · awaiting 16:00', released: 'Released to parents' })[status]; }
  names(row: AdminDailyNote) { return row.teachers.map(t => t.name).join(', ') || 'Not assigned'; }
  async chooseDate(value: string) {
    if (!value || value === this.date()) return;
    this.date.set(value); await this.load();
  }
  async load() {
    const sequence = ++this.sequence;
    clearTimeout(this.timer); this.loading.set(true); this.error.set('');
    // Clear the previous day's statuses while another date or a fresh check loads.
    this.data.set(null);
    try {
      const requestedAt = performance.now();
      const data = await this.api.dailyNotes(this.date() || undefined);
      if (this.disposed || sequence !== this.sequence) return;
      this.data.set(data); this.date.set(data.date);
      const wait = Math.max(1000, Date.parse(data.nextReleaseAt) - Date.parse(data.serverTime) - (performance.now() - requestedAt) + 1000);
      this.timer = setTimeout(() => void this.load(), Math.min(wait, 60_000));
    } catch (error) { if (!this.disposed && sequence === this.sequence) this.error.set(portalError(error)); }
    finally { if (!this.disposed && sequence === this.sequence) this.loading.set(false); }
  }
}
