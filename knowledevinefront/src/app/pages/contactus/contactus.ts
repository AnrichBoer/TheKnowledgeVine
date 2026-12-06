import { Component, DestroyRef, ElementRef, inject, signal, ViewChild, ChangeDetectionStrategy } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import {
  FormBuilder,
  FormGroupDirective,
  ReactiveFormsModule,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { EmailRequest, EmailService } from '../../services/email';

const notBlank: ValidatorFn = (control) =>
  typeof control.value === 'string' && !control.value.trim() ? { required: true } : null;

@Component({
  selector: 'app-contactus',
  imports: [ReactiveFormsModule],
  templateUrl: './contactus.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './contactus.scss',
})
export class Contactus {
  private readonly fb = inject(FormBuilder);
  private readonly emailService = inject(EmailService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  @ViewChild(FormGroupDirective) private formDirective?: FormGroupDirective;
  readonly sending = signal(false);
  readonly status = signal<'idle' | 'success' | 'error'>('idle');
  readonly feedback = signal('');
  readonly contactForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, notBlank, Validators.maxLength(100)]],
    contactNumber: [
      '',
      [Validators.required, notBlank, Validators.minLength(7), Validators.maxLength(30)],
    ],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    message: ['', [Validators.required, notBlank, Validators.maxLength(4000)]],
    companyWebsite: [''],
  });

  fieldError(name: keyof EmailRequest) {
    const control = this.contactForm.controls[name];
    return control.touched && control.invalid;
  }

  submitForm() {
    if (this.sending()) return;
    this.status.set('idle');
    this.feedback.set('');
    this.contactForm.markAllAsTouched();
    if (this.contactForm.invalid) {
      const field = (Object.keys(this.contactForm.controls) as (keyof EmailRequest)[])
        .find(name => this.contactForm.controls[name].invalid);
      this.host.nativeElement.querySelector<HTMLInputElement>(`[formControlName="${field}"]`)?.focus();
      return;
    }
    const values = this.contactForm.getRawValue();
    const typedWebsite = values.companyWebsite.trim();
    const domWebsite = this.host.nativeElement.querySelector<HTMLInputElement>('#contact-company')?.value.trim() ?? '';
    const payload = {
      name: values.name.trim(),
      contactNumber: values.contactNumber.trim(),
      email: values.email.trim(),
      message: values.message.trim(),
      companyWebsite: typedWebsite || domWebsite,
    };
    this.sending.set(true);
    this.emailService
      .sendEmail(payload)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.sending.set(false)),
      )
      .subscribe({
        next: (result) => {
          // Support the existing API during rollout, but never treat a false result as success.
          if (result !== true && (typeof result !== 'object' || result?.success !== true)) {
            this.showFailure();
            return;
          }
          this.status.set('success');
          this.feedback.set(
            'Thank you! Your enquiry has been sent. We look forward to speaking with you.',
          );
          this.contactForm.reset();
          this.formDirective?.resetForm(this.contactForm.getRawValue());
        },
        error: (error: unknown) => {
          if (error instanceof HttpErrorResponse && error.status === 429) {
            this.showRateLimit();
            return;
          }
          this.showFailure();
        },
      });
  }

  private showRateLimit() {
    this.status.set('error');
    this.feedback.set(
      'You’ve sent several enquiries recently. Please wait a little while and try again, or call us on 061 304 1993.',
    );
  }

  private showFailure() {
    this.status.set('error');
    this.feedback.set(
      'We could not send your enquiry. Your message is still here — please try again, or call us on 061 304 1993.',
    );
  }
}
