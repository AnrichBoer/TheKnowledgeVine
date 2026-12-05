import { Component, ChangeDetectionStrategy } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AboutQualification } from './about-qualification';

@Component({
  selector: 'app-aboutus',
  imports: [RouterLink, AboutQualification],
  templateUrl: './aboutus.html',
  changeDetection: ChangeDetectionStrategy.Eager,
  styleUrl: './aboutus.scss',
})
export class Aboutus {}
