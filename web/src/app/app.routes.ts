import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { ShellComponent } from './shared/components/shell.component';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent),
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: () => inject(AuthService).homePath() },
      {
        path: 'athlete',
        canActivate: [roleGuard],
        data: { role: 'Athlete' },
        loadChildren: () =>
          import('./features/athlete/athlete.routes').then((m) => m.athleteRoutes),
      },
      {
        path: 'coach',
        canActivate: [roleGuard],
        data: { role: 'Coach' },
        loadChildren: () => import('./features/coach/coach.routes').then((m) => m.coachRoutes),
      },
      { path: '**', redirectTo: '' },
    ],
  },
  { path: '**', redirectTo: '' },
];
