import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Panel con borde. "suave" usa el verde muy claro para separar zonas. */
@Component({
  selector: 'app-tarjeta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.suave]': 'suave()' },
  template: `
    @if (titulo()) {
      <h2 class="titulo">{{ titulo() }}</h2>
    }
    <ng-content />
  `,
  styles: `
    :host {
      display: block;
      padding: 1.25rem;
      border: 1px solid var(--borde);
      border-radius: var(--radio-panel);
      background: var(--blanco);
    }
    :host(.suave) { background: var(--verde-claro); border-color: transparent; }
    .titulo { font-size: var(--t-l); margin-bottom: 0.75rem; }
  `,
})
export class Tarjeta {
  readonly titulo = input<string>('');
  readonly suave = input(false);
}
