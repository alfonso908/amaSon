import { HttpClient } from '@angular/common/http';
import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CarritoServicio } from '../../core/carrito';
import { mensajeDeError } from '../../core/errores';
import { ProductoTienda } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';

/** El carrito del navegador con los precios y el stock actuales de la tienda. */
@Component({
  selector: 'app-carrito',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, CurrencyPipe, EstadoVista],
  template: `
    <div class="contenedor pagina">
      <h1>Carrito</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="lineas().length === 0"
                        textoVacio="Tu carrito está vacío." (reintentar)="cargar()">
        <a vacio routerLink="/productos" class="boton boton--principal">Ver la tienda</a>
        <ul class="lineas">
          @for (l of lineas(); track l.idProducto) {
            <li>
              <div class="datos">
                @if (l.producto; as p) {
                  <a [routerLink]="['/productos', p.id]" class="nombre">{{ p.nombre }}</a>
                  <span class="pequeno secundario">{{ p.precio | currency }} por unidad</span>
                } @else {
                  <span class="nombre">Producto retirado</span>
                }
                @if (l.problema) {
                  <span class="problema">{{ l.problema }}</span>
                }
              </div>
              @if (l.producto; as p) {
                <input type="number" min="1" [max]="p.stock" [value]="l.cantidad" [attr.aria-label]="'Cantidad de ' + p.nombre"
                       (change)="cambiar(l.idProducto, $event)" />
                <span class="importe">{{ l.importe | currency }}</span>
              }
              <button type="button" class="boton boton--texto" (click)="carrito.quitar(l.idProducto)"
                      [attr.aria-label]="'Quitar ' + (l.producto?.nombre ?? 'el producto retirado')">Quitar</button>
            </li>
          }
        </ul>
        <div class="total">
          <p><strong>Subtotal: {{ subtotal() | currency }}</strong><br />
            <span class="secundario">Sin el envío ni el IVA, que se calculan en el siguiente paso.</span></p>
          @if (hayProblemas()) {
            <p class="problema" role="status">Corrige los productos marcados para continuar.</p>
          } @else {
            <a routerLink="/tramitar" class="boton boton--principal">Tramitar pedido</a>
          }
        </div>
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1 { margin: 0; }
    .lineas { list-style: none; margin: 0 0 1.5rem; padding: 0; border-top: 2px solid var(--verde-oscuro); }
    .lineas li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1.25rem; padding: 1rem 0; border-bottom: 1px solid var(--borde); }
    .datos { display: grid; gap: 0.125rem; flex: 1 1 14rem; }
    .nombre { font-weight: 700; color: var(--texto); }
    .lineas input { width: 5.5rem; }
    .importe { min-width: 5.5rem; text-align: right; font-weight: 700; }
    .problema { color: var(--error); font-weight: 500; }
    .total { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem; }
    .total p { margin: 0; }
  `,
})
export class Carrito {
  private readonly http = inject(HttpClient);
  protected readonly carrito = inject(CarritoServicio);
  private readonly productos = signal<ProductoTienda[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  protected readonly lineas = computed(() =>
    this.carrito.lineas().map((l) => {
      const producto = this.productos().find((p) => p.id === l.idProducto);
      return { ...l, producto, importe: (producto?.precio ?? 0) * l.cantidad, problema: problemaDe(producto, l.cantidad) };
    }),
  );
  protected readonly subtotal = computed(() => this.lineas().reduce((s, l) => s + l.importe, 0));
  protected readonly hayProblemas = computed(() => this.lineas().some((l) => l.problema));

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

  protected cambiar(idProducto: number, evento: Event): void {
    const campo = evento.target as HTMLInputElement;
    this.carrito.poner(idProducto, campo.valueAsNumber);
    campo.value = String(this.carrito.cantidadDe(idProducto));
  }
}

function problemaDe(producto: ProductoTienda | undefined, cantidad: number): string | null {
  if (!producto) return 'Ya no está a la venta.';
  if (producto.stock === 0) return 'Agotado.';
  return cantidad > producto.stock ? `Solo quedan ${producto.stock} unidades.` : null;
}
