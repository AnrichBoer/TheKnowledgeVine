import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { PortalAuth, PortalRole } from './portal-auth';

export interface AdminToday {date:string;serverTime:string;notesAwaitingReview:number;photosAwaitingReview:number;parentNotesOutstanding:number;parentsAwaitingSetup:number;teacherOutstanding:number;approved:number;released:number;students:number;}
export interface AdminAccount { id: string; firstName: string; lastName: string; email: string; roles: PortalRole[]; isActive: boolean; isReady: boolean; version: string; studentIds: string[]; }
export interface AdminStudent { id: string; firstName: string; lastName: string; teacherUserId: string | null; teacherUserIds?: string[]; isActive: boolean; updatedAt: string; parentIds: string[]; }
export interface AdminDirectory { accounts: AdminAccount[]; students: AdminStudent[]; invitationPreview: boolean; }
export interface InvitationResult { account: AdminAccount; delivery: 'sent' | 'preview' | 'failed'; message: string; }
export interface InvitationPreview { text: string; setupUrl: string; }
export type DailyNoteStatus = 'not_started' | 'draft' | 'awaiting_review' | 'changes_requested' | 'approved' | 'released';
export interface AdminDailyNote { studentId: string; firstName: string; lastName: string; teachers: { id: string; name: string }[]; status: DailyNoteStatus; submittedAt: string | null; releaseAt: string | null; updatedAt: string | null; updatedByName: string | null; noteId?: string | null; isReleased?: boolean;hasWorkingCopy?:boolean; }
export interface AdminNoteOverview { today: string; date: string; serverTime: string; nextReleaseAt: string; total: number; submitted: number; outstanding: number; released: number; awaitingReview?: number; changesRequested?: number; approved?: number; students: AdminDailyNote[]; }
export interface StudentInput { firstName: string; lastName: string; teacherUserId: string | null; teacherUserIds?: string[]; isActive: boolean; parentIds: string[]; expectedUpdatedAt: string | null; expectedParentIds: string[]; initialPhotoPermission?: { familyAllowed: boolean; groupAllowed: boolean; evidence: string; verified: boolean; expectedVersion: number }; }
export interface NameDetails { firstName: string; lastName: string; }

export interface SubmittedNoteView { id:string; sourceVersion:number; version:number; decision:'pending'|'approved'|'changes_requested'|'legacy'; noteText:string; care:import('./portal-daily-care').DailyCare; submittedByName:string; submittedAt:string; earliestReleaseAt:string; releaseAt:string|null; reviewedByName:string|null; reviewedAt:string|null; feedback:string; isBaseline:boolean; }
export interface AdminNoteReview { id:string; studentId:string; studentName:string; date:string; noteVersion:number; status:DailyNoteStatus; isEnrolled:boolean; isReleased:boolean; canReview:boolean; serverTime:string; submission:SubmittedNoteView|null; history:SubmittedNoteView[]; }

@Injectable({ providedIn: 'root' })
export class PortalAdminApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(PortalAuth);
  private readonly router = inject(Router);
  private readonly base = '/api/portal/admin';
  readonly notice = signal<{ message: string; error: boolean } | null>(null);
  private noticeTimer?: ReturnType<typeof setTimeout>;
  constructor() { inject(DestroyRef).onDestroy(() => clearTimeout(this.noticeTimer)); }
  today(){return this.request(()=>firstValueFrom(this.http.get<AdminToday>(`${this.base}/today`)));}
  directory() { return this.request(() => firstValueFrom(this.http.get<AdminDirectory>(`${this.base}/directory`))); }
  dailyNotes(date?: string) { return this.request(() => firstValueFrom(this.http.get<AdminNoteOverview>(`${this.base}/daily-notes`, { params: date ? new HttpParams().set('date', date) : undefined }))); }
  reviewDetail(id:string) { return this.request(()=>firstValueFrom(this.http.get<AdminNoteReview>(`${this.base}/daily-notes/${id}`))); }
  reviewNote(data:AdminNoteReview, decision:'approved'|'changes_requested', feedback:string) {
    return this.mutate(()=>firstValueFrom(this.http.post<AdminNoteReview>(`${this.base}/daily-notes/${data.id}/review`,{
      revisionId:data.submission?.id,expectedNoteVersion:data.noteVersion,expectedReviewVersion:data.submission?.version,decision,feedback
    })));
  }
  createAccount(input: { firstName: string; lastName: string; email: string; role: 'Parent' | 'Teacher'; studentIds: string[] }) {
    return this.mutate(() => firstValueFrom(this.http.post<InvitationResult>(`${this.base}/accounts`, input)));
  }
  resend(account: AdminAccount) { return this.mutate(() => firstValueFrom(this.http.post<InvitationResult>(`${this.base}/accounts/${account.id}/resend`, { version: account.version }))); }
  state(account: AdminAccount, isActive: boolean) { return this.mutate(() => firstValueFrom(this.http.put<AdminAccount>(`${this.base}/accounts/${account.id}/state`, { version: account.version, isActive }))); }
  children(account: AdminAccount, studentIds: string[]) { return this.mutate(() => firstValueFrom(this.http.put<AdminAccount>(`${this.base}/accounts/${account.id}/children`, { version: account.version, studentIds, expectedStudentIds: account.studentIds }))); }
  accountDetails(account: AdminAccount, input: NameDetails) { return this.mutate(() => firstValueFrom(this.http.put<AdminAccount>(`${this.base}/accounts/${account.id}/details`, { ...input, version: account.version }))); }
  studentDetails(student: AdminStudent, input: NameDetails) { return this.mutate(() => firstValueFrom(this.http.put<AdminStudent>(`${this.base}/students/${student.id}/details`, { ...input, expectedUpdatedAt: student.updatedAt }))); }
  saveStudent(id: string | null, input: StudentInput) { return this.mutate(() => firstValueFrom(id
    ? this.http.put<AdminStudent>(`${this.base}/students/${id}`, input)
    : this.http.post<AdminStudent>(`${this.base}/students`, input))); }
  preview(id: string) { return this.request(() => firstValueFrom(this.http.get<InvitationPreview>(`${this.base}/accounts/${id}/invitation-preview`))); }
  flash(message: string, error = false) {
    clearTimeout(this.noticeTimer); this.notice.set({ message, error });
    if (!error) this.noticeTimer = setTimeout(() => this.notice.set(null), 10000);
  }
  private async mutate<T>(action: () => Promise<T>) { return this.request(async () => { await this.auth.prepareMutation(); return action(); }); }
  private async request<T>(action: () => Promise<T>): Promise<T> {
    try { return await action(); }
    catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        await this.auth.loadSession().catch(() => null);
        this.auth.expired.set(true);
        await this.router.navigateByUrl('/portal/login');
      }
      throw error;
    }
  }
}
