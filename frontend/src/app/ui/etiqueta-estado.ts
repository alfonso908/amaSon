import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Todos los estados de la base de datos con su texto. Se usan igual en toda la aplicación. */
const TEXTOS: Record<string, string> = {
  // paquete
  en_preparacion: 'En preparación',
  enviado: 'Enviado',
  en_reparto: 'En reparto',
  en_punto_recogida: 'En el punto de recogida',
  entregado: 'Entregado',
  cancelado: 'Cancelado',
  devuelto: 'Devuelto',
  // pedido
  pendiente: 'Pendiente',
  en_curso: 'En curso',
  // factura
  pagada: 'Pagada',
  vencida: 'Vencida',
  anulada: 'Anulada',
  // pago
  pagado: 'Pagado',
  fallido: 'Fallido',
  reembolsado: 'Reembolsado',
  // devolución
  recogida: 'Recogida',
  recibida: 'Recibida',
  reembolsada: 'Reembolsada',
  // punto colaborador y contactos externos
  aprobada: 'Aprobada',
  rechazada: 'Rechazada',
  aprobado: 'Aprobado',
  rechazado: 'Rechazado',
  revocado: 'Revocado',
  // ruta
  planificada: 'Planificada',
  finalizada: 'Finalizada',
  // solicitud
  enviada: 'Enviada',
  respondida: 'Respondida',
  // vehículo
  disponible: 'Disponible',
  en_ruta: 'En ruta',
  taller: 'En el taller',
  baja: 'De baja',
  vacaciones: 'De vacaciones',
  // reclamación
  abierta: 'Abierta',
  resuelta: 'Resuelta',
  cerrada: 'Cerrada',
};

/** Tono de cada estado: acabado bien, en marcha, esperando o con un problema. */
const TONOS: Record<string, 'hecho' | 'marcha' | 'espera' | 'problema'> = {
  entregado: 'hecho', pagada: 'hecho', pagado: 'hecho', reembolsada: 'hecho', reembolsado: 'hecho',
  aprobada: 'hecho', aprobado: 'hecho', finalizada: 'hecho', respondida: 'hecho', resuelta: 'hecho', cerrada: 'hecho', recibida: 'hecho',
  enviado: 'marcha', en_reparto: 'marcha', en_punto_recogida: 'espera', en_curso: 'marcha', en_ruta: 'marcha', recogida: 'marcha',
  cancelado: 'problema', devuelto: 'problema', vencida: 'problema', anulada: 'problema', fallido: 'problema',
  rechazada: 'problema', rechazado: 'problema', revocado: 'problema', taller: 'problema', baja: 'problema',
};

export function textoEstado(estado: string | null | undefined): string {
  return estado ? (TEXTOS[estado] ?? estado.replaceAll('_', ' ')) : '';
}

/** Etiqueta de estado: siempre con texto, y una marca de forma distinta según el tono (no solo el color). */
@Component({
  selector: 'app-etiqueta-estado',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': '"tono-" + tono()' },
  template: `<span class="marca" aria-hidden="true"></span>{{ texto() }}`,
  styles: `
    :host {
      display: inline-flex; align-items: center; gap: 0.4rem;
      padding: 0.125rem 0.625rem; border-radius: 999px;
      font-size: var(--t-s); font-weight: 500; white-space: nowrap;
      border: 1px solid var(--borde); background: var(--blanco); color: var(--texto);
    }
    .marca { width: 0.5rem; height: 0.5rem; border: 2px solid var(--texto-secundario); border-radius: 50%; }
    :host(.tono-hecho) { background: var(--verde-oscuro); border-color: var(--verde-oscuro); color: var(--blanco); }
    :host(.tono-hecho) .marca { background: var(--lima); border-color: var(--lima); }
    :host(.tono-marcha) { background: var(--lima); border-color: var(--lima); color: var(--verde-oscuro); }
    :host(.tono-marcha) .marca { border-color: var(--verde-oscuro); border-top-color: transparent; }
    :host(.tono-problema) { background: var(--melocoton-suave); border-color: var(--melocoton); }
    :host(.tono-problema) .marca { border-radius: 1px; transform: rotate(45deg); border-color: var(--error); }
  `,
})
export class EtiquetaEstado {
  readonly estado = input.required<string>();
  protected readonly texto = computed(() => textoEstado(this.estado()));
  protected readonly tono = computed(() => TONOS[this.estado()] ?? 'espera');
}
