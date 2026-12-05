import { DOCUMENT } from '@angular/common';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SwPush } from '@angular/service-worker';
import { PortalParentAlerts } from './portal-parent-alerts';
import { PortalAlertsApi, ParentAlertSettings } from './portal-alerts-api';
import { PortalAuth } from './portal-auth';
import { PortalReloadSafety } from './portal-reload-safety';

describe('Optional parent update alerts',()=>{
  let api:jasmine.SpyObj<PortalAlertsApi>;let data:ParentAlertSettings;let push:any;
  beforeEach(async()=>{
    data={enabled:true,mode:'Preview',sendingEnabled:false,pushConfigured:true,emailConfigured:true,publicKey:'public',keyId:'id',pushEnabled:false,emailFallbackEnabled:false,version:0,activeDevices:0,currentDeviceRegistered:false,recent:[]};
    api=jasmine.createSpyObj('PortalAlertsApi',['settings','save','subscribe','disableAll']);api.settings.and.callFake(async()=>structuredClone(data));
    push={isEnabled:false,requestSubscription:jasmine.createSpy(),unsubscribe:jasmine.createSpy().and.resolveTo()};
    await TestBed.configureTestingModule({imports:[PortalParentAlerts],providers:[provideZonelessChangeDetection(),provideRouter([]),{provide:PortalAlertsApi,useValue:api},{provide:SwPush,useValue:push},{provide:PortalAuth,useValue:{session:signal({id:'parent',name:'Fictional Parent',roles:['Parent']}),logout:jasmine.createSpy().and.resolveTo()}}]}).compileComponents();
  });
  async function render(){const f=TestBed.createComponent(PortalParentAlerts);f.detectChanges();await f.whenStable();f.detectChanges();return f;}
  it('starts off, explains privacy and does not request permission or silently opt into email',async()=>{
    const f=await render();expect(f.nativeElement.querySelectorAll('input:checked').length).toBe(0);expect(f.nativeElement.textContent).toContain('alerts are simulated');expect(f.nativeElement.textContent).toContain('outside South Africa');expect(api.save).not.toHaveBeenCalled();expect(push.requestSubscription).not.toHaveBeenCalled();
  });
  it('saves explicit choices with the current version and protects unsaved preferences',async()=>{
    const f=await render();const c=f.componentInstance;c.emailWanted.set(true);expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();api.save.and.resolveTo({...data,emailFallbackEnabled:true,version:1});await c.save();expect(api.save).toHaveBeenCalledWith(false,true,0);expect(c.data()?.version).toBe(1);expect(TestBed.inject(PortalReloadSafety).canReload()).toBeTrue();
  });
  it('reloads preferences when a save finishes after a hidden and visible transition',async()=>{
    const f=await render();const c=f.componentInstance;const doc=TestBed.inject(DOCUMENT);const visibility=spyOnProperty(doc,'visibilityState','get').and.returnValue('visible');let complete!:(d:ParentAlertSettings)=>void;api.save.and.returnValue(new Promise(r=>complete=r));c.emailWanted.set(true);const saving=c.save();visibility.and.returnValue('hidden');doc.dispatchEvent(new Event('visibilitychange'));visibility.and.returnValue('visible');doc.dispatchEvent(new Event('visibilitychange'));data.emailFallbackEnabled=true;data.version=1;complete({...data});await saving;await f.whenStable();expect(api.settings).toHaveBeenCalledTimes(2);expect(c.data()?.emailFallbackEnabled).toBeTrue();
  });
  it('never opens a real permission prompt in simulation mode',async()=>{
    data.pushEnabled=true;const f=await render();await f.componentInstance.enablePhone();expect(push.requestSubscription).not.toHaveBeenCalled();expect(api.subscribe).not.toHaveBeenCalled();expect(f.componentInstance.notice()).toContain('simulates');
  });
  it('shows dispatch as provider acceptance rather than claiming an update was read',async()=>{
    data.recent=[{schoolDate:'2026-11-02',state:'sent',finishedAt:'2026-11-02T14:00:00Z'}];const f=await render();expect(f.nativeElement.textContent).toContain('Accepted by the delivery service');expect(f.nativeElement.textContent).toContain('does not confirm');
  });
  it('requires explicit confirmation before turning off every device and fallback',async()=>{
    data.pushEnabled=true;data.emailFallbackEnabled=true;data.activeDevices=2;const f=await render();const confirmation=spyOn(window,'confirm').and.returnValue(false);await f.componentInstance.disableAll();expect(api.disableAll).not.toHaveBeenCalled();
    confirmation.and.returnValue(true);api.disableAll.and.resolveTo({...data,pushEnabled:false,emailFallbackEnabled:false,activeDevices:0});await f.componentInstance.disableAll();expect(api.disableAll).toHaveBeenCalledTimes(1);expect(f.componentInstance.data()?.activeDevices).toBe(0);
  });
});
