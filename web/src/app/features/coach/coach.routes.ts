import { Routes } from '@angular/router';
import { AnalyticsComponent } from '../analytics/analytics.component';
import { AthletesComponent } from './athletes/athletes.component';
import { DriveComponent } from './drive/drive.component';
import { ImportComponent } from './imports/import.component';
import { SessionsComponent } from './sessions/sessions.component';

export const coachRoutes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'athletes' },
  { path: 'athletes', component: AthletesComponent },
  { path: 'athletes/:athleteId/import', component: ImportComponent },
  { path: 'athletes/:athleteId/drive', component: DriveComponent },
  { path: 'athletes/:athleteId/analytics', component: AnalyticsComponent },
  { path: 'sessions', component: SessionsComponent },
];
