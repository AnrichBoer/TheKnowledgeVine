import { DOCUMENT } from '@angular/common';
import { Component, DestroyRef, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { PortalAuth, portalError } from './portal-auth';
import { PortalReloadSafety } from './portal-reload-safety';
import { MatDialog } from '@angular/material/dialog';
import { openLegal, PortalSetupContext } from './portal-legal';

@Component({ selector: 'app-portal-password', imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './portal-password.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrls: ['./portal-auth.scss', './portal-password.scss'] })
export class PortalPassword {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(PortalAuth);
  private readonly document = inject(DOCUMENT);
  private readonly dialog = inject(MatDialog);
  readonly recovery = this.route.snapshot.data['mode'] === 'recovery';
  readonly initial = this.route.snapshot.data['mode'] === 'setup';
  readonly busy = signal(false); readonly error = signal(''); readonly sent = signal('');
  readonly showPassword = signal(false); readonly showConfirmation = signal(false);
  readonly context = signal<PortalSetupContext | null>(null);
  readonly contextLoading = signal(false);
  readonly contextFailed = signal(false);
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.minLength(12), Validators.maxLength(128), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).+$/)]],
    confirmation: ['', Validators.required],
    agreement: [false],
  });
  private readonly fragment = new URLSearchParams(this.route.snapshot.fragment ?? '');
  private readonly userId = this.fragment.get('userId') ?? '';
  private readonly token = this.fragment.get('token') ?? '';
  readonly validLink = !!this.userId && !!this.token;

  constructor() {
    inject(PortalReloadSafety).protect(() => this.busy() || this.form.dirty || (!this.recovery && this.validLink), inject(DestroyRef), this.form.events);
    if (!this.recovery) {
      const window = this.document.defaultView;
      // Keep the link only in this screen's memory, never in storage/history/referrers.
      window?.history.replaceState(window.history.state, '', window.location.pathname);
    }
    if (this.initial && this.validLink) void this.loadContext();
  }

  async loadContext() {
    this.contextLoading.set(true); this.contextFailed.set(false);
    try { this.context.set(await this.auth.setupContext(this.userId, this.token)); }
    catch (error) { this.contextFailed.set(true); this.error.set(portalError(error)); }
    finally { this.contextLoading.set(false); }
  }

  openDocument(kind: 'terms' | 'privacy', event: Event) {
    event.preventDefault();
    const context = this.context();
    openLegal(this.dialog, kind === 'terms' ? context?.termsVersion ?? 'terms' : context?.privacyVersion ?? 'privacy');
  }

  async submit() {
    const controls = this.form.controls;
    if (this.initial && !this.context()) return;
    if (this.recovery ? controls.email.invalid : controls.password.invalid || controls.confirmation.invalid) {
      this.form.markAllAsTouched(); return;
    }
    if (!this.recovery && controls.password.value !== controls.confirmation.value) {
      this.error.set('The passwords do not match. Please try again.'); return;
    }
    if (this.initial && this.context()?.requiresParentAgreement && !controls.agreement.value) {
      controls.agreement.markAsTouched();
      this.error.set('Please accept the Parent Portal Terms of Use and acknowledge the Privacy Notice.'); return;
    }
    if (this.busy()) return;
    this.error.set(''); this.busy.set(true);
    try {
      if (this.recovery) this.sent.set(await this.auth.recover(controls.email.value.trim()));
      else {
        const context = this.context();
        const agreement = this.initial && context?.requiresParentAgreement ? { accepted: controls.agreement.value, termsVersion: context.termsVersion, privacyVersion: context.privacyVersion } : undefined;
        await this.auth.setPassword(this.userId, this.token, controls.password.value, this.initial, agreement);
        controls.password.reset(); controls.confirmation.reset();
        this.showPassword.set(false); this.showConfirmation.set(false);
        await this.router.navigate(['/portal/login'], { queryParams: { passwordSet: 1 } });
      }
    } catch (error) {
      this.error.set(portalError(error));
      if ((error as { error?: { code?: string } })?.error?.code === 'AgreementChanged') {
        this.form.controls.agreement.setValue(false);
        this.context.set(null); await this.loadContext();
      }
    }
    finally { this.busy.set(false); }
  }
}
