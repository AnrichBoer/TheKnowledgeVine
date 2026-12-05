import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { MatDialog, MatDialogClose, MatDialogContent } from '@angular/material/dialog';

@Component({
  selector: 'app-diploma-preview',
  imports: [MatDialogClose, MatDialogContent],
  template: `
    <div class="heading">
      <div><p>Our headmistress</p><h2 id="diploma-preview-title">Kaylynn’s Montessori diploma</h2></div>
      <button mat-dialog-close data-diploma-close type="button" aria-label="Close diploma preview">×</button>
    </div>
    <mat-dialog-content>
      <img src="assets/images/kaylynn-diploma-excerpt.jpg"
        alt="Diploma excerpt: The College of Modern Montessori certifies that Kaylynn Els completed the Early Childhood Course in the Montessori Method of Education, with the grade Highly Commended"
        width="900" height="945" />
      <p class="caption">Qualification excerpt · Awarded 2017</p>
    </mat-dialog-content>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: `
    .heading { display:flex; align-items:center; gap:20px; justify-content:space-between; padding:24px; background:#faf7ef; }
    .heading p { color:#846d39; font-size:10px; font-weight:600; letter-spacing:.16em; text-transform:uppercase; margin:0 0 6px; }
    h2 { font:500 30px/1.1 'Cormorant Garamond',serif; color:#254d38; margin:0; }
    button { flex-shrink:0; width:44px; height:44px; border:1px solid #d5c9a9; border-radius:50%; background:#fffdf8; color:#254d38; font-size:26px; cursor:pointer; }
    mat-dialog-content { padding:24px; max-height:calc(100dvh - 176px); background:#f1f0e5; }
    img { display:block; width:100%; height:auto; }
    .caption { margin:14px 0 0; text-align:center; font-size:11px; color:#596552; }
    @media(max-width:700px) { .heading { padding:18px; gap:10px; } h2 { font-size:24px; } mat-dialog-content { padding:16px; } }
  `,
})
class DiplomaPreview {}

@Component({
  selector: 'app-about-qualification',
  templateUrl: './about-qualification.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './about-qualification.scss',
})
export class AboutQualification {
  private readonly dialog = inject(MatDialog);

  openDiploma() {
    this.dialog.open(DiplomaPreview, {
      width: '640px',
      maxWidth: 'calc(100vw - 32px)',
      maxHeight: 'calc(100dvh - 32px)',
      ariaLabelledBy: 'diploma-preview-title',
      autoFocus: '[data-diploma-close]',
      restoreFocus: true,
    });
  }
}
