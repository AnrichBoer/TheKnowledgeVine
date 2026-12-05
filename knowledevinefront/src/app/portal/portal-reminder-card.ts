import { DatePipe } from '@angular/common';
import { Component, input, ChangeDetectionStrategy } from '@angular/core';
import { WeeklyReminder } from './portal-reminder-api';

@Component({selector:'app-reminder-card',imports:[DatePipe],templateUrl:'./portal-reminder-card.html',changeDetection: ChangeDetectionStrategy.Eager,
styleUrl:'./portal-reminder-card.scss'})
export class PortalReminderCard { readonly value=input.required<WeeklyReminder>(); readonly preview=input(false); }
