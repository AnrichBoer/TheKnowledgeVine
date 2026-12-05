import { Component, computed, input, output, ChangeDetectionStrategy } from '@angular/core';
import { careError, DailyCare, mealOptions, meals, moodOptions, napOptions, pottyOptions } from './portal-daily-care';

@Component({ selector: 'app-daily-care-form', templateUrl: './portal-daily-care-form.html', changeDetection: ChangeDetectionStrategy.Eager,
 styleUrl: './portal-daily-care-form.scss' })
export class PortalDailyCareForm {
  readonly value = input.required<DailyCare>();
  readonly disabled = input(false);
  readonly changed = output<DailyCare>();
  readonly pottyOptions = pottyOptions; readonly moodOptions = moodOptions;
  readonly mealOptions = mealOptions; readonly napOptions = napOptions; readonly meals = meals;
  readonly error = computed(() => careError(this.value()));
  readonly timeHint = computed(() => !!this.value().napStart !== !!this.value().napEnd);
  patch<K extends keyof DailyCare>(key: K, value: DailyCare[K]) {
    if (!this.disabled()) this.changed.emit({ ...this.value(), [key]: value });
  }
  toggle(key: 'potty' | 'moods', value: string, checked: boolean) {
    if (this.disabled()) return;
    const selected = this.value()[key];
    const values = checked ? [...new Set([...selected, value])] : selected.filter(x => x !== value);
    this.changed.emit({ ...this.value(), [key]: values,
      ...(key === 'moods' && value === 'other' && !checked ? { moodOther: '' } : {}) });
  }
  chooseNap(nap: string | null) {
    if (!this.disabled()) this.changed.emit({ ...this.value(), nap,
      ...(nap !== 'slept' ? { napStart: null, napEnd: null } : {}) });
  }
}
