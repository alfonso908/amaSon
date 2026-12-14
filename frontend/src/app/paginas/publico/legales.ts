import { ChangeDetectionStrategy, Component, ViewEncapsulation } from '@angular/core';
import { T } from '../../core/textos';

/**
 * Páginas legales. Cada una es un texto de la base de datos (privacidad.contenido, terminos.contenido) en HTML sencillo,
 * que Angular sanea al mostrarlo. Los datos entre [corchetes] están pendientes de completar o de confirmar.
 * Sin encapsulación: los estilos tienen que llegar al HTML que viene de la base de datos (van bajo .legal).
 */
const ESTILOS = `
  .legal { padding-block: 2.5rem; max-width: 48rem; }
  .legal h1 { margin: 0 0 0.5rem; }
  .legal h2 { margin: 2.5rem 0 0.75rem; font-size: var(--t-xl); }
  .legal h3 { margin: 1.5rem 0 0.375rem; font-size: var(--t-l); }
  .legal ul { margin: 0 0 1em; padding-left: 1.25rem; display: grid; gap: 0.375rem; max-width: 68ch; }
  .legal .tabla { margin-bottom: 1em; }
  .legal .formulario-desistimiento { margin: 0; padding: 1.25rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--verde-claro); }
  .legal .formulario-desistimiento p:last-child { margin: 0; }
`;

@Component({
  selector: 'app-privacidad',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  imports: [T],
  template: `<article class="contenedor legal" [innerHTML]="'privacidad.contenido' | t"></article>`,
  styles: ESTILOS,
})
export class Privacidad {}

@Component({
  selector: 'app-terminos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  imports: [T],
  template: `<article class="contenedor legal" [innerHTML]="'terminos.contenido' | t"></article>`,
  styles: ESTILOS,
})
export class Terminos {}
