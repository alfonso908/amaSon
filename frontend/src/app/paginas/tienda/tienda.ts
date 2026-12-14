import { HttpClient, HttpParams } from '@angular/common/http';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { CarritoServicio, MAXIMO_POR_LINEA } from '../../core/carrito';
import { mensajeDeError } from '../../core/errores';
import { CarritoVista, CategoriaTienda, FichaProducto as Ficha, LineaCarritoVista, PaginaProductos, ProductoTienda, TipoEntrega } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';

/** Imagen del producto o, si no tiene (o no carga), un hueco con su inicial. */
@Component({
  selector: 'app-imagen-producto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span class="inicial" aria-hidden="true">{{ nombre().charAt(0) }}</span>
    @if (url() && !rota()) {
      <img [src]="url()" [alt]="texto() ?? nombre()" loading="lazy" (error)="rota.set(true)" />
    }
  `,
  styles: `
    :host { position: relative; display: grid; place-items: center; aspect-ratio: 4 / 3; background: var(--verde-claro); border-radius: var(--radio-control); overflow: hidden; }
    .inicial { font-size: 3rem; font-weight: 700; color: var(--verde-oscuro); opacity: 0.35; }
    img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
  `,
})
export class ImagenProducto {
  readonly url = input<string | null>(null);
  readonly nombre = input('');
  readonly texto = input<string | null>(null);
  protected readonly rota = signal(false);
}

/** Producto en una rejilla: imagen, nombre, precio, valoración, disponibilidad y botón de añadir. */
@Component({
  selector: 'app-tarjeta-producto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CurrencyPipe, DecimalPipe, T, EtiquetaEstado, ImagenProducto],
  template: `
    @let p = producto();
    <a [routerLink]="['/productos', p.id]" class="enlace" [attr.aria-label]="p.nombre">
      <app-imagen-producto [url]="p.imagenUrl" [nombre]="p.nombre" />
    </a>
    <a [routerLink]="['/productos', p.id]" class="nombre">{{ p.nombre }}</a>
    <span class="precio">{{ p.precioConIva | currency }}</span>
    <span class="pequeno secundario">
      @if (p.valoracion !== null) {
        {{ 'producto.valoracion' | t: { nota: (p.valoracion | number: '1.1-1') } }} · {{ (p.resenas === 1 ? 'producto.resena' : 'producto.resenas') | t: { n: p.resenas } }}
      } @else {
        {{ 'producto.sin_resenas' | t }}
      }
    </span>
    @if (p.disponibilidad !== 'disponible') {
      <app-etiqueta-estado [estado]="p.disponibilidad" />
    }
    <button type="button" class="boton boton--principal" [disabled]="p.disponibilidad === 'agotado' || anadiendo()" (click)="anadir()">
      {{ (anadiendo() ? 'producto.anadiendo' : 'producto.anadir') | t }}
    </button>
    <span class="estado" role="status">
      @if (hecho()) {<a routerLink="/carrito">{{ 'producto.anadido' | t }}</a>}
      @if (error(); as e) {<span class="error">{{ e }}</span>}
    </span>
  `,
  styles: `
    :host { display: grid; gap: 0.375rem; align-content: start; padding-top: 1rem; border-top: 2px solid var(--verde-oscuro); }
    .enlace { display: block; margin-bottom: 0.375rem; text-decoration: none; }
    .nombre { font-weight: 700; color: var(--texto); font-size: var(--t-l); }
    .precio { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    app-etiqueta-estado { justify-self: start; }
    .boton { margin-top: 0.375rem; }
    .estado { font-size: var(--t-s); min-height: 1.25rem; }
    .error { color: var(--error); font-weight: 500; }
  `,
})
export class TarjetaProducto {
  readonly producto = input.required<ProductoTienda>();
  private readonly carrito = inject(CarritoServicio);
  protected readonly anadiendo = signal(false);
  protected readonly hecho = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async anadir(): Promise<void> {
    this.anadiendo.set(true);
    this.hecho.set(false);
    this.error.set(null);
    try {
      await this.carrito.anadir(this.producto().id, 1);
      this.hecho.set(true);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.anadiendo.set(false);
    }
  }
}

const ORDENES = ['', 'precio_asc', 'precio_desc', 'valoracion', 'vendidos'] as const;

/** Catálogo con búsqueda, categorías, precio, solo disponibles, orden y páginas. Los filtros van en la dirección. */
@Component({
  selector: 'app-productos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, T, EstadoVista, TarjetaProducto],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'productos.titulo' | t }}</h1>

      <form class="buscar" role="search" (ngSubmit)="aplicar({ q: texto || null })">
        <label for="buscar-producto" class="solo-lectores">{{ 'productos.buscar' | t }}</label>
        <input id="buscar-producto" name="q" type="search" [(ngModel)]="texto" [placeholder]="'productos.buscar' | t" />
        <button type="submit" class="boton boton--oscuro">{{ 'comun.buscar' | t }}</button>
      </form>

      <div class="rejilla">
        <aside class="filtros" [attr.aria-label]="'productos.filtros' | t">
          <nav [attr.aria-label]="'productos.categorias' | t">
            <h2>{{ 'productos.categorias' | t }}</h2>
            <ul>
              <li><a routerLink="/productos" [queryParams]="{ categoria: null, pagina: null }" queryParamsHandling="merge"
                     [class.activa]="!idCategoria()" [attr.aria-current]="!idCategoria() ? 'page' : null">{{ 'productos.todas' | t }}</a></li>
              @for (c of categorias(); track c.id) {
                <li><a routerLink="/productos" [queryParams]="{ categoria: c.id, pagina: null }" queryParamsHandling="merge"
                       [class.activa]="idCategoria() === c.id" [attr.aria-current]="idCategoria() === c.id ? 'page' : null">
                  {{ c.nombre }} <span class="secundario">({{ c.productos }})</span></a></li>
              }
            </ul>
          </nav>

          <form class="precio" (ngSubmit)="aplicar({ min: minimo ?? null, max: maximo ?? null })">
            <fieldset>
              <legend>{{ 'productos.precio' | t }}</legend>
              <div class="precio__campos">
                <label>{{ 'productos.desde' | t }}<input name="min" type="number" min="0" step="1" inputmode="decimal" [(ngModel)]="minimo" /></label>
                <label>{{ 'productos.hasta' | t }}<input name="max" type="number" min="0" step="1" inputmode="decimal" [(ngModel)]="maximo" /></label>
              </div>
              <button type="submit" class="boton">{{ 'productos.aplicar' | t }}</button>
            </fieldset>
          </form>

          <label class="casilla">
            <input type="checkbox" [checked]="disponibles() === 'true'" (change)="aplicar({ disponibles: $any($event.target).checked ? 'true' : null })" />
            {{ 'productos.solo_disponibles' | t }}
          </label>
        </aside>

        <section class="resultados" aria-labelledby="titulo-resultados">
          <div class="barra">
            <h2 id="titulo-resultados" class="pequeno secundario" aria-live="polite">
              @if (pagina(); as p) { {{ (p.total === 1 ? 'productos.uno' : 'productos.total') | t: { n: p.total } }} }
            </h2>
            <label class="orden">{{ 'productos.ordenar' | t }}
              <select [ngModel]="orden() ?? ''" (ngModelChange)="aplicar({ orden: $event || null })">
                @for (o of ordenes; track o) {
                  <option [value]="o">{{ 'productos.orden.' + (o || 'nombre') | t }}</option>
                }
              </select>
            </label>
          </div>

          <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="pagina()?.productos?.length === 0"
                            [textoVacio]="'productos.vacio' | t" (reintentar)="cargar()">
            <a vacio routerLink="/productos" class="boton">{{ 'productos.quitar_filtros' | t }}</a>
            <ul class="productos">
              @for (p of pagina()?.productos; track p.id) {
                <li><app-tarjeta-producto [producto]="p" /></li>
              }
            </ul>
            @if (paginas() > 1) {
              <nav class="paginas" [attr.aria-label]="'productos.paginas' | t">
                <button type="button" class="boton" [disabled]="actual() <= 1" (click)="aplicar({ pagina: actual() - 1 })">{{ 'productos.anterior' | t }}</button>
                <span>{{ 'productos.pagina' | t: { n: actual(), total: paginas() } }}</span>
                <button type="button" class="boton" [disabled]="actual() >= paginas()" (click)="aplicar({ pagina: actual() + 1 })">{{ 'productos.siguiente' | t }}</button>
              </nav>
            }
          </app-estado-vista>
        </section>
      </div>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; gap: 1.5rem; }
    h1 { margin: 0; }
    .buscar { display: flex; gap: 0.5rem; max-width: 40rem; }
    .rejilla { display: grid; grid-template-columns: 15rem minmax(0, 1fr); gap: 2rem; align-items: start; }
    .filtros { display: grid; gap: 1.5rem; }
    .filtros h2, legend { font-size: var(--t-m); font-weight: 700; margin: 0 0 0.5rem; padding: 0; }
    fieldset { border: 0; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .filtros ul { list-style: none; margin: 0; padding: 0; display: grid; }
    .filtros nav a { display: flex; align-items: center; gap: 0.375rem; min-height: 44px; padding: 0 0.75rem; border-radius: var(--radio-control); color: var(--texto); text-decoration: none; }
    .filtros nav a:hover { background: var(--verde-claro); }
    .filtros nav a.activa { background: var(--verde-oscuro); color: var(--blanco); }
    .filtros nav a.activa .secundario { color: inherit; }
    .precio__campos { display: grid; grid-template-columns: 1fr 1fr; gap: 0.5rem; }
    .precio__campos label { display: grid; gap: 0.25rem; font-size: var(--t-s); font-weight: 500; }
    .casilla { display: flex; gap: 0.625rem; align-items: center; min-height: 44px; cursor: pointer; font-weight: 500; }
    .barra { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.75rem; margin-bottom: 0.5rem; }
    .barra h2 { margin: 0; font-weight: 500; }
    .orden { display: flex; align-items: center; gap: 0.5rem; font-weight: 500; }
    .orden select { width: auto; }
    .productos { list-style: none; margin: 0; padding: 0; display: grid; gap: 1.5rem; grid-template-columns: repeat(auto-fill, minmax(13rem, 1fr)); }
    .paginas { display: flex; justify-content: center; align-items: center; gap: 1rem; margin-top: 2rem; }
    @media (max-width: 48rem) {
      .rejilla { grid-template-columns: 1fr; }
      .filtros nav ul { display: flex; overflow-x: auto; gap: 0.25rem; }
      .filtros nav a { white-space: nowrap; border: 1px solid var(--borde); }
    }
  `,
})
export class Productos {
  readonly q = input<string>();
  readonly categoria = input<string>();
  readonly orden = input<string>();
  readonly min = input<string>();
  readonly max = input<string>();
  readonly disponibles = input<string>();
  readonly paginaPedida = input<string>(undefined, { alias: 'pagina' });

  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly ordenes = ORDENES;
  protected readonly categorias = signal<CategoriaTienda[]>([]);
  protected readonly pagina = signal<PaginaProductos | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly actual = computed(() => Math.max(1, Number(this.paginaPedida()) || 1));
  protected readonly idCategoria = computed(() => Number(this.categoria()) || null);
  protected readonly paginas = computed(() => {
    const p = this.pagina();
    return p ? Math.ceil(p.total / p.porPagina) : 0;
  });
  protected texto = '';
  protected minimo: number | null = null;
  protected maximo: number | null = null;

  constructor() {
    this.http.get<CategoriaTienda[]>('/api/tienda/categorias').subscribe({ next: (c) => this.categorias.set(c), error: () => undefined });
    effect(() => {
      this.texto = this.q() ?? '';
      this.minimo = this.min() ? Number(this.min()) : null;
      this.maximo = this.max() ? Number(this.max()) : null;
      this.categoria(); this.orden(); this.disponibles(); this.actual();
      untracked(() => this.cargar());
    });
  }


  protected aplicar(cambios: Record<string, string | number | null>): void {
    void this.router.navigate(['/productos'], { queryParams: { pagina: null, ...cambios }, queryParamsHandling: 'merge' });
  }

  protected cargar(): void {
    let params = new HttpParams().set('pagina', this.actual());
    const valores: Record<string, string | undefined> = {
      q: this.q(), categoria: this.categoria(), orden: this.orden(), precioMin: this.min(), precioMax: this.max(),
      soloDisponibles: this.disponibles() === 'true' ? 'true' : undefined,
    };
    for (const [k, v] of Object.entries(valores)) if (v) params = params.set(k, v);
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<PaginaProductos>('/api/tienda/productos', { params }).subscribe({
      next: (p) => {
        this.pagina.set(p);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }
}

/** Ficha de un producto: fotos, datos, añadir al carrito, reseñas (y la tuya, si lo has recibido) y parecidos. */
@Component({
  selector: 'app-ficha-producto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, DecimalPipe, DatePipe, T, Aviso, EstadoVista, EtiquetaEstado, ImagenProducto, TarjetaProducto],
  template: `
    <div class="contenedor pagina">
      <a routerLink="/productos" class="volver">{{ 'producto.volver' | t }}</a>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (ficha(); as f) {
          @let p = f.producto;
          <article class="ficha">
            <div class="fotos">
              @let foto = f.imagenes[elegida()];
              <app-imagen-producto class="foto" [url]="foto?.url ?? p.imagenUrl" [nombre]="p.nombre" [texto]="foto?.texto ?? null" />
              @if (f.imagenes.length > 1) {
                <ul class="miniaturas" [attr.aria-label]="'producto.fotos' | t">
                  @for (i of f.imagenes; track i.url; let n = $index) {
                    <li>
                      <button type="button" (click)="elegida.set(n)" [attr.aria-pressed]="elegida() === n"
                              [attr.aria-label]="'producto.foto' | t: { n: n + 1 }">
                        <app-imagen-producto [url]="i.url" [nombre]="p.nombre" [texto]="i.texto" />
                      </button>
                    </li>
                  }
                </ul>
              }
            </div>

            <div class="datos">
              @if (p.categoria) {
                <a class="categoria" routerLink="/productos" [queryParams]="{ categoria: p.idCategoria }">{{ p.categoria }}</a>
              }
              <h1>{{ p.nombre }}</h1>
              <p class="valoracion secundario">
                @if (p.valoracion !== null) {
                  {{ 'producto.valoracion' | t: { nota: (p.valoracion | number: '1.1-1') } }} · {{ (p.resenas === 1 ? 'producto.resena' : 'producto.resenas') | t: { n: p.resenas } }}
                } @else {
                  {{ 'producto.sin_resenas' | t }}
                }
              </p>
              <p class="precio">{{ p.precioConIva | currency }} <span class="pequeno secundario">{{ 'producto.iva_incluido' | t }}</span></p>
              <app-etiqueta-estado [estado]="p.disponibilidad" />
              @if (p.disponibilidad === 'pocas' && p.quedan) {
                <p class="pequeno">{{ 'producto.quedan' | t: { n: p.quedan } }}</p>
              }

              @if (p.disponibilidad !== 'agotado') {
                <form class="comprar" (ngSubmit)="anadir()">
                  <label for="cantidad">{{ 'producto.cantidad' | t }}</label>
                  <input id="cantidad" name="cantidad" type="number" min="1" [max]="p.quedan ?? maximo" inputmode="numeric" [(ngModel)]="cantidad" />
                  <button type="submit" class="boton boton--principal" [disabled]="anadiendo()">
                    {{ (anadiendo() ? 'producto.anadiendo' : 'producto.anadir') | t }}
                  </button>
                </form>
              }
              @if (anadido()) {
                <app-aviso tipo="exito" [titulo]="'producto.anadido' | t">
                  <a routerLink="/carrito">{{ 'producto.ir_carrito' | t }}</a>
                </app-aviso>
              }
              @if (errorCarrito(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}

              @if (f.descripcion) {<p class="descripcion">{{ f.descripcion }}</p>}
              <dl class="caracteristicas">
                <div><dt>{{ 'producto.referencia' | t }}</dt><dd>{{ f.sku }}</dd></div>
                <div><dt>{{ 'producto.peso' | t }}</dt><dd>{{ f.pesoKg | number: '1.0-2' }} kg</dd></div>
                @if (f.medidas) {<div><dt>{{ 'producto.medidas' | t }}</dt><dd>{{ f.medidas }}</dd></div>}
                @if (f.fragil) {<div><dt>{{ 'producto.fragil' | t }}</dt><dd>{{ 'producto.fragil.si' | t }}</dd></div>}
              </dl>
            </div>
          </article>

          <section class="resenas" aria-labelledby="titulo-resenas">
            <h2 id="titulo-resenas">{{ 'producto.resenas.titulo' | t }}</h2>
            @if (f.puedoValorar) {
              <form class="formulario valorar" (ngSubmit)="valorar()">
                <fieldset>
                  <legend>{{ (mia() ? 'producto.cambiar_resena' : 'producto.tu_resena') | t }}</legend>
                  <div class="estrellas">
                    @for (n of [1, 2, 3, 4, 5]; track n) {
                      <label class="estrella" [class.elegida]="puntuacion === n">
                        <input type="radio" name="puntuacion" [value]="n" [(ngModel)]="puntuacion" />
                        {{ 'producto.puntos' | t: { n: n } }}
                      </label>
                    }
                  </div>
                </fieldset>
                <label for="comentario">{{ 'producto.comentario' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                <textarea id="comentario" name="comentario" rows="3" maxlength="1000" [(ngModel)]="comentario"></textarea>
                @if (errorResena(); as e) {<p class="error" role="alert">{{ e }}</p>}
                <div class="formulario__acciones">
                  <button type="submit" class="boton boton--oscuro" [disabled]="valorando()">{{ 'producto.publicar' | t }}</button>
                </div>
              </form>
            } @else if (!conSesion()) {
              <p class="secundario">{{ 'producto.resena.sesion' | t }}</p>
            }
            @if (f.resenas.length) {
              <ul class="lista-resenas">
                @for (r of f.resenas; track $index) {
                  <li>
                    <p><strong>{{ 'producto.puntos' | t: { n: r.puntuacion } }}</strong> · {{ r.autor }}@if (r.mia) { ({{ 'producto.tuya' | t }})}
                      · <span class="secundario">{{ r.fecha | date: ('formato.fecha_larga' | t) }}</span></p>
                    @if (r.comentario) {<p>{{ r.comentario }}</p>}
                  </li>
                }
              </ul>
            } @else {
              <p class="secundario">{{ 'producto.sin_resenas.largo' | t }}</p>
            }
          </section>

          @if (f.similares.length) {
            <section aria-labelledby="titulo-similares">
              <h2 id="titulo-similares">{{ 'producto.similares' | t }}</h2>
              <ul class="similares">
                @for (s of f.similares; track s.id) {<li><app-tarjeta-producto [producto]="s" /></li>}
              </ul>
            </section>
          }
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2rem 3rem; display: grid; gap: 1.5rem; }
    .volver { justify-self: start; }
    .ficha { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 2.5rem; align-items: start; }
    .fotos { display: grid; gap: 0.75rem; }
    .miniaturas { list-style: none; margin: 0; padding: 0; display: flex; gap: 0.5rem; flex-wrap: wrap; }
    .miniaturas button { width: 5rem; padding: 0; border: 2px solid transparent; border-radius: var(--radio-control); background: none; cursor: pointer; }
    .miniaturas button[aria-pressed='true'] { border-color: var(--verde-oscuro); }
    .datos { display: grid; gap: 0.75rem; justify-items: start; }
    .datos > * { margin: 0; }
    .categoria { font-weight: 500; }
    h1 { font-size: var(--t-3xl); line-height: 1.1; }
    .precio { font-size: var(--t-2xl); font-weight: 700; color: var(--verde-oscuro); }
    .comprar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; }
    .comprar label { font-weight: 500; }
    .comprar input { width: 6rem; }
    app-aviso { justify-self: stretch; }
    .descripcion { white-space: pre-line; max-width: 60ch; }
    .caracteristicas { display: grid; gap: 0.25rem; }
    .caracteristicas div { display: flex; gap: 0.5rem; }
    .caracteristicas dt { font-weight: 700; }
    .caracteristicas dd { margin: 0; }
    .resenas { display: grid; gap: 1rem; max-width: 48rem; }
    .resenas h2, section h2 { margin: 0; }
    fieldset { border: 0; margin: 0; padding: 0; }
    legend { font-weight: 700; padding: 0; margin-bottom: 0.5rem; }
    .estrellas { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .estrella { display: flex; align-items: center; gap: 0.375rem; min-height: 44px; padding: 0 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); cursor: pointer; }
    .estrella.elegida { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); }
    textarea { font: inherit; resize: vertical; }
    .error { margin: 0; color: var(--error); font-weight: 500; }
    .lista-resenas { list-style: none; margin: 0; padding: 0; display: grid; }
    .lista-resenas li { padding: 0.75rem 0; border-top: 1px solid var(--borde); }
    .lista-resenas p { margin: 0 0 0.25rem; }
    .similares { list-style: none; margin: 1rem 0 0; padding: 0; display: grid; gap: 1.5rem; grid-template-columns: repeat(auto-fill, minmax(13rem, 1fr)); }
    @media (max-width: 48rem) { .ficha { grid-template-columns: 1fr; gap: 1.5rem; } h1 { font-size: var(--t-2xl); } }
  `,
})
export class FichaProducto {
  readonly id = input.required<string>();
  private readonly http = inject(HttpClient);
  private readonly carrito = inject(CarritoServicio);
  private readonly sesion = inject(SesionServicio);
  protected readonly conSesion = this.sesion.conSesion;
  protected readonly maximo = MAXIMO_POR_LINEA;
  protected readonly ficha = signal<Ficha | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly elegida = signal(0);
  protected readonly anadiendo = signal(false);
  protected readonly anadido = signal(false);
  protected readonly errorCarrito = signal<string | null>(null);
  protected readonly valorando = signal(false);
  protected readonly errorResena = signal<string | null>(null);
  protected readonly mia = computed(() => this.ficha()?.resenas.find((r) => r.mia) ?? null);
  protected cantidad = 1;
  protected puntuacion = 5;
  protected comentario = '';

  constructor() {
    effect(() => {
      this.id();
      untracked(() => this.cargar());
    });
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    this.elegida.set(0);
    this.anadido.set(false);
    try {
      const f = await firstValueFrom(this.http.get<Ficha>(`/api/tienda/productos/${this.id()}`));
      this.ficha.set(f);
      const mia = f.resenas.find((r) => r.mia);
      this.puntuacion = mia?.puntuacion ?? 5;
      this.comentario = mia?.comentario ?? '';
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async anadir(): Promise<void> {
    const p = this.ficha()?.producto;
    if (!p) return;
    this.anadiendo.set(true);
    this.anadido.set(false);
    this.errorCarrito.set(null);
    try {
      await this.carrito.anadir(p.id, Math.max(1, Math.floor(this.cantidad || 1)));
      this.anadido.set(true);
    } catch (e) {
      this.errorCarrito.set(mensajeDeError(e));
    } finally {
      this.anadiendo.set(false);
    }
  }

  protected async valorar(): Promise<void> {
    this.valorando.set(true);
    this.errorResena.set(null);
    try {
      await firstValueFrom(this.http.put(`/api/tienda/productos/${this.id()}/resena`, {
        puntuacion: this.puntuacion, comentario: this.comentario.trim() || null,
      }));
      await this.cargar();
    } catch (e) {
      this.errorResena.set(mensajeDeError(e));
    } finally {
      this.valorando.set(false);
    }
  }
}

/** Carrito: cantidades, qué se compra ahora, tipo de entrega e importes que calcula la API. */
@Component({
  selector: 'app-carrito',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, T, Aviso, EstadoVista, ImagenProducto],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'carrito.titulo' | t }}</h1>
      @if (errorAccion(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}

      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!vista()?.lineas?.length"
                        [textoVacio]="'carrito.vacio' | t" (reintentar)="cargar()">
        <a vacio routerLink="/productos" class="boton boton--principal">{{ 'cuenta.ir_tienda' | t }}</a>
        @if (vista(); as v) {
          <div class="rejilla">
            <ul class="lineas" [attr.aria-label]="'carrito.lineas' | t">
              @for (l of v.lineas; track l.idProducto) {
                <li class="linea" [class.linea--fuera]="!l.seleccionado">
                  <app-imagen-producto class="linea__foto" [url]="l.imagenUrl" [nombre]="l.nombre" />
                  <div class="linea__datos">
                    <a [routerLink]="['/productos', l.idProducto]" class="linea__nombre">{{ l.nombre }}</a>
                    <span class="secundario pequeno">{{ 'carrito.precio_unidad' | t: { precio: (l.precioConIva | currency) } }}</span>
                    @if (l.aviso) {<span class="aviso" role="note">{{ aviso(l) }}</span>}
                    <label class="casilla">
                      <input type="checkbox" [checked]="l.seleccionado" [disabled]="ocupado()" (change)="cambiar(l, l.cantidad, $any($event.target).checked)" />
                      {{ 'carrito.comprar_ahora' | t }}
                    </label>
                  </div>
                  <div class="linea__cantidad">
                    <button type="button" class="boton" [disabled]="ocupado() || l.cantidad <= 1" (click)="cambiar(l, l.cantidad - 1)"
                            [attr.aria-label]="'carrito.menos' | t: { nombre: l.nombre }">−</button>
                    <span class="cantidad" [attr.aria-label]="'carrito.unidades' | t: { n: l.cantidad }">{{ l.cantidad }}</span>
                    <button type="button" class="boton" [disabled]="ocupado() || l.cantidad >= maximo" (click)="cambiar(l, l.cantidad + 1)"
                            [attr.aria-label]="'carrito.mas' | t: { nombre: l.nombre }">+</button>
                  </div>
                  <span class="linea__importe">{{ l.importeConIva | currency }}</span>
                  <button type="button" class="boton boton--texto linea__quitar" [disabled]="ocupado()" (click)="cambiar(l, 0)">
                    {{ 'carrito.quitar' | t }}<span class="solo-lectores"> {{ l.nombre }}</span>
                  </button>
                </li>
              }
            </ul>

            <aside class="resumen" [attr.aria-label]="'carrito.resumen' | t">
              <fieldset>
                <legend>{{ 'carrito.entrega' | t }}</legend>
                @for (e of entregas; track e) {
                  <label class="opcion">
                    <input type="radio" name="entrega" [value]="e" [checked]="entrega() === e" [disabled]="ocupado()" (change)="elegirEntrega(e)" />
                    {{ 'carrito.entrega.' + e | t }}
                  </label>
                }
              </fieldset>
              <dl class="importes">
                <div><dt>{{ 'carrito.subtotal' | t }}</dt><dd>{{ v.importes.subtotal | currency }}</dd></div>
                <div><dt>{{ 'carrito.envio' | t }}</dt><dd>{{ v.importes.costeEnvio | currency }}</dd></div>
                <div><dt>{{ 'carrito.iva' | t }}</dt><dd>{{ v.importes.impuestos | currency }}</dd></div>
                <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ v.importes.total | currency }}</dd></div>
              </dl>
              @if (!v.sePuedeComprar) {
                <p class="pequeno aviso">{{ 'carrito.no_se_puede' | t }}</p>
              }
              <button type="button" class="boton boton--principal boton--ancho" [disabled]="!v.sePuedeComprar || ocupado()" (click)="seguir()">
                {{ 'carrito.tramitar' | t }}
              </button>
              @if (!carrito.esCliente()) {
                <p class="pequeno secundario">{{ 'carrito.sesion' | t }}</p>
              }
            </aside>
          </div>
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; gap: 1.5rem; }
    h1 { margin: 0; }
    .rejilla { display: grid; grid-template-columns: minmax(0, 1fr) 20rem; gap: 2rem; align-items: start; }
    .lineas { list-style: none; margin: 0; padding: 0; display: grid; }
    .linea {
      display: grid; grid-template-columns: 6rem minmax(0, 1fr) auto auto auto; gap: 1rem; align-items: center;
      padding: 1rem 0; border-top: 1px solid var(--borde);
    }
    .linea--fuera .linea__foto, .linea--fuera .linea__importe { opacity: 0.5; }
    .linea__datos { display: grid; gap: 0.25rem; justify-items: start; }
    .linea__nombre { font-weight: 700; color: var(--texto); }
    .linea__cantidad { display: flex; align-items: center; gap: 0.25rem; }
    .linea__cantidad .boton { min-width: 44px; padding: 0; font-size: var(--t-l); }
    .cantidad { min-width: 2rem; text-align: center; font-weight: 700; }
    .linea__importe { font-weight: 700; min-width: 5.5rem; text-align: right; }
    .aviso { font-size: var(--t-s); font-weight: 500; color: var(--error); }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-size: var(--t-s); cursor: pointer; }
    .resumen { display: grid; gap: 1rem; padding: 1.25rem; background: var(--verde-claro); border-radius: var(--radio-panel); position: sticky; top: 1rem; }
    fieldset { border: 0; margin: 0; padding: 0; display: grid; gap: 0.25rem; }
    legend { font-weight: 700; padding: 0; margin-bottom: 0.25rem; }
    .opcion { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; cursor: pointer; }
    .importes { margin: 0; display: grid; gap: 0.375rem; }
    .importes div { display: flex; justify-content: space-between; gap: 1rem; }
    .importes dd { margin: 0; font-variant-numeric: tabular-nums; }
    .importes .total { padding-top: 0.5rem; border-top: 1px solid var(--borde); font-size: var(--t-l); font-weight: 700; }
    .resumen p { margin: 0; }
    @media (max-width: 56rem) {
      .rejilla { grid-template-columns: 1fr; }
      .resumen { position: static; }
      .linea { grid-template-columns: 4.5rem minmax(0, 1fr) auto; }
      .linea__cantidad { grid-column: 2; }
      .linea__importe { grid-column: 3; grid-row: 2; }
      .linea__quitar { grid-column: 2 / -1; justify-self: start; }
    }
  `,
})
export class Carrito {
  protected readonly carrito = inject(CarritoServicio);
  private readonly router = inject(Router);
  private readonly sesion = inject(SesionServicio);
  protected readonly vista = this.carrito.vista;
  protected readonly entrega = this.carrito.entrega;
  protected readonly entregas: TipoEntrega[] = ['domicilio', 'punto_recogida'];
  protected readonly maximo = MAXIMO_POR_LINEA;
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly ocupado = signal(false);

  constructor() {
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      await this.carrito.cargar();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected aviso(l: LineaCarritoVista): string {
    return t(`carrito.aviso.${l.aviso}`, { n: l.quedan ?? 0 });
  }

  protected cambiar(l: LineaCarritoVista, cantidad: number, seleccionado = l.seleccionado): Promise<void> {
    return this.hacer(() => this.carrito.cambiar(l.idProducto, cantidad, seleccionado));
  }

  protected elegirEntrega(e: TipoEntrega): Promise<void> {
    this.entrega.set(e);
    return this.hacer(() => this.carrito.cargar());
  }

  protected seguir(): void {
    // Sin sesión se pide entrar y se vuelve aquí; el carrito del navegador se guarda al entrar
    if (!this.sesion.conSesion()) void this.router.navigate(['/acceso'], { queryParams: { volver: '/pedido' } });
    else if (!this.carrito.esCliente()) this.errorAccion.set(t('carrito.solo_clientes'));
    else void this.router.navigate(['/pedido']);
  }

  private async hacer(accion: () => Promise<CarritoVista>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    try {
      await accion();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
