import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { t } from '../core/textos';

/** Tono de cada estado: acabado bien, en marcha, esperando o con un problema. */
const TONOS: Record<string, 'hecho' | 'marcha' | 'espera' | 'problema'> = {
  entregado: 'hecho', pagada: 'hecho', pagado: 'hecho', reembolsada: 'hecho', reembolsado: 'hecho',
  aprobada: 'hecho', aprobado: 'hecho', finalizada: 'hecho', respondida: 'hecho', resuelta: 'hecho', cerrada: 'hecho', recibida: 'hecho',
  enviado: 'marcha', en_reparto: 'marcha', en_punto_recogida: 'espera', en_curso: 'marcha', en_ruta: 'marcha', recogida: 'marcha',
  disponible: 'hecho', pocas: 'espera', pagado_en_parte: 'marcha', activo: 'hecho', enviada: 'marcha', cancelada: 'problema',
  cancelado: 'problema', devuelto: 'problema', vencida: 'problema', anulada: 'problema', fallido: 'problema', agotado: 'problema',
  rechazada: 'problema', rechazado: 'problema', correcto: 'hecho', error: 'problema', eliminado: 'problema',
  inactivo: 'problema', bloqueado: 'problema', provisional: 'espera', revocado: 'problema', taller: 'problema', baja: 'problema',
};

/** Texto de un estado de la base de datos (claves estado.*). Si no tiene texto, su nombre sin guiones. */
export function textoEstado(estado: string | null | undefined): string {
  if (!estado) return '';
  const clave = `estado.${estado}`;
  const texto = t(clave);
  return texto === clave ? estado.replaceAll('_', ' ') : texto;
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
