import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { dia, fecha, numero, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Creado, ESTILOS_OFICINA, PaginaDe, Paginador, PantallaOficina } from './comun';

interface CompraAdmin {
  id: number;
  numero: string;
  idProveedor: number;
  proveedor: string;
  fecha: string;
  estado: string;
  fechaPrevista: string | null;
  total: number;
}

interface CompraDetalle {
  resumen: CompraAdmin;
  subtotal: number;
  impuestos: number;
  observaciones: string | null;
  fechaRecepcion: string | null;
  registradoPor: string | null;
  lineas: { idProducto: number; sku: string; nombre: string; cantidad: number; precioUnitario: number; importe: number }[];
}

interface ProveedorBreve {
  id: number;
  nombre: string;
  activo: boolean;
}

interface ProductoBreve {
  id: number;
  sku: string;
  nombre: string;
  stock: number;
  stockMinimo: number | null;
  idProveedor: number;
}

/** Pedidos a proveedores. Al recibirlos entra el stock (lo hace un trigger). */
@Component({
  selector: 'app-compras',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <div class="cabecera-ficha">
      <h1>{{ 'admin.compras.titulo' | t }}</h1>
      @if (puedeEditar) {<a routerLink="/admin/compras/nueva" class="boton boton--principal">{{ 'admin.compras.nueva' | t }}</a>}
    </div>
    <p class="intro secundario">{{ 'admin.compras.entrada' | t }}</p>
    <div class="barra">
      <div><label for="f-estado">{{ 'admin.estado' | t }}</label>
        <select id="f-estado" [(ngModel)]="fEstado" (ngModelChange)="pagina.set(1); cargar()">
          <option value="">{{ 'admin.todas' | t }}</option>
          @for (e of estados; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
        </select></div>
    </div>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.compras.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'admin.compras.titulo' | t }}</caption>
          <thead><tr><th scope="col">{{ 'admin.col.numero' | t }}</th><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.campo.proveedor' | t }}</th>
            <th scope="col">{{ 'admin.compras.prevista' | t }}</th><th scope="col">{{ 'admin.estado' | t }}</th><th scope="col" class="num">{{ 'admin.col.total' | t }}</th></tr></thead>
          <tbody>
            @for (c of datos()?.elementos; track c.id) {
              <tr>
                <td><a [routerLink]="['/admin/compras', c.id]">{{ c.numero }}</a></td>
                <td>{{ c.fecha | date: ('formato.fecha' | t) }}</td>
                <td>{{ c.proveedor }}</td>
                <td>{{ c.fechaPrevista ? (c.fechaPrevista | date: ('formato.fecha' | t)) : '—' }}</td>
                <td><app-etiqueta-estado [estado]="c.estado" /></td>
                <td class="num">{{ c.total | currency }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <app-paginador [pagina]="datos()?.pagina ?? 1" [paginas]="datos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA,
})
export class Compras extends PantallaOficina<PaginaDe<CompraAdmin>> {
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('proveedores', 'editar');
  protected readonly estados = ['borrador', 'enviada', 'recibida', 'cancelada'];
  protected readonly pagina = signal(1);
  protected fEstado = '';

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/compras';
  }

  protected override parametros() {
    return { estado: this.fEstado, pagina: this.pagina() };
  }
}

