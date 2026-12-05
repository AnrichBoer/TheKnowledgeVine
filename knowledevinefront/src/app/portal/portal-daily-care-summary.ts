import { Component, computed, input, ChangeDetectionStrategy } from '@angular/core';
import { copyCare, DailyCare, hasCare, mealOptions, meals, moodOptions, pottyOptions } from './portal-daily-care';

@Component({ selector: 'app-daily-care-summary', templateUrl: './portal-daily-care-summary.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-daily-care-summary.scss' })
export class PortalDailyCareSummary {
  readonly value = input<DailyCare | null>();
  readonly care = computed(() => copyCare(this.value()));
  readonly visible = computed(() => hasCare(this.value()));
  readonly potty = computed(() => pottyOptions.filter(x => this.care().potty.includes(x.value)));
  readonly moods = computed(() => moodOptions.filter(x => this.care().moods.includes(x.value)));
  readonly meals = meals;
  food(value: string | null) { return mealOptions.find(x => x.value === value)?.label ?? 'Not recorded'; }
}
