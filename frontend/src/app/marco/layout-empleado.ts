import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SECCIONES } from '../core/secciones';
import { Logo } from '../ui/logo';
import { SesionServicio } from '../core/sesion';
import { Confirmacion } from '../ui/confirmacion';
import { SelectorIdioma } from '../ui/selector-idioma';
import { T, t } from '../core/textos';

/** Marco de las áreas de trabajo (oficina, logística y reparto). */
@Component({
  selector: 'app-layout-empleado',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Logo, T, SelectorIdioma],
  template: `
    <a class="saltar" href="#contenido">{{ 'comun.saltar' | t }}</a>
    <header class="cabecera">
      <div class="contenedor barra">
        <a [routerLink]="sesion.inicioDe()" class="marca" [attr.aria-label]="'comun.ir_inicio_area' | t"><app-logo fondo="oscuro" /></a>
        <div class="usuario">
          <span class="nombre">{{ sesion.perfil()?.nombre }}
            @if (sesion.perfil()?.departamento; as d) { <span class="departamento">{{ d }}</span> }
          </span>
          <app-selector-idioma />
          <button type="button" class="boton boton-salir" (click)="salir()">{{ 'comun.cerrar_sesion' | t }}</button>
        </div>
      </div>
      @if (secciones().length) {
        <nav class="secciones" [attr.aria-label]="'empleado.secciones' | t">
          <ul class="contenedor">
            @for (s of secciones(); track s.ruta) {
              <li><a [routerLink]="s.ruta" routerLinkActive="activa" [routerLinkActiveOptions]="{ exact: s.ruta === '/admin' }"
                     ariaCurrentWhenActive="page">{{ s.texto | t }}</a></li>
            }
          </ul>
        </nav>
      }
    </header>
    <main id="contenido" tabindex="-1" class="contenedor">
      <router-outlet />
    </main>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100vh; }
    main { flex: 1; outline: none; padding-block: 2rem; }
    .saltar { position: absolute; left: -999px; top: 0.5rem; z-index: 10; padding: 0.5rem 1rem; background: var(--lima); color: var(--verde-oscuro); }
    .saltar:focus { left: 0.5rem; }
    .cabecera { background: var(--verde-oscuro); color: var(--blanco); }
    .barra { display: flex; align-items: center; justify-content: space-between; gap: 1rem; min-height: 4rem; }
    .marca { text-decoration: none; display: inline-flex; }
    .usuario { display: flex; align-items: center; gap: 1rem; }
    .nombre { font-weight: 700; display: grid; line-height: 1.2; }
    .departamento { font-weight: 400; font-size: var(--t-s); color: var(--verde-claro); }
    .boton-salir { background: transparent; color: var(--blanco); border-color: var(--verde-claro); }
    .boton-salir:hover { background: #164f3c; color: var(--blanco); }
    .secciones { background: #0b3024; border-top: 1px solid #1d5a45; }
    .secciones ul { list-style: none; margin: 0 auto; padding-block: 0; display: flex; gap: 0.25rem; overflow-x: auto; }
    .secciones a { display: flex; align-items: center; min-height: 44px; padding: 0 0.75rem; color: var(--blanco); text-decoration: none; white-space: nowrap; border-bottom: 3px solid transparent; }
    .secciones a:hover { background: #164f3c; }
    .secciones a.activa { border-bottom-color: var(--lima); font-weight: 700; }
    @media (max-width: 30rem) { .nombre { display: none; } }
  `,
})
export class LayoutEmpleado {
  protected readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly secciones = computed(() => SECCIONES.filter((s) => this.sesion.tienePermiso(s.permiso)));

  protected async salir(): Promise<void> {
    if (await this.confirmacion.preguntar({ titulo: t('comun.cerrar_sesion'), mensaje: t('comun.cerrar_sesion.pregunta'), confirmar: t('comun.cerrar_sesion') }))
      this.sesion.cerrar('/acceso');
  }
}
