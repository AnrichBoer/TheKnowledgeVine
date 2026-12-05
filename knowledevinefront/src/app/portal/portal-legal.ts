import { Component, inject, Input, OnInit, signal, ChangeDetectionStrategy } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MAT_DIALOG_DATA, MatDialog, MatDialogClose, MatDialogContent } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';

export interface PortalLegalDocument { id: string; title: string; version: string; effectiveDate: string; sha256: string; markdown: string; }
export interface PortalAgreementInput { accepted: boolean; termsVersion: string; privacyVersion: string; }
export interface PortalSetupContext { requiresParentAgreement: boolean; termsVersion: string; privacyVersion: string; }

export interface LegalBlock { kind: 'heading' | 'item' | 'paragraph'; parts: { text: string; bold: boolean }[]; }
export function legalBlocks(markdown: string): LegalBlock[] {
  const content = markdown.replace(/^# [^\n]+\n(?:## [^\n]+\n)?\s*/, '');
  return content.split(/\n\s*\n/).filter(text => text.trim() && text.trim() !== '---').flatMap(text => {
    const lines = text.trim().split('\n');
    const isList = lines.every(line => line.startsWith('- '));
    return (isList ? lines : [lines.join(' ')]).map(line => {
      const kind = /^#{1,6} /.test(line) ? 'heading' : line.startsWith('- ') ? 'item' : 'paragraph';
      const clean = line.replace(/^#{1,6} /, '').replace(/^- /, '').replace(/^\*([^*].*)\*$/, '$1');
      // Render text through Angular interpolation, never innerHTML or a Markdown HTML parser.
      return { kind, parts: clean.split(/(\*\*[^*]+\*\*)/).filter(Boolean).map(part => ({ text: part.replace(/^\*\*|\*\*$/g, ''), bold: part.startsWith('**') })) } as LegalBlock;
    });
  });
}

@Component({ selector: 'app-portal-legal-copy', template: `
  <div class="legal-copy">
    @for (block of blocks; track $index) {
      @if (block.kind === 'heading') {
        @if (sectionLevel === 2) { <h2>@for (part of block.parts; track $index) { {{ part.text }} }</h2> }
        @else { <h3>@for (part of block.parts; track $index) { {{ part.text }} }</h3> }
      } @else {
        <p [class.list-item]="block.kind === 'item'">@if (block.kind === 'item') { <span aria-hidden="true">• </span> }@for (part of block.parts; track $index) { @if (part.bold) { <strong>{{ part.text }}</strong> } @else { {{ part.text }} } }</p>
      }
    }
  </div>`, changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-legal.scss' })
export class PortalLegalCopy {
  blocks: LegalBlock[] = [];
  @Input() sectionLevel: 2 | 3 = 3;
  @Input({ required: true }) set markdown(value: string) { this.blocks = legalBlocks(value); }
}

@Component({ selector: 'app-portal-legal-dialog', imports: [MatDialogClose, MatDialogContent, PortalLegalCopy], template: `
  <div class="legal-heading"><div><p class="eyebrow">KNOWLEDGE VINE PORTAL</p><h2 id="portal-legal-title">{{ document()?.title || title }}</h2></div><button type="button" mat-dialog-close class="close" aria-label="Close document" data-legal-close>×</button></div>
  <mat-dialog-content>
    @if (error()) { <p role="alert">We couldn’t load this document. Check your connection and try again.</p><button type="button" (click)="load()">Try again</button> }
    @else if (document(); as doc) { <p class="version">Version {{ doc.version }}</p><app-portal-legal-copy [markdown]="doc.markdown" /> }
    @else { <p role="status">Loading document…</p> }
  </mat-dialog-content>
  <div class="legal-actions"><button type="button" mat-dialog-close class="return">Close and continue</button></div>
  `, changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-legal.scss' })
export class PortalLegalDialog implements OnInit {
  private readonly http = inject(HttpClient);
  readonly id = inject<string>(MAT_DIALOG_DATA);
  readonly title = this.id.startsWith('parent-terms') || this.id === 'terms' ? 'Parent Portal Terms of Use' : 'Privacy Notice';
  readonly document = signal<PortalLegalDocument | null>(null);
  readonly error = signal(false);
  ngOnInit() { void this.load(); }
  async load() {
    this.error.set(false);
    try { this.document.set(await firstValueFrom(this.http.get<PortalLegalDocument>(`/api/portal/legal/${encodeURIComponent(this.id)}`))); }
    catch { this.error.set(true); }
  }
}

export function openLegal(dialog: MatDialog, id: string) {
  return dialog.open(PortalLegalDialog, { data: id, width: '760px', maxWidth: 'calc(100vw - 24px)', maxHeight: 'calc(100dvh - 24px)',
    ariaLabelledBy: 'portal-legal-title', autoFocus: '[data-legal-close]', restoreFocus: true });
}

@Component({ selector: 'app-portal-legal-links', template: `<nav class="legal-links" aria-label="Portal legal documents"><button type="button" (click)="open('privacy')">Privacy Notice</button><span aria-hidden="true">·</span><button type="button" (click)="open('terms')">Parent Portal Terms</button></nav>`, changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-legal.scss' })
export class PortalLegalLinks {
  private readonly dialog = inject(MatDialog);
  open(id: string) { openLegal(this.dialog, id); }
}

@Component({ selector: 'app-portal-legal-page', imports: [RouterLink, PortalLegalCopy], template: `
  <section class="legal-page"><a routerLink="/home" class="brand"><img src="assets/images/knowledge-vine-brand.webp" alt="The Knowledge Vine Montessori" width="1039" height="378" /></a><article>
    <p class="eyebrow">KNOWLEDGE VINE PORTAL</p><h1>{{ title }}</h1>
    @if (error()) { <p role="alert">We couldn’t load this document. Check your connection and try again.</p><button type="button" (click)="load()">Try again</button> }
    @else if (document(); as doc) { <p class="version">Version {{ doc.version }}</p><app-portal-legal-copy [markdown]="doc.markdown" [sectionLevel]="2" /> }
    @else { <p role="status">Loading document…</p> }
    <a routerLink="/portal/login" class="back-link">← Back to sign in</a>
  </article></section>`, changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-legal.scss' })
export class PortalLegalPage implements OnInit {
  private readonly http = inject(HttpClient);
  readonly id = inject(ActivatedRoute).snapshot.data['document'] as string;
  readonly title = this.id === 'terms' ? 'Parent Portal Terms of Use' : 'Privacy Notice';
  readonly document = signal<PortalLegalDocument | null>(null);
  readonly error = signal(false);
  ngOnInit() { void this.load(); }
  async load() {
    this.error.set(false);
    try { this.document.set(await firstValueFrom(this.http.get<PortalLegalDocument>(`/api/portal/legal/${this.id}`))); }
    catch { this.error.set(true); }
  }
}
