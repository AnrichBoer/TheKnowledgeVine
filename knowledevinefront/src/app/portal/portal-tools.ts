import { CdkTrapFocus } from '@angular/cdk/a11y';
import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { PortalPwa } from './portal-pwa';

@Component({ selector: 'app-portal-tools', imports: [CdkTrapFocus], templateUrl: './portal-tools.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-tools.scss' })
export class PortalTools { readonly pwa = inject(PortalPwa); }
