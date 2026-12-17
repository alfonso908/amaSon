import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../../core/errores';
import { CategoriaTienda, PaginaProductos, ProductoTienda } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { EstadoVista } from '../../ui/estado-vista';
import { ilustracionDe } from '../../ui/ilustracion-producto';
import { TarjetaProducto } from '../tienda/tienda';

/**
 * Portada. Arriba, en una franja corta, lo que más se busca en una paquetería: dónde está mi paquete.
 * Justo debajo, lo más vendido, que se ve sin bajar la página.
 */
@Component({
  selector: 'app-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, EstadoVista, TarjetaProducto, T],
  template: `
    <section class="portada">
      <!-- Paquetes de fondo que se mueven a distinta velocidad al bajar (solo en pantallas anchas y sin «reducir movimiento») -->
      <div class="paquetes" aria-hidden="true">
        <img src="/ilustraciones/caja.svg" alt="" class="paquete paquete--lejos" width="200" height="200" />
        <img src="/ilustraciones/caja.svg" alt="" class="paquete paquete--medio" width="200" height="200" />
        <img src="/ilustraciones/caja.svg" alt="" class="paquete paquete--cerca" width="200" height="200" />
      </div>
      <div class="contenedor portada__dentro">
        <div class="seguir">
          <h1>{{ "inicio.titulo" | t }}</h1>
          <p class="entrada">{{ "inicio.entrada" | t }}</p>
        </div>
        <form class="buscador" (ngSubmit)="seguir()" role="search">
          <label for="numero-portada">{{ "inicio.numero" | t }}</label>
          <input id="numero-portada" name="numero" [(ngModel)]="numero" placeholder="AMS000000001"
                 autocapitalize="characters" spellcheck="false" autocomplete="off" />
          <button type="submit" class="boton boton--principal">{{ "inicio.seguir" | t }}</button>
          @if (aviso()) {
            <p class="aviso-campo" role="alert">{{ aviso() }}</p>
          }
        </form>
      </div>
    </section>

    <section class="contenedor bloque bloque--primero" aria-labelledby="titulo-destacados">
      <div class="bloque__cabecera">
        <h2 id="titulo-destacados">{{ "inicio.destacados" | t }}</h2>
        <a routerLink="/productos">{{ "inicio.ver_productos" | t }}</a>
      </div>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="productos().length === 0"
                        [textoVacio]="'inicio.sin_productos' | t" (reintentar)="cargar()">
        <ul class="productos">
          @for (p of productos(); track p.id) {
            <li><app-tarjeta-producto [producto]="p" /></li>
          }
        </ul>
      </app-estado-vista>
    </section>

    <section class="contenedor accesos" aria-labelledby="titulo-accesos">
      <h2 id="titulo-accesos" class="solo-lectores">{{ "inicio.accesos" | t }}</h2>
      <a routerLink="/puntos" class="acceso">
        <span class="acceso__titulo">{{ "inicio.punto.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.punto.texto" | t }}</span>
      </a>
      <a routerLink="/cuenta/pedidos" class="acceso">
        <span class="acceso__titulo">{{ "inicio.devolver.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.devolver.texto" | t }}</span>
      </a>
      <a routerLink="/registro" [queryParams]="{ tipo: 'empresa' }" class="acceso">
        <span class="acceso__titulo">{{ "inicio.empresas.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.empresas.texto" | t }}</span>
      </a>
    </section>

    @if (categorias().length) {
      <section class="contenedor bloque" aria-labelledby="titulo-categorias">
        <div class="bloque__cabecera"><h2 id="titulo-categorias">{{ "inicio.categorias" | t }}</h2></div>
        <!-- Acordeón: los paneles se solapan y se desplazan (transform) para abrir el que se señala -->
        <ul class="categorias" [class.acordeon]="acordeon()">
          @for (c of categorias(); track c.id; let i = $index) {
            <li [class.abierta]="i === abierta()" [class.apartada]="i > abierta()" [style]="panel(i)" (mouseenter)="abierta.set(i)" (focusin)="abierta.set(i)">
              <a routerLink="/productos" [queryParams]="{ categoria: c.id }" class="categoria">
                <span class="categoria__foto">
                  <img [src]="c.imagenUrl ?? dibujo(c)" [class.dibujo]="!c.imagenUrl" alt="" loading="lazy" />
                </span>
                <span class="categoria__pie">
                  <span class="categoria__nombre">{{ c.nombre }}</span>
                  <span>{{ (c.productos === 1 ? "productos.uno" : "productos.total") | t: { n: c.productos } }}</span>
                </span>
              </a>
            </li>
          }
        </ul>
      </section>
    }
  `,
  styles: `
    /* Franja corta: el seguimiento a mano y los productos visibles sin bajar */
    .portada { position: relative; overflow: hidden; background: var(--verde-oscuro); color: var(--blanco); }
    .paquetes { display: none; }
    .portada__dentro { position: relative; display: flex; flex-wrap: wrap; align-items: flex-end; gap: 1.25rem 2.5rem; padding-block: 2rem; }
    .seguir { flex: 1 1 22rem; }
    .seguir > * { margin: 0; }
    h1 { font-size: clamp(2rem, 3.6vw, 2.75rem); letter-spacing: -0.03em; line-height: 1.05; color: var(--blanco); }
    .entrada { margin-top: 0.5rem; color: var(--verde-claro); max-width: 46ch; }
    .buscador { flex: 1 1 24rem; display: flex; flex-wrap: wrap; align-items: flex-end; gap: 0.5rem 0.75rem; }
    .buscador label { flex: 1 1 100%; font-weight: 500; color: var(--verde-claro); }
    .buscador input { flex: 1 1 13rem; width: auto; min-width: 0; min-height: 3rem; border: 0; font-size: var(--t-l); font-weight: 500; letter-spacing: 0.04em; }
    .buscador .boton { flex: none; min-height: 3rem; }
    .portada :focus-visible { outline-color: var(--lima); }
    .aviso-campo { flex: 1 1 100%; margin: 0; color: var(--melocoton); font-weight: 700; }

    .accesos { display: grid; grid-template-columns: repeat(3, 1fr); gap: 0 2.5rem; margin-top: 3.5rem; }
    .acceso { display: grid; gap: 0.375rem; align-content: start; padding: 1.625rem 0; border-bottom: 2px solid var(--verde-oscuro); color: var(--texto); text-decoration: none; }
    .acceso:hover .acceso__titulo { text-decoration: underline; }
    .acceso__titulo { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    .acceso__texto { color: var(--texto-secundario); }

    .bloque { margin-top: 3.5rem; }
    .bloque--primero { margin-top: 1.75rem; }
    .bloque__cabecera { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.5rem 1.5rem; margin-bottom: 1.5rem; }
    .bloque h2 { margin: 0; font-size: clamp(1.625rem, 3vw, 2.125rem); letter-spacing: -0.02em; color: var(--verde-oscuro); }
    .productos, .categorias { list-style: none; padding: 0; margin: 0; display: grid; gap: 2rem 1.5rem; grid-template-columns: repeat(4, minmax(0, 1fr)); }
    .productos li, .categorias li { display: grid; }
    .categorias { gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr)); }
    .categoria { position: relative; display: grid; overflow: hidden; border-radius: var(--radio-panel); background: var(--verde-claro); color: var(--blanco); text-decoration: none; }
    .categoria__foto { display: block; aspect-ratio: 4 / 3; overflow: hidden; }
    .categoria__foto img { display: block; width: 100%; height: 100%; object-fit: cover; }
    .categoria__foto img.dibujo { object-fit: contain; padding: 1rem; }
    /* Placa lisa bajo el texto: se lee igual sea cual sea la foto */
    .categoria__pie { position: absolute; left: 0.75rem; bottom: 0.75rem; display: grid; gap: 0.125rem; max-width: calc(100% - 1.5rem); padding: 0.5rem 0.75rem; border-radius: var(--radio-control); background: var(--verde-oscuro); }
    .categoria__nombre { font-size: var(--t-l); font-weight: 700; }
    .categoria:hover .categoria__nombre, .categoria:focus-visible .categoria__nombre { text-decoration: underline; }

    /* En pantallas anchas, acordeón. Cada panel mide lo que el abierto y los de su derecha lo tapan;
       al abrir uno, los de su derecha se apartan. Solo se anima transform. */
    @media (min-width: 48.01rem) {
      .paquetes { display: block; position: absolute; inset: 0; pointer-events: none; }
      .paquete { position: absolute; height: auto; transform: translate3d(0, calc(var(--bajada, 0) * var(--k) * 1px), 0) rotate(var(--giro)); will-change: transform; }
      .paquete--lejos { --k: -0.12; --giro: -8deg; width: 5rem; right: 16%; top: -2.25rem; opacity: 0.22; }
      .paquete--medio { --k: -0.3; --giro: 6deg; width: 7rem; right: 7%; bottom: -3.25rem; opacity: 0.3; }
      .paquete--cerca { --k: -0.55; --giro: -4deg; width: 9.5rem; right: -3.5rem; top: -1.5rem; opacity: 0.4; }

      .categorias.acordeon { display: block; position: relative; height: 22rem; overflow: hidden; border-radius: var(--radio-panel); }
      .acordeon li { position: absolute; top: 0; bottom: 0; left: var(--izquierda); width: var(--ancho); z-index: var(--capa); display: block; transition: transform 450ms cubic-bezier(0.2, 0.7, 0.2, 1); }
      .acordeon li.apartada { transform: translateX(var(--hueco)); }
      .acordeon .categoria { height: 100%; box-shadow: -6px 0 0 var(--blanco); }
      .acordeon .categoria__foto { position: absolute; inset: 0; aspect-ratio: auto; }
      .acordeon .categoria__pie { max-width: calc(var(--tira) - 1.5rem); }
      .acordeon .categoria__foto img { transform: translateX(var(--centrar)); transition: transform 450ms cubic-bezier(0.2, 0.7, 0.2, 1); }
      .acordeon li.abierta .categoria__foto img { transform: none; }
    }
    @media (prefers-reduced-motion: reduce) {
      .paquetes { display: none; }
      .acordeon li, .acordeon .categoria__foto img { transition: none; }
    }

    @media (max-width: 62rem) {
      .productos { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    }
    @media (max-width: 48rem) {
      .portada__dentro { padding-block: 1.5rem; }
      .buscador .boton { flex: 1 1 100%; }
      .accesos { grid-template-columns: minmax(0, 1fr); margin-top: 0.5rem; }
      .acceso { padding: 1.125rem 0; }
      .bloque { margin-top: 3.25rem; }
      .productos { gap: 1.75rem 0.875rem; }
      .categorias { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.75rem; }
      .categorias li:last-child:nth-child(odd) { grid-column: 1 / -1; }
      .categorias li:last-child:nth-child(odd) .categoria__foto { aspect-ratio: 8 / 3; }
      .categoria { grid-template-rows: auto 1fr; }
      .categoria__pie { position: static; max-width: none; border-radius: 0; }
    }
  `,
})
export class Inicio {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected numero = '';
  protected readonly aviso = signal<string | null>(null);
  protected readonly productos = signal<ProductoTienda[]>([]);
  protected readonly categorias = signal<CategoriaTienda[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  /** Panel abierto del acordeón de categorías. */
  protected readonly abierta = signal(0);
  /** Con más de seis no caben las tiras cerradas: entonces van en cuadrícula. */
  protected readonly acordeon = computed(() => this.categorias().length > 1 && this.categorias().length <= 6);

  constructor() {
    this.paralaje();
    this.cargar();
    // Las categorías son un atajo: si fallan, la portada sigue valiendo sin ellas
    this.http.get<CategoriaTienda[]>('/api/tienda/categorias').subscribe({ next: (c) => this.categorias.set(c), error: () => undefined });
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<PaginaProductos>('/api/tienda/productos', { params: { orden: 'vendidos' } }).subscribe({
      next: (p) => {
        this.productos.set(p.productos.slice(0, 4));
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  /**
   * Sitio de cada panel, en % del acordeón: el abierto mide el 40 % y los cerrados se reparten el resto.
   * --hueco (translateX) va en % del propio panel; --centrar enseña el centro de la foto en la tira cerrada.
   */
  protected panel(i: number): Record<string, string> {
    const n = this.categorias().length;
    const abierto = 40;
    const cerrado = (100 - abierto) / (n - 1);
    const hueco = ((abierto - cerrado) / abierto) * 100;
    // Solo variables: el CSS las usa en pantallas anchas y en móvil queda la cuadrícula
    return {
      '--izquierda': i * cerrado + '%',
      '--ancho': abierto + '%',
      '--capa': String(i + 1),
      '--hueco': hueco + '%',
      '--centrar': -hueco / 2 + '%',
      '--tira': (cerrado / abierto) * 100 + '%',
    };
  }

  /** Paralaje de la portada: pasa lo que se ha bajado a CSS una vez por fotograma, y solo mientras la franja se ve. */
  private paralaje(): void {
    if (typeof window === 'undefined' || matchMedia('(prefers-reduced-motion: reduce), (max-width: 48rem)').matches) return;
    const host = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    let pendiente = false;
    const mover = () => {
      pendiente = false;
      host.style.setProperty('--bajada', String(Math.min(window.scrollY, 400)));
    };
    const alBajar = () => {
      if (!pendiente && window.scrollY < 600) {
        pendiente = true;
        requestAnimationFrame(mover);
      }
    };
    window.addEventListener('scroll', alBajar, { passive: true });
    inject(DestroyRef).onDestroy(() => window.removeEventListener('scroll', alBajar));
  }

  /** Un producto típico de cada categoría; las que no conocemos llevan la caja. */
  protected dibujo(c: CategoriaTienda): string {
    const tipico: Record<string, string> = { Electrónica: 'auriculares', Papelería: 'cuadernos', Hogar: 'lámpara', Deporte: 'botella', Moda: 'gorra' };
    return ilustracionDe(tipico[c.nombre] ?? c.nombre);
  }

  protected seguir(): void {
    const n = this.numero.trim().toUpperCase();
    if (!n) {
      this.aviso.set(t('inicio.falta_numero'));
      return;
    }
    this.aviso.set(null);
    void this.router.navigate(['/seguimiento', n]);
  }
}
