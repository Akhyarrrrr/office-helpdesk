import { Component, input } from '@angular/core';

const paths = {
  check: 'M5 12.5l4.5 4.5L19 7.5',
  bell: 'M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15zM10 20.5a2 2 0 0 0 4 0',
  down: 'M7 10l5 5 5-5',
  plus: 'M12 5v14M5 12h14',
  laptop: 'M4.5 5h15v10.5h-15zM2.5 18.5h19',
  app: 'M4 4h16v16H4zM9 12l2 2 4-4.5',
  key: 'M10.5 12.5L19 4M16 7l2.5 2.5M14 9l2 2M11.5 15a3.5 3.5 0 1 1-7 0 3.5 3.5 0 0 1 7 0z',
  wifi: 'M3 9.5a13 13 0 0 1 18 0M6 13a8.2 8.2 0 0 1 12 0M9 16.4a3.8 3.8 0 0 1 6 0M12 19.5h.01',
  print: 'M7 9V4h10v5M3.5 9h17v7.5h-17zM7 14h10v6H7z',
  more: 'M20.5 12a8.5 8.5 0 1 1-17 0 8.5 8.5 0 0 1 17 0zM8.5 12h.01M12 12h.01M15.5 12h.01',
  send: 'M12 19V5M6 11l6-6 6 6',
  lock: 'M5.5 10.5h13V20h-13zM8.5 10.5V8a3.5 3.5 0 0 1 7 0v2.5',
  search: 'M17 11a6 6 0 1 1-12 0 6 6 0 0 1 12 0zM20 20l-4.5-4.5',
  person: 'M15.5 9a3.5 3.5 0 1 1-7 0 3.5 3.5 0 0 1 7 0zM5.5 19.5a6.5 6.5 0 0 1 13 0',
  wrench:
    'M14.5 6.5a4 4 0 0 0 5 5L12 19a2.1 2.1 0 0 1-3-3l7.5-7.5M14.5 6.5L17 4a4 4 0 0 0-2.5 2.5z',
  logout: 'M9 4H4v16h5M14 7l5 5-5 5M19 12H9',
} as const;

export type IconName = keyof typeof paths;

@Component({
  selector: 'app-icon',
  template:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path [attr.d]="paths[name()]" /></svg>',
  styles:
    ':host{display:inline-flex;width:20px;height:20px;flex:none;vertical-align:middle}svg{width:100%;height:100%}',
  host: { 'aria-hidden': 'true' },
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly paths = paths;
}
