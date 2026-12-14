import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { ESTILOS_OFICINA, PaginaDe, Paginador, PantallaOficina } from './comun';

export interface AlertaVista {
  id: number;
  tipo: string;
  mensaje: string;
  claveTexto: string | null;
  parametros: string | null;
  fecha: string;
  leida: boolean;
  departamento: string | null;
  paquete: string | null;
}

interface PanelDia {
  pedidosPorRevisar: number | null;
  pedidosSinAlbaran: number | null;
  albaranesPorFacturar: number | null;
  correosSinLeer: number | null;
  facturasSinPagar: number | null;
  facturasVencidas: number | null;
  reclamacionesAbiertas: number | null;
  solicitudes: { clave: string; n: number }[] | null;
  contactosPendientes: number | null;
  productosStockBajo: number | null;
  alertasSinLeer: number;
  ultimasAlertas: AlertaVista[];
}

interface Resultado {
  tipo: 'cliente' | 'producto' | 'pedido' | 'paquete';
  id: number | null;
  titulo: string;
  detalle: string | null;
  estado: string | null;
}

/** El aviso en el idioma de quien lo lee si su clave tiene texto; si no, el que guardó la base de datos. */
export function textoAlerta(a: AlertaVista): string {
  if (!a.claveTexto) return a.mensaje;
  let parametros: Record<string, string | number> = {};
  try {
    parametros = a.parametros ? JSON.parse(a.parametros) : {};
  } catch {
    return a.mensaje;
  }
  const texto = t(a.claveTexto, parametros);
  return texto === a.claveTexto ? a.mensaje : texto;
}

/** Buscador general: lleva a /admin/buscar?q=… */
@Component({
  selector: 'app-buscador',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, T],
  template: `
    <form role="search" class="buscador" (submit)="$event.preventDefault(); buscar()">
      <label for="buscar-q">{{ 'admin.buscar.etiqueta' | t }}</label>
      <div>
        <input id="buscar-q" name="q" type="search" [(ngModel)]="texto" [placeholder]="'admin.buscar.ejemplo' | t" />
        <button type="submit" class="boton boton--oscuro">{{ 'admin.buscar' | t }}</button>
      </div>
    </form>
  `,
  styles: `
    .buscador { display: grid; gap: 0.375rem; margin-bottom: 1.5rem; max-width: 40rem; }
    .buscador label { font-weight: 500; }
    .buscador div { display: flex; gap: 0.5rem; }
    .buscador input { flex: 1; min-width: 0; }
  `,
})
export class Buscador {
  readonly inicial = input('');
  private readonly router = inject(Router);
  protected texto = '';

  constructor() {
    effect(() => (this.texto = this.inicial()));
  }

  protected buscar(): void {
    void this.router.navigate(['/admin/buscar'], { queryParams: { q: this.texto.trim() } });
  }
}

