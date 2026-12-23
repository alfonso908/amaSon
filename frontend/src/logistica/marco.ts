import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SesionServicio } from '../app/core/sesion';
import { T, t } from '../app/core/textos';
import { Confirmacion } from '../app/ui/confirmacion';
import { Logo } from '../app/ui/logo';
import { SelectorIdioma } from '../app/ui/selector-idioma';

/** El marco de la aplicación de logística: un solo menú, siempre a la vista, con el orden en que se trabaja. */
@Component({
  selector: 'app-marco-logistica',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Logo, SelectorIdioma, T],
  template: `
    <a class="saltar" href="#contenido">{{ 'comun.saltar' | t }}</a>
    <header>
      <div class="contenedor barra">
        <a routerLink="/" class="marca" [attr.aria-label]="'logistica_app.ir_hoy' | t"><app-logo fondo="oscuro" /><span>{{ 'logistica_app.titulo' | t }}</span></a>
        <div class="usuario">
          <app-selector-idioma />
          <span class="nombre">{{ sesion.perfil()?.nombre }}</span>
          <button type="button" class="boton salir" (click)="salir()">{{ 'comun.cerrar_sesion' | t }}</button>
        </div>
      </div>
      <nav [attr.aria-label]="'comun.menu.principal' | t">
        <ul class="contenedor">
          <li><a routerLink="/" routerLinkActive="activa" [routerLinkActiveOptions]="{ exact: true }" ariaCurrentWhenActive="page">{{ 'logistica_app.hoy' | t }}</a></li>
          <li><a routerLink="/envios" routerLinkActive="activa" ariaCurrentWhenActive="page">{{ 'logistica_app.envios' | t }}</a></li>
          <li><a routerLink="/rutas" routerLinkActive="activa" ariaCurrentWhenActive="page">{{ 'logistica_app.rutas' | t }}</a></li>
          <li><a routerLink="/mapa" routerLinkActive="activa" ariaCurrentWhenActive="page">{{ 'logistica_app.mapa' | t }}</a></li>
          <li><a routerLink="/devoluciones" routerLinkActive="activa" ariaCurrentWhenActive="page">{{ 'devoluciones.titulo' | t }}</a></li>
          @for (a of altas; track a.ruta) {
            @if (sesion.tienePermiso(a.permiso)) {
              <li><a [routerLink]="a.ruta" routerLinkActive="activa" ariaCurrentWhenActive="page">{{ a.texto | t }}</a></li>
            }
          }
        </ul>
      </nav>
    </header>
    <main id="contenido" class="contenedor" tabindex="-1"><router-outlet /></main>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100vh; background: var(--verde-claro); --ancho-max: 1280px; }
    .saltar { position: absolute; left: -999px; top: 0.5rem; z-index: 10; padding: 0.5rem 1rem; background: var(--lima); color: var(--verde-oscuro); }
    .saltar:focus { left: 0.5rem; }
    header { background: var(--verde-oscuro); color: var(--blanco); }
    .barra { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem 1rem; min-height: 4rem; }
    .marca { display: inline-flex; align-items: center; gap: 0.75rem; min-height: 44px; color: var(--blanco); text-decoration: none; font-weight: 700; font-size: var(--t-l); }
    .marca span { padding-left: 0.75rem; border-left: 1px solid var(--verde-claro); }
    .usuario { display: flex; align-items: center; gap: 0.75rem; }
    .nombre { font-weight: 700; }
    .salir { background: transparent; color: var(--blanco); border-color: var(--verde-claro); }
    .salir:hover { background: #164f3c; color: var(--blanco); }
    nav { background: #0b3024; border-top: 1px solid #1d5a45; }
    ul { list-style: none; margin: 0 auto; padding-block: 0; display: flex; gap: 0.25rem; overflow-x: auto; }
    nav a { display: flex; align-items: center; min-height: 48px; padding: 0 1rem; color: var(--blanco); text-decoration: none; white-space: nowrap; border-bottom: 4px solid transparent; }
    nav a:hover { background: #164f3c; color: var(--blanco); }
    nav a.activa { border-bottom-color: var(--lima); font-weight: 700; }
    main { flex: 1; width: 100%; padding-block: 1.5rem 3rem; outline: none; }
    /* En el móvil el menú ocupa varias filas: siempre se ven todas las opciones */
    @media (max-width: 60rem) { ul { flex-wrap: wrap; } }
    @media (max-width: 40rem) { .nombre { display: none; } nav a { padding: 0 0.625rem; min-height: 44px; } }
  `,
})
export class Marco {
  protected readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly altas = [
    { ruta: '/altas/repartidores', texto: 'repartidores.titulo', permiso: 'repartidores' },
    { ruta: '/altas/furgonetas', texto: 'logistica_app.furgonetas', permiso: 'vehiculos' },
    { ruta: '/altas/puntos', texto: 'comun.menu.puntos', permiso: 'puntos' },
  ];

  protected async salir(): Promise<void> {
    if (await this.confirmacion.preguntar({ titulo: t('comun.cerrar_sesion'), mensaje: t('comun.cerrar_sesion.pregunta'), confirmar: t('comun.cerrar_sesion') }))
      this.sesion.cerrar('/acceso');
  }
}
