import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideServiceWorker } from '@angular/service-worker';
import { routes } from './app.routes';
import { AuthService } from './core/auth/auth.service';
import { authErrorInterceptor } from './core/interceptors/auth-error.interceptor';
import { csrfInterceptor } from './core/interceptors/csrf.interceptor';
import { IndexedDbOutboxStore, OUTBOX_STORE } from './core/offline/outbox.store';
import { OutboxService } from './core/offline/outbox.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([csrfInterceptor, authErrorInterceptor])),
    { provide: OUTBOX_STORE, useFactory: () => new IndexedDbOutboxStore() },
    // Load the signed-in user before the first navigation, so guards can decide synchronously.
    // The outbox starts alongside it: queued sets from an earlier visit are sent once the user is known.
    provideAppInitializer(() => {
      inject(OutboxService).start();
      return inject(AuthService).restore();
    }),
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
  ],
};
