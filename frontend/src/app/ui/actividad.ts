import { HttpInterceptorFn } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, Injectable, effect, inject, signal } from '@angular/core';
import { finalize } from 'rxjs';
import { T } from '../core/textos';

/** Cuántos cambios (POST, PUT, DELETE) están esperando a la API. */
@Injectable({ providedIn: 'root' })
export class Actividad {
  readonly pendientes = signal(0);
}

/** Cuenta los cambios que se mandan a la API, para avisar de que siguen en marcha. Las lecturas no cuentan. */
export const interceptorActividad: HttpInterceptorFn = (req, next) => {
  if (req.method === 'GET' || !req.url.startsWith('/api/')) return next(req);
  const actividad = inject(Actividad);
  actividad.pendientes.update((n) => n + 1);
  return next(req).pipe(finalize(() => actividad.pendientes.update((n) => n - 1)));
};

/**
 * Aviso abajo de la pantalla mientras se guarda algo: sale si tarda más de 0,3 s (antes sería un parpadeo)
 * y, si pasa de 8 s, explica que sigue en marcha. Solo refleja peticiones reales.
 */
@Component({
  selector: 'app-actividad',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <div class="actividad" role="status" aria-live="polite">
      @if (visible()) {
        <div class="actividad__caja">
          <span class="actividad__barra" aria-hidden="true"></span>
          {{ (lento() ? 'comun.actividad.lento' : 'comun.actividad.guardando') | t }}
        </div>
      }
    </div>
  `,
  styles: `
    .actividad { position: fixed; left: 1rem; bottom: 1rem; z-index: 50; }
    .actividad__caja {
      display: grid; gap: 0.5rem; min-width: 14rem; max-width: 22rem; padding: 0.75rem 1rem;
      background: var(--verde-oscuro); color: var(--blanco); border-radius: var(--radio-control); font-weight: 500;
    }
    .actividad__barra { display: block; height: 4px; border-radius: 2px; background: var(--lima); transform-origin: left; animation: avanzar 1.2s ease-in-out infinite; }
    @keyframes avanzar { 0% { transform: scaleX(0.1); } 50% { transform: scaleX(0.9); } 100% { transform: scaleX(0.1); } }
    @media (prefers-reduced-motion: reduce) { .actividad__barra { animation: none; } }
  `,
})
export class AvisoActividad {
  private readonly actividad = inject(Actividad);
  protected readonly visible = signal(false);
  protected readonly lento = signal(false);

  constructor() {
    effect((limpiar) => {
      if (this.actividad.pendientes() === 0) {
        this.visible.set(false);
        this.lento.set(false);
        return;
      }
      const corto = setTimeout(() => this.visible.set(true), 300);
      const largo = setTimeout(() => this.lento.set(true), 8000);
      limpiar(() => {
        clearTimeout(corto);
        clearTimeout(largo);
      });
    });
  }
}
