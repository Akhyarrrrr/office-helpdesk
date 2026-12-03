import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, TitleStrategy } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { PageTitleStrategy } from './page-title';

@Component({ template: '' })
class Blank {}

describe('PageTitleStrategy', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: '', component: Blank },
          { path: 'requests', title: 'My requests', component: Blank },
        ]),
        { provide: TitleStrategy, useClass: PageTitleStrategy },
      ],
    });
  });

  it('suffixes the page title with the app name', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/requests');
    expect(TestBed.inject(Title).getTitle()).toBe('My requests · Office Helpdesk');
  });

  it('uses the bare app name for a page without a title', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/');
    expect(TestBed.inject(Title).getTitle()).toBe('Office Helpdesk');
  });
});
