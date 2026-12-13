import { Routes } from '@angular/router';

/** Routed pages are lazy-loaded; the page title is set from each route's `title`. */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    title: 'Claims Workbench | ProtectYou',
    loadComponent: () =>
      import('./components/home/home-page/home-page.component').then((m) => m.HomePageComponent)
  },
  {
    path: '**',
    title: 'Page not found | ProtectYou',
    loadComponent: () =>
      import('./components/not-found/not-found-page/not-found-page.component').then((m) => m.NotFoundPageComponent)
  }
];
