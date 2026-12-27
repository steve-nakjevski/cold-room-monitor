import { Routes } from '@angular/router';
import { loggedIn, loggedOut } from './data/guards';
import { OverviewPage } from './overview/overview-page';
import { Shell } from './shell/shell';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./login/login-page').then((file) => file.LoginPage),
    canActivate: [loggedOut],
  },
  {
    path: '',
    component: Shell,
    canActivate: [loggedIn],
    children: [
      { path: '', component: OverviewPage },
      {
        path: 'rooms/:id',
        loadComponent: () => import('./room/room-page').then((file) => file.RoomPage),
      },
      {
        path: 'alarms',
        loadComponent: () => import('./alarms/alarms-page').then((file) => file.AlarmsPage),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
