import { ApplicationConfig, EnvironmentProviders, Provider, DEFAULT_CURRENCY_CODE, LOCALE_ID, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeEs from '@angular/common/locales/es';
import localeEn from '@angular/common/locales/en';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { PreloadAllModules, TitleStrategy, provideRouter, withComponentInputBinding, withInMemoryScrolling, withPreloading, Routes } from '@angular/router';
import { interceptorCache } from './core/cache';
import { interceptorSesion } from './core/interceptor';
import { interceptorActividad } from './ui/actividad';
import { TextosServicio, TituloTraducido } from './core/textos';

// Fechas e importes en el formato del idioma elegido (11/12/2026, 1.234,56 € en español)
registerLocaleData(localeEs);
registerLocaleData(localeEn);

/** Lo que comparten la web y la aplicación de logística; cada una pone sus rutas. */
export const configurar = (rutas: Routes, propios: (Provider | EnvironmentProviders)[] = []): ApplicationConfig => ({
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Las pantallas se descargan en segundo plano tras la primera: cambiar de pantalla no espera a la red
    provideRouter(rutas, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'top' }), withPreloading(PreloadAllModules)),
    { provide: TitleStrategy, useExisting: TituloTraducido },
    provideHttpClient(withInterceptors([interceptorCache, interceptorSesion, interceptorActividad])),
    { provide: LOCALE_ID, useFactory: () => inject(TextosServicio).idioma() },
    { provide: DEFAULT_CURRENCY_CODE, useValue: 'EUR' },
    // Los textos de las pantallas vienen de la base de datos: se cargan antes de enseñar nada
    provideAppInitializer(() => inject(TextosServicio).iniciar()),
    ...propios,
  ],
});
