import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';
import { DailyCare } from './portal-daily-care';

export interface ParentChild { id: string; firstName: string; lastName: string; }
export interface ParentWindow { year: number; serverTime: string; nextYearAt: string; nextReleaseAt?: string; }
export interface ParentChildren extends ParentWindow { children: ParentChild[]; }
export interface ParentNote { id: string; updateDate: string; noteText: string; authorName: string; editorName: string; sharedAt: string; updatedAt: string; isEdited: boolean; care?: DailyCare | null; isNew?: boolean; }
export interface ParentFeed extends ParentWindow { child: ParentChild; notes: ParentNote[]; nextBefore: string | null; seenBefore?: string | null; }

@Injectable({ providedIn: 'root' })
export class PortalParentApi {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(PortalAuth);
  private readonly base = '/api/portal/parent/children';
  private readonly seenBefore = new Map<string, string>();
  children() { return this.request(() => firstValueFrom(this.http.get<ParentChildren>(this.base))); }
  feed(child: string, before?: string) {
    let params = new HttpParams();
    if (before) {
      params = params.set('before', before);
      const seen = this.seenBefore.get(child);
      if (seen !== undefined) params = params.set('seenBefore', seen);
    }
    return this.request(async () => {
      const data = await firstValueFrom(this.http.get<ParentFeed>(`${this.base}/${child}/updates`,
        { params: before ? params : undefined }));
      if (!before) this.seenBefore.set(child, data.seenBefore ?? '');
      return data;
    });
  }
  private async request<T>(action: () => Promise<T>): Promise<T> {
    try { return await action(); }
    catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) this.auth.requireSignIn();
      throw error;
    }
  }
}
