import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Aviso } from './aviso';

/**
 * Los cuatro estados de una pantalla: cargando, error, vacío y con datos.
 *   <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="lista().length === 0"
 *                     textoVacio="Todavía no tienes envíos." (reintentar)="cargar()">
 *     ...contenido con datos...
 *   </app-estado-vista>
 */
@Component({
  selector: 'app-estado-vista',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Aviso],
  template: `
    @if (cargando()) {
      <p class="cargando" role="status"><span class="rueda" aria-hidden="true"></span>{{ textoCargando() }}</p>
    } @else if (error()) {
      <app-aviso tipo="error" titulo="No se ha podido cargar">
        <p>{{ error() }}</p>
        <button type="button" class="boton" (click)="reintentar.emit()">Volver a intentarlo</button>
      </app-aviso>
    } @else if (vacio()) {
      <div class="vacio">
        <p>{{ textoVacio() }}</p>
        <ng-content select="[vacio]" />
      </div>
    } @else {
      <ng-content />
    }
  `,
  styles: `
    .cargando { display: flex; align-items: center; gap: 0.75rem; color: var(--texto-secundario); padding: 1.5rem 0; }
    .rueda {
      width: 1.25rem; height: 1.25rem; border-radius: 50%;
      border: 3px solid var(--borde); border-top-color: var(--verde-oscuro);
      animation: girar 0.8s linear infinite;
    }
    @keyframes girar { to { transform: rotate(360deg); } }
    .vacio { padding: 2rem 1.25rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .vacio p { margin-inline: auto; }
  `,
})
export class EstadoVista {
  readonly cargando = input(false);
  readonly error = input<string | null>(null);
  readonly vacio = input(false);
  readonly textoCargando = input('Cargando…');
  readonly textoVacio = input('No hay nada que mostrar.');
  readonly reintentar = output<void>();
}
