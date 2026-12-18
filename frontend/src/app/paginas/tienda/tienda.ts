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
import { numero, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { ilustracionDe } from '../../ui/ilustracion-producto';
import { Vista3d } from '../../ui/vista-3d';

/** Foto del producto o, si no tiene (o no carga), su ilustración. */
@Component({
  selector: 'app-imagen-producto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (url() && !rota()) {
      <img class="foto" [src]="url()" [alt]="texto() ?? nombre()" loading="lazy" (error)="rota.set(true)" />
    } @else {
      <img class="dibujo" [src]="dibujo()" alt="" />
    }
  `,
  styles: `
    :host { position: relative; display: grid; place-items: center; aspect-ratio: 1; background: var(--verde-claro); border-radius: var(--radio-panel); overflow: hidden; }
    .foto { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
    .dibujo { width: 80%; height: 80%; }
  `,
})
export class ImagenProducto {
  readonly url = input<string | null>(null);
  readonly nombre = input('');
  readonly texto = input<string | null>(null);
  protected readonly rota = signal(false);
  protected readonly dibujo = computed(() => ilustracionDe(this.nombre()));
}

/** Producto en una rejilla: imagen con su disponibilidad, nombre, valoración, precio y, si se pide, el botón de añadir. */
@Component({
  selector: 'app-tarjeta-producto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CurrencyPipe, DecimalPipe, T, EtiquetaEstado, ImagenProducto],
  template: `
    @let p = producto();
    <!-- El nombre ya lleva a la ficha: la imagen es un segundo enlace solo para el ratón -->
    <a [routerLink]="['/productos', p.id]" class="enlace" tabindex="-1" aria-hidden="true">
      <app-imagen-producto [url]="p.imagenUrl" [nombre]="p.nombre" />
      @if (p.disponibilidad !== 'disponible') {
        <app-etiqueta-estado [estado]="p.disponibilidad" />
      }
    </a>
    <a [routerLink]="['/productos', p.id]" class="nombre">{{ p.nombre }}@if (p.disponibilidad !== 'disponible') {<span class="solo-lectores">, {{ 'estado.' + p.disponibilidad | t }}</span>}</a>
    <span class="pequeno secundario">{{ 'producto.proveedor' | t }}: <a class="proveedor" routerLink="/productos" [queryParams]="{ proveedor: p.idProveedor }">{{ p.proveedor }}</a></span>
    <span class="pequeno secundario">
      @if (p.valoracion !== null) {
        {{ 'producto.valoracion' | t: { nota: (p.valoracion | number: '1.1-1') } }} · {{ (p.resenas === 1 ? 'producto.resena' : 'producto.resenas') | t: { n: p.resenas } }}
      } @else {
        {{ 'producto.sin_resenas' | t }}
      }
    </span>
    <span class="precio">{{ p.precioConIva | currency }}</span>
    @if (conBoton()) {
      <button type="button" class="boton" [disabled]="p.disponibilidad === 'agotado' || anadiendo()" (click)="anadir()">
        {{ (p.disponibilidad === 'agotado' ? 'estado.agotado' : anadiendo() ? 'producto.anadiendo' : 'producto.anadir') | t }}<span class="solo-lectores">: {{ p.nombre }}</span>
      </button>
      <span class="estado" role="status">
        @if (hecho()) {<a routerLink="/carrito">{{ 'producto.anadido' | t }}</a>}
        @if (error(); as e) {<span class="error">{{ e }}</span>}
      </span>
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; gap: 0.375rem; min-width: 0; }
    .enlace { position: relative; display: block; margin-bottom: 0.5rem; text-decoration: none; }
    .enlace app-etiqueta-estado { position: absolute; left: 0.75rem; top: 0.75rem; }
    .nombre { font-weight: 700; color: var(--texto); font-size: var(--t-l); line-height: 1.25; text-decoration: none; }
    .nombre:hover { text-decoration: underline; }
    .proveedor { display: inline-block; padding-block: 0.25rem; overflow-wrap: anywhere; }
    .precio { margin-top: auto; font-size: 1.5rem; font-weight: 700; color: var(--verde-oscuro); }
    .boton { margin-top: 0.25rem; padding-inline: 0.5rem; }
    .estado { font-size: var(--t-s); min-height: 1.25rem; }
    @media (max-width: 48rem) { .nombre { font-size: var(--t-m); } .precio { font-size: 1.3125rem; } .boton { font-size: 0.9375rem; } }
    .error { color: var(--error); font-weight: 500; }
  `,
})
export class TarjetaProducto {
  readonly producto = input.required<ProductoTienda>();
  readonly conBoton = input(true);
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

/** Catálogo con búsqueda, categorías, precio, valoración, solo disponibles, orden y páginas. Los filtros van en la dirección. */
@Component({
  selector: 'app-productos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, T, CampoError, EstadoVista, TarjetaProducto],
  template: `
    <div class="cabecera"><div class="contenedor cabecera__fila">
      <div>
        @if (proveedor() && pagina()?.proveedor; as nombre) {
          <h1>{{ 'productos.de_proveedor' | t: { proveedor: nombre } }}</h1>
        } @else {
          <h1>{{ 'productos.titulo' | t }}</h1>
        }
        @if (proveedor()) {
          <a class="todos" routerLink="/productos" [queryParams]="{ proveedor: null, pagina: null }" queryParamsHandling="merge">{{ 'productos.todos_proveedores' | t }}</a>
        }
      </div>
      <form class="buscar" role="search" (ngSubmit)="aplicar({ q: texto || null })">
        <label for="buscar-producto" class="solo-lectores">{{ 'productos.buscar' | t }}</label>
        <input id="buscar-producto" name="q" type="search" [(ngModel)]="texto" [placeholder]="'productos.buscar' | t" />
        <button type="submit" class="boton boton--oscuro">{{ 'comun.buscar' | t }}</button>
      </form>
    </div></div>

    <div class="contenedor pagina">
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
                  {{ c.nombre }} <span class="secundario">{{ c.productos }}</span></a></li>
              }
            </ul>
          </nav>

          <button type="button" class="boton abrir-filtros" [attr.aria-expanded]="filtrosAbiertos()" aria-controls="mas-filtros"
                  (click)="filtrosAbiertos.set(!filtrosAbiertos())">{{ 'productos.filtros' | t }}</button>
          <div id="mas-filtros" class="mas-filtros" [class.abiertos]="filtrosAbiertos()">
          <form class="precio" (ngSubmit)="filtrarPrecio()">
            <fieldset>
              <legend>{{ 'productos.precio' | t }}</legend>
              <div class="precio__campos">
                <label>{{ 'productos.desde' | t }}<input name="min" type="number" min="0" step="1" inputmode="decimal" [(ngModel)]="minimo" campoError="min" [errores]="errores" /></label>
                <label>{{ 'productos.hasta' | t }}<input name="max" type="number" min="0" step="1" inputmode="decimal" [(ngModel)]="maximo" campoError="max" [errores]="errores" /></label>
              </div>
              <button type="submit" class="boton">{{ 'productos.aplicar' | t }}</button>
            </fieldset>
          </form>

          <fieldset>
            <legend>{{ 'productos.valoracion' | t }}</legend>
            @for (v of valoraciones; track v) {
              <label class="casilla">
                <input type="radio" name="valoracion" [value]="v" [checked]="(valoracion() ?? '') === v" (change)="aplicar({ valoracion: v || null })" />
                {{ (v ? 'productos.valoracion.desde' : 'productos.valoracion.todas') | t: { n: v } }}
              </label>
            }
          </fieldset>

          <label class="casilla">
            <input type="checkbox" [checked]="disponibles() === 'true'" (change)="aplicar({ disponibles: $any($event.target).checked ? 'true' : null })" />
            {{ 'productos.solo_disponibles' | t }}
          </label>
          </div>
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
    .cabecera { background: var(--verde-claro); }
    .cabecera__fila { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1.25rem 3rem; padding-block: 2.75rem; }
    .pagina { padding-block: 2.5rem; }
    h1 { margin: 0; font-size: clamp(2.5rem, 5vw, 3.5rem); line-height: 1; letter-spacing: -0.03em; color: var(--verde-oscuro); }
    .todos { display: inline-flex; align-items: center; min-height: 44px; }
    .buscar { display: flex; gap: 0.5rem; flex: 1 1 22rem; max-width: 35rem; }
    .buscar input, .buscar .boton { min-height: 3.125rem; }
    .rejilla { display: grid; grid-template-columns: 14rem minmax(0, 1fr); gap: 2.5rem; align-items: start; }
    .filtros, .mas-filtros { display: grid; gap: 1.75rem; }
    .abrir-filtros { display: none; }
    .filtros h2, legend { font-size: var(--t-m); font-weight: 700; margin: 0 0 0.5rem; padding: 0; }
    fieldset { border: 0; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .filtros ul { list-style: none; margin: 0; padding: 0; display: grid; }
    .filtros nav a { display: flex; align-items: center; justify-content: space-between; gap: 0.625rem; min-height: 44px; padding: 0 0.75rem; border-radius: var(--radio-control); color: var(--texto); text-decoration: none; }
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
    .productos { list-style: none; margin: 0; padding: 0; display: grid; gap: 2rem 1.5rem; grid-template-columns: repeat(auto-fill, minmax(13rem, 1fr)); }
    .productos li { display: grid; }
    .paginas { display: flex; justify-content: center; align-items: center; gap: 1rem; margin-top: 2rem; }
    @media (max-width: 48rem) {
      .cabecera__fila { padding-block: 1.75rem; }
      .pagina { padding-block: 1.25rem; }
      .rejilla { grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
      .filtros { gap: 0.75rem; grid-template-columns: minmax(0, 1fr); }
      .filtros nav h2 { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
      .filtros nav ul { display: flex; overflow-x: auto; scrollbar-width: none; gap: 0.5rem; margin-inline: -1.25rem; padding-inline: 1.25rem; }
      .filtros nav a { white-space: nowrap; border: 1px solid var(--borde); }
      .abrir-filtros { display: flex; }
      .mas-filtros { display: none; padding: 1rem; border-radius: var(--radio-panel); background: var(--verde-claro); }
      .mas-filtros.abiertos { display: grid; }
      .productos { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.75rem 0.875rem; }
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
  readonly valoracion = input<string>();
  readonly proveedor = input<string>();
  readonly paginaPedida = input<string>(undefined, { alias: 'pagina' });

  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly ordenes = ORDENES;
  protected readonly valoraciones = ['', '4', '3'];
  /** Solo en el móvil: en pantallas anchas los filtros están siempre a la vista. */
  protected readonly filtrosAbiertos = signal(false);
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
  protected readonly errores = new Errores();
  protected minimo: number | null = null;
  protected maximo: number | null = null;

  constructor() {
    effect((alCambiar) => {
      const proveedor = this.proveedor();
      const peticion = this.http.get<CategoriaTienda[]>('/api/tienda/categorias', { params: proveedor ? { proveedor } : {} })
        .subscribe({ next: (c) => this.categorias.set(c), error: () => undefined });
      alCambiar(() => peticion.unsubscribe());
    });
    effect(() => {
      this.texto = this.q() ?? '';
      this.minimo = this.min() ? Number(this.min()) : null;
      this.maximo = this.max() ? Number(this.max()) : null;
      this.categoria(); this.orden(); this.disponibles(); this.valoracion(); this.proveedor(); this.actual();
      untracked(() => this.cargar());
    });
  }


  protected filtrarPrecio(): void {
    const regla = numero({ min: 0, decimales: 2 });
    const alReves = this.minimo != null && this.maximo != null && this.maximo < this.minimo;
    const bien = this.errores.comprobar({ min: revisar(this.minimo, regla), max: revisar(this.maximo, regla) ?? (alReves ? t('validar.precio_orden') : null) });
    if (bien) this.aplicar({ min: this.minimo ?? null, max: this.maximo ?? null });
  }

  protected aplicar(cambios: Record<string, string | number | null>): void {
    void this.router.navigate(['/productos'], { queryParams: { pagina: null, ...cambios }, queryParamsHandling: 'merge' });
  }

  protected cargar(): void {
    let params = new HttpParams().set('pagina', this.actual());
    const valores: Record<string, string | undefined> = {
      q: this.q(), categoria: this.categoria(), orden: this.orden(), precioMin: this.min(), precioMax: this.max(), valoracionMin: this.valoracion(), proveedor: this.proveedor(),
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
  imports: [RouterLink, FormsModule, CurrencyPipe, DecimalPipe, DatePipe, T, Aviso, EstadoVista, EtiquetaEstado, ImagenProducto, TarjetaProducto, Vista3d],
  template: `
    <div class="contenedor pagina">
      <nav class="volver">
        <a routerLink="/productos">{{ 'producto.volver' | t }}</a>
        @if (ficha()?.producto; as p) {
          @if (p.categoria) {<span aria-hidden="true">/</span> <a routerLink="/productos" [queryParams]="{ categoria: p.idCategoria }">{{ p.categoria }}</a>}
        }
      </nav>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (ficha(); as f) {
          @let p = f.producto;
          <article class="ficha">
            <div class="fotos">
              @let foto = f.imagenes[elegida()];
              @if (con3d()) {
                <!-- Al entrar, el producto en 3D; las miniaturas llevan a sus fotos -->
                <app-vista-3d [hidden]="elegida() >= 0" [producto]="p.id" [nombre]="p.nombre" [foto]="p.imagenUrl"
                              (sinModelo)="con3d.set(false); elegida.set(0)" />
              }
              @if (!con3d() || elegida() >= 0) {
                <app-imagen-producto class="foto" [url]="foto?.url ?? p.imagenUrl" [nombre]="p.nombre" [texto]="foto?.texto ?? null" />
              }
              @if (f.imagenes.length > 1 || (con3d() && f.imagenes.length)) {
                <ul class="miniaturas" [attr.aria-label]="'producto.fotos' | t">
                  @if (con3d()) {
                    <li>
                      <button type="button" class="miniatura-3d" (click)="elegida.set(-1)" [attr.aria-pressed]="elegida() < 0">
                        {{ 'producto.vista3d.miniatura' | t }}
                      </button>
                    </li>
                  }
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
              <h1>{{ p.nombre }}</h1>
              <p class="secundario">{{ 'producto.proveedor' | t }}: <a routerLink="/productos" [queryParams]="{ proveedor: p.idProveedor }">{{ p.proveedor }}</a></p>
              @if (f.descripcion) {<p class="descripcion">{{ f.descripcion }}</p>}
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
                  <label for="cantidad" class="solo-lectores">{{ 'producto.cantidad' | t }}</label>
                  <div class="unidades">
                    <button type="button" [disabled]="cantidad <= 1" (click)="cantidad = cantidad - 1" [attr.aria-label]="'carrito.menos' | t: { nombre: p.nombre }">−</button>
                    <input id="cantidad" name="cantidad" type="number" min="1" [max]="p.quedan ?? maximo" inputmode="numeric" [(ngModel)]="cantidad" [attr.aria-invalid]="errorCantidad() ? true : null" [attr.aria-describedby]="errorCantidad() ? 'error-cantidad' : null" />
                    <button type="button" [disabled]="cantidad >= (p.quedan ?? maximo)" (click)="cantidad = cantidad + 1" [attr.aria-label]="'carrito.mas' | t: { nombre: p.nombre }">+</button>
                  </div>
                  <button type="submit" class="boton boton--principal" [disabled]="anadiendo()">
                    {{ (anadiendo() ? 'producto.anadiendo' : 'producto.anadir') | t }}
                  </button>
                  @if (errorCantidad(); as e) {<p id="error-cantidad" class="error-campo" role="alert">{{ e }}</p>}
                </form>
              }
              @if (anadido()) {
                <app-aviso tipo="exito" [titulo]="'producto.anadido' | t">
                  <a routerLink="/carrito">{{ 'producto.ir_carrito' | t }}</a>
                </app-aviso>
              }
              @if (errorCarrito(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}

              <div class="llega">
                <h2>{{ 'producto.como_llega' | t }}</h2>
                <dl class="tabla-datos">
                  <div><dt>{{ 'carrito.entrega.domicilio' | t }}</dt><dd>{{ f.envio.domicilio | currency }}</dd></div>
                  <div><dt>{{ 'carrito.entrega.punto_recogida' | t }}</dt><dd>{{ f.envio.puntoRecogida | currency }}</dd></div>
                </dl>
                <p class="secundario">{{ 'producto.entrega_dias' | t: { n: f.envio.dias } }}</p>
              </div>
            </div>
          </article>

          <div class="detalles">
            <section aria-labelledby="titulo-caracteristicas">
              <h2 id="titulo-caracteristicas">{{ 'producto.caracteristicas' | t }}</h2>
              <dl class="tabla-datos">
                <div><dt>{{ 'producto.referencia' | t }}</dt><dd>{{ f.sku }}</dd></div>
                <div><dt>{{ 'producto.peso' | t }}</dt><dd>{{ f.pesoKg | number: '1.0-2' }} kg</dd></div>
                @if (f.medidas) {<div><dt>{{ 'producto.medidas' | t }}</dt><dd>{{ f.medidas }}</dd></div>}
                @if (f.fragil) {<div><dt>{{ 'producto.fragil' | t }}</dt><dd>{{ 'producto.fragil.si' | t }}</dd></div>}
              </dl>
            </section>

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
          </div>

          @if (f.similares.length) {
            <section aria-labelledby="titulo-similares">
              <h2 id="titulo-similares">{{ 'producto.similares' | t }}</h2>
              <ul class="similares">
                @for (s of f.similares; track s.id) {
                  <li>
                    <app-tarjeta-producto [producto]="s" [conBoton]="false" />
                    <label class="marcar"><input type="checkbox" [checked]="marcados().includes(s.id)" [disabled]="anadiendo()" (change)="marcar(s.id)" />
                      {{ 'producto.anadir_tambien' | t }}<span class="solo-lectores">: {{ s.nombre }}</span></label>
                  </li>
                }
              </ul>
              <div class="varios">
                <button type="button" class="boton boton--oscuro" [disabled]="marcados().length === 0 || anadiendo()" (click)="anadirMarcados()">
                  {{ 'producto.anadir_marcados' | t: { n: marcados().length } }}</button>
                <span role="status">
                  @if (marcados().length) {{{ 'producto.suman' | t: { importe: (sumaMarcados() | currency) } }}}
                  @if (variosAnadidos()) {<a routerLink="/carrito">{{ 'producto.anadido' | t }}</a>}
                  @if (errorVarios(); as e) {<span class="error">{{ e }}</span>}
                </span>
              </div>
            </section>
          }
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2rem 3rem; display: grid; gap: 1.5rem; }
    .volver { display: flex; flex-wrap: wrap; gap: 0.5rem; color: var(--texto-secundario); }
    .ficha { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 3.5rem; align-items: start; }
    .fotos { display: grid; gap: 0.75rem; }
    .miniaturas { list-style: none; margin: 0; padding: 0; display: flex; gap: 0.5rem; flex-wrap: wrap; }
    .miniaturas button { width: 5rem; padding: 0; border: 2px solid transparent; border-radius: var(--radio-control); background: none; cursor: pointer; }
    .miniaturas button[aria-pressed='true'] { border-color: var(--verde-oscuro); }
    .miniatura-3d { aspect-ratio: 1; display: grid; place-items: center; font-weight: 700; color: var(--verde-oscuro); background: var(--verde-claro) !important; }
    .datos { display: grid; gap: 0.75rem; justify-items: start; }
    .datos > * { margin: 0; }
    .datos { gap: 1rem; }
    h1 { font-size: clamp(2.25rem, 4.5vw, 3.375rem); line-height: 1.02; letter-spacing: -0.03em; color: var(--verde-oscuro); }
    .descripcion { font-size: var(--t-l); white-space: pre-line; max-width: 60ch; }
    .precio { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.625rem; font-size: clamp(2.25rem, 4vw, 2.75rem); font-weight: 700; letter-spacing: -0.02em; line-height: 1.1; color: var(--verde-oscuro); }
    .precio .pequeno { font-size: var(--t-m); font-weight: 400; letter-spacing: 0; }
    .comprar { display: flex; flex-wrap: wrap; gap: 0.75rem; justify-self: stretch; }
    .comprar .boton { flex: 1 1 12rem; min-height: 3.5rem; font-size: 1.125rem; }
    .unidades { display: flex; border: 1px solid #7f8f86; border-radius: var(--radio-control); }
    .unidades button { width: 3rem; border: 0; background: none; font: inherit; font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); cursor: pointer; }
    .unidades button:disabled { opacity: 0.4; cursor: not-allowed; }
    .unidades input { width: 3rem; min-height: 3.375rem; padding: 0; border: 0; text-align: center; font-size: 1.125rem; font-weight: 700; appearance: textfield; }
    .unidades input::-webkit-inner-spin-button { appearance: none; }
    app-aviso { justify-self: stretch; }
    .llega { justify-self: stretch; border-top: 2px solid var(--verde-oscuro); padding-top: 1rem; margin-top: 0.5rem; }
    .llega h2 { font-size: 1.125rem; margin: 0; }
    .llega p { margin: 0.75rem 0 0; }
    .tabla-datos { margin: 0; }
    .tabla-datos div { display: flex; justify-content: space-between; gap: 1rem; padding: 0.75rem 0; border-bottom: 1px solid var(--borde); }
    .tabla-datos dt { color: var(--texto-secundario); }
    .tabla-datos dd { margin: 0; font-weight: 700; text-align: right; }
    .detalles { display: grid; grid-template-columns: minmax(0, 2fr) minmax(0, 3fr); gap: 3rem 4.5rem; align-items: start; margin-block: 3rem; }
    .resenas { display: grid; gap: 1rem; }
    .resenas h2, section > h2 { margin: 0; font-size: clamp(1.625rem, 3vw, 2.125rem); letter-spacing: -0.02em; color: var(--verde-oscuro); }
    .detalles section > h2 { margin-bottom: 0.5rem; }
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
    .similares { list-style: none; margin: 1.5rem 0 0; padding: 0; display: grid; gap: 2rem 1.5rem; grid-template-columns: repeat(4, minmax(0, 1fr)); }
    .similares li { display: grid; grid-template-rows: 1fr auto; }
    .marcar { display: flex; align-items: center; gap: 0.625rem; min-height: 44px; font-weight: 500; cursor: pointer; }
    .varios { display: flex; flex-wrap: wrap; align-items: center; gap: 0.875rem 1.5rem; margin-top: 1.5rem; }
    .varios span { display: inline-flex; flex-wrap: wrap; gap: 0.25rem 1rem; font-weight: 500; }
    @media (max-width: 62rem) { .similares { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
    @media (max-width: 48rem) {
      .ficha, .detalles { grid-template-columns: minmax(0, 1fr); gap: 1.75rem; }
      .detalles { gap: 3rem; margin-block: 2rem; }
      .similares { gap: 1.75rem 0.875rem; }
    }
  `,
})
export class FichaProducto {
  readonly id = input.required<string>();

  /** Si se intenta el modelo 3D; pasa a false si el producto no tiene (le faltan fotos o medidas). */
  protected readonly con3d = signal(true);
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
  protected readonly errorCantidad = signal<string | null>(null);
  protected readonly valorando = signal(false);
  protected readonly errorResena = signal<string | null>(null);
  /** Parecidos marcados para añadirlos de una vez. */
  protected readonly marcados = signal<number[]>([]);
  protected readonly variosAnadidos = signal(false);
  protected readonly errorVarios = signal<string | null>(null);
  protected readonly sumaMarcados = computed(() =>
    (this.ficha()?.similares ?? []).filter((s) => this.marcados().includes(s.id)).reduce((suma, s) => suma + s.precioConIva, 0));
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
    this.elegida.set(-1);
    this.con3d.set(true);
    this.anadido.set(false);
    this.marcados.set([]);
    this.variosAnadidos.set(false);
    this.errorVarios.set(null);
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
    this.anadido.set(false);
    this.errorCantidad.set(revisar(this.cantidad, obligatorio, numero({ min: 1, max: p.quedan ?? this.maximo })));
    if (this.errorCantidad()) return;
    this.anadiendo.set(true);
    this.errorCarrito.set(null);
    try {
      await this.carrito.anadir(p.id, Number(this.cantidad));
      this.anadido.set(true);
    } catch (e) {
      this.errorCarrito.set(mensajeDeError(e));
    } finally {
      this.anadiendo.set(false);
    }
  }

  protected marcar(id: number): void {
    this.variosAnadidos.set(false);
    this.marcados.update((ids) => (ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id]));
  }

  /** De uno en uno, porque cada cambio del carrito devuelve el carrito entero. Los ya añadidos se desmarcan: si falla uno, no se repiten. */
  protected async anadirMarcados(): Promise<void> {
    this.anadiendo.set(true);
    this.errorVarios.set(null);
    try {
      for (const id of this.marcados()) {
        await this.carrito.anadir(id, 1);
        this.marcados.update((ids) => ids.filter((x) => x !== id));
      }
      this.variosAnadidos.set(true);
    } catch (e) {
      this.errorVarios.set(mensajeDeError(e));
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
