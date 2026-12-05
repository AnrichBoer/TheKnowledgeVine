import { Component, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { NavigationEnd, NavigationStart, Router, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Header } from './components/header/header';
import { Footer } from './components/footer/footer';
import { PortalTools } from './portal/portal-tools';
import { PortalLegalLinks } from './portal/portal-legal';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, Header, Footer, PortalTools, PortalLegalLinks],
  templateUrl: './app.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './app.scss',
})
export class App {
  private readonly document = inject(DOCUMENT);
  private readonly router = inject(Router);
  readonly portal = signal(this.document.defaultView?.location.pathname.startsWith('/portal') ?? this.router.url.startsWith('/portal'));
  constructor() {
    this.router.events.pipe(takeUntilDestroyed()).subscribe(event => {
      if (event instanceof NavigationStart && event.url.startsWith('/portal')) {
        this.portal.set(true);
      }
      if (event instanceof NavigationEnd) {
        this.portal.set(event.urlAfterRedirects.startsWith('/portal'));
        let robots = this.document.querySelector<HTMLMetaElement>('meta[name="robots"]');
        if (this.portal()) {
          if (!robots) { robots = this.document.createElement('meta'); robots.name = 'robots'; this.document.head.appendChild(robots); }
          robots.content = 'noindex, nofollow';
        } else robots?.remove();
      }
    });
  }
  skipToContent(event: Event) {
    event.preventDefault();
    const main = this.document.getElementById('main-content');
    main?.focus();
    main?.scrollIntoView({ block: 'start' });
  }
}