/** Panel del día: solo salen las cifras de lo que el usuario puede ver (la API manda null en lo demás). */
@Component({
  selector: 'app-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, T, EstadoVista, Buscador],
  template: `
    <h1>{{ 'admin.panel.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'admin.panel.entrada' | t }}</p>
    <app-buscador />

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as p) {
        <ul class="cifras">
          @for (c of cifras(); track c.texto) {
            <li>
              @if (c.ruta) {
                <a [routerLink]="c.ruta" [queryParams]="c.filtro" class="cifra" [class.cifra--aviso]="c.n > 0 && c.aviso">
                  <span class="cifra__n">{{ c.n }}</span><span>{{ c.texto | t }}</span>
                </a>
              } @else {
                <div class="cifra" [class.cifra--aviso]="c.n > 0 && c.aviso"><span class="cifra__n">{{ c.n }}</span><span>{{ c.texto | t }}</span></div>
              }
            </li>
          }
        </ul>

        @if (p.solicitudes) {
          <section class="panel" aria-labelledby="titulo-solicitudes">
            <h2 id="titulo-solicitudes">{{ 'admin.panel.solicitudes' | t }}</h2>
            @if (p.solicitudes.length) {
              <ul class="etiquetas">
                @for (s of p.solicitudes; track s.clave) {<li><strong>{{ s.n }}</strong> {{ 'admin.solicitud.' + s.clave | t }}</li>}
              </ul>
            } @else {
              <p class="secundario">{{ 'admin.panel.sin_solicitudes' | t }}</p>
            }
          </section>
        }

        <section class="panel" aria-labelledby="titulo-alertas">
          <div class="cabecera-ficha">
            <h2 id="titulo-alertas">{{ 'admin.panel.alertas' | t: { n: p.alertasSinLeer } }}</h2>
            <a routerLink="/admin/alertas" class="volver">{{ 'admin.panel.ver_alertas' | t }}</a>
          </div>
          @if (p.ultimasAlertas.length) {
            <ul class="alertas">
              @for (a of p.ultimasAlertas; track a.id) {
                <li><span>{{ texto(a) }}</span> <span class="pequeno secundario">{{ a.fecha | date: ('formato.dia_hora' | t) }}</span></li>
              }
            </ul>
          } @else {
            <p class="secundario">{{ 'admin.alertas.vacia' | t }}</p>
          }
        </section>
      }
    </app-estado-vista>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    ul { list-style: none; margin: 0; padding: 0; }
    .cifras { display: grid; grid-template-columns: repeat(auto-fill, minmax(12rem, 1fr)); gap: 0.75rem; margin-bottom: 1.25rem; }
    .cifra { display: grid; gap: 0.25rem; padding: 1rem 1.25rem; min-height: 6rem; background: var(--blanco); border: 1px solid var(--borde);
             border-radius: var(--radio-panel); color: var(--texto); text-decoration: none; }
    .cifra:hover { border-color: var(--verde-oscuro); }
    .cifra__n { font-size: 2rem; font-weight: 700; line-height: 1; color: var(--verde-oscuro); }
    .cifra--aviso { border-left: 6px solid var(--melocoton); }
    .etiquetas { display: flex; flex-wrap: wrap; gap: 0.5rem 1.5rem; }
    .alertas { display: grid; gap: 0.5rem; }
    .alertas li { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 0.5rem; border-bottom: 1px solid var(--borde); padding-bottom: 0.5rem; }
  `,
})
export class Panel extends PantallaOficina<PanelDia> {
  protected readonly texto = textoAlerta;
  protected readonly cifras = computed(() => {
    const p = this.datos();
    if (!p) return [];
    const todas = [
      { n: p.pedidosPorRevisar, texto: 'admin.panel.pedidos_revisar', ruta: '/admin/pedidos', filtro: { estado: 'pendiente' }, aviso: true },
      { n: p.pedidosSinAlbaran, texto: 'admin.panel.sin_albaran', ruta: '/admin/pedidos', filtro: { estado: 'en_curso' }, aviso: false },
      { n: p.albaranesPorFacturar, texto: 'admin.panel.por_facturar', ruta: '/admin/albaranes', filtro: { pendientes: 'facturar' }, aviso: true },
      { n: p.facturasSinPagar, texto: 'admin.panel.facturas_sin_pagar', ruta: '/admin/facturas', filtro: { estado: 'sin_pagar' }, aviso: false },
      { n: p.facturasVencidas, texto: 'admin.panel.facturas_vencidas', ruta: '/admin/facturas', filtro: { estado: 'vencida' }, aviso: true },
      { n: p.correosSinLeer, texto: 'admin.panel.correos', ruta: '/correo/entrada', filtro: {}, aviso: false },
      { n: p.contactosPendientes, texto: 'admin.panel.contactos', ruta: '/lista-confianza', filtro: {}, aviso: true },
      { n: p.productosStockBajo, texto: 'admin.panel.stock_bajo', ruta: '/admin/productos', filtro: { estado: 'stock_bajo' }, aviso: true },
      { n: p.reclamacionesAbiertas, texto: 'admin.panel.reclamaciones', ruta: '', filtro: {}, aviso: true },   // la pantalla de reclamaciones llega en la fase 9
    ];
    return todas.filter((c): c is typeof c & { n: number } => c.n !== null);
  });

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/panel';
  }
}

/** Resultados del buscador general, agrupados por tipo. */
@Component({
  selector: 'app-buscar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T, EstadoVista, EtiquetaEstado, Buscador],
  template: `
    <h1>{{ 'admin.buscar.titulo' | t }}</h1>
    <app-buscador [inicial]="q() ?? ''" />
    @if (q()) {
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.length" [textoVacio]="'admin.buscar.nada' | t: { q: q() }" (reintentar)="cargar()">
        @for (g of grupos(); track g.tipo) {
          <section class="panel" [attr.aria-labelledby]="'grupo-' + g.tipo">
            <h2 [id]="'grupo-' + g.tipo">{{ 'admin.buscar.' + g.tipo | t }}</h2>
            <ul>
              @for (r of g.lista; track $index) {
                <li>
                  <a [routerLink]="enlace(r).ruta" [queryParams]="enlace(r).params">{{ r.titulo }}</a>
                  @if (r.detalle) {<span class="secundario"> {{ r.detalle }}</span>}
                  @if (r.estado) { <app-etiqueta-estado [estado]="r.estado" />}
                </li>
              }
            </ul>
          </section>
        }
      </app-estado-vista>
    }
  `,
  styles: `
    ${ESTILOS_OFICINA}
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; min-height: 44px; }
  `,
})
export class Buscar extends PantallaOficina<Resultado[]> {
  readonly q = input<string>();
  protected readonly grupos = computed(() =>
    (['cliente', 'producto', 'pedido', 'paquete'] as const)
      .map((tipo) => ({ tipo, lista: (this.datos() ?? []).filter((r) => r.tipo === tipo) }))
      .filter((g) => g.lista.length),
  );

