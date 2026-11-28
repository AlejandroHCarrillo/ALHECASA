import { Routes } from '@angular/router';

export const SITE_SETTINGS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () => import('./site-settings-page/site-settings-page').then((m) => m.SiteSettingsPage),
  },
];
