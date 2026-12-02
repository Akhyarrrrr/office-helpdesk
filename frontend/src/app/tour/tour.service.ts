import { computed, Injectable, signal } from '@angular/core';

export type TourStepKey = 'report' | 'switch' | 'resolve' | 'confirm';

export const tourSteps: { key: TourStepKey; label: string; hint: string }[] = [
  {
    key: 'report',
    label: 'Report a problem as Maya',
    hint: 'Use "Report a problem" on My requests.',
  },
  {
    key: 'switch',
    label: 'Switch to Arif, the technician',
    hint: 'Use "Viewing as" at the top right.',
  },
  { key: 'resolve', label: "Resolve Maya's ticket", hint: 'Claim it on the board, then resolve.' },
  {
    key: 'confirm',
    label: 'Switch back and confirm the fix',
    hint: 'Switch to Maya and say "Yes, it\'s fixed".',
  },
];

const storageKey = 'office-helpdesk.tour';

interface TourState {
  done: TourStepKey[];
  dismissed: boolean;
}

@Injectable({ providedIn: 'root' })
export class TourService {
  private readonly state = signal<TourState>(this.load());
  readonly steps = tourSteps;
  readonly doneKeys = computed(() => this.state().done);
  readonly doneCount = computed(() => this.state().done.length);
  readonly dismissed = computed(() => this.state().dismissed);
  readonly nextKey = computed(() => tourSteps.find((s) => !this.state().done.includes(s.key))?.key);

  mark(key: TourStepKey): void {
    if (this.state().done.includes(key)) return;
    this.set({ ...this.state(), done: [...this.state().done, key] });
  }

  dismiss(): void {
    this.set({ ...this.state(), dismissed: true });
  }

  /** Called on every demo start so a new workspace gets a fresh tour. */
  reset(): void {
    this.set({ done: [], dismissed: false });
  }

  private set(state: TourState): void {
    this.state.set(state);
    try {
      sessionStorage.setItem(storageKey, JSON.stringify(state));
    } catch {
      // Storage can be blocked; the tour still works for this page load.
    }
  }

  private load(): TourState {
    try {
      const parsed = JSON.parse(sessionStorage.getItem(storageKey) ?? 'null');
      if (parsed && Array.isArray(parsed.done)) {
        return {
          done: parsed.done.filter((k: TourStepKey) => tourSteps.some((s) => s.key === k)),
          dismissed: parsed.dismissed === true,
        };
      }
    } catch {
      // Ignore unreadable storage.
    }
    return { done: [], dismissed: false };
  }
}
