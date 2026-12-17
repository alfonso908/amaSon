import { ChangeDetectionStrategy, Component, effect, input, output, signal } from '@angular/core';
import { Aviso } from './aviso';
import { T } from '../core/textos';

/**
 * Los cuatro estados de una pantalla: cargando, error, vacío y con datos.
 * Al volver a cargar (tras guardar, al filtrar) se queda lo que había mientras llega lo nuevo, sin parpadeos;
 * la rueda solo sale en la primera carga y si tarda más de 0,2 s.
 *   <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="lista().length === 0"
 *                     textoVacio="Todavía no tienes envíos." (reintentar)="cargar()">
 *     ...contenido con datos...
 *   </app-estado-vista>
 */
@Component({
  selector: 'app-estado-vista',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Aviso, T],
  template: `
    @if (cargando() && !listo()) {
      @if (rueda()) {
        <p class="cargando" role="status"><span class="rueda" aria-hidden="true"></span>{{ textoCargando() || ('comun.cargando' | t) }}</p>
      }
    } @else if (error() && !cargando()) {
      <app-aviso tipo="error" [titulo]="'comun.error_cargar' | t">
        <p>{{ error() }}</p>
        <button type="button" class="boton" (click)="reintentar.emit()">{{ 'comun.reintentar' | t }}</button>
      </app-aviso>
    } @else if (vacio()) {
      <div class="vacio">
        <p>{{ textoVacio() || ('comun.vacio' | t) }}</p>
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
  readonly textoCargando = input('');
  readonly textoVacio = input('');
  readonly reintentar = output<void>();

  /** Ya se ha enseñado algo (datos o vacío): las recargas no lo quitan. */
  protected readonly listo = signal(false);
  protected readonly rueda = signal(false);

  constructor() {
    effect(() => {
      if (!this.cargando() && !this.error()) this.listo.set(true);
    });
    effect((limpiar) => {
      if (!this.cargando()) return this.rueda.set(false);
      const espera = setTimeout(() => this.rueda.set(true), 200);
      limpiar(() => clearTimeout(espera));
    });
  }
}
