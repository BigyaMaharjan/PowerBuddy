import { Routes } from '@angular/router';
import { DashboardComponent } from './dashboard/dashboard.component';
import { DayComponent } from './workout/day.component';
import { SessionComponent } from './workout/session.component';
import { unsavedChangesGuard } from './workout/unsaved-changes.guard';

export const athleteRoutes: Routes = [
  { path: '', component: DashboardComponent },
  { path: 'days/:dayId', component: DayComponent },
  {
    path: 'sessions/:sessionId',
    component: SessionComponent,
    canDeactivate: [unsavedChangesGuard],
  },
];
