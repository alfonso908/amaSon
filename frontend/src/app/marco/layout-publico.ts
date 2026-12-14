import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { Logo } from '../ui/logo';
import { CarritoServicio } from '../core/carrito';
import { SesionServicio } from '../core/sesion';

interface Enlace {
  ruta: string;
  texto: string;
  exacto?: boolean;
}

/** Marco de la web pública y del área del cliente, con el menú común. */
@Component({
  selector: 'app-layout-publico',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Logo],
  template: `
    <a class="saltar" href="#contenido">Saltar al contenido</a>
    <header class="cabecera">
      <div class="contenedor barra">
        <a routerLink="/" class="marca" aria-label="amaSón, ir al inicio"><app-logo /></a>

        <button type="button" class="boton boton--texto boton-menu" [attr.aria-expanded]="menuAbierto()"
                aria-controls="menu-principal" (click)="menuAbierto.set(!menuAbierto())">
          {{ menuAbierto() ? 'Cerrar' : 'Menú' }}
        </button>

        <nav id="menu-principal" class="menu" [class.abierto]="menuAbierto()" aria-label="Principal">
          <ul class="secciones">
            @for (e of secciones; track e.ruta) {
              <li><a [routerLink]="e.ruta" routerLinkActive="activo" [routerLinkActiveOptions]="{ exact: !!e.exacto }"
                     ariaCurrentWhenActive="page">{{ e.texto }}</a></li>
            }
          </ul>
          <ul class="utilidades">
            <li><a routerLink="/carrito" routerLinkActive="activo" ariaCurrentWhenActive="page">Carrito{{ carrito.unidades() ? ' (' + carrito.unidades() + ')' : '' }}</a></li>
            <li>
              <a class="cuenta" [routerLink]="sesion.conSesion() ? sesion.inicioDe() : '/acceso'"
                 routerLinkActive="activo" ariaCurrentWhenActive="page">
                {{ sesion.esEmpleado() ? 'Mi área' : 'Mi cuenta' }}
              </a>
            </li>
          </ul>
        </nav>
      </div>
    </header>

    <main id="contenido" tabindex="-1">
      <router-outlet />
    </main>

    <footer class="pie">
      <div class="contenedor pie__contenido">
        <app-logo fondo="oscuro" [tamano]="32" />
        <ul>
          <li><a routerLink="/seguimiento">Seguir un envío</a></li>
          <li><a routerLink="/puntos">Puntos de recogida</a></li>
          <li><a routerLink="/contacto">Contacto</a></li>
          <li><a routerLink="/sobre-nosotros">Sobre nosotros</a></li>
          <li><a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">Quiero ser punto de recogida</a></li>
          <li><a routerLink="/privacidad">Política de privacidad</a></li>
          <li><a routerLink="/terminos">Términos y condiciones</a></li>
        </ul>
        <p class="pequeno">amaSón · Paquetería y tienda</p>
      </div>
    </footer>
  `,
  styles: `
    :host { display: flex; flex-direction: column; min-height: 100vh; }
    main { flex: 1; outline: none; }
    .saltar { position: absolute; left: -999px; top: 0.5rem; z-index: 10; padding: 0.5rem 1rem; background: var(--lima); color: var(--verde-oscuro); }
    .saltar:focus { left: 0.5rem; }

    .cabecera { border-bottom: 1px solid var(--borde); background: var(--blanco); position: sticky; top: 0; z-index: 5; }
    .barra { display: flex; align-items: center; gap: 1.5rem; min-height: 4.5rem; }
    .marca { text-decoration: none; display: inline-flex; }
    .menu { display: flex; align-items: center; justify-content: space-between; flex: 1; gap: 1rem; }
    .menu ul { list-style: none; margin: 0; padding: 0; display: flex; gap: 0.25rem; }
    .menu a {
      display: inline-flex; align-items: center; min-height: 44px; padding: 0 0.625rem;
      border-radius: var(--radio-control); color: var(--texto); text-decoration: none; font-weight: 500; white-space: nowrap;
    }
    .menu a:hover { background: var(--verde-claro); }
    .menu a.activo { color: var(--verde-oscuro); font-weight: 700; box-shadow: inset 0 -3px 0 var(--lima); }
    .menu .cuenta { border: 1px solid var(--verde-oscuro); }
    .boton-menu { display: none; margin-left: auto; }

    @media (max-width: 75rem) {
      .boton-menu { display: inline-flex; }
      .menu {
        display: none; position: absolute; top: 100%; left: 0; right: 0;
        flex-direction: column; align-items: stretch; padding: 0.75rem 1.25rem 1.25rem;
        background: var(--blanco); border-bottom: 1px solid var(--borde);
      }
      .menu.abierto { display: flex; }
      .menu ul { flex-direction: column; }
      .menu a { width: 100%; }
      .utilidades { border-top: 1px solid var(--borde); padding-top: 0.75rem !important; }
    }

    .pie { background: var(--verde-oscuro); color: var(--verde-claro); margin-top: 4rem; }
    .pie__contenido { display: grid; gap: 1.25rem; padding-block: 2.5rem; }
    .pie ul { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 0.5rem 1.5rem; }
    .pie a { color: var(--blanco); display: inline-flex; min-height: 44px; align-items: center; }
    .pie a:hover { color: var(--lima); }
    .pie p { margin: 0; color: var(--verde-claro); }
  `,
})
export class LayoutPublico {
  protected readonly sesion = inject(SesionServicio);
  protected readonly carrito = inject(CarritoServicio);
  protected readonly menuAbierto = signal(false);
  protected readonly secciones: Enlace[] = [
    { ruta: '/', texto: 'Inicio', exacto: true },
    { ruta: '/productos', texto: 'Productos' },
    { ruta: '/seguimiento', texto: 'Seguimiento' },
    { ruta: '/puntos', texto: 'Puntos de recogida' },
    { ruta: '/contacto', texto: 'Contacto' },
    { ruta: '/sobre-nosotros', texto: 'Sobre nosotros' },
  ];

  constructor() {
    inject(Router).events.pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => this.menuAbierto.set(false));
  }
}
