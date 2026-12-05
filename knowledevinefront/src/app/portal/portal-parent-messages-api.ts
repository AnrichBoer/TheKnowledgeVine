import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';
export type ParentMessageRole = 'parent' | 'teacher' | 'admin';
export interface ParentMessage {
  id:string;studentId:string;studentName:string;parentName:string;message:string;targetDate:string;sentAt:string;
  status:'scheduled'|'awaiting_review'|'reviewed'|'cancelled';isOverdue:boolean;reviewedByUserId:string|null;
  reviewedByName:string|null;reviewedAt:string|null;cancelledAt:string|null;version:number;
}
export interface ParentMessagesWindow {today:string;targetDate:string;serverTime:string;nextDayAt:string;notes:ParentMessage[];outstandingCount:number;nextOffset:number|null;}
export interface SendParentMessage {requestId:string;message:string;expectedTargetDate:string;}
@Injectable({providedIn:'root'})
export class PortalParentMessagesApi {
  private readonly http=inject(HttpClient);private readonly auth=inject(PortalAuth);
  list(role:ParentMessageRole,child='',view='outstanding',offset=0) {
    const path=role==='parent' ? `parent/children/${encodeURIComponent(child)}/parent-notes` : `${role}/parent-notes`;
    return this.request(()=>firstValueFrom(this.http.get<ParentMessagesWindow>(`/api/portal/${path}`,{params:{view,offset}})));
  }
  send(child:string,input:SendParentMessage) {return this.mutate(()=>firstValueFrom(this.http.post<ParentMessage>(`/api/portal/parent/children/${encodeURIComponent(child)}/parent-notes`,input)));}
  decide(role:'parent'|'teacher',note:ParentMessage) {return this.mutate(()=>firstValueFrom(this.http.post<ParentMessage>(`/api/portal/${role}/parent-notes/${encodeURIComponent(note.id)}/${role==='parent' ? 'cancel':'review'}`,{expectedVersion:note.version})));}
  private mutate<T>(action:()=>Promise<T>) {return this.request(async()=>{await this.auth.prepareMutation();return action();});}
  private async request<T>(action:()=>Promise<T>) {try{return await action();}catch(e){if(e instanceof HttpErrorResponse && e.status===401)this.auth.requireSignIn();throw e;}}
}
