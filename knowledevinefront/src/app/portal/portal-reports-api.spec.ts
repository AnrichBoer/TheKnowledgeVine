import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PortalAuth } from './portal-auth';
import { PortalReportsApi, ReportCard } from './portal-reports-api';

describe('Report API boundaries',()=>{
  let api:PortalReportsApi,http:HttpTestingController,auth:any;
  const card={id:'report',version:3,studentId:'child',sha256:'digest'} as ReportCard;
  beforeEach(()=>{auth={prepareMutation:jasmine.createSpy().and.resolveTo(),requireSignIn:jasmine.createSpy()};TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting(),{provide:PortalAuth,useValue:auth}]});api=TestBed.inject(PortalReportsApi);http=TestBed.inject(HttpTestingController);});
  afterEach(()=>http.verify());
  it('uses the private parent list without term/year filtering across New Year',async()=>{const p=api.list(false,2027,1);const r=http.expectOne('/api/portal/reports/parent');expect(r.request.method).toBe('GET');r.flush({reports:[]});await p;});
  it('passes explicit period filters only to the administrator endpoint',async()=>{const p=api.list(true,2026,4);const r=http.expectOne('/api/portal/reports/admin?year=2026&term=4');r.flush({reports:[]});await p;});
  it('prepares CSRF before uploading and passes a multipart file plus immutable request identity',async()=>{
    const file=new File(['fake'],'report.pdf',{type:'application/pdf'});const p=api.upload({requestId:'same-id',studentId:'child',title:'Term report',academicYear:2026,term:4},file);await Promise.resolve();
    const r=http.expectOne('/api/portal/reports/upload');expect(auth.prepareMutation).toHaveBeenCalled();expect(r.request.body.get('requestId')).toBe('same-id');expect(r.request.body.get('file')).toBe(file);expect(r.request.body.get('replacesReportId')).toBeNull();r.flush(card);await p;
  });
  it('publishes only the displayed version/student/hash and predecessor version',async()=>{const p=api.publish(card,{...card,version:5});await Promise.resolve();const r=http.expectOne('/api/portal/reports/report/publish');expect(r.request.body).toEqual({expectedVersion:3,confirmedStudentId:'child',confirmedSha256:'digest',expectedReplacedVersion:5});r.flush(card);await p;});
  it('always bypasses the service worker on private document URLs',()=>{expect(api.url(card,'view')).toBe('/api/portal/reports/files/report/view?ngsw-bypass=true');expect(api.url({...card,id:'x/y'},'download')).toContain('x%2Fy');});
  it('requires sign-in rather than treating an expired session as an empty report list',async()=>{const p=api.list(false).catch(e=>e);http.expectOne('/api/portal/reports/parent').flush({}, {status:401,statusText:'Unauthorized'});await p;expect(auth.requireSignIn).toHaveBeenCalled();});
});
