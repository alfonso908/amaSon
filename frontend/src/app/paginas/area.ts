import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PanelServicio, cifrasDe } from '../core/panel';
import { categoriasVisibles, ubicar } from '../core/secciones';
import { SesionServicio } from '../core/sesion';
import { T } from '../core/textos';

/**
 * Resumen de una categoría (/area/ventas…): una tarjeta por cada sección que el usuario puede abrir,
 * con lo que tiene pendiente según el panel del día. El menú de la izquierda lo pone el marco.
 */
@Component({
  selector: 'app-area',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T],
  template: `
    @if (categoria(); as c) {
      <h1>{{ c.texto | t }}</h1>
      <p class="intro secundario">{{ c.descripcion | t }}</p>
      <ul class="secciones">
        @for (s of secciones(); track s.ruta) {
          <li>
            <a [routerLink]="s.ruta" class="seccion">
              <span class="seccion__nombre">{{ s.texto | t }}</span>
              <span class="secundario">{{ s.descripcion | t }}</span>
              @if (s.pendientes.length) {
                <span class="pendientes">
                  @for (p of s.pendientes; track p.texto) {
                    <span class="pendiente" [class.pendiente--aviso]="p.aviso && p.n > 0">{{ p.n }} · {{ p.texto | t }}</span>
                  }
                </span>
              }
              <span class="abrir" aria-hidden="true">{{ 'panel.abrir' | t }} →</span>
            </a>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    h1 { margin: 0 0 0.25rem; }
    .intro { margin: 0 0 1.5rem; }
    ul { list-style: none; margin: 0; padding: 0; }
    .secciones { display: grid; grid-template-columns: repeat(auto-fill, minmax(16rem, 1fr)); gap: 0.875rem; }
    .seccion { height: 100%; box-sizing: border-box; display: flex; flex-direction: column; gap: 0.375rem; padding: 1.25rem 1.375rem;
               background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); color: var(--texto); text-decoration: none; }
    .seccion:hover { border-color: var(--verde-oscuro); color: var(--texto); }
    .seccion__nombre { font-weight: 700; font-size: var(--t-xl); }
    .pendientes { display: flex; flex-wrap: wrap; gap: 0.375rem; }
    .pendiente { font-size: var(--t-s); font-weight: 700; padding: 0.125rem 0.625rem; border-radius: 999px; background: var(--verde-claro); color: var(--verde-oscuro); }
    .pendiente--aviso { background: var(--melocoton-suave); color: var(--error); }
    .abrir { margin-top: auto; padding-top: 0.25rem; color: var(--enlace); font-weight: 700; }
  `,
})
export class Area {
  /** El id de la categoría, desde la ruta (data). */
  readonly categoriaId = input.required<string>();
  private readonly sesion = inject(SesionServicio);
  private readonly panel = inject(PanelServicio);

  protected readonly categoria = computed(() =>
    categoriasVisibles((codigo) => this.sesion.tienePermiso(codigo)).find((c) => c.id === this.categoriaId()),
  );

  protected readonly secciones = computed(() => {
    const c = this.categoria();
    const panel = this.panel.datos();
    if (!c) return [];
    const cifras = panel ? cifrasDe(panel) : [];
    return c.secciones.map((s) => ({ ...s, pendientes: cifras.filter((x) => ubicar(x.ruta)?.seccion?.ruta === s.ruta) }));
  });

  constructor() {
    void this.panel.cargar(true);
  }
}
