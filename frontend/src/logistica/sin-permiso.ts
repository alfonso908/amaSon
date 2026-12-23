import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SesionServicio } from '../app/core/sesion';
import { T } from '../app/core/textos';

@Component({
  selector: 'app-sin-permiso',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <main class="contenedor">
      <h1>{{ 'logistica_app.sin_permiso' | t }}</h1>
      <p>{{ 'logistica_app.sin_permiso.texto' | t }}</p>
      <button type="button" class="boton boton--principal" (click)="sesion.cerrar('/acceso')">{{ 'logistica_app.otra_cuenta' | t }}</button>
    </main>
  `,
  styles: `main { padding-block: 3rem; }`,
})
export class SinPermiso {
  protected readonly sesion = inject(SesionServicio);
}
