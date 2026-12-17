import { CanDeactivateFn } from '@angular/router';

// Interface the guard needs, so it does not depend on a specific screen.
export interface HasUnsavedChanges {
  hasUnsavedChanges(): boolean;
}

// Asks before leaving a workout that has edited sets not yet saved (spec 11.2).
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) =>
  !component.hasUnsavedChanges() ||
  confirm('You have sets that are not saved. Leave and lose them?');
