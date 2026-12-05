import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';
export type PhotoRole='Teacher'|'Parent'|'Admin';
export interface PhotoChild {id:string;name:string;familyAllowed:boolean;groupAllowed:boolean;permissionVersion:number;evidence:string;}
export interface PhotoFile {id:string;width:number;height:number;bytes:number;}
export interface PhotoPost {id:string;teacherUserId:string;teacherName:string;audience:string;studentId:string|null;studentName:string;subjectIds:string[];caption:string;status:string;version:number;createdAt:string;expiresAt:string;submittedAt:string|null;releaseAt:string|null;feedback:string;permissionsOk:boolean;photos:PhotoFile[];}
export interface PhotoWindow {serverTime:string;weekStart:string;expiresAt:string;children:PhotoChild[];posts:PhotoPost[];nextOffset:number|null;cleanupPending:number;}
export interface PhotoDraft {requestId:string;audience:string;studentId:string|null;subjectIds:string[];caption:string;expectedVersion:number;}
@Injectable({providedIn:'root'})
export class PortalPhotosApi {
 private readonly http=inject(HttpClient);private readonly auth=inject(PortalAuth);private readonly base='/api/portal/photos';
 list(role:PhotoRole,offset=0,status="all"){return this.request(()=>firstValueFrom(this.http.get<PhotoWindow>(`${this.base}/${role.toLowerCase()}`,{params:status==='all'?{offset}:{offset,status}})));}
 save(input:PhotoDraft){return this.mutate(()=>firstValueFrom(this.http.post<PhotoPost>(`${this.base}/draft`,input)));}
 upload(post:PhotoPost,id:string,file:File){const form=new FormData();form.append('file',file);form.append('expectedVersion',String(post.version));return this.mutate(()=>firstValueFrom(this.http.post<PhotoPost>(`${this.base}/${post.id}/files/${id}`,form)));}
 remove(post:PhotoPost,id:string){return this.mutate(()=>firstValueFrom(this.http.post<PhotoPost>(`${this.base}/${post.id}/files/${id}/remove`,{expectedVersion:post.version})));}
 act(post:PhotoPost,decision:string,feedback='',confirmedSubjects=false){return this.mutate(()=>firstValueFrom(this.http.post<PhotoPost>(`${this.base}/${post.id}/${decision==='submit'?'submit':'review'}`,{expectedVersion:post.version,decision,feedback,confirmedSubjects})));}
 permission(child:PhotoChild,familyAllowed:boolean,groupAllowed:boolean,evidence:string,verified:boolean){return this.mutate(()=>firstValueFrom(this.http.post<void>(`${this.base}/permissions/${child.id}`,{familyAllowed,groupAllowed,evidence,verified,expectedVersion:child.permissionVersion})));}
 url(id:string,variant:'thumb'|'view'|'download'){return `${this.base}/files/${encodeURIComponent(id)}/${variant}?ngsw-bypass=true`;}
 download(id:string){return this.request(()=>firstValueFrom(this.http.get(this.url(id,'download'),{responseType:'blob'})));}
 private mutate<T>(work:()=>Promise<T>){return this.request(async()=>{await this.auth.prepareMutation();return work();});}
 private async request<T>(work:()=>Promise<T>){try{return await work();}catch(e){if(e instanceof HttpErrorResponse&&e.status===401)this.auth.requireSignIn();throw e;}}
}
