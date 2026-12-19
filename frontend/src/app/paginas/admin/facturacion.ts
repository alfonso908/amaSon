import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DEFAULT_CURRENCY_CODE, LOCALE_ID, effect, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { descargar } from '../../core/ficheros';
import { ClienteEncontrado } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { maximo, numero, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Creado, ESTILOS_OFICINA, PaginaDe, Paginador, PantallaOficina } from './comun';
import { DestinoArchivos } from './destino-archivos';

/** Guarda el PDF de la factura en Archivos y devuelve el aviso para el usuario. */
async function archivarFactura(http: HttpClient, id: number, destino: DestinoArchivos): Promise<string> {
  const v = destino.valor();
  if (!v) throw new Error(t('archivos.destino.error'));
  await firstValueFrom(http.post(`/api/admin/facturas/${id}/archivar`, v));
  return v.carpeta ? t('archivos.destino.guardada', { carpeta: v.carpeta }) : t('archivos.destino.guardada_principal');
}

interface DocumentoBreve {
  id: number;
  numero: string;
  fecha: string;
  estado: string | null;
}

interface AlbaranAdmin {
  id: number;
  numero: string;
  fecha: string;
  idPedido: number;
  cliente: string;
  estadoPedido: string;
  factura: DocumentoBreve | null;
  puedeFacturar: boolean;
}

interface AlbaranDetalle {
  resumen: AlbaranAdmin;
  observaciones: string | null;
  lineas: { idProducto: number; sku: string; nombre: string; cantidad: number }[];
  entrega: { numeroSeguimiento: string; estado: string; tipoEntrega: string; destino: string } | null;
}

interface FacturaAdmin {
  id: number;
  numero: string;
  fechaEmision: string;
  idCliente: number;
  cliente: string;
  idPedido: number;
  albaran: string;
  formaPago: string;
  total: number;
  estado: string;
  fechaVencimiento: string | null;
}

export interface PagoAdmin {
  id: number;
  fecha: string;
  importe: number;
  metodo: string;
  estado: string;
  origen: 'pedido' | 'factura' | 'devolucion';
  idPedido: number | null;
  idFactura: number | null;
  factura: string | null;
  cliente: string | null;
  numeroPlazo: number | null;
  fechaPrevista: string | null;
  puedeMarcarCobrado: boolean;
  puedeDevolver: boolean;
}

interface RecibosPrevios {
  empresas: number;
  envios: number;
  total: number;
  sinCuenta: string[];
}

interface FacturaDetalle {
  resumen: FacturaAdmin;
  cliente: { id: number; nombre: string; nifCif: string; email: string; telefono: string | null };
  baseImponible: number;
  iva: number;
  lineas: { concepto: string; cantidad: number; precioUnitario: number; ivaPorcentaje: number; importe: number }[];
  pagos: PagoAdmin[];
  cobrado: number;
  pendiente: number;
  puedeAnular: boolean;
  puedeRegistrarPago: boolean;
  /** Dónde está su PDF en Archivos; null si no se ha podido guardar. */
  archivo: { id: number; idDepartamento: number; departamento: string; carpeta: string; version: number } | null;
}

/** Albaranes: uno por pedido confirmado. Los de pedidos ya entregados se pueden facturar. */
@Component({
  selector: 'app-albaranes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, RouterLink, T, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <h1>{{ 'admin.albaranes.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'admin.albaranes.entrada' | t }}</p>
    <form class="barra" (submit)="$event.preventDefault(); pagina.set(1); cargar()">
      <div><label for="f-q">{{ 'admin.albaranes.buscar' | t }}</label><input id="f-q" name="q" type="search" [(ngModel)]="fQ" /></div>
      <label class="check"><input type="checkbox" name="pf" [(ngModel)]="porFacturar" (ngModelChange)="pagina.set(1); cargar()" /> {{ 'admin.albaranes.por_facturar' | t }}</label>
      <button type="submit" class="boton">{{ 'admin.filtrar' | t }}</button>
    </form>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.albaranes.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'admin.albaranes.titulo' | t }}</caption>
          <thead><tr><th scope="col">{{ 'admin.col.numero' | t }}</th><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.col.pedido' | t }}</th>
            <th scope="col">{{ 'admin.col.cliente' | t }}</th><th scope="col">{{ 'admin.col.estado_pedido' | t }}</th><th scope="col">{{ 'admin.factura' | t }}</th></tr></thead>
          <tbody>
            @for (a of datos()?.elementos; track a.id) {
              <tr>
                <td><a [routerLink]="['/admin/albaranes', a.id]">{{ a.numero }}</a></td>
                <td>{{ a.fecha | date: ('formato.fecha' | t) }}</td>
                <td><a [routerLink]="['/admin/pedidos', a.idPedido]">{{ a.idPedido }}</a></td>
                <td>{{ a.cliente }}</td>
                <td><app-etiqueta-estado [estado]="a.estadoPedido" /></td>
                <td>@if (a.factura; as f) {<a [routerLink]="['/admin/facturas', f.id]">{{ f.numero }}</a>} @else if (a.puedeFacturar) {{{ 'admin.albaranes.sin_factura' | t }}} @else {—}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <app-paginador [pagina]="datos()?.pagina ?? 1" [paginas]="datos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />
    </app-estado-vista>
  `,
  styles: `${ESTILOS_OFICINA} .check { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }`,
})
export class Albaranes extends PantallaOficina<PaginaDe<AlbaranAdmin>> {
  readonly pendientes = input<string>();
  protected readonly pagina = signal(1);
  protected fQ = '';
  protected porFacturar = false;

  constructor() {
    super();
    effect(() => {
      this.porFacturar = this.pendientes() === 'facturar';
      void this.cargar();
    });
  }

  protected url(): string {
    return '/api/admin/albaranes';
  }

  protected override parametros() {
    return { q: this.fQ.trim(), pendientes: this.porFacturar ? 'facturar' : '', pagina: this.pagina() };
  }
}

/** Un albarán: lo que sale del almacén. Desde aquí se hace la factura cuando el pedido está entregado. */
@Component({
  selector: 'app-albaran',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, T, Aviso, EstadoVista, EtiquetaEstado],
  template: `
    <a routerLink="/admin/albaranes" class="volver">{{ 'admin.albaranes.volver' | t }}</a>
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as a) {
        <div class="cabecera-ficha">
          <h1>{{ 'admin.albaran' | t }} {{ a.resumen.numero }}</h1>
          <div class="acciones">
            <button type="button" class="boton" (click)="imprimir()">{{ 'admin.imprimir' | t }}</button>
            @if (a.resumen.puedeFacturar && puedeFacturar) {
              <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="facturar(a)">{{ 'admin.factura.hacer' | t }}</button>
            }
          </div>
        </div>
        <section class="panel">
          <dl class="datos">
            <div><dt>{{ 'admin.col.fecha' | t }}</dt><dd>{{ a.resumen.fecha | date: ('formato.fecha' | t) }}</dd></div>
            <div><dt>{{ 'admin.col.pedido' | t }}</dt><dd><a [routerLink]="['/admin/pedidos', a.resumen.idPedido]">{{ a.resumen.idPedido }}</a> <app-etiqueta-estado [estado]="a.resumen.estadoPedido" /></dd></div>
            <div><dt>{{ 'admin.col.cliente' | t }}</dt><dd>{{ a.resumen.cliente }}</dd></div>
            @if (a.entrega; as e) {<div><dt>{{ 'admin.entrega.' + e.tipoEntrega | t }}</dt><dd>{{ e.destino }} ({{ e.numeroSeguimiento }})</dd></div>}
            @if (a.resumen.factura; as f) {<div><dt>{{ 'admin.factura' | t }}</dt><dd><a [routerLink]="['/admin/facturas', f.id]">{{ f.numero }}</a></dd></div>}
          </dl>
          @if (a.observaciones) {<p><strong>{{ 'admin.albaran.observaciones' | t }}:</strong> {{ a.observaciones }}</p>}
          @if (!a.resumen.factura && !a.resumen.puedeFacturar) {<p class="secundario">{{ 'admin.albaran.sin_entregar' | t }}</p>}
        </section>
        <div class="tabla-contenedor">
          <table class="tabla">
            <thead><tr><th scope="col">{{ 'admin.col.referencia' | t }}</th><th scope="col">{{ 'admin.col.producto' | t }}</th><th scope="col" class="num">{{ 'admin.col.cantidad' | t }}</th></tr></thead>
            <tbody>@for (l of a.lineas; track l.idProducto) {<tr><td>{{ l.sku }}</td><td>{{ l.nombre }}</td><td class="num">{{ l.cantidad }}</td></tr>}</tbody>
          </table>
        </div>
      }
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA,
})
export class AlbaranFicha extends PantallaOficina<AlbaranDetalle> {
  readonly id = input.required<string>();
  private readonly router = inject(Router);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeFacturar = inject(SesionServicio).tienePermiso('facturas', 'editar');

