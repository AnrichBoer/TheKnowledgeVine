import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { PortalAuth } from './portal-auth';

export interface ParentAlertSettings {
  enabled:boolean;mode:'Off'|'Preview'|'Live';sendingEnabled:boolean;pushConfigured:boolean;emailConfigured:boolean;
  publicKey:string;keyId:string;pushEnabled:boolean;emailFallbackEnabled:boolean;version:number;activeDevices:number;currentDeviceRegistered:boolean;
  recent:{schoolDate:string;state:string;finishedAt:string|null}[];
}
@Injectable({providedIn:'root'})
export class PortalAlertsApi {
  private readonly http=inject(HttpClient);private readonly auth=inject(PortalAuth);private readonly base='/api/portal/notifications';
  settings(){return this.request(()=>firstValueFrom(this.http.get<ParentAlertSettings>(`${this.base}/preferences`)));}
  save(pushEnabled:boolean,emailFallbackEnabled:boolean,expectedVersion:number){return this.mutate(()=>firstValueFrom(this.http.put<ParentAlertSettings>(`${this.base}/preferences`,{pushEnabled,emailFallbackEnabled,expectedVersion})));}
  subscribe(subscription:PushSubscriptionJSON){return this.mutate(()=>firstValueFrom(this.http.post<ParentAlertSettings>(`${this.base}/subscription`,subscription)));}
  disableAll(){return this.mutate(()=>firstValueFrom(this.http.post<ParentAlertSettings>(`${this.base}/disable-all`,{})));}
  private mutate<T>(action:()=>Promise<T>){return this.request(async()=>{await this.auth.prepareMutation();return action();});}
  private async request<T>(action:()=>Promise<T>){try{return await action();}catch(e){if(e instanceof HttpErrorResponse&&e.status===401)this.auth.requireSignIn();throw e;}}
}
