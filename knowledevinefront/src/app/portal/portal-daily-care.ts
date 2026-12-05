export interface DailyCare {
  potty: string[];
  changesVisits: number | null;
  pottyNotes: string;
  breakfast: string | null;
  snack: string | null;
  lunch: string | null;
  moods: string[];
  moodOther: string;
  nap: string | null;
  napStart: string | null;
  napEnd: string | null;
}

export const pottyOptions = [
  { value: 'dry', label: 'Dry' }, { value: 'wet', label: 'Wet' },
  { value: 'bm', label: 'BM (bowel movement)' }, { value: 'toilet', label: 'Potty / toilet' },
];
export const moodOptions = [
  { value: 'happy', label: 'Happy' }, { value: 'calm', label: 'Calm' },
  { value: 'tired', label: 'Tired' }, { value: 'upset', label: 'Upset' }, { value: 'other', label: 'Other' },
];
export const mealOptions = [
  { value: null, label: 'Not recorded' }, { value: 'all', label: 'All' },
  { value: 'some', label: 'Some' }, { value: 'little_none', label: 'Little / none' },
];
export const napOptions = [
  { value: null, label: 'Not recorded' }, { value: 'no_nap', label: 'No nap' }, { value: 'slept', label: 'Slept' },
];
export const meals = [{ key: 'breakfast', label: 'Breakfast' }, { key: 'snack', label: 'Snack' }, { key: 'lunch', label: 'Lunch' }] as const;

export function copyCare(value?: DailyCare | null): DailyCare {
  return { potty: [...(value?.potty ?? [])], changesVisits: value?.changesVisits ?? null,
    pottyNotes: value?.pottyNotes ?? '', breakfast: value?.breakfast ?? null, snack: value?.snack ?? null,
    lunch: value?.lunch ?? null, moods: [...(value?.moods ?? [])], moodOther: value?.moodOther ?? '',
    nap: value?.nap ?? null, napStart: value?.napStart ?? null, napEnd: value?.napEnd ?? null };
}
export function hasCare(value?: DailyCare | null): boolean {
  const c = copyCare(value);
  return !!(c.potty.length || c.changesVisits !== null || c.pottyNotes.trim() || c.breakfast || c.snack || c.lunch || c.moods.length || c.nap);
}
export function careError(c: DailyCare, sharing = false): string {
  if (c.changesVisits !== null && (!Number.isInteger(c.changesVisits) || c.changesVisits < 0 || c.changesVisits > 99))
    return 'Changes / visits must be a whole number from 0 to 99.';
  if (c.pottyNotes.length > 300 || c.moodOther.length > 120) return 'Shorten the potty notes (300 characters) or other mood (120 characters).';
  if ([c.napStart, c.napEnd].some(t => t && !/^([01]\d|2[0-3]):[0-5]\d$/.test(t))) return 'Check the nap times.';
  if (c.napStart && c.napEnd && c.napEnd <= c.napStart) return 'Nap end time must be later than its start time.';
  if (sharing && !!c.napStart !== !!c.napEnd) return 'Complete both nap times, or leave both blank before sharing. You can save a partial time as a draft.';
  return '';
}