  constructor() {
    super();
    // Viene de crear la factura manual: cuenta si se guardó en Archivos
    const vengo = inject(Router).currentNavigation()?.extras.state as { hecho?: string; error?: string } | undefined;
    if (vengo?.hecho) this.hecho.set(vengo.hecho);
    if (vengo?.error) this.errorAccion.set(vengo.error);
    effect(() => void (this.id() && this.cargar()));
  }

  protected url(): string {
    return `/api/admin/albaranes/${this.id()}`;
  }

  protected imprimir(): void {
    window.print();
  }

  protected async facturar(a: AlbaranDetalle): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.factura.hacer'), mensaje: t('admin.factura.hacer.mensaje', { numero: a.resumen.numero }), confirmar: t('admin.factura.hacer'),
    });
    if (!ok) return;
    let id = 0;
    if (await this.accion(async () => (id = (await firstValueFrom(this.http.post<Creado>(`/api/admin/albaranes/${a.resumen.id}/factura`, {}))).id), '', false))
      await this.router.navigate(['/admin/facturas', id]);
  }
}

/** Facturas con su estado de cobro. */
@Component({
  selector: 'app-facturas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <div class="cabecera-ficha">
      <h1>{{ 'admin.facturas.titulo' | t }}</h1>
      @if (puedeCrear) {<a routerLink="/admin/facturas/nueva" class="boton boton--oscuro">{{ 'factura_manual.titulo' | t }}</a>}
    </div>
    <form class="barra" (submit)="$event.preventDefault(); pagina.set(1); cargar()">
      <div>
        <label for="f-estado">{{ 'admin.estado' | t }}</label>
        <select id="f-estado" name="estado" [(ngModel)]="fEstado" (ngModelChange)="pagina.set(1); cargar()">
          <option value="">{{ 'admin.todas' | t }}</option>
          <option value="sin_pagar">{{ 'admin.facturas.sin_pagar' | t }}</option>
          @for (e of estados; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
        </select>
      </div>
      <div><label for="f-q">{{ 'admin.facturas.buscar' | t }}</label><input id="f-q" name="q" type="search" [(ngModel)]="fQ" /></div>
      <button type="submit" class="boton">{{ 'admin.filtrar' | t }}</button>
    </form>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.facturas.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'admin.facturas.titulo' | t }}</caption>
          <thead><tr><th scope="col">{{ 'admin.col.numero' | t }}</th><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.col.cliente' | t }}</th>
            <th scope="col">{{ 'admin.col.vence' | t }}</th><th scope="col">{{ 'admin.estado' | t }}</th><th scope="col" class="num">{{ 'admin.col.total' | t }}</th></tr></thead>
          <tbody>
            @for (f of datos()?.elementos; track f.id) {
              <tr>
                <td><a [routerLink]="['/admin/facturas', f.id]">{{ f.numero }}</a></td>
                <td>{{ f.fechaEmision | date: ('formato.fecha' | t) }}</td>
                <td>{{ f.cliente }}</td>
                <td>{{ f.fechaVencimiento ? (f.fechaVencimiento | date: ('formato.fecha' | t)) : '—' }}</td>
                <td><app-etiqueta-estado [estado]="f.estado" /></td>
                <td class="num">{{ f.total | currency }}</td>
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
export class Facturas extends PantallaOficina<PaginaDe<FacturaAdmin>> {
  readonly estado = input<string>();
  protected readonly puedeCrear = inject(SesionServicio).tienePermiso('facturas', 'editar');
  protected readonly estados = ['pendiente', 'vencida', 'pagada', 'anulada'];
  protected readonly pagina = signal(1);
  protected fEstado = '';
  protected fQ = '';

  constructor() {
    super();
    effect(() => {
      this.fEstado = this.estado() ?? '';
      void this.cargar();
    });
  }

  protected url(): string {
    return '/api/admin/facturas';
  }

  protected override parametros() {
    return { estado: this.fEstado, q: this.fQ.trim(), pagina: this.pagina() };
  }
}

/** Una factura: líneas, cobros, registrar un pago o anularla. */
@Component({
  selector: 'app-factura',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule, RouterLink, T, Aviso, CampoError, EstadoVista, EtiquetaEstado, DestinoArchivos],
  template: `
    <a routerLink="/admin/facturas" class="volver">{{ 'admin.facturas.volver' | t }}</a>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as f) {
        <div class="cabecera-ficha">
          <h1>{{ 'admin.factura' | t }} {{ f.resumen.numero }} <app-etiqueta-estado [estado]="f.resumen.estado" /></h1>
          <div class="acciones">
            <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="pdf(f)">{{ 'factura.pdf' | t }}</button>
            @if (puedeArchivar) {
              @if (f.archivo; as a) {
                <a class="boton" routerLink="/admin/documentos" [queryParams]="{ departamento: a.idDepartamento, carpeta: a.carpeta }">{{ 'archivos.abrir_carpeta' | t }}</a>
              } @else {
                <button type="button" class="boton" [disabled]="ocupado()" (click)="soloArchivos(f)">{{ 'archivos.solo' | t }}</button>
              }
            }
            <button type="button" class="boton" (click)="imprimir()">{{ 'admin.imprimir' | t }}</button>
            @if (f.puedeAnular && puedeAnular) {
              <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="anular(f)">{{ 'admin.factura.anular' | t }}</button>
            }
          </div>
        </div>
        @if (puedeArchivar) {
          <details class="panel archivar" [open]="!f.archivo">
            <summary>
              @if (f.archivo; as a) { {{ 'archivos.factura.guardada' | t: { donde: a.departamento + ' / ' + (a.carpeta || ('archivos.destino.principal' | t)), version: a.version } }} }
              @else { {{ 'archivos.factura.sin_guardar' | t }} }
            </summary>
            <p class="secundario">{{ 'archivos.factura.texto' | t }}</p>
            <app-destino-archivos #destino id="ficha-destino" />
            <div class="acciones">
              <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="archivar(f)">{{ 'archivos.destino.guardar' | t }}</button>
              <a routerLink="/admin/documentos" class="boton boton--texto">{{ 'archivos.destino.ir' | t }}</a>
            </div>
          </details>
        }
        <section class="panel">
          <dl class="datos">
            <div><dt>{{ 'admin.col.fecha' | t }}</dt><dd>{{ f.resumen.fechaEmision | date: ('formato.fecha' | t) }}</dd></div>
            <div><dt>{{ 'admin.col.vence' | t }}</dt><dd>{{ f.resumen.fechaVencimiento ? (f.resumen.fechaVencimiento | date: ('formato.fecha' | t)) : '—' }}</dd></div>
            <div><dt>{{ 'admin.col.cliente' | t }}</dt><dd>{{ f.cliente.nombre }} ({{ f.cliente.nifCif }})</dd></div>
            <div><dt>{{ 'admin.col.pedido' | t }}</dt><dd><a [routerLink]="['/admin/pedidos', f.resumen.idPedido]">{{ f.resumen.idPedido }}</a> · {{ f.resumen.albaran }}</dd></div>
            <div><dt>{{ 'admin.col.forma_pago' | t }}</dt><dd>{{ 'admin.forma.' + f.resumen.formaPago | t }}</dd></div>
          </dl>
        </section>
        <div class="tabla-contenedor">
          <table class="tabla">
            <thead><tr><th scope="col">{{ 'admin.col.concepto' | t }}</th><th scope="col" class="num">{{ 'admin.col.cantidad' | t }}</th>
              <th scope="col" class="num">{{ 'admin.col.precio' | t }}</th><th scope="col" class="num">{{ 'admin.col.iva' | t }}</th><th scope="col" class="num">{{ 'admin.col.base' | t }}</th></tr></thead>
            <tbody>
              @for (l of f.lineas; track $index) {
                <tr><td>{{ l.concepto }}</td><td class="num">{{ l.cantidad | number: '1.0-2' }}</td><td class="num">{{ l.precioUnitario | currency }}</td>
                  <td class="num">{{ l.ivaPorcentaje | number: '1.0-2' }} %</td><td class="num">{{ l.importe | currency }}</td></tr>
              }
            </tbody>
          </table>
        </div>
        <dl class="totales">
          <div><dt>{{ 'admin.col.base' | t }}</dt><dd>{{ f.baseImponible | currency }}</dd></div>
          <div><dt>{{ 'admin.col.iva' | t }}</dt><dd>{{ f.iva | currency }}</dd></div>
          <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ f.resumen.total | currency }}</dd></div>
          <div><dt>{{ 'admin.factura.cobrado' | t }}</dt><dd>{{ f.cobrado | currency }}</dd></div>
          <div><dt>{{ 'admin.factura.pendiente' | t }}</dt><dd>{{ f.pendiente | currency }}</dd></div>
        </dl>

        <section class="panel" aria-labelledby="t-pagos">
          <h2 id="t-pagos">{{ 'mis_pedidos.pagos' | t }}</h2>
          @if (f.pagos.length) {
            <ul class="pagos">
              @for (p of f.pagos; track p.id) {
                <li>{{ p.fecha | date: ('formato.dia_hora' | t) }} · {{ 'mis_pedidos.metodo.' + p.metodo | t }} · {{ p.importe | currency }}
                  · {{ 'admin.pago.origen.' + p.origen | t }} <app-etiqueta-estado [estado]="p.estado" /></li>
              }
            </ul>
          } @else {<p class="secundario">{{ 'admin.pedido.sin_pagos' | t }}</p>}

          @if (f.puedeRegistrarPago && puedePagos) {
            <form class="formulario__fila nuevo-pago" (submit)="$event.preventDefault(); registrar(f)" aria-labelledby="t-registrar">
              <h3 id="t-registrar">{{ 'admin.pago.registrar' | t }}</h3>
              <div><label for="importe">{{ 'mis_pedidos.importe' | t }}</label><input id="importe" name="importe" type="number" min="0.01" step="0.01" [max]="f.pendiente" [(ngModel)]="importe" campoError="importe" [errores]="errores" /></div>
              <div><label for="metodo">{{ 'mis_pedidos.metodo' | t }}</label>
                <select id="metodo" name="metodo" [(ngModel)]="metodo">
                  @for (m of metodos; track m) {<option [value]="m">{{ 'mis_pedidos.metodo.' + m | t }}</option>}
                </select></div>
              <div class="boton-abajo"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.pago.registrar' | t }}</button></div>
            </form>
          }
        </section>
      }
    </app-estado-vista>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .pagos { list-style: none; margin: 0 0 1rem; padding: 0; display: grid; gap: 0.5rem; }
    .nuevo-pago { align-items: end; border-top: 1px solid var(--borde); padding-top: 1rem; }
    .nuevo-pago h3 { grid-column: 1 / -1; margin: 0; font-size: var(--t-m); }
    .nuevo-pago div { display: grid; gap: 0.375rem; }
    .archivar { display: grid; gap: 0.75rem; }
    .archivar summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; font-weight: 700; color: var(--verde-oscuro); }
    .archivar p { margin: 0; }
    .archivar .acciones { margin-top: 0.75rem; }
  `,
})
export class FacturaFicha extends PantallaOficina<FacturaDetalle> {
  readonly id = input.required<string>();
  private readonly confirmacion = inject(Confirmacion);
  private readonly sesion = inject(SesionServicio);
  protected readonly puedeAnular = this.sesion.tienePermiso('facturas', 'total');
  protected readonly puedePagos = this.sesion.tienePermiso('pagos', 'editar');
  protected readonly puedeArchivar = this.sesion.tienePermiso('documentos', 'editar');
  private readonly destino = viewChild<DestinoArchivos>('destino');
  protected readonly metodos = ['transferencia', 'efectivo', 'tarjeta'];
  protected readonly errores = new Errores();
  protected importe: number | null = null;
  protected metodo = 'transferencia';

  constructor() {
    super();
    effect(() => void (this.id() && this.cargar()));
    effect(() => (this.importe = this.datos()?.pendiente ?? null));
  }

  protected url(): string {
    return `/api/admin/facturas/${this.id()}`;
  }

  protected imprimir(): void {
    window.print();
  }

  /** Lo baja a este dispositivo y la API lo deja también en Archivos. */
  protected async pdf(f: FacturaDetalle): Promise<void> {
    let guardado: boolean | null = null;
    const ok = await this.accion(async () => (guardado = await descargar(this.http, `/api/admin/facturas/${f.resumen.id}/pdf`, f.resumen.numero + '.pdf')), '');
    if (!ok) return;
    if (guardado) this.hecho.set(t('archivos.descargado_y_guardado'));
    else this.errorAccion.set(t('archivos.descargado_sin_guardar'));
  }

  /** Sin bajar nada a este dispositivo: a la carpeta de las facturas. */
  protected async soloArchivos(f: FacturaDetalle): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post(`/api/admin/facturas/${f.resumen.id}/archivar`, {})), t('archivos.solo_hecho'));
  }

  protected async archivar(f: FacturaDetalle): Promise<void> {
    const destino = this.destino();
    if (!destino) return;
    let aviso = '';
    if (await this.accion(async () => (aviso = await archivarFactura(this.http, f.resumen.id, destino)), '')) this.hecho.set(aviso);
  }

  protected async anular(f: FacturaDetalle): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.factura.anular.titulo', { numero: f.resumen.numero }), mensaje: t('admin.factura.anular.mensaje'),
      confirmar: t('admin.factura.anular'), peligro: true,
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/facturas/${f.resumen.id}/anular`, {})), t('admin.factura.anulada', { numero: f.resumen.numero }));
  }

  protected async registrar(f: FacturaDetalle): Promise<void> {
    const importe = Number(this.importe);
    if (!this.errores.comprobar({ importe: revisar(this.importe, obligatorio, numero({ min: 0.01, max: f.pendiente, decimales: 2 })) })) return;
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pago.registrar'),
      mensaje: t('admin.pago.registrar.mensaje', { importe: importe.toFixed(2), numero: f.resumen.numero, metodo: t('mis_pedidos.metodo.' + this.metodo) }),
      confirmar: t('admin.pago.registrar'),
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/facturas/${f.resumen.id}/pagos`, { importe, metodo: this.metodo })), t('admin.pago.registrado'));
  }
}

