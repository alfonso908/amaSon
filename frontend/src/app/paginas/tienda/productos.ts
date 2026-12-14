import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CarritoServicio } from '../../core/carrito';
import { mensajeDeError } from '../../core/errores';
import { ProductoTienda } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';

/** Lista de la tienda y, con un id en la ruta, la ficha de ese producto. */
@Component({
  selector: 'app-productos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, DecimalPipe, EstadoVista],
  template: `
    <div class="contenedor pagina">
      @if (id()) {
        <a routerLink="/productos">Volver a la tienda</a>
      } @else {
        <h1>Productos</h1>
        <p class="secundario">Material de embalaje y envío. Los precios no incluyen el IVA: lo verás desglosado antes de confirmar.</p>
      }

      <!-- Siempre en la página, para que el lector de pantalla anuncie los cambios -->
      <p class="anadido" role="status">
        @if (anadido(); as nombre) {
          «{{ nombre }}» está en el carrito. <a routerLink="/carrito">Ver el carrito</a>
        }
      </p>

      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="id() ? !producto() : productos().length === 0"
                        [textoVacio]="id() ? 'Este producto ya no está a la venta.' : 'Todavía no hay productos a la venta.'"
                        (reintentar)="cargar()">
        @if (producto(); as p) {
          <article class="ficha">
            @if (p.categoria) {
              <p class="secundario">{{ p.categoria }}</p>
            }
            <h1>{{ p.nombre }}</h1>
            @if (p.imagenUrl) {
              <img [src]="p.imagenUrl" [alt]="p.nombre" />
            }
            <p class="precio">{{ p.precio | currency }} <span class="pequeno secundario">+ {{ p.ivaPorcentaje | number }} % de IVA</span></p>
            @if (p.descripcion) {
              <p>{{ p.descripcion }}</p>
            }
            <dl>
              <dt>Peso</dt><dd>{{ p.pesoKg | number }} kg</dd>
              @if (p.altoCm && p.anchoCm && p.largoCm) {
                <dt>Medidas</dt><dd>{{ p.largoCm | number }} × {{ p.anchoCm | number }} × {{ p.altoCm | number }} cm</dd>
              }
              <dt>Frágil</dt><dd>{{ p.fragil ? 'Sí' : 'No' }}</dd>
              <dt>Disponibilidad</dt><dd>{{ p.stock > 0 ? p.stock + ' unidades' : 'Agotado' }}</dd>
            </dl>
            @if (p.stock > 0) {
              <form class="comprar" (ngSubmit)="anadir(p, cantidad)">
                <label for="cantidad">Cantidad</label>
                <input id="cantidad" name="cantidad" type="number" min="1" [max]="p.stock" [(ngModel)]="cantidad" />
                <button type="submit" class="boton boton--principal">Añadir al carrito</button>
              </form>
            }
          </article>
        } @else {
          <ul class="productos">
            @for (p of productos(); track p.id) {
              <li class="producto">
                <a [routerLink]="['/productos', p.id]" class="nombre">{{ p.nombre }}</a>
                <span class="pequeno secundario">{{ p.categoria }}</span>
                <span class="precio">{{ p.precio | currency }}</span>
                @if (p.stock > 0) {
                  <button type="button" class="boton" (click)="anadir(p, 1)" [attr.aria-label]="'Añadir al carrito: ' + p.nombre">Añadir al carrito</button>
                } @else {
                  <span class="agotado">Agotado</span>
                }
              </li>
            }
          </ul>
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; }
    h1, .pagina > p { margin: 0; }
    .anadido { font-weight: 500; min-height: 1.5rem; }
    .productos { list-style: none; padding: 0; margin: 0; display: grid; gap: 1.5rem; grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr)); }
    .producto { display: grid; gap: 0.375rem; align-content: start; padding: 1rem 0; border-top: 2px solid var(--verde-oscuro); }
    .nombre { font-weight: 700; color: var(--texto); font-size: var(--t-l); }
    .precio { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    .precio .pequeno { font-size: var(--t-s); font-weight: 400; }
    .agotado { font-weight: 700; color: var(--error); min-height: 44px; display: flex; align-items: center; }
    .ficha { display: grid; gap: 1rem; max-width: 40rem; }
    .ficha p, .ficha h1 { margin: 0; }
    dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.375rem 1.5rem; margin: 0; }
    dt { color: var(--texto-secundario); }
    dd { margin: 0; }
    .comprar { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; }
    .comprar label { font-weight: 500; }
    .comprar input { width: 6rem; }
  `,
})
export class Productos {
  /** Desde la ruta /productos/:id. */
  readonly id = input(undefined, { transform: (v: unknown) => (v === undefined ? undefined : numberAttribute(v, -1)) });
  private readonly http = inject(HttpClient);
  private readonly carrito = inject(CarritoServicio);
  protected readonly productos = signal<ProductoTienda[]>([]);
  protected readonly producto = computed(() => this.productos().find((p) => p.id === this.id()));
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly anadido = signal<string | null>(null);
  protected cantidad = 1;

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<ProductoTienda[]>('/api/tienda/productos').subscribe({
      next: (p) => {
        this.productos.set(p);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected anadir(p: ProductoTienda, cantidad: number): void {
    this.carrito.poner(p.id, Math.min(this.carrito.cantidadDe(p.id) + Math.max(Math.trunc(cantidad) || 1, 1), p.stock));
    this.anadido.set(p.nombre);
  }
}
