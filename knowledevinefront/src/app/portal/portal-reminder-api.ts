import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';

export interface WeeklyReminder {
  id: string; weekStart: string; weekEnd: string; expiresAt: string; title: string; message: string;
  postedAt: string; updatedAt: string; removedAt: string | null; version: number;
}
export interface ReminderWindow { weekStart: string; weekEnd: string; expiresAt: string; serverTime: string; reminder: WeeklyReminder | null; }
export interface ReminderInput { weekStart: string; title: string; message: string; expectedVersion: number | null; }

@Injectable({ providedIn: 'root' })
export class PortalReminderApi {
  private readonly http=inject(HttpClient); private readonly auth=inject(PortalAuth);
  current(admin=false) { return this.request(() => firstValueFrom(this.http.get<ReminderWindow>(`/api/portal/${admin ? 'admin' : 'parent'}/weekly-reminder`))); }
  save(input: ReminderInput) { return this.mutate(() => firstValueFrom(this.http.put<ReminderWindow>('/api/portal/admin/weekly-reminder',input))); }
  remove(weekStart: string, expectedVersion: number) { return this.mutate(() => firstValueFrom(this.http.post<ReminderWindow>('/api/portal/admin/weekly-reminder/remove',{weekStart,expectedVersion}))); }
  private mutate<T>(action: () => Promise<T>) { return this.request(async () => { await this.auth.prepareMutation(); return action(); }); }
  private async request<T>(action: () => Promise<T>) {
    try { return await action(); }
    catch(error) { if(error instanceof HttpErrorResponse && error.status===401) this.auth.requireSignIn(); throw error; }
  }
}
