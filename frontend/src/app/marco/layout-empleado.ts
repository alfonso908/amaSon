import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { PanelServicio } from '../core/panel';
import { cadaSegundos } from '../core/refresco';
import { categoriasVisibles, rutaCategoria, ubicar } from '../core/secciones';
import { Logo } from '../ui/logo';
import { SesionServicio } from '../core/sesion';
import { Confirmacion } from '../ui/confirmacion';
import { SelectorIdioma } from '../ui/selector-idioma';
import { T, t } from '../core/textos';

/**
 * Marco de las áreas de trabajo (oficina, logística y reparto). Arriba, lo que se usa a diario (buscar, alertas,
 * correo y documentos) y las categorías que el usuario puede abrir; a la izquierda, las secciones de la categoría
 * en la que está.
 */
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
          @if (puede('panel')) {
            <a routerLink="/admin/buscar" routerLinkActive="activo" ariaCurrentWhenActive="page" class="icono"
               [attr.aria-label]="'admin.buscar' | t" [attr.title]="'admin.buscar' | t">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
            </a>
            <a routerLink="/admin/alertas" routerLinkActive="activo" ariaCurrentWhenActive="page" class="icono"
               [attr.aria-label]="alertas() ? ('empleado.alertas_sin_leer' | t: { n: alertas() }) : ('admin.alertas.titulo' | t)" [attr.title]="'admin.alertas.titulo' | t">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"/><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0"/></svg>
              @if (alertas()) { <span class="contador" aria-hidden="true">{{ alertas() }}</span> }
            </a>
          }
          @if (puede('correo')) {
            <a routerLink="/correo" routerLinkActive="activo" ariaCurrentWhenActive="page" class="icono"
               [attr.aria-label]="correos() ? ('empleado.correos_sin_leer' | t: { n: correos() }) : ('correo.titulo' | t)" [attr.title]="'correo.titulo' | t">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="2"/><path d="m3 7 9 6 9-6"/></svg>
              @if (correos()) { <span class="contador" aria-hidden="true">{{ correos() }}</span> }
            </a>
          }
          @if (puede('documentos')) {
            <a routerLink="/admin/documentos" routerLinkActive="activo" ariaCurrentWhenActive="page" class="icono"
               [attr.aria-label]="'oficina.documentos.titulo' | t" [attr.title]="'oficina.documentos.titulo' | t">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" aria-hidden="true"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></svg>
            </a>
          }
          <app-selector-idioma />
          <a routerLink="/empleado" routerLinkActive="activo" ariaCurrentWhenActive="page" class="nombre" [attr.title]="'titulo.cuenta' | t">
            {{ sesion.perfil()?.nombre }}
            @if (sesion.perfil()?.departamento; as d) { <span class="departamento">{{ d }}</span> }
          </a>
          <button type="button" class="boton boton-salir" (click)="salir()">
            <svg class="salir__icono" width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5"/><path d="M21 12H9"/></svg>
            <span class="salir__texto">{{ 'comun.cerrar_sesion' | t }}</span>
          </button>
        </div>
      </div>
      @if (categorias().length) {
        <nav class="categorias" [attr.aria-label]="'empleado.categorias' | t">
          <ul class="contenedor">
            @if (puede('panel')) {
              <li><a routerLink="/admin" [class.activa]="enInicio()" [attr.aria-current]="enInicio() ? 'page' : null">{{ 'empleado.inicio' | t }}</a></li>
            }
            @for (c of categorias(); track c.id) {
              <li><a [routerLink]="ruta(c)" [class.activa]="lugar()?.categoria?.id === c.id"
                     [attr.aria-current]="lugar()?.categoria?.id === c.id ? 'true' : null">{{ c.texto | t }}</a></li>
            }
          </ul>
        </nav>
      }
    </header>
    <div class="contenedor cuerpo" [class.cuerpo--lateral]="categoriaActual()">
      @if (categoriaActual(); as c) {
        <nav class="lateral" [attr.aria-label]="'empleado.secciones_de' | t: { categoria: (c.texto | t) }">
          <p class="lateral__titulo">{{ c.texto | t }}</p>
          <ul>
            <li><a [routerLink]="ruta(c)" [class.activa]="!lugar()?.seccion" [attr.aria-current]="!lugar()?.seccion ? 'page' : null">{{ 'empleado.resumen' | t }}</a></li>
            @for (s of c.secciones; track s.ruta) {
              <li><a [routerLink]="s.ruta" [class.activa]="lugar()?.seccion?.ruta === s.ruta"
                     [attr.aria-current]="lugar()?.seccion?.ruta === s.ruta ? 'true' : null">{{ s.texto | t }}</a></li>
            }
          </ul>
        </nav>
      }
      <main id="contenido" tabindex="-1">
        <router-outlet />
      </main>
    </div>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100vh; background: var(--verde-claro); }
    .saltar { position: absolute; left: -999px; top: 0.5rem; z-index: 10; padding: 0.5rem 1rem; background: var(--lima); color: var(--verde-oscuro); }
    .saltar:focus { left: 0.5rem; }
    .cabecera { background: var(--verde-oscuro); color: var(--blanco); }
    .barra { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem 1rem; min-height: 4rem; }
    .marca { text-decoration: none; display: inline-flex; }
    .usuario { display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem 0.5rem; }
    .icono { position: relative; display: inline-flex; align-items: center; justify-content: center; width: 44px; height: 44px;
             border-radius: var(--radio-control); color: var(--blanco); }
    .icono:hover, .icono.activo { background: #164f3c; color: var(--blanco); }
    .contador { position: absolute; top: 3px; right: 1px; min-width: 18px; height: 18px; padding: 0 4px; border-radius: 9px; box-sizing: border-box;
                display: flex; align-items: center; justify-content: center; background: var(--lima); color: var(--verde-oscuro);
                font-size: 0.75rem; font-weight: 700; line-height: 1; }
    .nombre { display: grid; line-height: 1.2; min-height: 44px; align-content: center; padding: 0 0.625rem; border-radius: var(--radio-control);
              color: var(--blanco); font-weight: 700; text-decoration: none; }
    .nombre:hover, .nombre.activo { background: #164f3c; color: var(--blanco); }
    .departamento { font-weight: 400; font-size: var(--t-s); color: var(--verde-claro); }
    .boton-salir { background: transparent; color: var(--blanco); border-color: var(--verde-claro); }
    .boton-salir:hover { background: #164f3c; color: var(--blanco); }
    .categorias { background: #0b3024; border-top: 1px solid #1d5a45; }
    .categorias ul { list-style: none; margin: 0 auto; padding-block: 0; display: flex; gap: 0.25rem; overflow-x: auto; }
    .categorias a { display: flex; align-items: center; min-height: 48px; padding: 0 1rem; color: var(--blanco); text-decoration: none;
                    white-space: nowrap; border-bottom: 4px solid transparent; }
    .categorias a:hover { background: #164f3c; }
    .categorias a.activa { border-bottom-color: var(--lima); font-weight: 700; background: #164f3c; }
    .cuerpo { flex: 1; width: 100%; box-sizing: border-box; padding-block: 2rem; }
    .cuerpo--lateral { display: flex; flex-wrap: wrap; gap: 2rem; align-items: start; }
    main { outline: none; }
    .cuerpo--lateral main { flex: 999 1 35rem; min-width: 0; }
    .lateral { flex: 1 1 14rem; max-width: 100%; box-sizing: border-box; background: var(--blanco); border: 1px solid var(--borde);
               border-radius: var(--radio-panel); padding: 0.75rem; }
    .lateral__titulo { margin: 0.25rem 0.75rem 0.5rem; font-size: var(--t-xs); font-weight: 700; color: var(--texto-secundario);
                       text-transform: uppercase; letter-spacing: 0.06em; }
    .lateral ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.125rem; }
    .lateral a { display: flex; align-items: center; min-height: 44px; padding: 0 0.75rem; border-radius: var(--radio-control);
                 color: var(--texto); text-decoration: none; }
    .lateral a:hover { background: var(--borde); color: var(--texto); }
    .lateral a.activa { background: var(--verde-oscuro); color: var(--blanco); font-weight: 700; }
    @media (min-width: 60rem) { .lateral { flex: 0 0 15rem; } }
    /* En el móvil, las secciones van en una fila que se desliza, para no empujar la pantalla hacia abajo */
    @media (max-width: 59.99rem) {
      .cuerpo--lateral { gap: 1.25rem; }
      .lateral { flex-basis: 100%; background: none; border: 0; padding: 0; }
      .lateral__titulo { display: none; }
      .lateral ul { display: flex; gap: 0.5rem; overflow-x: auto; padding-bottom: 0.25rem; }
      .lateral a { white-space: nowrap; background: var(--blanco); border: 1px solid var(--borde); }
    }
    @media (max-width: 30rem) { .nombre { display: none; } }
    .salir__icono { display: none; }
    /* Móvil: arriba el logo y salir; debajo los accesos, en una sola fila */
    @media (max-width: 40rem) {
      .barra { gap: 0.25rem; padding-block: 0.375rem; }
      .usuario { display: contents; }
      .marca { flex: 1 1 calc(100% - 3.5rem); order: 0; }
      .boton-salir { order: 1; width: 44px; min-width: 44px; padding: 0; justify-content: center; }
      .salir__icono { display: block; }
      .salir__texto { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
      .icono, .nombre, app-selector-idioma { order: 2; }
      app-selector-idioma { margin-left: auto; }
    }
  `,
})
export class LayoutEmpleado {
  protected readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  private readonly panel = inject(PanelServicio);
  private readonly router = inject(Router);

  private readonly url = toSignal(
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)),
    { initialValue: this.router.url },
  );

  protected readonly categorias = computed(() => categoriasVisibles((codigo) => this.sesion.tienePermiso(codigo)));
  /** La categoría y la sección de la pantalla abierta, entre las que el usuario puede ver. */
  protected readonly lugar = computed(() => ubicar(this.url(), this.categorias()));
  protected readonly categoriaActual = computed(() => this.lugar()?.categoria ?? null);
  protected readonly enInicio = computed(() => this.url().split(/[?#]/)[0] === '/admin');

  protected readonly alertas = computed(() => this.panel.datos()?.alertasSinLeer ?? 0);
  protected readonly correos = computed(() => this.panel.datos()?.correosSinLeer ?? 0);

  protected readonly ruta = rutaCategoria;

  constructor() {
    // Los contadores de la barra se ponen al día solos cada minuto y al cambiar de pantalla (como mucho cada 30 segundos)
    cadaSegundos(60, () => void this.panel.cargar(true));
    effect(() => {
      this.url();
      untracked(() => void this.panel.cargar(true));
    });
  }

  protected puede(codigo: string): boolean {
    return this.sesion.tienePermiso(codigo);
  }

  protected async salir(): Promise<void> {
    if (await this.confirmacion.preguntar({ titulo: t('comun.cerrar_sesion'), mensaje: t('comun.cerrar_sesion.pregunta'), confirmar: t('comun.cerrar_sesion') }))
      this.sesion.cerrar('/acceso');
  }
}
