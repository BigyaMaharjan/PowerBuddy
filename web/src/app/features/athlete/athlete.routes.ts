import { Routes } from '@angular/router';
import { AnalyticsComponent } from '../analytics/analytics.component';
import { DashboardComponent } from './dashboard/dashboard.component';
import { DayComponent } from './workout/day.component';
import { SessionComponent } from './workout/session.component';
import { unsavedChangesGuard } from './workout/unsaved-changes.guard';

export const athleteRoutes: Routes = [
  { path: '', component: DashboardComponent },
  { path: 'days/:dayId', component: DayComponent },
  { path: 'analytics', component: AnalyticsComponent },
  {
    path: 'sessions/:sessionId',
    component: SessionComponent,
    canDeactivate: [unsavedChangesGuard],
  },
];
