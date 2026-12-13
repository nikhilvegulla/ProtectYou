import { Routes } from '@angular/router';

/** Routed pages are lazy-loaded; the page title is set from each route's `title`. */
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'claims' },
  {
    path: 'claims',
    title: 'Caseload | ProtectYou Claims Workbench',
    loadComponent: () =>
      import('./components/claims/claim-caseload-page/claim-caseload-page.component').then(
        (m) => m.ClaimCaseloadPageComponent
      )
  },
  {
    path: 'claims/:claimId',
    title: 'Claim details | ProtectYou Claims Workbench',
    loadComponent: () =>
      import('./components/claims/claim-details-page/claim-details-page.component').then(
        (m) => m.ClaimDetailsPageComponent
      )
  },
  {
    path: '**',
    title: 'Page not found | ProtectYou Claims Workbench',
    loadComponent: () =>
      import('./components/not-found/not-found-page/not-found-page.component').then((m) => m.NotFoundPageComponent)
  }
];
