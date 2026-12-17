import { ApplicationConfig, DEFAULT_CURRENCY_CODE, LOCALE_ID, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeEs from '@angular/common/locales/es';
import localeEn from '@angular/common/locales/en';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { TitleStrategy, provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { routes } from './app.routes';
import { interceptorSesion } from './core/interceptor';
import { interceptorActividad } from './ui/actividad';
import { TextosServicio, TituloTraducido } from './core/textos';

// Fechas e importes en el formato del idioma elegido (11/12/2026, 1.234,56 € en español)
registerLocaleData(localeEs);
registerLocaleData(localeEn);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'top' })),
    { provide: TitleStrategy, useExisting: TituloTraducido },
    provideHttpClient(withInterceptors([interceptorSesion, interceptorActividad])),
    { provide: LOCALE_ID, useFactory: () => inject(TextosServicio).idioma() },
    { provide: DEFAULT_CURRENCY_CODE, useValue: 'EUR' },
    // Los textos de las pantallas vienen de la base de datos: se cargan antes de enseñar nada
    provideAppInitializer(() => inject(TextosServicio).cargar()),
  ],
};
