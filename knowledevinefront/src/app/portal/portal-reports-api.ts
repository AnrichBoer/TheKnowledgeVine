import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';

export interface ReportStudent { id: string; name: string; isActive: boolean; }
export interface ReportCard {
  id: string; studentId: string; studentName: string; title: string; academicYear: number; term: number;
  status: 'draft'|'published'|'withdrawn'|'expired'; version: number; filename: string; byteSize: number;
  pageCount: number; sha256: string; uploadedAt: string; publishedAt: string|null; firstPublishedAt: string|null;
  expiresAt: string; replacesReportId: string|null; fileAvailable: boolean; canReplace: boolean; cleanupError: string;
}
export interface ReportWindow { serverTime: string; academicYear: number; term: number; children: ReportStudent[]; reports: ReportCard[]; cleanupPending: number; }
export interface ReportUpload { requestId: string; studentId: string; title: string; academicYear: number; term: number; replacesReportId?: string; expectedReplacedVersion?: number; }
@Injectable({providedIn:'root'})
export class PortalReportsApi {
  private readonly http=inject(HttpClient); private readonly auth=inject(PortalAuth); private readonly base='/api/portal/reports';
  list(admin: boolean, year?: number, term?: number) {
    let params=new HttpParams(); if(admin&&year!==undefined)params=params.set('year',year); if(admin&&term!==undefined)params=params.set('term',term);
    return this.request(()=>firstValueFrom(this.http.get<ReportWindow>(`${this.base}/${admin?'admin':'parent'}`,{params})));
  }
  upload(input: ReportUpload, file: File) {
    const data=new FormData(); data.append('file',file);
    for(const [key,value] of Object.entries(input))if(value!==undefined)data.append(key,String(value));
    return this.mutate(()=>firstValueFrom(this.http.post<ReportCard>(`${this.base}/upload`,data)));
  }
  publish(card: ReportCard, previous?: ReportCard) {
    return this.mutate(()=>firstValueFrom(this.http.post<ReportCard>(`${this.base}/${card.id}/publish`,{
      expectedVersion:card.version,confirmedStudentId:card.studentId,confirmedSha256:card.sha256,expectedReplacedVersion:previous?.version
    })));
  }
  withdraw(card: ReportCard) { return this.mutate(()=>firstValueFrom(this.http.post<ReportCard>(`${this.base}/${card.id}/withdraw`,{expectedVersion:card.version}))); }
  title(card: ReportCard, title: string) { return this.mutate(()=>firstValueFrom(this.http.put<ReportCard>(`${this.base}/${card.id}/title`,{expectedVersion:card.version,title}))); }
  url(card: ReportCard, variant: 'view'|'download') { return `${this.base}/files/${encodeURIComponent(card.id)}/${variant}?ngsw-bypass=true`; }
  private mutate<T>(work:()=>Promise<T>) { return this.request(async()=>{await this.auth.prepareMutation();return work();}); }
  private async request<T>(work:()=>Promise<T>) { try{return await work();}catch(e){if(e instanceof HttpErrorResponse&&e.status===401)this.auth.requireSignIn();throw e;} }
}
