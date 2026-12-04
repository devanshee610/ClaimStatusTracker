import { Routes } from '@angular/router';
import { AdjusterPortal } from './adjuster/adjuster-portal';
import { CustomerTracker } from './customer/customer-tracker';

// Maps a URL to the screen shown inside <router-outlet>.
export const routes: Routes = [
  { path: '', redirectTo: 'adjuster', pathMatch: 'full' },
  { path: 'adjuster', component: AdjusterPortal },
  { path: 'track', component: CustomerTracker },
];
