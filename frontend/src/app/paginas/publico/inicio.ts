import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../../core/errores';
import { CategoriaTienda, PaginaProductos, ProductoTienda } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { EstadoVista } from '../../ui/estado-vista';
import { ilustracionDe } from '../../ui/ilustracion-producto';
import { TarjetaProducto } from '../tienda/tienda';

/**
 * Portada. A un lado, lo que más se busca en una paquetería: dónde está mi paquete. Al otro, el escaparate:
 * la ruta en S del logo, convertida en la estantería de los productos.
 */
@Component({
  selector: 'app-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, EstadoVista, TarjetaProducto, T],
  template: `
    <section class="portada">
      <div class="seguir">
        <h1>{{ "inicio.titulo" | t }}</h1>
        <p class="entrada">{{ "inicio.entrada" | t }}</p>
        <form class="buscador" (ngSubmit)="seguir()" role="search">
          <label for="numero-portada">{{ "inicio.numero" | t }}</label>
          <input id="numero-portada" name="numero" [(ngModel)]="numero" placeholder="AMS000000001"
                 autocapitalize="characters" spellcheck="false" autocomplete="off" />
          <button type="submit" class="boton boton--principal">{{ "inicio.seguir" | t }}</button>
        </form>
        @if (aviso()) {
          <p class="aviso-campo" role="alert">{{ aviso() }}</p>
        }
      </div>
      <div class="escaparate">
        <img src="/ilustraciones/escaparate.svg" width="620" height="600" [alt]="'inicio.escaparate' | t" />
        <a routerLink="/productos" class="boton boton--oscuro">{{ "inicio.tienda.titulo" | t }}</a>
      </div>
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

    <section class="contenedor bloque" aria-labelledby="titulo-destacados">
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

    @if (categorias().length) {
      <section class="contenedor bloque" aria-labelledby="titulo-categorias">
        <div class="bloque__cabecera"><h2 id="titulo-categorias">{{ "inicio.categorias" | t }}</h2></div>
        <ul class="categorias">
          @for (c of categorias(); track c.id) {
            <li>
              <a routerLink="/productos" [queryParams]="{ categoria: c.id }" class="categoria">
                <img [src]="dibujo(c)" alt="" width="110" height="110" loading="lazy" />
                <span class="categoria__nombre">{{ c.nombre }}</span>
                <span>{{ (c.productos === 1 ? "productos.uno" : "productos.total") | t: { n: c.productos } }}</span>
              </a>
            </li>
          }
        </ul>
      </section>
    }
  `,
  styles: `
    .portada { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
    .seguir {
      display: flex; flex-direction: column; justify-content: center; gap: 1.5rem; background: var(--verde-oscuro); color: var(--blanco);
      /* El texto empieza donde el resto de la página, aunque el fondo llegue al borde */
      padding: 5rem 3rem 5rem max(1.25rem, calc((100vw - var(--ancho-max)) / 2 + 1.25rem));
    }
    .seguir > * { margin: 0; }
    h1 { font-size: clamp(2.75rem, 5.4vw, 4.5rem); letter-spacing: -0.035em; line-height: 1; }
    .entrada { font-size: var(--t-l); color: var(--verde-claro); max-width: 32ch; }
    .buscador { display: flex; flex-wrap: wrap; gap: 0.625rem; max-width: 34rem; }
    .buscador label { flex: 1 1 100%; font-weight: 500; color: var(--verde-claro); }
    .buscador input { flex: 1 1 13rem; width: auto; min-width: 0; min-height: 3.5rem; border: 0; font-size: var(--t-l); font-weight: 500; letter-spacing: 0.04em; }
    .buscador .boton { flex: none; min-height: 3.5rem; }
    .seguir :focus-visible { outline-color: var(--lima); }
    .aviso-campo { color: var(--melocoton); font-weight: 700; }
    .escaparate { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 1.25rem; padding: 3rem 2.5rem 2.5rem; background: var(--verde-claro); }
    .escaparate img { width: 100%; max-width: 32rem; height: auto; }

    .accesos { display: grid; grid-template-columns: repeat(3, 1fr); gap: 0 2.5rem; margin-top: 1.5rem; }
    .acceso { display: grid; gap: 0.375rem; align-content: start; padding: 1.625rem 0; border-bottom: 2px solid var(--verde-oscuro); color: var(--texto); text-decoration: none; }
    .acceso:hover .acceso__titulo { text-decoration: underline; }
    .acceso__titulo { font-size: var(--t-xl); font-weight: 700; color: var(--verde-oscuro); }
    .acceso__texto { color: var(--texto-secundario); }

    .bloque { margin-top: 5rem; }
    .bloque__cabecera { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.5rem 1.5rem; margin-bottom: 1.5rem; }
    .bloque h2 { margin: 0; font-size: clamp(1.625rem, 3vw, 2.125rem); letter-spacing: -0.02em; color: var(--verde-oscuro); }
    .productos, .categorias { list-style: none; padding: 0; margin: 0; display: grid; gap: 2rem 1.5rem; grid-template-columns: repeat(4, minmax(0, 1fr)); }
    .productos li, .categorias li { display: grid; }
    .categorias { gap: 1rem; grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr)); }
    .categoria { display: grid; gap: 0.125rem; padding: 1rem; border-radius: var(--radio-panel); background: var(--verde-claro); color: var(--verde-oscuro); text-decoration: none; }
    .categoria img { justify-self: end; }
    .categoria__nombre { font-size: var(--t-l); font-weight: 700; }
    .categoria:hover .categoria__nombre { text-decoration: underline; }

    @media (max-width: 62rem) {
      .productos { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    }
    @media (max-width: 48rem) {
      .portada { grid-template-columns: minmax(0, 1fr); }
      .seguir { padding: 2.75rem 1.25rem 3rem; gap: 1.25rem; }
      .buscador .boton { flex: 1 1 100%; }
      .escaparate { padding: 2.25rem 1.25rem 1.75rem; }
      .escaparate img { max-width: 22rem; }
      .accesos { grid-template-columns: minmax(0, 1fr); margin-top: 0.5rem; }
      .acceso { padding: 1.125rem 0; }
      .bloque { margin-top: 3.25rem; }
      .productos { gap: 1.75rem 0.875rem; }
      .categorias { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.75rem; }
      .categorias li:last-child:nth-child(odd) { grid-column: 1 / -1; }
      .categoria img { width: 5.25rem; height: 5.25rem; }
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

  constructor() {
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
