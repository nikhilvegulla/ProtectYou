import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from './app.routes';
import { HomePageComponent } from './components/home/home-page/home-page.component';
import { NotFoundPageComponent } from './components/not-found/not-found-page/not-found-page.component';

describe('app routes', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter(routes)] });
  });

  it('loads the home page for the root URL', async () => {
    const harness = await RouterTestingHarness.create();

    const page = await harness.navigateByUrl('/', HomePageComponent);

    expect(page).toBeInstanceOf(HomePageComponent);
  });

  it('loads the not-found page for an unknown URL', async () => {
    const harness = await RouterTestingHarness.create();

    const page = await harness.navigateByUrl('/no-such-page', NotFoundPageComponent);

    expect(page).toBeInstanceOf(NotFoundPageComponent);
    expect(TestBed.inject(Router).url).toBe('/no-such-page');
  });
});
