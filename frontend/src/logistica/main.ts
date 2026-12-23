import { bootstrapApplication } from '@angular/platform-browser';
import { configurar } from '../app/configurar';
import { App } from '../app/app';
import { INICIO } from '../app/core/sesion';
import { rutasLogistica } from './rutas';

/** Aplicación propia de logística: otra entrada, con su acceso y su menú. Comparte con la web los componentes y la API. */
bootstrapApplication(App, configurar(rutasLogistica, [{ provide: INICIO, useValue: '/' }]))
  .catch((err) => console.error(err));
