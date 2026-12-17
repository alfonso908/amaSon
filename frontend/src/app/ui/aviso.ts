import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, inject, input } from '@angular/core';

export type TipoAviso = 'info' | 'exito' | 'alerta' | 'error';

/**
 * Aviso con texto: la información no depende solo del color. Errores y alertas se anuncian al lector de pantalla.
 * El de hecho y el de error, que responden a lo que acaba de hacer el usuario, se traen a la vista si no se ven.
 */
@Component({
  selector: 'app-aviso',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"aviso aviso--" + tipo()',
    '[attr.role]': 'tipo() === "error" || tipo() === "alerta" ? "alert" : "status"',
  },
  template: `
    @if (titulo()) {
      <p class="titulo">{{ titulo() }}</p>
    }
    <div class="cuerpo"><ng-content /></div>
  `,
  styles: `
    :host {
      display: block;
      padding: 0.875rem 1rem;
      border-radius: var(--radio-control);
      border: 1px solid var(--borde);
      border-left-width: 5px;
      background: var(--blanco);
    }
    :host(.aviso--info) { border-left-color: var(--enlace); background: var(--verde-claro); }
    :host(.aviso--exito) { border-left-color: var(--verde-oscuro); background: var(--verde-claro); }
    :host(.aviso--alerta) { border-color: var(--melocoton); background: var(--melocoton-suave); }
    :host(.aviso--error) { border-color: var(--melocoton); border-left-color: var(--error); background: var(--melocoton-suave); }
    :host(.aviso--exito), :host(.aviso--error) { animation: aparecer 0.2s ease-out; }
    @keyframes aparecer { from { opacity: 0; transform: translateY(-4px); } }
    @media (prefers-reduced-motion: reduce) { :host(.aviso--exito), :host(.aviso--error) { animation: none; } }
    .titulo { font-weight: 700; margin: 0 0 0.25rem; }
    .cuerpo ::ng-deep p:last-child { margin-bottom: 0; }
  `,
})
export class Aviso {
  readonly tipo = input<TipoAviso>('info');
  readonly titulo = input<string>('');

  constructor() {
    const el = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => {
      if (this.tipo() !== 'exito' && this.tipo() !== 'error') return;
      const caja = el.getBoundingClientRect();
      if (caja.top >= 0 && caja.bottom <= innerHeight) return;
      const quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;
      el.scrollIntoView({ block: 'center', behavior: quieto ? 'auto' : 'smooth' });
    });
  }
}
