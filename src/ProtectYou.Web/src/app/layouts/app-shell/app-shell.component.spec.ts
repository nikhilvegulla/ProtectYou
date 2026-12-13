import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { AppShellComponent } from './app-shell.component';

describe('AppShellComponent', () => {
  let element: HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AppShellComponent],
      providers: [provideRouter([])]
    }).compileComponents();

    const fixture = TestBed.createComponent(AppShellComponent);
    fixture.detectChanges();
    element = fixture.nativeElement;
  });

  it('has header, labelled navigation and main landmarks', () => {
    expect(element.querySelector('header')).not.toBeNull();
    expect(element.querySelector('nav')?.getAttribute('aria-label')).toBe('Main');
    expect(element.querySelector('main#main-content')).not.toBeNull();
  });

  it('starts with a skip link to the main content', () => {
    const skipLink = element.querySelector('a');

    expect(skipLink?.textContent?.trim()).toBe('Skip to main content');
    expect(skipLink?.getAttribute('href')).toBe('#main-content');
  });

  it('hosts the routed page inside main', () => {
    expect(element.querySelector('main router-outlet')).not.toBeNull();
  });
});
