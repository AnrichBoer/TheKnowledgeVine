import { provideZonelessChangeDetection } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { BehaviorSubject, Subject } from 'rxjs';
import { Contactus } from './contactus';
import { EmailResponse, EmailService } from '../../services/email';

describe('Contactus', () => {
  let fixture: ComponentFixture<Contactus>;
  let component: Contactus;
  let sender: jasmine.SpyObj<EmailService>;
  let response: Subject<EmailResponse>;
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  const enquiry = {
    name: 'Parent',
    contactNumber: '0613041993',
    email: 'parent@example.com',
    message: 'Can we arrange a visit?',
    companyWebsite: '',
  };
  beforeEach(async () => {
    sender = jasmine.createSpyObj<EmailService>('EmailService', ['sendEmail']);
    response = new Subject<EmailResponse>();
    sender.sendEmail.and.returnValue(response);
    params = new BehaviorSubject(convertToParamMap({}));
    await TestBed.configureTestingModule({
      imports: [Contactus],
      providers: [
        provideZonelessChangeDetection(),
        { provide: EmailService, useValue: sender },
        { provide: ActivatedRoute, useValue: { queryParamMap: params } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(Contactus);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });
  it('shows validation errors instead of sending an empty enquiry', () => {
    const first = fixture.nativeElement.querySelector('#contact-name') as HTMLInputElement;
    const focus = spyOn(first, 'focus');
    fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();
    expect(sender.sendEmail).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelectorAll('.field-error').length).toBe(4);
    expect(focus).toHaveBeenCalled();
    for (const control of fixture.nativeElement.querySelectorAll('[aria-invalid="true"]')) {
      const error = fixture.nativeElement.querySelector('#' + control.getAttribute('aria-describedby'));
      expect(error?.textContent.trim()).toBeTruthy();
    }
  });
  it('rejects whitespace-only names and messages', () => {
    component.contactForm.setValue({ ...enquiry, name: '   ', message: '   ' });
    component.submitForm();
    expect(sender.sendEmail).not.toHaveBeenCalled();
  });
  it('prevents duplicate submissions while sending', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    component.submitForm();
    fixture.detectChanges();
    expect(sender.sendEmail).toHaveBeenCalledTimes(1);
    expect(component.sending()).toBeTrue();
    expect(fixture.nativeElement.querySelector('button[type="submit"]').disabled).toBeTrue();
    expect(fixture.nativeElement.querySelector('form').getAttribute('aria-busy')).toBe('true');
    expect([...fixture.nativeElement.querySelectorAll('input,textarea')].every((input: any) => input.readOnly)).toBeTrue();
  });
  it('retains the message and shows failure when the existing API returns false', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.next(false);
    response.complete();
    fixture.detectChanges();
    expect(component.status()).toBe('error');
    expect(component.contactForm.getRawValue()).toEqual(enquiry);
    expect(component.sending()).toBeFalse();
    expect(fixture.nativeElement.querySelector('[role="status"]').textContent).toContain(
      'could not send',
    );
  });
  it('retains the message after an HTTP failure and permits retry', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.error(new Error('503'));
    expect(component.status()).toBe('error');
    expect(component.contactForm.getRawValue()).toEqual(enquiry);
    expect(component.sending()).toBeFalse();
    response = new Subject<EmailResponse>();
    sender.sendEmail.and.returnValue(response);
    component.submitForm();
    expect(sender.sendEmail).toHaveBeenCalledTimes(2);
  });
  it('clears the form only after confirmed success', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.next({ success: true });
    response.complete();
    fixture.detectChanges();
    expect(component.status()).toBe('success');
    expect(component.contactForm.controls.message.value).toBe('');
    expect(fixture.nativeElement.querySelectorAll('.field-error').length).toBe(0);
    expect(fixture.nativeElement.querySelectorAll('[aria-invalid="true"]').length).toBe(0);
  });
  it('recognises a successful response from the existing API', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.next(true);
    response.complete();
    expect(component.status()).toBe('success');
  });
  it('keeps the enquiry and explains when too many were sent', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.error(new HttpErrorResponse({ status: 429 }));
    fixture.detectChanges();
    expect(component.status()).toBe('error');
    expect(component.contactForm.getRawValue()).toEqual(enquiry);
    expect(component.sending()).toBeFalse();
    const feedback = fixture.nativeElement.querySelector('[role="status"]').textContent;
    expect(feedback).toContain('wait a little while');
    expect(feedback).toContain('061 304 1993');
  });
  it('keeps the service failure message for other HTTP errors', () => {
    component.contactForm.setValue(enquiry);
    component.submitForm();
    response.error(new HttpErrorResponse({ status: 503 }));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="status"]').textContent).toContain('could not send');
  });
  it('posts the hidden website field and keeps it out of the tab order', () => {
    const honeypot = fixture.nativeElement.querySelector('#contact-company') as HTMLInputElement;
    const wrapper = honeypot.closest('.honeypot') as HTMLElement;
    expect(honeypot.getAttribute('tabindex')).toBe('-1');
    expect(honeypot.getAttribute('autocomplete')).toBe('off');
    expect(wrapper.getAttribute('aria-hidden')).toBe('true');
    expect(getComputedStyle(honeypot).display).not.toBe('none');
    expect(getComputedStyle(wrapper).display).not.toBe('none');
    expect(getComputedStyle(wrapper).position).toBe('absolute');
    component.contactForm.setValue(enquiry);
    honeypot.value = 'https://spam.example';
    component.submitForm();
    expect(sender.sendEmail).toHaveBeenCalledWith({ ...enquiry, companyWebsite: 'https://spam.example' });
  });
  it('uses the normal contact form for a retired open day enquiry link', () => {
    spyOn(Date, 'now').and.returnValue(Date.parse('2026-10-09T12:00:00+02:00'));
    params.next(convertToParamMap({ enquiry: 'open-day' }));
    fixture.detectChanges();
    expect(component.contactForm.controls.message.value).toBe('');
    expect(fixture.nativeElement.querySelector('.contact-form-header').textContent).toContain('Let’s start a conversation.');
    expect(fixture.nativeElement.querySelector('.visit-link').getAttribute('href')).toBe('contact#contact-enquiry');
    expect(sender.sendEmail).not.toHaveBeenCalled();
  });
  it('preserves an existing draft when an old open day link is used', () => {
    component.contactForm.controls.message.setValue('My own enquiry');
    params.next(convertToParamMap({ enquiry: 'open-day' }));
    expect(component.contactForm.controls.message.value).toBe('My own enquiry');
  });
});
