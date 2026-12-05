import { provideZonelessChangeDetection } from '@angular/core';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA } from '@angular/material/dialog';
import { legalBlocks, PortalLegalDialog } from './portal-legal';

describe('Legal document reading', () => {
  afterEach(() => { TestBed.resetTestingModule(); });
  it('renders supplied text as text rather than executable HTML', async () => {
    await TestBed.configureTestingModule({ imports:[PortalLegalDialog], providers:[provideZonelessChangeDetection(),provideHttpClient(withXhr()),provideHttpClientTesting(),
      {provide:MAT_DIALOG_DATA,useValue:'privacy-v1'}] }).compileComponents();
    const fixture=TestBed.createComponent(PortalLegalDialog); fixture.detectChanges();
    const http=TestBed.inject(HttpTestingController);
    http.expectOne('/api/portal/legal/privacy-v1').flush({id:'privacy-v1',title:'Privacy Notice',version:'v1',markdown:'# Privacy\n\n**Information Officer:** Anrich Boer\n\n<script>alert(1)</script>'});
    await fixture.whenStable(); fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Anrich Boer');
    expect(fixture.nativeElement.textContent).toContain('<script>alert(1)</script>');
    expect(fixture.nativeElement.querySelector('script')).toBeNull(); http.verify();
  });
  it('groups policy headings, paragraphs and bullet items without dropping text', () => {
    const blocks=legalBlocks('### Rights\n\n- Access\n- **Correction**\n\nContact the school.');
    expect(blocks.map(b=>b.kind)).toEqual(['heading','item','item','paragraph']);
    expect(blocks[2].parts).toEqual([{text:'Correction',bold:true}]);
  });
});
