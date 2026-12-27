import { Routes } from '@angular/router';
import { loggedIn, loggedOut } from './data/guards';
import { Shell } from './shell/shell';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./login/login-page').then((file) => file.LoginPage),
    canActivate: [loggedOut],
  },
  { path: '', component: Shell, canActivate: [loggedIn] },
  { path: '**', redirectTo: '' },
];
