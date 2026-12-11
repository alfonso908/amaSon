import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../../core/errores';
import { ProductoDestacado } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';

/**
 * Portada. Lo primero es lo que más se busca en una paquetería: dónde está mi paquete.
 * La ruta en S del logo se dibuja grande con las cuatro fases reales de un envío.
 */
@Component({
  selector: 'app-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, DecimalPipe, EstadoVista],
  template: `
    <section class="portada">
      <div class="contenedor portada__rejilla">
        <div class="portada__texto">
          <h1>¿Dónde está tu paquete?</h1>
          <p class="entrada">Escribe el número de seguimiento que aparece en la confirmación de tu pedido.</p>
          <form class="buscador" (ngSubmit)="seguir()" role="search">
            <label for="numero-portada" class="solo-lectores">Número de seguimiento</label>
            <input id="numero-portada" name="numero" [(ngModel)]="numero" placeholder="AMS000000001"
                   autocapitalize="characters" spellcheck="false" autocomplete="off" />
            <button type="submit" class="boton boton--principal">Seguir envío</button>
          </form>
          @if (aviso()) {
            <p class="aviso-campo" role="alert">{{ aviso() }}</p>
          }
        </div>

        <svg class="ruta" viewBox="0 0 360 380" role="img"
             aria-label="Las cuatro fases de un envío: en preparación, enviado, en reparto y entregado">
          <path d="M60 340 H230 a70 70 0 0 0 0-140 H130 a70 70 0 0 1 0-140 H300"
                fill="none" stroke="var(--borde)" stroke-width="14" stroke-linecap="round" stroke-linejoin="round" />
          <path d="M60 340 H230 a70 70 0 0 0 0-140 H130 a70 70 0 0 1 0-140 H300"
                fill="none" stroke="var(--verde-oscuro)" stroke-width="4" stroke-dasharray="2 12" stroke-linecap="round" />
          <g class="parada"><circle cx="60" cy="340" r="11" /><text x="60" y="372" text-anchor="middle">En preparación</text></g>
          <g class="parada"><circle cx="300" cy="270" r="11" /><text x="320" y="275">Enviado</text></g>
          <g class="parada"><circle cx="60" cy="130" r="11" /><text x="60" y="105" text-anchor="middle">En reparto</text></g>
          <g class="parada parada--fin"><circle cx="300" cy="60" r="15" /><text x="300" y="30" text-anchor="middle">Entregado</text></g>
        </svg>
      </div>
    </section>

    <section class="contenedor accesos" aria-labelledby="titulo-accesos">
      <h2 id="titulo-accesos" class="solo-lectores">Qué puedes hacer</h2>
      <a routerLink="/puntos" class="acceso">
        <span class="acceso__titulo">Recoger en un punto</span>
        <span class="acceso__texto">Elige una tienda cercana y recoge cuando te venga bien con tu código.</span>
      </a>
      <a routerLink="/productos" class="acceso">
        <span class="acceso__titulo">Comprar en la tienda</span>
        <span class="acceso__texto">Productos de amaSón y de empresas colaboradoras, con el envío incluido en el seguimiento.</span>
      </a>
      <a routerLink="/registro" [queryParams]="{ tipo: 'empresa' }" class="acceso">
        <span class="acceso__titulo">Para empresas</span>
        <span class="acceso__texto">Crea una cuenta de empresa y consulta el estado de todos tus paquetes.</span>
      </a>
    </section>

    <section class="contenedor destacados" aria-labelledby="titulo-destacados">
      <div class="destacados__cabecera">
        <h2 id="titulo-destacados">Lo más vendido</h2>
        <a routerLink="/productos">Ver todos los productos</a>
      </div>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="productos().length === 0"
                        textoVacio="Todavía no hay productos a la venta." (reintentar)="cargar()">
        <ul class="productos">
          @for (p of productos(); track p.id) {
            <li class="producto">
              <a [routerLink]="['/productos', p.id]" class="producto__nombre">{{ p.nombre }}</a>
              <span class="producto__precio">{{ p.precio | currency }}</span>
              <span class="pequeno secundario">
                @if (p.valoracion !== null) {
                  {{ p.valoracion | number: '1.1-1' }} de 5 en las reseñas
                } @else {
                  Sin reseñas todavía
                }
              </span>
              @if (!p.disponible) {
                <span class="pequeno agotado">Agotado</span>
              }
            </li>
          }
        </ul>
      </app-estado-vista>
    </section>
  `,
  styles: `
    .portada { background: var(--verde-claro); border-bottom: 1px solid var(--borde); }
    .portada__rejilla {
      display: grid; grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr); align-items: center; gap: 2rem;
      padding-block: 3.5rem;
    }
    h1 { font-size: clamp(2.25rem, 6vw, 4rem); letter-spacing: -0.035em; line-height: 1.02; color: var(--verde-oscuro); margin-bottom: 1rem; }
    .entrada { font-size: var(--t-l); color: var(--texto-secundario); max-width: 34rem; }
    .buscador { display: flex; gap: 0.5rem; max-width: 34rem; }
    .buscador input { font-size: var(--t-l); min-height: 3.25rem; letter-spacing: 0.04em; }
    .buscador .boton { min-height: 3.25rem; flex: none; }
    .aviso-campo { color: var(--error); font-weight: 500; margin-top: 0.5rem; }

    .ruta { width: 100%; max-width: 22rem; justify-self: end; overflow: visible; }
    .parada circle { fill: var(--blanco); stroke: var(--verde-oscuro); stroke-width: 4; }
    .parada--fin circle { fill: var(--lima); }
    .parada text { font: 500 15px var(--fuente); fill: var(--texto); }

    .accesos { display: grid; grid-template-columns: repeat(3, 1fr); gap: 0; margin-block: 3rem; }
    .acceso {
      display: grid; gap: 0.375rem; align-content: start; padding: 0.5rem 1.5rem 0.75rem;
      border-left: 4px solid var(--borde); color: var(--texto); text-decoration: none;
    }
    .acceso:hover { border-left-color: var(--lima); color: var(--texto); }
    .acceso:hover .acceso__titulo { text-decoration: underline; }
    .acceso__titulo { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    .acceso__texto { color: var(--texto-secundario); }

    .destacados__cabecera { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.5rem 1rem; }
    .productos { list-style: none; padding: 0; margin: 1rem 0 0; display: grid; gap: 1rem; grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr)); }
    .producto { display: grid; gap: 0.25rem; padding: 1rem 0; border-top: 2px solid var(--verde-oscuro); }
    .producto__nombre { font-weight: 700; color: var(--texto); font-size: var(--t-l); }
    .producto__precio { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    .agotado { font-weight: 700; color: var(--error); }

    @media (max-width: 48rem) {
      .portada__rejilla { grid-template-columns: 1fr; padding-block: 2.5rem; }
      .ruta { display: none; }
      .buscador { flex-direction: column; }
      .accesos { grid-template-columns: 1fr; gap: 1.25rem; }
    }
  `,
})
export class Inicio {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected numero = '';
  protected readonly aviso = signal<string | null>(null);
  protected readonly productos = signal<ProductoDestacado[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<ProductoDestacado[]>('/api/publico/mas-vendidos', { params: { cantidad: 4 } }).subscribe({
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

  protected seguir(): void {
    const n = this.numero.trim().toUpperCase();
    if (!n) {
      this.aviso.set('Escribe el número de seguimiento.');
      return;
    }
    this.aviso.set(null);
    void this.router.navigate(['/seguimiento', n]);
  }
}