  constructor() {
    super();
    effect(() => {
      if (this.q()) void this.cargar();
    });
  }

  protected url(): string {
    return '/api/admin/buscar';
  }

  protected override parametros() {
    return { q: this.q() ?? '' };
  }

  protected enlace(r: Resultado): { ruta: string; params: Record<string, string> } {
    switch (r.tipo) {
      case 'cliente':
        return { ruta: '/admin/clientes', params: { q: r.detalle?.split(' · ')[0] ?? r.titulo } };
      case 'producto':
        return { ruta: `/admin/productos/${r.id}`, params: {} };
      case 'pedido':
        return { ruta: `/admin/pedidos/${r.id}`, params: {} };
      default:
        return r.id ? { ruta: `/admin/pedidos/${r.id}`, params: {} } : { ruta: '/seguimiento', params: { numero: r.titulo } };
    }
  }
}

/** Alertas del usuario y de su departamento; con el permiso de alertas, también las de todos. */
@Component({
  selector: 'app-alertas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, T, Aviso, EstadoVista, Paginador],
  template: `
    <h1>{{ 'admin.alertas.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'admin.alertas.entrada' | t }}</p>
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <div class="barra">
      <label class="check"><input type="checkbox" [ngModel]="sinLeer()" (ngModelChange)="sinLeer.set($event); pagina.set(1); cargar()" /> {{ 'admin.alertas.sin_leer' | t }}</label>
      @if (puedeVerTodas) {
        <label class="check"><input type="checkbox" [ngModel]="todas()" (ngModelChange)="todas.set($event); pagina.set(1); cargar()" /> {{ 'admin.alertas.todas' | t }}</label>
      }
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.alertas.vacia' | t" (reintentar)="cargar()">
      <ul class="alertas">
        @for (a of datos()?.elementos; track a.id) {
          <li [class.leida]="a.leida">
            <div>
              <p><strong>{{ texto(a) }}</strong></p>
              <p class="pequeno secundario">
                {{ a.fecha | date: ('formato.dia_hora' | t) }} · {{ 'admin.alerta.tipo.' + a.tipo | t }}
                @if (a.departamento) { · {{ a.departamento }} }
                · {{ (a.leida ? 'admin.alertas.leida' : 'admin.alertas.no_leida') | t }}
              </p>
            </div>
            <button type="button" class="boton" [disabled]="ocupado()" (click)="marcar(a)">
              {{ (a.leida ? 'admin.alertas.marcar_no_leida' : 'admin.alertas.marcar_leida') | t }}
            </button>
          </li>
        }
      </ul>
      <app-paginador [pagina]="datos()?.pagina ?? 1" [paginas]="datos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />
    </app-estado-vista>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .check { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }
    .alertas { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .alertas li { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.75rem;
                  background: var(--blanco); border: 1px solid var(--borde); border-left: 6px solid var(--melocoton); border-radius: var(--radio-panel); padding: 0.75rem 1rem; }
    .alertas li.leida { border-left-color: var(--borde); }
    .alertas p { margin: 0; }
  `,
})
export class Alertas extends PantallaOficina<PaginaDe<AlertaVista>> {
  protected readonly puedeVerTodas = inject(SesionServicio).tienePermiso('alertas');
  protected readonly texto = textoAlerta;
  protected readonly sinLeer = signal(true);
  protected readonly todas = signal(false);
  protected readonly pagina = signal(1);

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/alertas';
  }

  protected override parametros() {
    return { sinLeer: this.sinLeer(), todas: this.todas(), pagina: this.pagina() };
  }

  protected marcar(a: AlertaVista): void {
    void this.accion(() => firstValueFrom(this.http.put(`/api/admin/alertas/${a.id}/leida`, { leida: !a.leida })), '');
  }
}