/** Todos los pagos: de la tienda, de facturas y de devoluciones. Lo que se cobra en mano se marca aquí. */
@Component({
  selector: 'app-pagos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, Aviso, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <h1>{{ 'admin.pagos.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'admin.pagos.entrada' | t }}</p>
    @if (puedeEditar) {
      <section class="recibos" aria-labelledby="titulo-recibos">
        <h2 id="titulo-recibos">{{ 'admin.recibos' | t }}</h2>
        <p class="intro">{{ 'admin.recibos.texto' | t }}</p>
        <form class="barra" (ngSubmit)="prepararRecibos()" novalidate>
          <div><label for="r-fecha">{{ 'admin.recibos.fecha' | t }}</label>
            <input id="r-fecha" name="fecha" type="date" [(ngModel)]="fechaRecibos" /></div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.recibos.preparar' | t }}</button>
        </form>
      </section>
    }
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <div class="barra">
      <div><label for="f-estado">{{ 'admin.estado' | t }}</label>
        <select id="f-estado" [(ngModel)]="fEstado" (ngModelChange)="pagina.set(1); cargar()">
          <option value="">{{ 'admin.todos' | t }}</option>
          @for (e of estados; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
        </select></div>
      <div><label for="f-metodo">{{ 'mis_pedidos.metodo' | t }}</label>
        <select id="f-metodo" [(ngModel)]="fMetodo" (ngModelChange)="pagina.set(1); cargar()">
          <option value="">{{ 'admin.todos' | t }}</option>
          @for (m of metodos; track m) {<option [value]="m">{{ 'mis_pedidos.metodo.' + m | t }}</option>}
        </select></div>
      <div><label for="f-origen">{{ 'admin.pago.origen' | t }}</label>
        <select id="f-origen" [(ngModel)]="fOrigen" (ngModelChange)="pagina.set(1); cargar()">
          <option value="">{{ 'admin.todos' | t }}</option>
          @for (o of origenes; track o) {<option [value]="o">{{ 'admin.pago.origen.' + o | t }}</option>}
        </select></div>
    </div>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.pagos.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'admin.pagos.titulo' | t }}</caption>
          <thead><tr><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.pago.origen' | t }}</th><th scope="col">{{ 'admin.col.cliente' | t }}</th>
            <th scope="col">{{ 'mis_pedidos.metodo' | t }}</th><th scope="col">{{ 'admin.col.prevista' | t }}</th><th scope="col">{{ 'admin.estado' | t }}</th>
            <th scope="col" class="num">{{ 'mis_pedidos.importe' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
          <tbody>
            @for (p of datos()?.elementos; track p.id) {
              <tr>
                <td>{{ p.fecha | date: ('formato.dia_hora' | t) }}</td>
                <td>@if (p.idPedido) {<a [routerLink]="['/admin/pedidos', p.idPedido]">{{ 'admin.pedido.titulo' | t: { n: p.idPedido } }}</a>}
                  @else if (p.idFactura) {<a [routerLink]="['/admin/facturas', p.idFactura]">{{ p.factura }}</a>}
                  @else {{{ 'admin.pago.origen.devolucion' | t }}}</td>
                <td>{{ p.cliente ?? '—' }}</td>
                <td>{{ 'mis_pedidos.metodo.' + p.metodo | t }}@if (p.numeroPlazo) { ({{ 'mis_pedidos.plazo' | t: { n: p.numeroPlazo } }})}</td>
                <td>{{ p.fechaPrevista ? (p.fechaPrevista | date: ('formato.fecha' | t)) : '—' }}</td>
                <td><app-etiqueta-estado [estado]="p.estado" /></td>
                <td class="num">{{ p.importe | currency }}</td>
                <td>@if (p.puedeMarcarCobrado && puedeEditar) {
                  <button type="button" class="boton" [disabled]="ocupado()" (click)="cobrado(p)">{{ 'admin.pago.marcar_cobrado' | t }}</button>}
                  @if (p.puedeDevolver && puedeEditar) {
                  <button type="button" class="boton" [disabled]="ocupado()" (click)="devuelto(p)">{{ 'admin.recibos.devuelto' | t }}</button>}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <app-paginador [pagina]="datos()?.pagina ?? 1" [paginas]="datos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />
    </app-estado-vista>
  `,
  styles: [ESTILOS_OFICINA, `.recibos { margin-bottom: 1rem; border-bottom: 1px solid var(--borde); } .recibos h2 { margin: 0 0 0.25rem; font-size: var(--t-l); }`],
})
export class Pagos extends PantallaOficina<PaginaDe<PagoAdmin>> {
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('pagos', 'editar');
  protected readonly estados = ['pendiente', 'pagado', 'fallido', 'reembolsado'];
  protected readonly metodos = ['tarjeta', 'efectivo', 'transferencia'];
  protected readonly origenes = ['pedido', 'factura', 'devolucion'];
  protected readonly pagina = signal(1);
  protected fEstado = '';
  protected fMetodo = '';
  protected fOrigen = '';
  /** Mañana, en la hora de aquí: el banco necesita al menos un día. */
  protected fechaRecibos = new Date(Date.now() + 86_400_000).toLocaleDateString('sv');

  constructor() {
    super();
    void this.cargar();
  }

  /** Primero enseña cuánto se va a cobrar; al confirmar, descarga el fichero y los envíos quedan cobrados. */
  protected async prepararRecibos(): Promise<void> {
    const fecha = this.fechaRecibos;
    if (!fecha) {
      this.errorAccion.set(t('admin.recibos.sin_fecha'));
      return;
    }
    let previo: RecibosPrevios | undefined;
    const leido = await this.accion(async () => {
      previo = await firstValueFrom(this.http.get<RecibosPrevios>('/api/admin/recibos', { params: { fecha } }));
    }, '', false);
    if (!leido || !previo) return;
    const sinCuenta = previo.sinCuenta.length ? ' ' + t('admin.recibos.sin_cuenta', { empresas: previo.sinCuenta.join(', ') }) : '';
    if (!previo.envios) {
      this.errorAccion.set(t('admin.recibos.ninguno') + sinCuenta);
      return;
    }
    const si = await this.confirmacion.preguntar({
      titulo: t('admin.recibos.preparar'),
      mensaje: t('admin.recibos.mensaje', { total: previo.total.toFixed(2), empresas: previo.empresas, envios: previo.envios }) + sinCuenta,
      confirmar: t('admin.recibos.preparar'),
    });
    if (!si) return;
    await this.accion(async () => {
      const f = await firstValueFrom(this.http.post<{ nombre: string; xml: string }>('/api/admin/recibos', { fecha }));
      const url = URL.createObjectURL(new Blob([f.xml], { type: 'application/xml' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = f.nombre;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    }, t('admin.recibos.hecho'));
  }

  protected async devuelto(p: PagoAdmin): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('admin.recibos.devuelto'), mensaje: t('admin.recibos.devuelto.mensaje', { cliente: p.cliente ?? '' }), confirmar: t('admin.recibos.devuelto'), peligro: true,
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pagos/${p.id}/devuelto`, {})), t('admin.recibos.devuelto.hecho'));
  }

  protected url(): string {
    return '/api/admin/pagos';
  }

  protected override parametros() {
    return { estado: this.fEstado, metodo: this.fMetodo, origen: this.fOrigen, pagina: this.pagina() };
  }

  protected async cobrado(p: PagoAdmin): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pago.marcar_cobrado'), mensaje: t('admin.pago.marcar_cobrado.mensaje', { importe: p.importe.toFixed(2) }), confirmar: t('admin.pago.marcar_cobrado'),
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pagos/${p.id}/cobrado`, {})), t('admin.pago.cobrado'));
  }
}

interface ComisionAdmin {
  id: number;
  fecha: string;
  idPunto: number;
  punto: string;
  paquete: string;
  importe: number;
  pagada: boolean;
}

interface ComisionesDePunto {
  idPunto: number;
  punto: string;
  porcentaje: number | null;
  pendientes: number;
  importePendiente: number;
  importePagado: number;
}

interface ComisionesAdmin {
  puntos: ComisionesDePunto[];
  totalPendiente: number;
  lista: PaginaDe<ComisionAdmin>;
}

/**
 * Comisiones de los puntos de recogida: nacen solas con cada entrega y devolución en un punto colaborador.
 * Arriba, lo que se debe a cada punto (se paga de una vez); abajo, una a una.
 */
@Component({
  selector: 'app-comisiones',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, T, Aviso, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <h1>{{ 'comisiones.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'comisiones.entrada' | t }}</p>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <app-estado-vista [cargando]="cargando() && !datos()" [error]="error()" [vacio]="false" (reintentar)="cargar()">
      @if (datos(); as d) {
        <section class="panel" aria-labelledby="com-puntos">
          <h2 id="com-puntos">{{ 'comisiones.por_punto' | t }}</h2>
          <p>{{ 'comisiones.total_pendiente' | t: { importe: (d.totalPendiente | currency) } }}</p>
          @if (d.puntos.length) {
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'comisiones.por_punto' | t }}</caption>
                <thead><tr><th scope="col">{{ 'comisiones.col.punto' | t }}</th><th scope="col" class="num">{{ 'comisiones.col.porcentaje' | t }}</th>
                  <th scope="col" class="num">{{ 'comisiones.col.pendientes' | t }}</th><th scope="col" class="num">{{ 'comisiones.col.por_pagar' | t }}</th>
                  <th scope="col" class="num">{{ 'comisiones.col.pagado' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
                <tbody>
                  @for (p of d.puntos; track p.idPunto) {
                    <tr>
                      <td>{{ p.punto }}</td>
                      <td class="num">{{ p.porcentaje === null ? '—' : ('comisiones.porcentaje' | t: { n: p.porcentaje }) }}</td>
                      <td class="num">{{ p.pendientes }}</td>
                      <td class="num">{{ p.importePendiente | currency }}</td>
                      <td class="num">{{ p.importePagado | currency }}</td>
                      <td class="acciones-fila">
                        <button type="button" class="boton" (click)="verPunto(p.idPunto)">{{ 'comisiones.ver' | t }}<span class="solo-lectores">: {{ p.punto }}</span></button>
                        @if (p.pendientes && puedeEditar) {
                          <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="pagarPunto(p)">{{ 'comisiones.pagar_punto' | t }}<span class="solo-lectores">: {{ p.punto }}</span></button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {<p class="secundario">{{ 'comisiones.sin_puntos' | t }}</p>}
        </section>

        <section class="panel" aria-labelledby="com-lista">
          <h2 id="com-lista">{{ 'comisiones.detalle' | t }}</h2>
          <div class="barra">
            <div><label for="f-punto">{{ 'comisiones.col.punto' | t }}</label>
              <select id="f-punto" [(ngModel)]="fPunto" (ngModelChange)="pagina.set(1); cargar()">
                <option value="">{{ 'admin.todos' | t }}</option>
                @for (p of d.puntos; track p.idPunto) {<option [value]="'' + p.idPunto">{{ p.punto }}</option>}
              </select></div>
            <div><label for="f-estado-com">{{ 'admin.estado' | t }}</label>
              <select id="f-estado-com" [(ngModel)]="fEstado" (ngModelChange)="pagina.set(1); cargar()">
                <option value="">{{ 'admin.todos' | t }}</option>
                <option value="pendiente">{{ 'estado.pendiente' | t }}</option>
                <option value="pagada">{{ 'estado.pagada' | t }}</option>
              </select></div>
          </div>
          @if (d.lista.elementos.length) {
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'comisiones.detalle' | t }}</caption>
                <thead><tr><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'comisiones.col.punto' | t }}</th>
                  <th scope="col">{{ 'comisiones.col.paquete' | t }}</th><th scope="col">{{ 'admin.estado' | t }}</th>
                  <th scope="col" class="num">{{ 'mis_pedidos.importe' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
                <tbody>
                  @for (c of d.lista.elementos; track c.id) {
                    <tr>
                      <td>{{ c.fecha | date: ('formato.fecha' | t) }}</td>
                      <td>{{ c.punto }}</td>
                      <td>{{ c.paquete }}</td>
                      <td><app-etiqueta-estado [estado]="c.pagada ? 'pagada' : 'pendiente'" /></td>
                      <td class="num">{{ c.importe | currency }}</td>
                      <td>@if (!c.pagada && puedeEditar) {
                        <button type="button" class="boton" [disabled]="ocupado()" (click)="marcarPagada(c)">{{ 'comisiones.marcar_pagada' | t }}<span class="solo-lectores">: {{ c.paquete }}</span></button>}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <app-paginador [pagina]="d.lista.pagina" [paginas]="d.lista.paginas" (cambiar)="pagina.set($event); cargar()" />
          } @else {<p class="secundario">{{ 'comisiones.vacio' | t }}</p>}
        </section>
      }
    </app-estado-vista>
  `,
  styles: [
    ESTILOS_OFICINA,
    `
      .tabla td { vertical-align: middle; }
      .tabla .boton { white-space: nowrap; }
      .acciones-fila { display: flex; flex-wrap: wrap; gap: 0.5rem; justify-content: flex-end; }
    `,
  ],
})
export class Comisiones extends PantallaOficina<ComisionesAdmin> {
  private readonly confirmacion = inject(Confirmacion);
  private readonly moneda = new CurrencyPipe(inject(LOCALE_ID), inject(DEFAULT_CURRENCY_CODE));
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('pagos', 'editar');
  protected readonly pagina = signal(1);
  protected fPunto = '';
  protected fEstado = 'pendiente';

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/comisiones';
  }

  protected override parametros() {
    return { punto: this.fPunto, estado: this.fEstado, pagina: this.pagina() };
  }

  protected verPunto(idPunto: number): void {
    this.fPunto = String(idPunto);
    this.fEstado = '';
    this.pagina.set(1);
    void this.cargar();
  }

  protected async pagarPunto(p: ComisionesDePunto): Promise<void> {
    const importe = this.euros(p.importePendiente);
    const ok = await this.confirmacion.preguntar({
      titulo: t('comisiones.pagar_punto'), mensaje: t('comisiones.pagar_punto.mensaje', { n: p.pendientes, punto: p.punto, importe }), confirmar: t('comisiones.pagar_punto'),
    });
    if (ok) {
      await this.accion(() => firstValueFrom(this.http.post(`/api/admin/comisiones/puntos/${p.idPunto}/pagar`, {})),
        t('comisiones.pagadas', { n: p.pendientes, punto: p.punto, importe }));
    }
  }

  protected async marcarPagada(c: ComisionAdmin): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('comisiones.marcar_pagada'), mensaje: t('comisiones.marcar_pagada.mensaje', { paquete: c.paquete, punto: c.punto, importe: this.euros(c.importe) }),
      confirmar: t('comisiones.marcar_pagada'),
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/comisiones/${c.id}/pagada`, {})), t('comisiones.pagada'));
  }

  private euros(n: number): string {
    return this.moneda.transform(n) ?? String(n);
  }
}

/** Sugerencia del buscador de conceptos: precio sin IVA. */
interface ConceptoFactura {
  tipo: 'producto' | 'envio' | 'anterior';
  concepto: string;
  detalle: string | null;
  precio: number;
  ivaPorcentaje: number;
}

interface LineaManual {
  concepto: string;
  cantidad: number | null;
  precioUnitario: number | null;
  ivaPorcentaje: number | null;
}

/** Factura escrita a mano: cliente, líneas libres y forma de pago. La API crea por detrás un pedido entregado y su albarán. */
@Component({
  selector: 'app-factura-manual',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, FormsModule, RouterLink, T, Aviso, CampoError, DestinoArchivos],
  template: `
    <a routerLink="/admin/facturas" class="volver">{{ 'admin.facturas.volver' | t }}</a>
    <h1>{{ 'factura_manual.titulo' | t }}</h1>
    <p class="intro">{{ 'factura_manual.intro' | t }}</p>
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <section class="panel" aria-labelledby="fm-cliente">
      <h2 id="fm-cliente">{{ 'factura_manual.cliente' | t }}</h2>
      @if (cliente(); as c) {
        <div class="cabecera-ficha">
          <p><strong>{{ c.nombre }}</strong><br /><span class="secundario">{{ c.nifCif }}, {{ c.email }}</span></p>
          <button type="button" class="boton" (click)="cliente.set(null)">{{ 'factura_manual.cambiar_cliente' | t }}</button>
        </div>
      } @else {
        <form class="barra" role="search" (submit)="$event.preventDefault(); buscar()">
          <div><label for="fm-buscar">{{ 'factura_manual.buscar' | t }}</label><input id="fm-buscar" name="buscar" type="search" autocomplete="off" [(ngModel)]="texto" /></div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.buscar' | t }}</button>
        </form>
        <p class="secundario" role="status">{{ aviso() }}</p>
        <ul class="clientes">
          @for (c of clientes(); track c.id) {
            <li>
              <span><strong>{{ c.nombre }}</strong><br /><span class="pequeno secundario">{{ c.nifCif }}, {{ c.email }}</span></span>
              <button type="button" class="boton" (click)="cliente.set(c)" [attr.aria-label]="'factura_manual.elegir_a' | t: { nombre: c.nombre }">{{ 'factura_manual.elegir' | t }}</button>
            </li>
          }
        </ul>
      }
    </section>

    <form class="panel" aria-labelledby="fm-lineas" (ngSubmit)="crear()">
      <h2 id="fm-lineas">{{ 'factura_manual.lineas' | t }}</h2>
      @for (l of lineas(); track $index; let i = $index) {
        <fieldset class="linea">
          <legend class="solo-lectores">{{ 'factura_manual.linea_n' | t: { n: i + 1 } }}</legend>
          <div class="concepto buscador-concepto">
            <label [for]="'fm-c' + i">{{ 'factura_manual.concepto' | t }}</label>
            <input [id]="'fm-c' + i" [name]="'c' + i" maxlength="200" autocomplete="off" role="combobox" aria-autocomplete="list"
                   [attr.aria-expanded]="abierta() === i && sugerencias().length > 0" [attr.aria-controls]="'fm-s' + i"
                   [attr.aria-activedescendant]="abierta() === i && activa() >= 0 ? 'fm-s' + i + '-' + activa() : null"
                   aria-describedby="fm-ayuda-c" [(ngModel)]="l.concepto" [campoError]="'c' + i" [errores]="errores"
                   (ngModelChange)="sugerir(i, $event)" (keydown)="teclas(i, $event)" (blur)="cerrarLuego()" />
            @if (abierta() === i && sugerencias().length) {
              <ul class="sugerencias" role="listbox" [id]="'fm-s' + i" [attr.aria-label]="'factura_manual.sugerencias' | t">
                @for (s of sugerencias(); track $index; let j = $index) {
                  <li role="option" [id]="'fm-s' + i + '-' + j" [attr.aria-selected]="activa() === j" [class.activa]="activa() === j"
                      (mousedown)="$event.preventDefault(); elegirConcepto(i, s)">
                    <span>{{ s.concepto }}@if (s.detalle) {<span class="secundario">, {{ s.detalle }}</span>}</span>
                    <span class="pequeno">{{ 'factura_manual.sugerencia.' + s.tipo | t }}, {{ s.precio | currency }} + {{ s.ivaPorcentaje }} %</span>
                  </li>
                }
              </ul>
            }
          </div>
          <div><label [for]="'fm-n' + i">{{ 'factura_manual.cantidad' | t }}</label><input [id]="'fm-n' + i" [name]="'n' + i" type="number" min="0.01" step="0.01" [(ngModel)]="l.cantidad" [campoError]="'n' + i" [errores]="errores" /></div>
          <div><label [for]="'fm-p' + i">{{ 'factura_manual.precio' | t }}</label><input [id]="'fm-p' + i" [name]="'p' + i" type="number" min="0" step="0.01" [(ngModel)]="l.precioUnitario" [campoError]="'p' + i" [errores]="errores" /></div>
          <div><label [for]="'fm-i' + i">{{ 'factura_manual.iva' | t }}</label><input [id]="'fm-i' + i" [name]="'i' + i" type="number" min="0" max="100" step="0.01" [(ngModel)]="l.ivaPorcentaje" [campoError]="'i' + i" [errores]="errores" /></div>
          @if (lineas().length > 1) {
            <button type="button" class="boton boton--texto" (click)="quitar(i)" [attr.aria-label]="'factura_manual.quitar_n' | t: { n: i + 1 }">{{ 'factura_manual.quitar' | t }}</button>
          }
        </fieldset>
      }
      <p id="fm-ayuda-c" class="pequeno secundario">{{ 'factura_manual.concepto.ayuda' | t }}</p>
      <button type="button" class="boton" [disabled]="lineas().length >= 30" (click)="anadir()">{{ 'factura_manual.anadir' | t }}</button>

      <div class="barra separado">
        <div>
          <label for="fm-pago">{{ 'factura_manual.forma_pago' | t }}</label>
          <select id="fm-pago" name="formaPago" [(ngModel)]="formaPago">
            @for (f of formas; track f) {<option [value]="f">{{ 'admin.forma.' + f | t }}</option>}
          </select>
        </div>
        <div class="concepto"><label for="fm-obs">{{ 'factura_manual.observaciones' | t }}</label><input id="fm-obs" name="obs" maxlength="500" [(ngModel)]="observaciones" /></div>
      </div>
      @if (puedeArchivar) {
        <fieldset class="guardar">
          <legend class="solo-lectores">{{ 'archivos.destino.titulo' | t }}</legend>
          <p class="secundario">{{ 'archivos.factura.sola' | t }}</p>
          <label class="casilla"><input type="checkbox" name="otraCarpeta" [(ngModel)]="otraCarpeta" /> {{ 'archivos.factura.otra' | t }}</label>
          @if (otraCarpeta) {<app-destino-archivos #destino id="fm-destino" />}
        </fieldset>
      }
      <p class="total">{{ 'factura_manual.total' | t: { base: (base() | currency) ?? '', total: (total() | currency) ?? '' } }}</p>
      <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'factura_manual.crear' | t }}</button>
    </form>
  `,
  styles: ESTILOS_OFICINA + `
    .clientes { list-style: none; margin: 0; padding: 0; }
    .clientes li { display: flex; justify-content: space-between; align-items: center; gap: 1rem; padding: 0.75rem 0; border-top: 1px solid var(--borde); overflow-wrap: anywhere; }
    .linea { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; border: 0; border-bottom: 1px solid var(--borde); margin: 0 0 0.75rem; padding: 0 0 0.75rem; }
    .linea > div, .barra .concepto { display: grid; gap: 0.375rem; flex: 1 1 7rem; }
    .linea .concepto, .barra .concepto { flex: 3 1 16rem; }
    .linea input { width: 100%; }
    .separado { margin-top: 1rem; }
    .guardar { border: 0; margin: 1rem 0 0; padding: 0; display: grid; gap: 0.75rem; }
    .casilla { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 500; }
    .casilla input { width: 1.25rem; height: 1.25rem; }
    .total { font-size: var(--t-l); font-weight: 600; }
    .buscador-concepto { position: relative; }
    .sugerencias { position: absolute; top: 100%; left: 0; right: 0; z-index: 5; list-style: none; margin: 0.25rem 0 0; padding: 0.25rem 0;
      background: var(--blanco); border: 1px solid var(--texto-secundario); border-radius: var(--radio-control); max-height: 18rem; overflow-y: auto; }
    .sugerencias li { display: grid; gap: 0.125rem; padding: 0.5rem 0.75rem; min-height: 44px; cursor: pointer; }
    .sugerencias li.activa, .sugerencias li:hover { background: var(--verde-claro); }
  `,
})
export class FacturaManual {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly formas = ['efectivo', 'tarjeta', 'plazos', 'fecha_indicada', 'fraccionado'];
  protected readonly cliente = signal<ClienteEncontrado | null>(null);
  protected readonly clientes = signal<ClienteEncontrado[]>([]);
  protected readonly aviso = signal('');
  protected readonly lineas = signal<LineaManual[]>([this.nueva()]);
  protected readonly ocupado = signal(false);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly sugerencias = signal<ConceptoFactura[]>([]);
  protected readonly abierta = signal<number | null>(null);
  protected readonly activa = signal(-1);
  private espera?: ReturnType<typeof setTimeout>;
  protected readonly puedeArchivar = inject(SesionServicio).tienePermiso('documentos', 'editar');
  private readonly destino = viewChild<DestinoArchivos>('destino');
  protected otraCarpeta = false;
  protected texto = '';
  protected readonly errores = new Errores();
  protected formaPago = 'efectivo';
  protected observaciones = '';

  // Importes como los calcula la API (redondeo a 2 decimales), solo para orientar: la API manda.
  protected base(): number {
    return this.lineas().reduce((s, l) => s + this.importe(l), 0);
  }

  protected total(): number {
    return this.lineas().reduce((s, l) => s + this.importe(l) + Math.round(this.importe(l) * (l.ivaPorcentaje ?? 0)) / 100, 0);
  }

  private nueva(): LineaManual {
    return { concepto: '', cantidad: 1, precioUnitario: null, ivaPorcentaje: 21 };
  }

  private importe(l: LineaManual): number {
    return Math.round((l.cantidad ?? 0) * Math.round((l.precioUnitario ?? 0) * 100)) / 100;
  }

  /** Busca en la base de datos lo que se va escribiendo en el concepto (desde 2 letras, sin lanzar una petición por tecla). */
  protected sugerir(i: number, texto: string): void {
    clearTimeout(this.espera);
    this.abierta.set(i);
    this.activa.set(-1);
    const buscar = texto.trim();
    if (buscar.length < 2) return this.sugerencias.set([]);
    this.espera = setTimeout(async () => {
      try {
        const lista = await firstValueFrom(this.http.get<ConceptoFactura[]>('/api/admin/facturas/conceptos', { params: { buscar } }));
        if (this.abierta() === i && this.lineas()[i]?.concepto.trim() === buscar) this.sugerencias.set(lista);
      } catch {
        this.sugerencias.set([]);   // sin sugerencias se puede seguir escribiendo el concepto a mano
      }
    }, 250);
  }

  protected teclas(i: number, e: KeyboardEvent): void {
    const n = this.abierta() === i ? this.sugerencias().length : 0;
    if (!n) return;
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      this.activa.update((a) => (e.key === 'ArrowDown' ? (a + 1) % n : (a - 1 + n) % n));
    } else if (e.key === 'Enter' && this.activa() >= 0) {
      e.preventDefault();
      this.elegirConcepto(i, this.sugerencias()[this.activa()]);
    } else if (e.key === 'Escape') {
      this.cerrar();
    }
  }

  /** Rellena la línea con el concepto, el precio sin IVA y el IVA de lo elegido; se pueden cambiar después. */
  protected elegirConcepto(i: number, s: ConceptoFactura): void {
    this.lineas.update((ls) => ls.map((l, j) => (j === i ? { ...l, concepto: s.concepto, precioUnitario: s.precio, ivaPorcentaje: s.ivaPorcentaje } : l)));
    this.errores.limpiar();
    this.cerrar();
  }

  protected cerrarLuego(): void {
    setTimeout(() => this.cerrar(), 150);
  }

  private cerrar(): void {
    clearTimeout(this.espera);
    this.abierta.set(null);
    this.sugerencias.set([]);
    this.activa.set(-1);
  }

  protected anadir(): void {
    this.lineas.update((ls) => [...ls, this.nueva()]);
  }

  protected quitar(i: number): void {
    this.lineas.update((ls) => ls.filter((_, j) => j !== i));
    this.errores.limpiar();   // los errores van por número de línea
  }

  protected async buscar(): Promise<void> {
    const buscar = this.texto.trim();
    this.clientes.set([]);
    if (buscar.length < 3) return this.aviso.set(t('factura_manual.minimo'));
    try {
      const lista = await firstValueFrom(this.http.get<ClienteEncontrado[]>('/api/admin/facturas/clientes', { params: { buscar } }));
      this.clientes.set(lista);
      this.aviso.set(lista.length ? t('factura_manual.encontrados', { n: lista.length }) : t('factura_manual.ninguno'));
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async crear(): Promise<void> {
    this.errorAccion.set(null);
    const c = this.cliente();
    if (!c) return this.errorAccion.set(t('factura_manual.falta_cliente'));
    const lineas = this.lineas();
    const revisados = lineas.flatMap((l, i) => [
      ['c' + i, revisar(l.concepto, obligatorio, maximo(200))],
      ['n' + i, revisar(l.cantidad, obligatorio, numero({ min: 0.01, max: 100_000, decimales: 2 }))],
      ['p' + i, revisar(l.precioUnitario, obligatorio, numero({ min: 0, max: 1_000_000, decimales: 2 }))],
      ['i' + i, revisar(l.ivaPorcentaje, numero({ min: 0, max: 100, decimales: 2 }))],
    ]);
    if (!this.errores.comprobar(Object.fromEntries(revisados))) return;
    if (!(this.total() > 0)) return this.errorAccion.set(t('validar.total_cero'));
    this.ocupado.set(true);
    try {
      const r = await firstValueFrom(this.http.post<Creado>('/api/admin/facturas/manual', {
        idCliente: c.id, formaPago: this.formaPago, observaciones: this.observaciones, lineas,
        archivo: this.otraCarpeta ? this.destino()?.valor() : null,
      }));
      // La ficha dice en qué carpeta ha quedado el PDF, o deja guardarlo si no se ha podido
      await this.router.navigate(['/admin/facturas', r.id]);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
