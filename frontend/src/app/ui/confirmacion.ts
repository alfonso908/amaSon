import {
  ChangeDetectionStrategy, Component, ElementRef, Injectable, effect, inject, signal, viewChild,
} from '@angular/core';
import { T } from '../core/textos';

export interface PreguntaConfirmacion {
  titulo: string;
  mensaje: string;
  /** Texto del botón que confirma; dice exactamente lo que pasa ("Cancelar pedido", "Enviar fuera"). */
  confirmar: string;
  /** Texto del botón que no hace nada. */
  volver?: string;
  /** Acción que no se puede deshacer o arriesgada: el aviso es más llamativo. */
  peligro?: boolean;
  /** Puntos que hay que leer antes de confirmar (por ejemplo, los destinatarios de fuera). */
  detalles?: string[];
}

/** Pide confirmación antes de las acciones que no se pueden deshacer. */
@Injectable({ providedIn: 'root' })
export class Confirmacion {
  readonly pregunta = signal<PreguntaConfirmacion | null>(null);
  private resolver?: (si: boolean) => void;

  preguntar(pregunta: PreguntaConfirmacion): Promise<boolean> {
    this.resolver?.(false);
    this.pregunta.set(pregunta);
    return new Promise((resolve) => (this.resolver = resolve));
  }

  responder(si: boolean): void {
    this.pregunta.set(null);
    this.resolver?.(si);
    this.resolver = undefined;
  }
}

/** Ventana de confirmación: se coloca una vez en la raíz de la aplicación. Usa <dialog>, que ya atrapa el foco. */
@Component({
  selector: 'app-ventana-confirmacion',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <dialog #dialogo [class.peligro]="p()?.peligro" aria-labelledby="confirmacion-titulo"
            aria-describedby="confirmacion-mensaje" (cancel)="confirmacion.responder(false)">
      @if (p(); as p) {
        <h2 id="confirmacion-titulo">{{ p.titulo }}</h2>
        <p id="confirmacion-mensaje">{{ p.mensaje }}</p>
        @if (p.detalles?.length) {
          <ul>
            @for (d of p.detalles; track d) {
              <li>{{ d }}</li>
            }
          </ul>
        }
        <div class="acciones">
          <button type="button" class="boton" (click)="confirmacion.responder(false)">{{ p.volver ?? ('comun.volver' | t) }}</button>
          <button type="button" class="boton" [class.boton--peligro]="p.peligro" [class.boton--oscuro]="!p.peligro"
                  (click)="confirmacion.responder(true)">{{ p.confirmar }}</button>
        </div>
      }
    </dialog>
  `,
  styles: `
    dialog {
      width: min(30rem, calc(100vw - 2rem));
      padding: 1.5rem;
      border: 1px solid var(--borde);
      border-radius: var(--radio-panel);
      color: var(--texto);
      box-shadow: 0 1rem 3rem rgba(15, 61, 46, 0.18);
    }
    dialog::backdrop { background: rgba(22, 36, 29, 0.45); }
    dialog.peligro { border-top: 6px solid var(--melocoton); }
    h2 { font-size: var(--t-xl); }
    ul { margin: 0 0 1rem; padding-left: 1.25rem; }
    .acciones { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 0.75rem; }
  `,
})
export class VentanaConfirmacion {
  protected readonly confirmacion = inject(Confirmacion);
  protected readonly p = this.confirmacion.pregunta;
  private readonly dialogo = viewChild.required<ElementRef<HTMLDialogElement>>('dialogo');

  constructor() {
    effect(() => {
      const d = this.dialogo().nativeElement;
      if (this.p() && !d.open) d.showModal();
      else if (!this.p() && d.open) d.close();
    });
  }
}
