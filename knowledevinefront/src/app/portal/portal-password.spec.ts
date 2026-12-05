import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { PortalAuth } from './portal-auth';
import { PortalPassword } from './portal-password';

describe('Password setup visibility', () => {
  for (const mode of ['setup', 'reset']) {
    it(`masks both ${mode} fields initially and toggles each without submitting or changing their text`, async () => {
      const auth = { setPassword: jasmine.createSpy(), recover: jasmine.createSpy(), setupContext: jasmine.createSpy().and.resolveTo({ requiresParentAgreement: true, termsVersion: 'terms-v1', privacyVersion: 'privacy-v1' }) };
      await TestBed.configureTestingModule({ imports: [PortalPassword], providers: [provideZonelessChangeDetection(), provideRouter([]),
        { provide: PortalAuth, useValue: auth }, { provide: ActivatedRoute, useValue: { snapshot: { data: { mode }, fragment: 'userId=fictional&token=test-only-link' } } }] }).compileComponents();
      spyOn(window.history, 'replaceState');
      const fixture = TestBed.createComponent(PortalPassword); const component = fixture.componentInstance;
      await fixture.whenStable();
      component.form.controls.password.setValue('Fictional-Password-42!');
      component.form.controls.confirmation.setValue('Fictional-Password-42!'); fixture.detectChanges();
      const password = fixture.nativeElement.querySelector('#new-password') as HTMLInputElement;
      const confirmation = fixture.nativeElement.querySelector('#confirm-password') as HTMLInputElement;
      const buttons = fixture.nativeElement.querySelectorAll('.eye-toggle') as NodeListOf<HTMLButtonElement>;
      expect(password.type).toBe('password'); expect(confirmation.type).toBe('password');
      buttons[0].click(); fixture.detectChanges();
      expect(password.type).toBe('text'); expect(confirmation.type).toBe('password');
      expect(buttons[0].getAttribute('aria-label')).toBe('Hide new password'); expect(buttons[0].getAttribute('aria-pressed')).toBe('true');
      buttons[1].click(); fixture.detectChanges(); expect(confirmation.type).toBe('text');
      expect(buttons[1].getAttribute('aria-label')).toBe('Hide password confirmation');
      buttons[0].click(); fixture.detectChanges(); expect(password.type).toBe('password'); expect(confirmation.type).toBe('text');
      expect(component.form.controls.password.value).toBe('Fictional-Password-42!');
      expect(component.form.controls.confirmation.value).toBe('Fictional-Password-42!');
      expect(buttons[0].type).toBe('button'); expect(buttons[1].type).toBe('button'); expect(auth.setPassword).not.toHaveBeenCalled();
    });
  }
});

describe('Parent setup agreement', () => {
  async function setup(mode = 'setup', parent = true) {
    const auth = { setPassword: jasmine.createSpy().and.resolveTo(), recover: jasmine.createSpy(),
      setupContext: jasmine.createSpy().and.resolveTo({ requiresParentAgreement: parent, termsVersion: 'terms-v1', privacyVersion: 'privacy-v1' }) };
    await TestBed.configureTestingModule({ imports: [PortalPassword], providers: [provideZonelessChangeDetection(), provideRouter([]),
      { provide: PortalAuth, useValue: auth }, { provide: ActivatedRoute, useValue: { snapshot: { data: { mode }, fragment: 'userId=fictional&token=test-only-link' } } }] }).compileComponents();
    if (!jasmine.isSpy(window.history.replaceState)) spyOn(window.history, 'replaceState');
    const fixture = TestBed.createComponent(PortalPassword); await fixture.whenStable(); fixture.detectChanges();
    fixture.componentInstance.form.patchValue({ password: 'Fictional-Password-42!', confirmation: 'Fictional-Password-42!' });
    fixture.detectChanges(); return { fixture, auth, component: fixture.componentInstance };
  }

  it('starts unticked, disables submission and rejects attempts to bypass the checkbox', async () => {
    const { fixture, auth, component } = await setup();
    expect(fixture.nativeElement.querySelector('#parent-agreement').checked).toBeFalse();
    expect(fixture.nativeElement.querySelector('.primary').disabled).toBeTrue();
    await component.submit();
    expect(auth.setPassword).not.toHaveBeenCalled();
    expect(component.error()).toContain('Please accept');
    component.form.controls.agreement.setValue(true); fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.primary').disabled).toBeFalse();
  });

  it('sends the exact reviewed versions only after parent acceptance', async () => {
    const { auth, component } = await setup();
    // Avoid navigation so this unit test can inspect the submission in isolation.
    auth.setPassword.and.rejectWith(new Error('Test stops before navigation'));
    component.form.controls.agreement.setValue(true); await component.submit();
    expect(auth.setPassword).toHaveBeenCalledWith('fictional','test-only-link','Fictional-Password-42!',true,
      { accepted: true, termsVersion: 'terms-v1', privacyVersion: 'privacy-v1' });
  });

  it('does not show parent-only agreement on teacher invitations or routine resets', async () => {
    const { fixture } = await setup('setup', false);
    expect(fixture.nativeElement.querySelector('#parent-agreement')).toBeNull();
    TestBed.resetTestingModule();
    const reset = await setup('reset');
    expect(reset.fixture.nativeElement.querySelector('#parent-agreement')).toBeNull();
    expect(reset.auth.setupContext).not.toHaveBeenCalled();
  });

  it('requires fresh acceptance after a document-version conflict and preserves password text', async () => {
    const { auth, component } = await setup();
    component.form.controls.agreement.setValue(true);
    auth.setPassword.and.rejectWith({ status: 400, error: { code: 'AgreementChanged', message: 'Review again' } });
    auth.setupContext.and.resolveTo({ requiresParentAgreement: true, termsVersion: 'terms-v2', privacyVersion: 'privacy-v2' });
    await component.submit();
    expect(component.context()?.termsVersion).toBe('terms-v2'); expect(component.form.controls.agreement.value).toBeFalse();
    expect(component.form.controls.password.value).toBe('Fictional-Password-42!');
    expect(component.form.controls.confirmation.value).toBe('Fictional-Password-42!');
  });
});