/** Una compra: sus líneas y los pasos borrador → enviada → recibida. */
@Component({
  selector: 'app-compra',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, RouterLink, T, Aviso, EstadoVista, EtiquetaEstado],
  template: `
    <a routerLink="/admin/compras" class="volver">{{ 'admin.compras.volver' | t }}</a>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as c) {
        <div class="cabecera-ficha">
          <h1>{{ 'admin.compra' | t }} {{ c.resumen.numero }} <app-etiqueta-estado [estado]="c.resumen.estado" /></h1>
          @if (puedeEditar) {
            <div class="acciones">
              @if (c.resumen.estado === 'borrador') {
                <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="cambiar(c, 'enviada')">{{ 'admin.compra.enviar' | t }}</button>
              }
              @if (c.resumen.estado === 'enviada') {
                <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="cambiar(c, 'recibida')">{{ 'admin.compra.recibir' | t }}</button>
              }
              @if (c.resumen.estado === 'borrador' || c.resumen.estado === 'enviada') {
                <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="cambiar(c, 'cancelada')">{{ 'admin.compra.cancelar' | t }}</button>
              }
            </div>
          }
        </div>
        <section class="panel">
          <dl class="datos">
            <div><dt>{{ 'admin.campo.proveedor' | t }}</dt><dd>{{ c.resumen.proveedor }}</dd></div>
            <div><dt>{{ 'admin.col.fecha' | t }}</dt><dd>{{ c.resumen.fecha | date: ('formato.fecha' | t) }}</dd></div>
            <div><dt>{{ 'admin.compras.prevista' | t }}</dt><dd>{{ c.resumen.fechaPrevista ? (c.resumen.fechaPrevista | date: ('formato.fecha' | t)) : '—' }}</dd></div>
            @if (c.fechaRecepcion) {<div><dt>{{ 'admin.compras.recibida' | t }}</dt><dd>{{ c.fechaRecepcion | date: ('formato.dia_hora' | t) }}</dd></div>}
            @if (c.registradoPor) {<div><dt>{{ 'admin.pedido.registrado' | t }}</dt><dd>{{ c.registradoPor }}</dd></div>}
          </dl>
          @if (c.observaciones) {<p><strong>{{ 'admin.albaran.observaciones' | t }}:</strong> {{ c.observaciones }}</p>}
        </section>
        <div class="tabla-contenedor">
          <table class="tabla">
            <thead><tr><th scope="col">{{ 'admin.col.referencia' | t }}</th><th scope="col">{{ 'admin.col.producto' | t }}</th><th scope="col" class="num">{{ 'admin.col.cantidad' | t }}</th>
              <th scope="col" class="num">{{ 'admin.col.precio' | t }}</th><th scope="col" class="num">{{ 'admin.col.base' | t }}</th></tr></thead>
            <tbody>
              @for (l of c.lineas; track l.idProducto) {
                <tr><td>{{ l.sku }}</td><td>{{ l.nombre }}</td><td class="num">{{ l.cantidad }}</td><td class="num">{{ l.precioUnitario | currency }}</td><td class="num">{{ l.importe | currency }}</td></tr>
              }
            </tbody>
          </table>
        </div>
        <dl class="totales">
          <div><dt>{{ 'admin.col.base' | t }}</dt><dd>{{ c.subtotal | currency }}</dd></div>
          <div><dt>{{ 'admin.col.iva' | t }}</dt><dd>{{ c.impuestos | currency }}</dd></div>
          <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ c.resumen.total | currency }}</dd></div>
        </dl>
      }
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA,
})
export class CompraFicha extends PantallaOficina<CompraDetalle> {
  readonly id = input.required<string>();
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('proveedores', 'editar');

  constructor() {
    super();
    effect(() => void (this.id() && this.cargar()));
  }

  protected url(): string {
    return `/api/admin/compras/${this.id()}`;
  }

  protected async cambiar(c: CompraDetalle, estado: 'enviada' | 'recibida' | 'cancelada'): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t(`admin.compra.${estado}.titulo`, { numero: c.resumen.numero }),
      mensaje: t(`admin.compra.${estado}.mensaje`),
      confirmar: t(estado === 'enviada' ? 'admin.compra.enviar' : estado === 'recibida' ? 'admin.compra.recibir' : 'admin.compra.cancelar'),
      peligro: estado !== 'enviada',
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.put(`/api/admin/compras/${c.resumen.id}/estado`, { estado })), t('admin.compra.cambiada', { estado: t('estado.' + estado) }));
  }
}

interface LineaCompra {
  producto: ProductoBreve;
  cantidad: number;
  precio: number | null;
}

/** Nueva compra en borrador: proveedor y productos suyos (los que van bajos de stock salen primero). */
@Component({
  selector: 'app-nueva-compra',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, T, Aviso, CampoError, EtiquetaEstado],
  template: `
    <a routerLink="/admin/compras" class="volver">{{ 'admin.compras.volver' | t }}</a>
    <h1>{{ 'admin.compras.nueva' | t }}</h1>
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <form class="panel formulario" (submit)="$event.preventDefault(); crear()">
      <div class="formulario__fila">
        <div><label for="prov">{{ 'admin.campo.proveedor' | t }}</label>
          <select id="prov" name="prov" [ngModel]="idProveedor()" campoError="proveedor" [errores]="errores" (ngModelChange)="elegirProveedor($event)">
            <option [ngValue]="null">{{ 'admin.elige' | t }}</option>
            @for (p of proveedores(); track p.id) {<option [ngValue]="p.id">{{ p.nombre }}</option>}
          </select></div>
        <div><label for="prevista">{{ 'admin.compras.prevista' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
          <input id="prevista" name="prevista" type="date" [min]="hoy" [(ngModel)]="fechaPrevista" campoError="prevista" [errores]="errores" /></div>
      </div>

      @if (idProveedor()) {
        <h2>{{ 'mis_pedidos.productos' | t }}</h2>
        <div class="barra">
          <div><label for="b-prod">{{ 'admin.nuevo.buscar_producto' | t }}</label>
            <input id="b-prod" name="bprod" type="search" [(ngModel)]="textoProducto" (keydown.enter)="$event.preventDefault(); cargarProductos()" /></div>
          <button type="button" class="boton" (click)="cargarProductos()">{{ 'admin.buscar' | t }}</button>
        </div>
        @if (productosProveedor().length) {
          <ul class="opciones">
            @for (p of productosProveedor(); track p.id) {
              <li><button type="button" class="boton" (click)="anadir(p)">{{ p.nombre }} ({{ 'admin.col.stock' | t }}: {{ p.stock }})
                @if (p.stockMinimo !== null && p.stock < p.stockMinimo) { <app-etiqueta-estado estado="pocas" />}</button></li>
            }
          </ul>
        } @else {<p class="secundario">{{ 'admin.compras.sin_productos' | t }}</p>}
      }

      @if (lineas().length) {
        <div class="tabla-contenedor">
          <table class="tabla">
            <thead><tr><th scope="col">{{ 'admin.col.producto' | t }}</th><th scope="col">{{ 'admin.col.cantidad' | t }}</th>
              <th scope="col">{{ 'admin.compras.precio_coste' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
            <tbody>
              @for (l of lineas(); track l.producto.id) {
                <tr>
                  <td>{{ l.producto.nombre }}</td>
                  <td><label class="solo-lectores" [for]="'c-' + l.producto.id">{{ 'admin.col.cantidad' | t }}</label>
                    <input [id]="'c-' + l.producto.id" [name]="'c-' + l.producto.id" type="number" min="1" step="1" class="corto" [(ngModel)]="l.cantidad" [campoError]="'c-' + l.producto.id" [errores]="errores" /></td>
                  <td><label class="solo-lectores" [for]="'p-' + l.producto.id">{{ 'admin.compras.precio_coste' | t }}</label>
                    <input [id]="'p-' + l.producto.id" [name]="'p-' + l.producto.id" type="number" min="0" step="0.01" class="corto" [(ngModel)]="l.precio" [campoError]="'p-' + l.producto.id" [errores]="errores" /></td>
                  <td><button type="button" class="boton boton--texto" (click)="quitar(l)">{{ 'carrito.quitar' | t }}</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
      <div>
        <label for="obs">{{ 'admin.albaran.observaciones' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
        <textarea id="obs" name="obs" rows="2" maxlength="2000" [(ngModel)]="observaciones"></textarea>
      </div>
      <div class="formulario__acciones"><button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ 'admin.compras.crear' | t }}</button></div>
    </form>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .opciones { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .corto { width: 7rem; }
    textarea { width: 100%; }
    h2 { font-size: var(--t-m); margin: 0; }
  `,
})
export class NuevaCompra extends PantallaOficina<null> {
  private readonly router = inject(Router);
  protected readonly proveedores = signal<ProveedorBreve[]>([]);
  protected readonly productos = signal<ProductoBreve[]>([]);
  protected readonly idProveedor = signal<number | null>(null);
  protected readonly lineas = signal<LineaCompra[]>([]);
  /** Los que van bajos de stock, primero. */
  protected readonly productosProveedor = computed(() => [...this.productos()].sort((a, b) => Number(this.bajo(b)) - Number(this.bajo(a))));
  protected readonly errores = new Errores();
  protected readonly hoy = dia();
  protected fechaPrevista = '';
  protected textoProducto = '';
  protected observaciones = '';

  constructor() {
    super();
    this.cargando.set(false);
    void this.cargarListas();
  }

  protected url(): string {
    return '';
  }

  private bajo(p: ProductoBreve): boolean {
    return p.stockMinimo !== null && p.stock < p.stockMinimo;
  }

  private async cargarListas(): Promise<void> {
    try {
      const prov = await firstValueFrom(this.http.get<ProveedorBreve[]>('/api/admin/proveedores'));
      this.proveedores.set(prov.filter((p) => p.activo));
    } catch {
      this.errorAccion.set(t('admin.error.cargar'));
    }
  }

  protected elegirProveedor(id: number | null): void {
    this.idProveedor.set(id);
    this.lineas.set([]);
    this.productos.set([]);
    this.textoProducto = '';
    if (id) void this.cargarProductos();
  }

  /** Productos activos del proveedor (la primera página de la API; para otros, se busca por nombre). */
  protected async cargarProductos(): Promise<void> {
    try {
      const r = await firstValueFrom(this.http.get<PaginaDe<ProductoBreve>>('/api/admin/productos', {
        params: { proveedor: this.idProveedor()!, estado: 'activos', q: this.textoProducto.trim() },
      }));
      this.productos.set(r.elementos);
    } catch {
      this.errorAccion.set(t('admin.error.cargar'));
    }
  }

  protected anadir(p: ProductoBreve): void {
    if (!this.lineas().some((l) => l.producto.id === p.id)) this.lineas.update((ls) => [...ls, { producto: p, cantidad: 1, precio: null }]);
  }

  protected quitar(l: LineaCompra): void {
    this.lineas.update((ls) => ls.filter((x) => x !== l));
  }

  protected async crear(): Promise<void> {
    this.errorAccion.set(null);
    const bien = this.errores.comprobar({
      proveedor: this.idProveedor() ? null : t('admin.compras.falta_proveedor'),
      prevista: revisar(this.fechaPrevista, fecha({ desde: this.hoy })),
      ...Object.fromEntries(this.lineas().flatMap((l) => [
        ['c-' + l.producto.id, revisar(l.cantidad, obligatorio, numero({ min: 1, max: 100_000 }))],
        ['p-' + l.producto.id, revisar(l.precio, obligatorio, numero({ min: 0, max: 1_000_000, decimales: 2 }))],
      ])),
    });
    if (!bien) return;
    if (!this.lineas().length) return this.errorAccion.set(t('admin.nuevo.falta_productos'));
    let id = 0;
    const ok = await this.accion(async () => {
      id = (await firstValueFrom(this.http.post<Creado>('/api/admin/compras', {
        idProveedor: this.idProveedor(),
        fechaPrevista: this.fechaPrevista || null,
        observaciones: this.observaciones.trim() || null,
        lineas: this.lineas().map((l) => ({ idProducto: l.producto.id, cantidad: Number(l.cantidad), precioUnitario: Number(l.precio ?? 0) })),
      }))).id;
    }, '', false);
    if (ok) await this.router.navigate(['/admin/compras', id]);
  }
}
