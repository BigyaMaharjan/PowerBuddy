import { Routes } from '@angular/router';
import { AthletesComponent } from './athletes/athletes.component';
import { ImportComponent } from './imports/import.component';
import { SessionsComponent } from './sessions/sessions.component';

export const coachRoutes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'athletes' },
  { path: 'athletes', component: AthletesComponent },
  { path: 'athletes/:athleteId/import', component: ImportComponent },
  { path: 'sessions', component: SessionsComponent },
];
