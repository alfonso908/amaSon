import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../../core/errores';
import { PaginaProductos, ProductoTienda } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { EstadoVista } from '../../ui/estado-vista';

/**
 * Portada. Lo primero es lo que más se busca en una paquetería: dónde está mi paquete.
 * La ruta en S del logo se dibuja grande con las cuatro fases reales de un envío.
 */
@Component({
  selector: 'app-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, DecimalPipe, EstadoVista, T],
  template: `
    <section class="portada">
      <div class="contenedor portada__rejilla">
        <div class="portada__texto">
          <h1>{{ "inicio.titulo" | t }}</h1>
          <p class="entrada">{{ "inicio.entrada" | t }}</p>
          <form class="buscador" (ngSubmit)="seguir()" role="search">
            <label for="numero-portada" class="solo-lectores">{{ "inicio.numero" | t }}</label>
            <input id="numero-portada" name="numero" [(ngModel)]="numero" placeholder="AMS000000001"
                   autocapitalize="characters" spellcheck="false" autocomplete="off" />
            <button type="submit" class="boton boton--principal">{{ "inicio.seguir" | t }}</button>
          </form>
          @if (aviso()) {
            <p class="aviso-campo" role="alert">{{ aviso() }}</p>
          }
        </div>

        <svg class="ruta" viewBox="0 0 360 380" role="img"
             [attr.aria-label]="'inicio.fases' | t">
          <path d="M60 340 H230 a70 70 0 0 0 0-140 H130 a70 70 0 0 1 0-140 H300"
                fill="none" stroke="var(--borde)" stroke-width="14" stroke-linecap="round" stroke-linejoin="round" />
          <path d="M60 340 H230 a70 70 0 0 0 0-140 H130 a70 70 0 0 1 0-140 H300"
                fill="none" stroke="var(--verde-oscuro)" stroke-width="4" stroke-dasharray="2 12" stroke-linecap="round" />
          <g class="parada"><circle cx="60" cy="340" r="11" /><text x="60" y="372" text-anchor="middle">{{ "estado.en_preparacion" | t }}</text></g>
          <g class="parada"><circle cx="300" cy="270" r="11" /><text x="320" y="275">{{ "estado.enviado" | t }}</text></g>
          <g class="parada"><circle cx="60" cy="130" r="11" /><text x="60" y="105" text-anchor="middle">{{ "estado.en_reparto" | t }}</text></g>
          <g class="parada parada--fin"><circle cx="300" cy="60" r="15" /><text x="300" y="30" text-anchor="middle">{{ "estado.entregado" | t }}</text></g>
        </svg>
      </div>
    </section>

    <section class="contenedor accesos" aria-labelledby="titulo-accesos">
      <h2 id="titulo-accesos" class="solo-lectores">{{ "inicio.accesos" | t }}</h2>
      <a routerLink="/puntos" class="acceso">
        <span class="acceso__titulo">{{ "inicio.punto.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.punto.texto" | t }}</span>
      </a>
      <a routerLink="/productos" class="acceso">
        <span class="acceso__titulo">{{ "inicio.tienda.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.tienda.texto" | t }}</span>
      </a>
      <a routerLink="/registro" [queryParams]="{ tipo: 'empresa' }" class="acceso">
        <span class="acceso__titulo">{{ "inicio.empresas.titulo" | t }}</span>
        <span class="acceso__texto">{{ "inicio.empresas.texto" | t }}</span>
      </a>
    </section>

    <section class="contenedor destacados" aria-labelledby="titulo-destacados">
      <div class="destacados__cabecera">
        <h2 id="titulo-destacados">{{ "inicio.destacados" | t }}</h2>
        <a routerLink="/productos">{{ "inicio.ver_productos" | t }}</a>
      </div>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="productos().length === 0"
                        [textoVacio]="'inicio.sin_productos' | t" (reintentar)="cargar()">
        <ul class="productos">
          @for (p of productos(); track p.id) {
            <li class="producto">
              <a [routerLink]="['/productos', p.id]" class="producto__nombre">{{ p.nombre }}</a>
              <span class="producto__precio">{{ p.precioConIva | currency }}</span>
              <span class="pequeno secundario">
                @if (p.valoracion !== null) {
                  {{ "producto.valoracion" | t: { nota: (p.valoracion | number: "1.1-1") } }}
                } @else {
                  {{ "producto.sin_resenas" | t }}
                }
              </span>
              @if (p.disponibilidad === "agotado") {
                <span class="pequeno agotado">{{ "estado.agotado" | t }}</span>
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
  protected readonly productos = signal<ProductoTienda[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.cargar();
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
