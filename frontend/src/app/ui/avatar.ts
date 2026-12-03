import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  return (
    (parts[0]?.[0] ?? '') + (parts.length > 1 ? parts[parts.length - 1][0] : '')
  ).toUpperCase();
}

/** Stable pastel per name, from the design's a1..a8 palette. */
export function avatarTone(name: string): number {
  let hash = 0;
  for (const ch of name) hash = (hash * 31 + ch.charCodeAt(0)) >>> 0;
  return (hash % 8) + 1;
}

@Component({
  selector: 'app-avatar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '{{ text() }}',
  host: {
    class: 'av',
    '[class]': "'av a' + tone() + (size() === 's' ? ' s' : size() === 'l' ? ' l' : '')",
    '[attr.title]': 'name()',
    'aria-hidden': 'true',
  },
})
export class Avatar {
  readonly name = input.required<string>();
  readonly size = input<'s' | 'm' | 'l'>('m');
  protected readonly text = computed(() => initials(this.name()));
  protected readonly tone = computed(() => avatarTone(this.name()));
}
