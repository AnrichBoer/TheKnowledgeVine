import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, Component, computed, effect, DestroyRef, ElementRef, HostListener, inject, Injector, signal, viewChild, ChangeDetectionStrategy } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { combineLatest } from 'rxjs';
import { PortalAuth, portalError } from './portal-auth';
import { PortalNoteMemory } from './portal-note-memory';
import { PortalTeacherApi, TeacherEditor, TeacherNote, TeacherStudent, TeacherNoteInput } from './portal-teacher-api';
import { copyCare, DailyCare, hasCare, careError } from './portal-daily-care';
import { PortalDailyCareForm } from './portal-daily-care-form';
import { PortalDailyCareSummary } from './portal-daily-care-summary';
import { PortalConnection } from './portal-connection';
import { PortalParentMessages } from './portal-parent-messages';
import { PortalReloadSafety } from './portal-reload-safety';

@Component({ selector: 'app-portal-teacher', imports: [RouterLink, DatePipe, PortalDailyCareForm, PortalDailyCareSummary, PortalParentMessages], changeDetection: ChangeDetectionStrategy.Eager,
 templateUrl: './portal-teacher.html' })
export class PortalTeacher {
  readonly auth = inject(PortalAuth);
  readonly notes = inject(PortalNoteMemory);
  readonly connection = inject(PortalConnection);
  private readonly api = inject(PortalTeacherApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly shareButton = viewChild<ElementRef<HTMLButtonElement>>('confirmButton');
  private sequence = 0;
  private readonly ownerId = this.auth.session()?.id;
  readonly loading = signal(true); readonly busy = signal(false); readonly error = signal(''); readonly notice = signal('');
  readonly today = signal(''); readonly date = signal(''); readonly studentId = signal('');
  readonly students = signal<TeacherStudent[]>([]); readonly editor = signal<TeacherEditor | null>(null);
  readonly text = signal(''); readonly baseline = signal(''); readonly expectedVersion = signal<number | null>(null);
  readonly expectedDraftVersion=signal(0); readonly savingDraft=signal(false); readonly draftSaveFailed=signal(false); readonly savedAt=signal('');
  private autosaveTimer?:ReturnType<typeof setTimeout>; private draftWrite?:Promise<void>;
  private retryDraft?:TeacherNoteInput; private submitRequest?:TeacherNoteInput;
  readonly search = signal(''); readonly confirmShare = signal(false); readonly conflict = signal(false);
  readonly latest = signal<TeacherEditor | null>(null); readonly accessLost = signal(false);
  readonly recoveryOnly = signal('');
  readonly care = signal<DailyCare>(copyCare()); readonly baselineCare = signal<DailyCare>(copyCare());
  readonly recoveryCare = signal<DailyCare | null>(null); private readonly recoveryHeld = signal(false);
  readonly hasRecovery = computed(() => this.recoveryHeld() || !!this.recoveryOnly());
  readonly dirty = computed(() => this.text() !== this.baseline() || JSON.stringify(this.care()) !== JSON.stringify(this.baselineCare()));
  readonly hasContent = computed(() => !!this.text().trim() || hasCare(this.care()));
  readonly validForSharing = computed(() => this.text().length <= 2000 && this.hasContent() && !careError(this.care(), true));
  readonly shared = computed(() => this.editor()?.note?.status === 'shared');
  readonly visibleStudents = computed(() => this.students().filter(s => this.name(s).toLowerCase().includes(this.search().trim().toLowerCase())));
  readonly sharedCount = computed(() => this.students().filter(s => s.status === 'shared').length);
  readonly draftCount = computed(() => this.students().filter(s => s.status === 'draft').length);
  readonly validNote = computed(() => this.text().length <= 2000 && !careError(this.care(),false));
  constructor() {
    effect(()=>{if(this.connection.disconnected())clearTimeout(this.autosaveTimer);});
    inject(PortalReloadSafety).protect(() => this.busy() || this.savingDraft() || this.dirty() || this.hasRecovery(), this.destroy);
    combineLatest([this.route.paramMap, this.route.queryParamMap]).pipe(takeUntilDestroyed(this.destroy)).subscribe(() => void this.load());
    this.destroy.onDestroy(() => {this.sequence++;clearTimeout(this.autosaveTimer);});
  }
  name(student: TeacherStudent) { return `${student.firstName} ${student.lastName}`; }
  label(status: string, released?: boolean, review?:string) {
    const state=review ?? (status==='shared' ? 'awaiting_review' : status);
    return ({not_started:'Not started',draft:'Draft',awaiting_review:'Awaiting admin review',changes_requested:'Changes requested',approved:'Approved · awaiting 16:00',released:'Released to parents'} as Record<string,string>)[state] ?? 'Draft';
  }
  readonly reviewStatus=computed(()=>this.editor()?.note?.reviewStatus ?? (this.shared() ? 'awaiting_review' : 'draft'));
  readonly canSubmit=computed(()=>this.dirty() || !!this.editor()?.workingCopy || !this.editor()?.note || ['draft','changes_requested'].includes(this.reviewStatus()));
  edited(note: TeacherNote) { return !!note.sharedAt && Date.parse(note.updatedAt) > Date.parse(note.sharedAt); }
  requestShare() {
    if (this.connection.disconnected()) { this.error.set('Connect to the portal before submitting for review. Nothing has been sent.'); return; }
    if (this.busy() || this.conflict() || this.accessLost() || !this.validForSharing()) return;
    this.confirmShare.set(true);
    afterNextRender(() => this.shareButton()?.nativeElement.focus(), { injector: this.injector });
  }

  async load() {
    clearTimeout(this.autosaveTimer);this.retryDraft=undefined;this.submitRequest=undefined;
    const sequence = ++this.sequence;
    const id = this.route.snapshot.paramMap.get('id') ?? '';
    const date = this.route.snapshot.queryParamMap.get('date') ?? undefined;
    this.loading.set(true); this.error.set(''); this.notice.set(''); this.latest.set(null); this.conflict.set(false);
    this.confirmShare.set(false); this.accessLost.set(false); this.recoveryOnly.set(''); this.recoveryCare.set(null); this.recoveryHeld.set(false); this.studentId.set(id);
    try {
      if (id) {
        const data = await this.api.editor(id, date); if (sequence !== this.sequence) return;
        this.accept(data);
        const held = this.notes.pending();
        if (held && held.ownerId === this.auth.session()?.id && held.studentId === id && held.date === data.date) {
          this.text.set(held.text); this.baseline.set(held.baseline); this.care.set(copyCare(held.care)); this.baselineCare.set(copyCare(held.baselineCare)); this.expectedVersion.set(held.expectedVersion);
          this.expectedDraftVersion.set(held.expectedDraftVersion??0);
          if ((data.note?.version ?? null) !== held.expectedVersion || (data.draftVersion??0)!==(held.expectedDraftVersion??0)) { this.conflict.set(true); this.latest.set(data); }
          this.notice.set('Your unsaved notes and selections have been restored in this tab. Review them before saving.');
        } else if (held) this.notes.clear();
      } else {
        const data = await this.api.worklist(date); if (sequence !== this.sequence) return;
        this.students.set(data.students); this.today.set(data.today); this.date.set(data.date); this.editor.set(null);
      }
    } catch (error) {
      if (sequence === this.sequence) {
        this.error.set(portalError(error));
        const held = this.notes.pending();
        if (error instanceof HttpErrorResponse && (error.status === 404 || error.status === 403)
          && held?.ownerId === this.ownerId && held?.studentId === id) {
          this.recoveryOnly.set(held.text); this.recoveryCare.set(copyCare(held.care)); this.recoveryHeld.set(true); this.accessLost.set(true);
        }
      }
    }
    finally { if (sequence === this.sequence) this.loading.set(false); }
  }
  private accept(data: TeacherEditor) {
    this.editor.set(data); this.today.set(data.today); this.date.set(data.date);
    this.text.set(data.workingCopy?.noteText ?? data.note?.noteText ?? ''); this.baseline.set(this.text());
    this.care.set(copyCare(data.workingCopy?.care??data.note?.care)); this.baselineCare.set(copyCare(this.care()));
    this.expectedVersion.set(data.note?.version ?? null);
    this.expectedDraftVersion.set(data.draftVersion??0);this.savedAt.set(data.workingCopy?.savedAt??'');this.draftSaveFailed.set(false);
    if(data.workingCopy && data.workingCopy.baseNoteVersion!==(data.note?.version??null)){this.conflict.set(true);this.latest.set(data);}
  }
  input(value: string) {
    this.text.set(value); this.confirmShare.set(false); this.notice.set('');this.submitRequest=undefined; this.remember();this.scheduleAutosave();
  }
  changeCare(value: DailyCare) {
    this.care.set(copyCare(value)); this.confirmShare.set(false); this.notice.set('');this.submitRequest=undefined; this.remember();this.scheduleAutosave();
  }
  private remember() {
    const ownerId = this.ownerId;
    if (!ownerId || !this.studentId() || !this.editor()) return;
    if (!this.dirty()) { this.notes.clear(); return; }
    this.notes.pending.set({ ownerId, studentId: this.studentId(), date: this.date(), text: this.text(),
      expectedVersion: this.expectedVersion(),expectedDraftVersion:this.expectedDraftVersion(), baseline: this.baseline(), care: copyCare(this.care()), baselineCare: copyCare(this.baselineCare()) });
  }
  private scheduleAutosave() {
    clearTimeout(this.autosaveTimer);
    if(this.dirty()&&!this.connection.disconnected())this.autosaveTimer=setTimeout(()=>void this.autosave(),2000);
  }
  async autosave() {
    if(this.destroy.destroyed||this.busy()||this.conflict()||this.accessLost()||!this.validNote()||!this.dirty()||this.connection.disconnected()||!this.auth.session())return;
    try{await this.writeDraft();if(!this.destroy.destroyed&&this.dirty())this.scheduleAutosave();}catch(e){this.saveError(e);}
  }
  private async writeDraft():Promise<void> {
    if(this.draftWrite)return this.draftWrite;
    const sequence=this.sequence;
    const input=this.retryDraft??{updateDate:this.date(),noteText:this.text(),care:copyCare(this.care()),share:false,expectedVersion:this.expectedVersion(),expectedDraftVersion:this.expectedDraftVersion(),requestId:crypto.randomUUID()};
    this.retryDraft=input;this.savingDraft.set(true);this.draftSaveFailed.set(false);
    this.draftWrite=(async()=>{
      const saved=await this.api.save(this.studentId(),input);
      if(sequence!==this.sequence||this.auth.expired()||this.auth.session()?.id!==this.ownerId)return;
      this.editor.set(saved);this.expectedVersion.set(saved.note?.version??null);this.expectedDraftVersion.set(saved.draftVersion??0);
      // A late acknowledgement must not replace newer typing or selections.
      this.baseline.set(input.noteText);this.baselineCare.set(copyCare(input.care));
      this.savedAt.set(saved.workingCopy?.savedAt??saved.note?.updatedAt??'');this.retryDraft=undefined;this.remember();
    })();
    try{await this.draftWrite;}finally{this.draftWrite=undefined;this.savingDraft.set(false);}
  }
  private saveError(error:unknown) {
    this.draftSaveFailed.set(true);this.error.set(portalError(error));this.remember();
    if(error instanceof HttpErrorResponse){this.conflict.set(error.status===409);this.accessLost.set(error.status===403||error.status===404);}
  }
  async save(share: boolean) {
    if(this.busy()||!this.editor()||this.accessLost()||this.conflict()||!this.validNote()||(share&&!this.validForSharing()))return;
    if(this.connection.disconnected()){this.remember();this.error.set('Connect to the portal before saving. Your unsaved notes and selections are kept in this tab.');return;}
    clearTimeout(this.autosaveTimer);this.remember();this.busy.set(true);this.error.set('');this.notice.set('');this.confirmShare.set(false);
    try {
      if(this.draftWrite)await this.draftWrite;
      if(this.dirty()||!this.editor()?.workingCopy||this.retryDraft)await this.writeDraft();
      if(this.dirty())await this.writeDraft();
      if(this.auth.expired()||this.auth.session()?.id!==this.ownerId)return;
      if(!share){this.notice.set('Draft saved securely. It has not been submitted for review.');return;}
      this.submitRequest??={updateDate:this.date(),noteText:this.text(),share:true,expectedVersion:this.expectedVersion(),expectedDraftVersion:this.expectedDraftVersion(),care:copyCare(this.care()),requestId:crypto.randomUUID()};
      const saved=await this.api.save(this.studentId(),this.submitRequest);
      if(this.auth.expired()||this.auth.session()?.id!==this.ownerId)return;
      this.accept(saved);this.notes.clear();this.latest.set(null);this.submitRequest=undefined;
      this.notice.set('Update submitted for admin review. Parents see it only after approval and the release time.');
    }catch(error){this.saveError(error);}finally{this.busy.set(false);}
  }
  async discardDraft() {
    if(this.busy()||this.savingDraft()||!this.editor()?.workingCopy||this.accessLost()||!window.confirm('Discard this working draft? Submitted and approved updates will be kept.'))return;
    clearTimeout(this.autosaveTimer);this.busy.set(true);this.error.set('');
    try{const saved=await this.api.discard(this.studentId(),{updateDate:this.date(),expectedDraftVersion:this.expectedDraftVersion(),expectedNoteVersion:this.expectedVersion(),requestId:crypto.randomUUID()});
      this.accept(saved);this.notes.clear();this.retryDraft=undefined;this.submitRequest=undefined;this.notice.set('Working draft discarded. Submitted updates were kept.');
    }catch(e){this.saveError(e);}finally{this.busy.set(false);}
  }
  async compareLatest() {
    if (this.busy()) return;
    this.busy.set(true); this.error.set('');
    try { this.latest.set(await this.api.editor(this.studentId(), this.date())); }
    catch (error) {
      this.error.set(portalError(error));
      if (error instanceof HttpErrorResponse && (error.status === 404 || error.status === 403)) this.accessLost.set(true);
    } finally { this.busy.set(false); }
  }
  resolve(useMine: boolean) {
    const latest = this.latest(); if (!latest || this.busy()) return;
    if (!useMine && !window.confirm('Replace your unsaved notes and selections with the latest saved update?')) return;
    const mine = this.text(); const myCare = copyCare(this.care()); this.accept(latest);
    if (useMine) { this.text.set(mine); this.care.set(myCare); }
    this.latest.set(null); this.conflict.set(false); this.error.set('');this.retryDraft=undefined;this.submitRequest=undefined; this.remember();
    this.notice.set(useMine ? 'Your notes and selections are ready for review against the latest version. Save when you are happy with them.' : 'Latest saved note loaded.');
  }
  async changeDate(value: string) {
    if (!value || value === this.date() || this.busy()) return;
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value > this.today()) { this.error.set('Choose today or an earlier school date.'); return; }
    if (!this.mayLeave()) return;
    await this.router.navigate([], { relativeTo: this.route, queryParams: { date: value } });
  }
  async selectDate(event: Event) {
    const input = event.target as HTMLInputElement;
    const value = input.value; input.value = this.date();
    await this.changeDate(value);
  }
  mayLeave(): boolean {
    if (this.auth.expired()) { this.remember(); return true; }
    if (!this.auth.session()) return true;
    if (this.busy()||this.savingDraft()) return false;
    if ((this.dirty() || this.hasRecovery()) && !window.confirm('Leave this note? Your unsaved changes will be discarded.')) return false;
    this.notes.clear(); return true;
  }
  async logout() {
    if (!this.mayLeave()) return;
    this.busy.set(true); this.error.set('');
    try { await this.auth.logout(); } catch (error) { this.remember(); this.error.set(portalError(error)); }
    finally { this.busy.set(false); }
  }
  @HostListener('window:beforeunload', ['$event']) beforeUnload(event: BeforeUnloadEvent) {
    if (this.dirty() || this.hasRecovery()||this.savingDraft()) { event.preventDefault(); event.returnValue = ''; }
  }
}
