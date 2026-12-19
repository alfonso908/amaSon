import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { textoEstado } from './etiqueta-estado';
import { T, t } from '../core/textos';

export interface FaseHecha {
  estado: string;
  fecha: string;
  ciudad?: string | null;
}

const FASES = ['en_preparacion', 'enviado', 'en_reparto', 'entregado'];
// En un punto, el paquete espera allí hasta que lo recogen (v7: estado propio, distinto de entregado)
const FASES_PUNTO = ['en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida', 'entregado'];

/**
 * Barra de fases de un paquete, dibujada como una ruta con sus paradas (la misma idea que el logo).
 * Cada parada dice con texto si está hecha, cuándo y dónde. Un paquete cancelado o devuelto se marca aparte.
 */
@Component({
  selector: 'app-barra-fases',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, T],
  template: `
    <ol class="ruta" [attr.aria-label]="'comun.fases' | t: { resumen: resumen() }">
      @for (f of fases(); track f.estado) {
        <li class="parada" [class.hecha]="f.hecha" [class.actual]="f.actual">
          <span class="punto" aria-hidden="true"></span>
          <span class="nombre">{{ f.nombre }}</span>
          @if (f.fecha) {
            <span class="detalle">{{ f.fecha | date: ('formato.dia_hora' | t) }}@if (f.ciudad) {<br />{{ f.ciudad }}}</span>
          } @else if (!f.hecha) {
            <span class="detalle">{{ 'comun.fase.sin_fecha' | t }}</span>
          }
        </li>
      }
    </ol>
  `,
  styles: `
    .ruta { list-style: none; margin: 0; padding: 0; display: grid; grid-auto-columns: 1fr; grid-auto-flow: column; }
    .parada { position: relative; padding-top: 1.75rem; padding-right: 0.75rem; }
    /* El tramo de ruta que lleva a cada parada */
    .parada::before {
      content: ''; position: absolute; top: 0.5625rem; left: 0; right: 0;
      border-top: 4px dashed var(--borde);
    }
    .parada:first-child::before { left: 0.75rem; }
    .parada:last-child::before { right: calc(100% - 0.75rem); }
    .parada.hecha::before { border-top-style: solid; border-top-color: var(--verde-oscuro); }
    .punto {
      position: absolute; top: 0; left: 0; width: 1.5rem; height: 1.5rem; border-radius: 50%;
      background: var(--blanco); border: 4px solid var(--borde);
    }
    .hecha .punto { border-color: var(--verde-oscuro); background: var(--verde-oscuro); }
    .actual .punto { background: var(--lima); border-color: var(--verde-oscuro); box-shadow: 0 0 0 4px var(--verde-claro); }
    .nombre { display: block; font-weight: 700; }
    .parada:not(.hecha) .nombre { color: var(--texto-secundario); font-weight: 500; }
    .detalle { display: block; font-size: var(--t-s); color: var(--texto-secundario); }

    @media (max-width: 40rem) {
      .ruta { grid-auto-flow: row; }
      .parada { padding: 0 0 1.25rem 2.5rem; min-height: 3.5rem; }
      .parada::before { top: 0.75rem; bottom: 0; left: 0.5625rem; right: auto; border-top: 0; border-left: 4px dashed var(--borde); }
      .parada:first-child::before { left: 0.5625rem; }
      .parada:last-child::before { display: none; }
      .parada.hecha::before { border-left-style: solid; border-left-color: var(--verde-oscuro); }
    }
  `,
})
export class BarraFases {
  readonly eventos = input.required<FaseHecha[]>();
  readonly tipoEntrega = input<string>('domicilio');
  /** Otras paradas que no son las de un envío (las de una devolución). */
  readonly paradas = input<string[]>();

  protected readonly fases = computed(() => {
    const eventos = this.eventos();
    const fases = this.paradas() ?? (this.tipoEntrega() === 'punto_recogida' ? FASES_PUNTO : FASES);
    const ultimaFase = Math.max(...eventos.map((e) => fases.indexOf(e.estado)));
    return fases.map((estado, i) => {
      const evento = [...eventos].reverse().find((e) => e.estado === estado);
      return {
        estado,
        nombre: textoEstado(estado),
        hecha: i <= ultimaFase,
        actual: i === ultimaFase,
        fecha: evento?.fecha ?? null,
        ciudad: evento?.ciudad ?? null,
      };
    });
  });

  protected readonly resumen = computed(() =>
    this.fases().map((f) => `${f.nombre}: ${t(f.hecha ? 'comun.fase.hecha' : 'comun.fase.pendiente')}`).join(', '),
  );
}
