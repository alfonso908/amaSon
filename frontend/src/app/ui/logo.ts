import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * Logo de amaSón: una S con forma de ruta que acaba en un punto (el paquete localizado),
 * dentro de un cuadrado verde oscuro. En fondo oscuro, el cuadrado lleva un borde claro para no perderse.
 */
@Component({
  selector: 'app-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg [attr.width]="tamano()" [attr.height]="tamano()" viewBox="0 0 48 48" aria-hidden="true" focusable="false">
      <rect x="1" y="1" width="46" height="46" rx="11" fill="#0F3D2E"
            [attr.stroke]="fondo() === 'oscuro' ? '#F3F6EF' : '#0F3D2E'" stroke-width="2" />
      <path d="M14 36H26a6 6 0 0 0 0-12H22a6 6 0 0 1 0-12H34" fill="none" stroke="#F3F6EF"
            stroke-width="4" stroke-linecap="round" stroke-linejoin="round" />
      <circle cx="34" cy="12" r="4" fill="#C8F04B" />
    </svg>
    @if (conNombre()) {
      <span class="nombre" [class.nombre--oscuro]="fondo() === 'oscuro'">amaSón</span>
    } @else {
      <span class="solo-lectores">amaSón</span>
    }
  `,
  styles: `
    :host { display: inline-flex; align-items: center; gap: 0.5rem; }
    svg { flex: none; display: block; }
    .nombre { font-weight: 700; font-size: 1.375rem; letter-spacing: -0.02em; color: var(--verde-oscuro); }
    .nombre--oscuro { color: var(--blanco); }
  `,
})
export class Logo {
  readonly fondo = input<'claro' | 'oscuro'>('claro');
  readonly conNombre = input(true);
  readonly tamano = input(36);
}
