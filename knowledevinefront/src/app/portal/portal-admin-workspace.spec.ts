import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { AdminAccount, AdminDirectory, PortalAdminApi } from './portal-admin-api';
import { PortalAdminWorkspace } from './portal-admin-workspace';
import { HttpErrorResponse } from '@angular/common/http';
import { PortalReloadSafety } from './portal-reload-safety';

describe('Admin workspace', () => {
  let api: jasmine.SpyObj<PortalAdminApi>;
  let data: AdminDirectory;
  let route: { snapshot: any; paramMap: BehaviorSubject<any>; data: BehaviorSubject<any>; queryParamMap: BehaviorSubject<any> };
  const account = (id: string, role: 'Parent' | 'Teacher', ready: boolean, active = true): AdminAccount => ({ id, firstName: id, lastName: 'Fictional', email: `${id}@example.test`, roles: [role], isReady: ready, isActive: active, version: 'v1', studentIds: [] });
  beforeEach(async () => {
    data = { invitationPreview: true, accounts: [account('ready-teacher', 'Teacher', true), account('pending-teacher', 'Teacher', false), account('inactive-teacher', 'Teacher', true, false), account('parent', 'Parent', false), { ...account('inactive-parent', 'Parent', false, false), studentIds: ['former-child'] }], students: [{ id: 'child', firstName: 'Fictional', lastName: 'Child', teacherUserId: null, isActive: true, updatedAt: '2026-10-14T12:00:00Z', parentIds: [] }, { id: 'former-child', firstName: 'Former', lastName: 'Child', teacherUserId: null, isActive: false, updatedAt: '2026-10-14T12:00:00Z', parentIds: ['inactive-parent'] }] };
    route = { snapshot: { data: { view: 'students' }, paramMap: convertToParamMap({}), queryParamMap: convertToParamMap({}) }, paramMap: new BehaviorSubject(convertToParamMap({})), data: new BehaviorSubject({ view: 'students' }), queryParamMap: new BehaviorSubject(convertToParamMap({})) };
    api = jasmine.createSpyObj('PortalAdminApi', ['directory', 'createAccount', 'resend', 'state', 'children', 'saveStudent', 'accountDetails', 'studentDetails', 'preview', 'flash'], { notice: signal(null) });
    api.directory.and.callFake(async () => structuredClone(data));
    await TestBed.configureTestingModule({ imports: [PortalAdminWorkspace], providers: [provideZonelessChangeDetection(), provideRouter([]), { provide: ActivatedRoute, useValue: route }, { provide: PortalAdminApi, useValue: api }] }).compileComponents();
    spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  });
  async function render(view: string, id?: string) {
    route.snapshot.data = { view }; route.snapshot.paramMap = convertToParamMap(id ? { id } : {});
    const fixture = TestBed.createComponent(PortalAdminWorkspace); fixture.detectChanges(); await fixture.whenStable(); fixture.detectChanges(); return fixture;
  }
  function selectFilter(fixture: ComponentFixture<PortalAdminWorkspace>, index: number, value: string) {
    const select = fixture.nativeElement.querySelectorAll('.filters select')[index] as HTMLSelectElement;
    select.value = value; select.dispatchEvent(new Event('change')); fixture.detectChanges();
  }
  function search(fixture: ComponentFixture<PortalAdminWorkspace>, value: string) {
    const input = fixture.nativeElement.querySelector('.filters input[type=search]') as HTMLInputElement;
    input.value = value; input.dispatchEvent(new Event('input')); fixture.detectChanges();
  }
  function count(fixture: ComponentFixture<PortalAdminWorkspace>) {
    return fixture.nativeElement.querySelector('.list-summary [role=status]').textContent.trim();
  }
  it('defaults accounts to active teachers and parents, including pending setup', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    expect(fixture.nativeElement.querySelectorAll('.filters select')[1].value).toBe('active');
    expect(component.accounts().map(a => a.id)).toEqual(['ready-teacher', 'pending-teacher', 'parent']);
    expect(fixture.nativeElement.querySelector('tbody').textContent).not.toContain('inactive-teacher');
    expect(fixture.nativeElement.querySelector('tbody').textContent).not.toContain('inactive-parent');
    expect(fixture.nativeElement.querySelector('tbody').textContent).toContain('Pending setup');
    expect(count(fixture)).toBe('Showing 3 accounts');
    expect(component.directory().accounts.length).toBe(5);
  });
  it('combines inactive and all-account filters with role, search and visible counts', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    selectFilter(fixture, 1, 'inactive');
    expect(component.accounts().map(a => a.id)).toEqual(['inactive-teacher', 'inactive-parent']);
    expect(count(fixture)).toBe('Showing 2 accounts');
    selectFilter(fixture, 0, 'Teacher'); search(fixture, 'inactive-parent');
    expect(count(fixture)).toBe('Showing 0 accounts');
    expect(fixture.nativeElement.querySelector('tbody').textContent).toContain('No accounts match your search and filters.');
    selectFilter(fixture, 0, 'Parent');
    expect(component.accounts().map(a => a.id)).toEqual(['inactive-parent']);
    expect(count(fixture)).toBe('Showing 1 account');
    expect(fixture.nativeElement.querySelector('.record-name').getAttribute('href')).toBe('/portal/admin/accounts/inactive-parent');
    search(fixture, ''); selectFilter(fixture, 1, '');
    expect(component.accounts().map(a => a.id)).toEqual(['parent', 'inactive-parent']);
    expect(count(fixture)).toBe('Showing 2 accounts');
  });
  it('keeps ready and pending setup filters limited to active accounts', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    selectFilter(fixture, 1, 'ready');
    expect(component.accounts().map(a => a.id)).toEqual(['ready-teacher']);
    selectFilter(fixture, 1, 'pending');
    expect(component.accounts().map(a => a.id)).toEqual(['pending-teacher', 'parent']);
  });
  it('defaults students to enrolled children without removing former records', async () => {
    const fixture = await render('students'); const component = fixture.componentInstance;
    expect(fixture.nativeElement.querySelector('.filters select').value).toBe('active');
    expect(component.students().map(s => s.id)).toEqual(['child']);
    expect(fixture.nativeElement.querySelector('tbody').textContent).not.toContain('Former Child');
    expect(count(fixture)).toBe('Showing 1 student');
    expect(component.directory().students.length).toBe(2);
  });
  it('keeps former-student history searchable and preserves filters when refreshed', async () => {
    const fixture = await render('students'); const component = fixture.componentInstance;
    selectFilter(fixture, 0, 'inactive'); search(fixture, 'Former');
    await component.load(); fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.filters select').value).toBe('inactive');
    expect(component.students().map(s => s.id)).toEqual(['former-child']);
    expect(count(fixture)).toBe('Showing 1 student');
    expect(fixture.nativeElement.querySelector('.record-name').getAttribute('href')).toBe('/portal/admin/students/former-child');
    selectFilter(fixture, 0, ''); search(fixture, 'Child');
    expect(component.students().length).toBe(2); expect(count(fixture)).toBe('Showing 2 students');
    search(fixture, 'missing');
    expect(count(fixture)).toBe('Showing 0 students');
    expect(fixture.nativeElement.querySelector('tbody').textContent).toContain('No students match your search and filters.');
  });
  it('returns newly deactivated and reactivated accounts to the correct lists on refresh', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    data.accounts[0].isActive = false;
    await component.load(); fixture.detectChanges();
    expect(component.accounts().map(a => a.id)).toEqual(['pending-teacher', 'parent']);
    selectFilter(fixture, 1, 'inactive');
    expect(component.accounts().map(a => a.id)).toContain('ready-teacher');
    data.accounts[0].isActive = true;
    await component.load(); fixture.detectChanges();
    expect(component.accounts().map(a => a.id)).not.toContain('ready-teacher');
    selectFilter(fixture, 1, 'active');
    expect(component.accounts().map(a => a.id)).toContain('ready-teacher');
    expect(component.directory().accounts.length).toBe(5);
  });
  it('resets list entry to current records after navigating from historical views', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    selectFilter(fixture, 1, 'inactive'); selectFilter(fixture, 0, 'Teacher'); search(fixture, 'inactive');
    route.snapshot.data = { view: 'students' }; route.data.next(route.snapshot.data);
    await fixture.whenStable(); fixture.detectChanges();
    expect(component.state()).toBe('active'); expect(component.students().map(s => s.id)).toEqual(['child']);
    route.snapshot.data = { view: 'accounts' }; route.data.next(route.snapshot.data);
    await fixture.whenStable(); fixture.detectChanges();
    expect(component.accounts().map(a => a.id)).toEqual(['ready-teacher', 'pending-teacher', 'parent']);
    expect(count(fixture)).toBe('Showing 3 accounts');
  });
  it('can still open inactive parents for reactivation and retain former child links', async () => {
    const fixture = await render('account', 'inactive-parent'); const component = fixture.componentInstance;
    expect(component.account()?.isActive).toBeFalse();
    expect(component.selectedChildren()).toEqual(['former-child']);
    expect(component.childOptions().map(s => s.id)).toContain('former-child');
    expect(fixture.nativeElement.textContent).toContain('Reactivate account');
    expect(api.state).not.toHaveBeenCalled(); expect(api.children).not.toHaveBeenCalled();
  });
  it('creates a pending teacher without assigning students or entering a password', async () => {
    const fixture = await render('teacher'); const component = fixture.componentInstance;
    component.form.patchValue({ firstName: 'Fictional', lastName: 'Teacher', email: 'teacher@example.test' });
    api.createAccount.and.resolveTo({ account: data.accounts[1], delivery: 'preview', message: 'Preview saved' });
    await component.createAccount();
    expect(api.createAccount).toHaveBeenCalledWith({ firstName: 'Fictional', lastName: 'Teacher', email: 'teacher@example.test', role: 'Teacher', studentIds: [] });
    expect(fixture.nativeElement.querySelector('input[type=password]')).toBeNull();
    expect(fixture.nativeElement.querySelector('fieldset')).toBeNull();
  });
  it('creates a parent with the selected children while their setup is pending', async () => {
    const fixture = await render('parent'); const component = fixture.componentInstance;
    component.form.patchValue({ firstName: 'Fictional', lastName: 'Parent', email: 'parent@example.test' }); component.selectedChildren.set(['child']);
    api.createAccount.and.resolveTo({ account: data.accounts[3], delivery: 'preview', message: 'Preview saved' });
    await component.createAccount();
    expect(api.createAccount).toHaveBeenCalledWith({ firstName: 'Fictional', lastName: 'Parent', email: 'parent@example.test', role: 'Parent', studentIds: ['child'] });
  });
  it('does not submit blank names or invalid email addresses', async () => {
    const fixture = await render('parent'); await fixture.componentInstance.createAccount(); fixture.detectChanges();
    expect(api.createAccount).not.toHaveBeenCalled(); expect(fixture.nativeElement.textContent).toContain('Enter a valid email address.');
    fixture.componentInstance.form.patchValue({ firstName: '   ', lastName: 'Family', email: 'parent@example.test' });
    await fixture.componentInstance.createAccount(); expect(api.createAccount).not.toHaveBeenCalled();
  });
  it('offers only active, setup-complete teachers in the student selector', async () => {
    const fixture = await render('student');
    const selector = [...fixture.nativeElement.querySelectorAll('fieldset')].find((f: any) => f.querySelector('legend')?.textContent.includes('Assigned teachers')) as HTMLElement;
    expect(selector.textContent).toContain('ready-teacher'); expect(selector.textContent).not.toContain('pending-teacher'); expect(selector.textContent).not.toContain('inactive-teacher');
  });
  it('starts new-student photo permissions unchecked and omits permission when none is selected', async () => {
    const f=await render('student');const c=f.componentInstance;
    expect(f.nativeElement.querySelector('.photo-permissions')).not.toBeNull();
    expect(c.photoPermissions.getRawValue()).toEqual({familyAllowed:false,groupAllowed:false,evidence:'',verified:false});
    expect(f.nativeElement.querySelector('#initial-photo-evidence')).toBeNull();
    c.form.patchValue({firstName:'Fictional',lastName:'Child'});api.saveStudent.and.resolveTo(data.students[0]);
    await c.saveStudent();expect(api.saveStudent).toHaveBeenCalled();
    expect(api.saveStudent.calls.mostRecent().args[1].initialPhotoPermission).toBeUndefined();
  });
  it('requires a permission source and verification before creating a child with photo sharing', async () => {
    const f=await render('student');const c=f.componentInstance;c.form.patchValue({firstName:'Fictional',lastName:'Child'});
    const checkbox=f.nativeElement.querySelector('[formControlName=familyAllowed]') as HTMLInputElement;
    checkbox.click();f.detectChanges();expect(c.photoPermissions.controls.familyAllowed.value).toBeTrue();
    expect(f.nativeElement.querySelector('#initial-photo-evidence')).not.toBeNull();
    await c.saveStudent();f.detectChanges();expect(api.saveStudent).not.toHaveBeenCalled();
    expect(f.nativeElement.textContent).toContain('Describe the permission record');
    expect(f.nativeElement.textContent).toContain('Confirm that you have checked');
    c.photoPermissions.patchValue({evidence:'   ',verified:true});await c.saveStudent();expect(api.saveStudent).not.toHaveBeenCalled();
    c.photoPermissions.patchValue({evidence:'x'.repeat(501)});await c.saveStudent();expect(api.saveStudent).not.toHaveBeenCalled();
  });
  it('saves selected audiences with the new student in one request and preserves choices after failure', async () => {
    const f=await render('student');const c=f.componentInstance;c.form.patchValue({firstName:'Fictional',lastName:'Child'});
    c.photoPermissions.patchValue({familyAllowed:true,groupAllowed:false,evidence:'  Signed school form  ',verified:true});
    api.saveStudent.and.rejectWith(new HttpErrorResponse({status:503,error:{message:'Try again'}}));
    await c.saveStudent();expect(c.photoPermissions.controls.familyAllowed.value).toBeTrue();
    expect(c.photoPermissions.controls.evidence.value).toBe('  Signed school form  ');
    expect(api.saveStudent).toHaveBeenCalledWith(null,jasmine.objectContaining({initialPhotoPermission:{familyAllowed:true,groupAllowed:false,evidence:'Signed school form',verified:true,expectedVersion:0}}));
    c.photoPermissions.patchValue({groupAllowed:true});api.saveStudent.and.resolveTo(data.students[0]);await c.saveStudent();
    expect(api.saveStudent.calls.mostRecent().args[1].initialPhotoPermission?.groupAllowed).toBeTrue();
  });
  it('does not expose or submit initial permissions when editing an existing student', async () => {
    const f=await render('student','child');const c=f.componentInstance;
    expect(f.nativeElement.querySelector('.photo-permissions')).toBeNull();
    c.photoPermissions.patchValue({familyAllowed:true,groupAllowed:true,evidence:'Unused',verified:true});
    api.saveStudent.and.resolveTo(data.students[0]);await c.saveStudent();
    expect(api.saveStudent.calls.mostRecent().args[1].initialPhotoPermission).toBeUndefined();
  });
  it('retains other teachers when assigning from a teacher account and saves the complete selection', async () => {
    data.accounts.push(account('second-teacher', 'Teacher', true));
    data.students[0].teacherUserIds = ['ready-teacher'];
    route.snapshot.queryParamMap = convertToParamMap({ assignTo: 'second-teacher' });
    const fixture = await render('student', 'child'); const c = fixture.componentInstance;
    expect(c.selectedTeachers()).toEqual(['ready-teacher', 'second-teacher']);
    expect(c.linkedStudents()).toEqual([]);
    api.saveStudent.and.resolveTo({ ...data.students[0], teacherUserIds: ['ready-teacher', 'second-teacher'] });
    await c.saveStudent(); expect(api.saveStudent).toHaveBeenCalledWith('child', jasmine.objectContaining({ teacherUserIds: ['ready-teacher', 'second-teacher'] }));
  });
  it('keeps assignment disabled for pending teachers', async () => {
    const fixture = await render('account', 'pending-teacher');
    const button = [...fixture.nativeElement.querySelectorAll('button')].find((b: any) => b.textContent.trim() === 'Assign students') as HTMLButtonElement;
    expect(button.disabled).toBeTrue(); expect(fixture.nativeElement.textContent).toContain('must complete password setup');
  });
  it('lets pending parents save child links', async () => {
    const fixture = await render('account', 'parent'); const component = fixture.componentInstance;
    component.selectedChildren.set(['child']); api.children.and.resolveTo(data.accounts[3]); await component.saveChildren();
    expect(api.children).toHaveBeenCalledWith(jasmine.objectContaining({ id: 'parent', isReady: false }), ['child']);
  });
  it('reports delivery failure while retaining the saved account for retry', async () => {
    const fixture = await render('teacher'); const component = fixture.componentInstance;
    component.form.patchValue({ firstName: 'Fictional', lastName: 'Teacher', email: 'teacher@example.test' });
    api.createAccount.and.resolveTo({ account: data.accounts[1], delivery: 'failed', message: 'Account saved, invitation failed' }); await component.createAccount();
    expect(api.flash).toHaveBeenCalledWith('Account saved, invitation failed', true);
    expect(TestBed.inject(Router).navigate).toHaveBeenCalledWith(['/portal/admin/accounts', 'pending-teacher']);
  });
  it('shows the existing account link without clearing the entered details on a duplicate', async () => {
    const fixture = await render('teacher'); const component = fixture.componentInstance;
    component.form.patchValue({ firstName: 'Fictional', lastName: 'Teacher', email: 'teacher@example.test' });
    api.createAccount.and.rejectWith(new HttpErrorResponse({ status: 409, error: { message: 'Already exists', existingAccountId: 'ready-teacher' } }));
    await component.createAccount(); fixture.detectChanges();
    expect(component.existingAccountId()).toBe('ready-teacher'); expect(component.form.controls.email.value).toBe('teacher@example.test'); expect(fixture.nativeElement.textContent).toContain('Open existing account');
  });
  it('preserves unsaved student fields on a conflicting save', async () => {
    const fixture = await render('student', 'child'); const component = fixture.componentInstance;
    component.form.patchValue({ firstName: 'Unsaved name' }); component.selectedParents.set(['parent']);
    api.saveStudent.and.rejectWith(new HttpErrorResponse({ status: 409, error: { message: 'Student changed; refresh' } }));
    await component.saveStudent(); expect(component.form.controls.firstName.value).toBe('Unsaved name'); expect(component.selectedParents()).toEqual(['parent']);
    expect(api.saveStudent).toHaveBeenCalledWith('child', jasmine.objectContaining({ expectedUpdatedAt: data.students[0].updatedAt, expectedParentIds: [] }));
  });
  it('labels inactive accounts separately from completed setup', async () => {
    const fixture = await render('accounts'); const component = fixture.componentInstance;
    component.state.set('inactive'); fixture.detectChanges(); expect(component.accounts().map(a => a.id)).toEqual(['inactive-teacher', 'inactive-parent']); expect(fixture.nativeElement.textContent).toContain('Inactive');
  });
  it('opens a prefilled parent name editor and cancels without changing the account', async () => {
    const f = await render('account','parent'); const c = f.componentInstance;
    expect(f.nativeElement.querySelector('#edit-name-details').textContent).toContain('Edit details');
    expect(f.nativeElement.querySelector('#details-first-name')).toBeNull();
    c.editDetails(); f.detectChanges();
    expect(c.detailsForm.getRawValue()).toEqual({firstName:'parent',lastName:'Fictional'});
    expect(f.nativeElement.querySelector('input[type=email]')).toBeNull();
    c.detailsForm.controls.firstName.setValue('Unsaved'); c.detailsForm.markAsDirty();
    expect(TestBed.inject(PortalReloadSafety).canReload()).toBeFalse();
    c.cancelDetails(); f.detectChanges();
    expect(c.detailsForm.controls.firstName.value).toBe('parent'); expect(c.detailsForm.pristine).toBeTrue();
    expect(api.accountDetails).not.toHaveBeenCalled(); expect(c.editingDetails()).toBeFalse();
  });
  it('saves parent names only and keeps unsaved child selections', async () => {
    const f = await render('account','parent'); const c = f.componentInstance; const original = c.account()!;
    c.selectedChildren.set(['child']); c.editDetails(); c.detailsForm.setValue({firstName:' Corrected ',lastName:' Family '});
    const saved = {...original,firstName:'Corrected',lastName:'Family',version:'v2'}; api.accountDetails.and.resolveTo(saved);
    await c.saveDetails(); f.detectChanges();
    expect(api.accountDetails).toHaveBeenCalledWith(original,{firstName:'Corrected',lastName:'Family'});
    expect(c.account()?.version).toBe('v2'); expect(c.selectedChildren()).toEqual(['child']);
    expect(f.nativeElement.querySelector('h1').textContent).toContain('Corrected Family');
    expect(c.editingDetails()).toBeFalse(); expect(api.children).not.toHaveBeenCalled();
    expect(api.state).not.toHaveBeenCalled(); expect(api.resend).not.toHaveBeenCalled();
  });
  it('rejects blank detail fields and preserves typed corrections after conflicts', async () => {
    const f = await render('account','parent'); const c = f.componentInstance; c.editDetails();
    c.detailsForm.patchValue({firstName:'   '}); await c.saveDetails(); f.detectChanges();
    expect(api.accountDetails).not.toHaveBeenCalled(); expect(f.nativeElement.textContent).toContain('Enter a first name');
    c.detailsForm.patchValue({firstName:'Unsaved correction'});
    api.accountDetails.and.rejectWith(new HttpErrorResponse({status:409,error:{message:'This account changed in another window.'}}));
    await c.saveDetails();
    expect(c.editingDetails()).toBeTrue(); expect(c.detailsForm.controls.firstName.value).toBe('Unsaved correction');
    expect(c.error()).toContain('another window'); expect(c.account()?.firstName).toBe('parent');
  });
  it('saves student names independently of unsaved assignment and enrolment choices', async () => {
    const f = await render('student','child'); const c = f.componentInstance; const original = c.student()!;
    c.selectedTeachers.set(['ready-teacher']); c.selectedParents.set(['parent']); c.form.patchValue({isActive:false});
    c.editDetails(); c.detailsForm.setValue({firstName:'Corrected',lastName:'Child'});
    api.studentDetails.and.resolveTo({...original,firstName:'Corrected',updatedAt:'2026-11-01T10:01:00Z'});
    await c.saveDetails();
    expect(api.studentDetails).toHaveBeenCalledWith(original,{firstName:'Corrected',lastName:'Child'});
    expect(c.selectedTeachers()).toEqual(['ready-teacher']); expect(c.selectedParents()).toEqual(['parent']);
    expect(c.form.controls.isActive.value).toBeFalse(); expect(c.student()?.isActive).toBeTrue();
    expect(c.student()?.updatedAt).toBe('2026-11-01T10:01:00Z'); expect(api.saveStudent).not.toHaveBeenCalled();
  });
  it('does not send hidden name edits when saving an existing student’s access links', async () => {
    const f = await render('student','child'); const c = f.componentInstance;
    c.form.patchValue({firstName:'Must not rename',lastName:'Through access form'}); api.saveStudent.and.resolveTo(data.students[0]);
    await c.saveStudent();
    expect(api.saveStudent).toHaveBeenCalledWith('child',jasmine.objectContaining({firstName:'Fictional',lastName:'Child'}));
    expect(api.studentDetails).not.toHaveBeenCalled();
  });
  it('keeps other account actions disabled while the name editor is open', async () => {
    const f = await render('account','parent'); const c = f.componentInstance; c.editDetails(); f.detectChanges();
    const saveLinks = [...f.nativeElement.querySelectorAll('button')].find((x:any)=>x.textContent.trim()==='Save child links') as HTMLButtonElement;
    expect(saveLinks.disabled).toBeTrue();
    await c.saveChildren(); await c.resend(c.account()!); await c.setState();
    expect(api.children).not.toHaveBeenCalled(); expect(api.resend).not.toHaveBeenCalled(); expect(api.state).not.toHaveBeenCalled();
  });
  it('supports corrections for retained inactive parents and former students', async () => {
    const f = await render('account','inactive-parent'); const c = f.componentInstance; c.editDetails();
    api.accountDetails.and.resolveTo({...c.account()!,firstName:'Corrected'}); c.detailsForm.patchValue({firstName:'Corrected'});
    await c.saveDetails(); expect(c.account()?.isActive).toBeFalse(); expect(c.account()?.studentIds).toEqual(['former-child']);
  });
  it('keeps teacher and administrator names outside the parent editor', async () => {
    const f = await render('account','ready-teacher'); expect(f.nativeElement.querySelector('#edit-name-details')).toBeNull();
    data.accounts[0].roles = ['Admin','Parent']; await f.componentInstance.load(); f.detectChanges();
    expect(f.nativeElement.querySelector('#edit-name-details')).toBeNull();
  });
});
