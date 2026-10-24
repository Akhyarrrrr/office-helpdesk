import { Component, input } from '@angular/core';

const paths = {
  tickets: 'M4 5h16v5a2 2 0 0 0 0 4v5H4v-5a2 2 0 0 0 0-4V5Zm11 0v3m0 3v2m0 3v3',
  plus: 'M12 5v14M5 12h14',
  user: 'M20 21v-2a6 6 0 0 0-6-6h-4a6 6 0 0 0-6 6v2M12 9a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7Z',
  arrow: 'M5 12h14m-6-6 6 6-6 6',
  back: 'M19 12H5m6-6-6 6 6 6',
  search: 'M21 21l-5-5M10.5 17a6.5 6.5 0 1 0 0-13 6.5 6.5 0 0 0 0 13Z',
  filter: 'M4 6h16M7 12h10M10 18h4',
  check: 'm5 12 4 4L19 6',
  clock: 'M12 8v5l3 2m6-3a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
  chat: 'M21 11.5a8.5 8.5 0 0 1-8.5 8.5H4l1.5-4A8.5 8.5 0 1 1 21 11.5ZM8 10h8m-8 4h5',
  refresh: 'M20 7v5h-5M4 17v-5h5m10.5-4a8 8 0 0 0-13-3m-2 11a8 8 0 0 0 13 3',
  printer: 'M7 8V3h10v5M7 17H4V8h16v9h-3M7 14h10v7H7v-7Zm9-3h1',
  network: 'M3 8a14 14 0 0 1 18 0M6 12a9 9 0 0 1 12 0m-9 4a4 4 0 0 1 6 0m-3 4h.01',
  application: 'M4 4h16v16H4V4Zm0 5h16M8 6.5h.01M11 6.5h.01M9 13l-2 2 2 2m6-4 2 2-2 2',
  info: 'M12 11v6m0-10h.01m9 5a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
  logout: 'M9 4H4v16h5m5-13 5 5-5 5m-5-5h10',
  chevron: 'm9 5 7 7-7 7',
  mail: 'M3 5h18v14H3V5Zm0 1 9 7 9-7',
  lock: 'M6 10h12v11H6V10Zm3 0V6a3 3 0 0 1 6 0v4m-3 5v2',
} as const;

@Component({
  selector: 'app-icon',
  template:
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path [attr.d]="paths[name()]" /></svg>',
  styles:
    ':host{display:inline-flex;width:1.25rem;height:1.25rem;flex:none;vertical-align:middle}svg{width:100%;height:100%}',
  host: { 'aria-hidden': 'true' },
})
export class Icon {
  readonly name = input.required<keyof typeof paths>();
  protected readonly paths = paths;
}
