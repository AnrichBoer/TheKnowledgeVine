import { provideZonelessChangeDetection } from '@angular/core';
import { OverlayContainer } from '@angular/cdk/overlay';
import { MatDialog } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';

import { Aboutus } from './aboutus';

describe('Aboutus', () => {
  let component: Aboutus;
  let fixture: ComponentFixture<Aboutus>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Aboutus],
      providers: [provideZonelessChangeDetection(), provideRouter([])],
    }).compileComponents();

    fixture = TestBed.createComponent(Aboutus);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('opens a labelled diploma excerpt that visitors can close without leaving the page', async () => {
    fixture.nativeElement.querySelector('.view-diploma').click();
    fixture.detectChanges();
    await fixture.whenStable();

    const overlay = TestBed.inject(OverlayContainer).getContainerElement();
    const dialog = overlay.querySelector('[role="dialog"]')!;
    expect(dialog.getAttribute('aria-labelledby')).toBe('diploma-preview-title');
    expect(dialog.querySelector('h2')?.textContent).toContain('Kaylynn');
    expect(dialog.querySelector('img')?.getAttribute('src')).toBe(
      'assets/images/kaylynn-diploma-excerpt.jpg',
    );

    const closed = firstValueFrom(TestBed.inject(MatDialog).openDialogs[0].afterClosed());
    (dialog.querySelector('[aria-label="Close diploma preview"]') as HTMLButtonElement).click();
    await closed;
    expect(TestBed.inject(MatDialog).openDialogs.length).toBe(0);
  });
});
