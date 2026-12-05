import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { PortalAuth } from './portal-auth';
import { PortalReminderApi } from './portal-reminder-api';

describe('Weekly reminder API',()=> {
  let api:PortalReminderApi,http:HttpTestingController,auth:any;
  beforeEach(()=> {auth={prepareMutation:jasmine.createSpy().and.resolveTo(),requireSignIn:jasmine.createSpy()};TestBed.configureTestingModule({providers:[provideZonelessChangeDetection(),provideHttpClient(withXhr()),provideHttpClientTesting(),{provide:PortalAuth,useValue:auth}]});api=TestBed.inject(PortalReminderApi);http=TestBed.inject(HttpTestingController);});
  afterEach(()=>http.verify());
  it('reads from the role-specific private endpoint',async()=> {const parent=api.current();http.expectOne('/api/portal/parent/weekly-reminder').flush({reminder:null});await parent;const admin=api.current(true);http.expectOne('/api/portal/admin/weekly-reminder').flush({reminder:null});await admin;});
  it('prepares CSRF protection for publishing and sends the expected version',async()=> {const input={weekStart:'2026-10-19',title:'Hats',message:'Please bring one',expectedVersion:2};const saving=api.save(input);await Promise.resolve();await Promise.resolve();const request=http.expectOne('/api/portal/admin/weekly-reminder');expect(request.request.method).toBe('PUT');expect(request.request.body).toEqual(input);request.flush({});await saving;expect(auth.prepareMutation).toHaveBeenCalled();});
  it('requires sign-in again after a private read returns 401',async()=> {const reading=api.current();http.expectOne('/api/portal/parent/weekly-reminder').flush({}, {status:401,statusText:'Unauthorized'});await expectAsync(reading).toBeRejected();expect(auth.requireSignIn).toHaveBeenCalled();});
});
