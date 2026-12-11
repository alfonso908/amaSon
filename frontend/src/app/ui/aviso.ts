import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export type TipoAviso = 'info' | 'exito' | 'alerta' | 'error';

/** Aviso con texto: la información no depende solo del color. Errores y alertas se anuncian al lector de pantalla. */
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
    .titulo { font-weight: 700; margin: 0 0 0.25rem; }
    .cuerpo ::ng-deep p:last-child { margin-bottom: 0; }
  `,
})
export class Aviso {
  readonly tipo = input<TipoAviso>('info');
  readonly titulo = input<string>('');
}
