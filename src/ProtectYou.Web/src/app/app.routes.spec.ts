import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { routes } from './app.routes';
import { ClaimCaseloadPageComponent } from './components/claims/claim-caseload-page/claim-caseload-page.component';
import { ClaimDetailsPageComponent } from './components/claims/claim-details-page/claim-details-page.component';
import { NotFoundPageComponent } from './components/not-found/not-found-page/not-found-page.component';

describe('app routes', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()]
    });
  });

  it('redirects the root URL to the caseload', async () => {
    const harness = await RouterTestingHarness.create();

    const page = await harness.navigateByUrl('/', ClaimCaseloadPageComponent);

    expect(page).toBeInstanceOf(ClaimCaseloadPageComponent);
    expect(TestBed.inject(Router).url).toBe('/claims');
  });

  it('loads claim details for /claims/:claimId', async () => {
    const harness = await RouterTestingHarness.create();

    const page = await harness.navigateByUrl('/claims/ca000000-0000-0000-0000-000000000001', ClaimDetailsPageComponent);

    expect(page).toBeInstanceOf(ClaimDetailsPageComponent);
  });

  it('loads the not-found page for an unknown URL', async () => {
    const harness = await RouterTestingHarness.create();

    const page = await harness.navigateByUrl('/no-such-page', NotFoundPageComponent);

    expect(page).toBeInstanceOf(NotFoundPageComponent);
    expect(TestBed.inject(Router).url).toBe('/no-such-page');
  });
});
