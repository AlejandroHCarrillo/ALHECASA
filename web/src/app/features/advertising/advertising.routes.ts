import { Routes } from '@angular/router';

export const ADVERTISING_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./advertisement-list/advertisement-list').then((m) => m.AdvertisementList),
  },
];
