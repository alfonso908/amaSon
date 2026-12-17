import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { PaginaProductos, PedidoDetalle, ProductoTienda, PuntoRecogida } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { codigoPostal, fecha, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { EtiquetaQr } from '../../ui/etiqueta-qr';
import { Creado, ESTILOS_OFICINA, PaginaDe, Paginador, PantallaOficina } from './comun';
import { ClienteFicha } from './fichas';

export interface PedidoAdmin {
  id: number;
  fecha: string;
  idCliente: number;
  cliente: string;
  canal: 'web' | 'telefono';
  estado: string;
  formaPago: string;
  total: number;
  estadoPago: string;
  albaran: string | null;
  factura: string | null;
}

interface DocumentoBreve {
  id: number;
  numero: string;
  fecha: string;
  estado: string | null;
}

interface PedidoAdminDetalle extends Omit<PedidoDetalle, 'resumen' | 'importeAPagar'> {
  resumen: PedidoAdmin;
  cliente: { id: number; nombre: string; nifCif: string; email: string; telefono: string | null; tieneCuenta: boolean };
  registradoPor: string | null;
  revisadoPor: string | null;
  albaran: DocumentoBreve | null;
  factura: DocumentoBreve | null;
  puedeConfirmar: boolean;
  puedeCancelar: boolean;
  puedeHacerAlbaran: boolean;
  puedeEnviarEnlacePago: boolean;
}

/** Lista de pedidos con sus filtros en la dirección (el panel enlaza, por ejemplo, a los pendientes). */
@Component({
  selector: 'app-pedidos-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    <div class="cabecera-ficha">
      <h1>{{ 'admin.pedidos.titulo' | t }}</h1>
      @if (puedeEditar) {<a routerLink="/admin/pedidos/nuevo" class="boton boton--principal">{{ 'admin.pedidos.nuevo' | t }}</a>}
    </div>

    <form class="barra" (submit)="$event.preventDefault(); filtrar()">
      <div>
        <label for="f-estado">{{ 'admin.estado' | t }}</label>
        <select id="f-estado" name="estado" [(ngModel)]="fEstado" (ngModelChange)="filtrar()">
          <option value="">{{ 'admin.todos' | t }}</option>
          @for (e of estados; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
        </select>
      </div>
      <div>
        <label for="f-canal">{{ 'admin.pedidos.canal' | t }}</label>
        <select id="f-canal" name="canal" [(ngModel)]="fCanal" (ngModelChange)="filtrar()">
          <option value="">{{ 'admin.todos' | t }}</option>
          <option value="web">{{ 'admin.canal.web' | t }}</option>
          <option value="telefono">{{ 'admin.canal.telefono' | t }}</option>
        </select>
      </div>
      <div>
        <label for="f-q">{{ 'admin.pedidos.buscar' | t }}</label>
        <input id="f-q" name="q" type="search" [(ngModel)]="fQ" />
      </div>
      <button type="submit" class="boton">{{ 'admin.filtrar' | t }}</button>
    </form>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length" [textoVacio]="'admin.pedidos.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'admin.pedidos.titulo' | t }}</caption>
          <thead><tr>
            <th scope="col">{{ 'admin.col.numero' | t }}</th><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.col.cliente' | t }}</th>
            <th scope="col">{{ 'admin.pedidos.canal' | t }}</th><th scope="col">{{ 'admin.estado' | t }}</th><th scope="col">{{ 'admin.col.pago' | t }}</th>
            <th scope="col" class="num">{{ 'admin.col.total' | t }}</th><th scope="col">{{ 'admin.col.documentos' | t }}</th>
          </tr></thead>
          <tbody>
            @for (p of datos()?.elementos; track p.id) {
              <tr>
                <td><a [routerLink]="['/admin/pedidos', p.id]">{{ p.id }}</a></td>
                <td>{{ p.fecha | date: ('formato.dia_hora' | t) }}</td>
                <td>{{ p.cliente }}</td>
                <td>{{ 'admin.canal.' + p.canal | t }}</td>
                <td><app-etiqueta-estado [estado]="p.estado" /></td>
                <td><app-etiqueta-estado [estado]="p.estadoPago" /></td>
                <td class="num">{{ p.total | currency }}</td>
                <td>{{ p.albaran ?? '—' }}@if (p.factura) {<br />{{ p.factura }}}</td>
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
export class PedidosAdmin extends PantallaOficina<PaginaDe<PedidoAdmin>> {
  readonly estado = input<string>();
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('pedidos', 'editar');
  protected readonly estados = ['pendiente', 'en_curso', 'entregado', 'cancelado'];
  protected readonly pagina = signal(1);
  protected fEstado = '';
  protected fCanal = '';
  protected fQ = '';

  constructor() {
    super();
    effect(() => {
      this.fEstado = this.estado() ?? '';
      void this.cargar();
    });
  }

  protected url(): string {
    return '/api/admin/pedidos';
  }

  protected override parametros() {
    return { estado: this.fEstado, canal: this.fCanal, q: this.fQ.trim(), pagina: this.pagina() };
  }

  protected filtrar(): void {
    this.pagina.set(1);
    void this.cargar();
  }
}

/** Ficha de un pedido: revisarlo, confirmarlo, cancelarlo, hacer el albarán y cobrar. */
@Component({
  selector: 'app-pedido-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, Aviso, EstadoVista, EtiquetaEstado, EtiquetaQr],
  template: `
    <a routerLink="/admin/pedidos" class="volver">{{ 'admin.pedidos.volver' | t }}</a>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <div class="cabecera-ficha">
          <h1>{{ 'admin.pedido.titulo' | t: { n: d.resumen.id } }}
            <app-etiqueta-estado [estado]="d.resumen.estado" /><app-etiqueta-estado [estado]="d.resumen.estadoPago" /></h1>
          <div class="acciones">
            @if (puedePedidos && d.puedeConfirmar) {
              <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="confirmar(d)">{{ 'admin.pedido.confirmar' | t }}</button>
            }
            @if (puedePagos && d.puedeEnviarEnlacePago) {
              <button type="button" class="boton" [disabled]="ocupado()" (click)="enlacePago(d)">{{ 'admin.pedido.enlace_pago' | t }}</button>
            }
            @if (puedePedidos && d.puedeCancelar) {
              <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="cancelar(d)">{{ 'admin.pedido.cancelar' | t }}</button>
            }
          </div>
        </div>

        <section class="panel" aria-labelledby="t-datos">
          <h2 id="t-datos">{{ 'admin.pedido.datos' | t }}</h2>
          <dl class="datos">
            <div><dt>{{ 'admin.col.fecha' | t }}</dt><dd>{{ d.resumen.fecha | date: ('formato.dia_hora' | t) }}</dd></div>
            <div><dt>{{ 'admin.pedidos.canal' | t }}</dt><dd>{{ 'admin.canal.' + d.resumen.canal | t }}</dd></div>
            <div><dt>{{ 'admin.col.forma_pago' | t }}</dt><dd>{{ 'admin.forma.' + d.resumen.formaPago | t }}</dd></div>
            <div><dt>{{ 'admin.col.cliente' | t }}</dt><dd>{{ d.cliente.nombre }} ({{ d.cliente.nifCif }})</dd></div>
            <div><dt>{{ 'perfil.correo' | t }}</dt><dd>{{ d.cliente.email }}</dd></div>
            <div><dt>{{ 'admin.campo.telefono' | t }}</dt><dd>{{ d.cliente.telefono ?? '—' }}</dd></div>
            <div><dt>{{ 'admin.pedido.cuenta' | t }}</dt><dd>{{ (d.cliente.tieneCuenta ? 'admin.si' : 'admin.no') | t }}</dd></div>
            @if (d.registradoPor) {<div><dt>{{ 'admin.pedido.registrado' | t }}</dt><dd>{{ d.registradoPor }}</dd></div>}
            <div><dt>{{ 'admin.pedido.revisado' | t }}</dt><dd>{{ d.revisadoPor ?? ('admin.pedido.sin_revisar' | t) }}</dd></div>
          </dl>
        </section>

        <section class="panel" aria-labelledby="t-lineas">
          <h2 id="t-lineas">{{ 'mis_pedidos.productos' | t }}</h2>
          <div class="tabla-contenedor">
            <table class="tabla">
              <thead><tr><th scope="col">{{ 'admin.col.producto' | t }}</th><th scope="col" class="num">{{ 'admin.col.cantidad' | t }}</th>
                <th scope="col" class="num">{{ 'admin.col.precio_iva' | t }}</th><th scope="col" class="num">{{ 'mis_pedidos.importe' | t }}</th></tr></thead>
              <tbody>
                @for (l of d.lineas; track l.idProducto) {
                  <tr><td>{{ l.nombre }}</td><td class="num">{{ l.cantidad }}</td><td class="num">{{ l.precioConIva | currency }}</td><td class="num">{{ l.importeConIva | currency }}</td></tr>
                }
              </tbody>
            </table>
          </div>
          <dl class="totales">
            <div><dt>{{ 'carrito.subtotal' | t }}</dt><dd>{{ d.subtotal | currency }}</dd></div>
            <div><dt>{{ 'carrito.envio' | t }}</dt><dd>{{ d.costeEnvio | currency }}</dd></div>
            <div><dt>{{ 'carrito.iva' | t }}</dt><dd>{{ d.impuestos | currency }}</dd></div>
            <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ d.resumen.total | currency }}</dd></div>
          </dl>
        </section>

        <section class="panel" aria-labelledby="t-documentos">
          <h2 id="t-documentos">{{ 'admin.pedido.documentos' | t }}</h2>
          @if (d.albaran; as a) {
            <p>{{ 'admin.albaran' | t }}: <a [routerLink]="['/admin/albaranes', a.id]">{{ a.numero }}</a> ({{ a.fecha | date: ('formato.fecha' | t) }})</p>
          } @else if (d.puedeHacerAlbaran && puedeAlbaranes) {
            <form class="formulario" (submit)="$event.preventDefault(); hacerAlbaran(d)">
              <div>
                <label for="obs">{{ 'admin.albaran.observaciones' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                <textarea id="obs" name="obs" rows="2" maxlength="2000" [(ngModel)]="observaciones"></textarea>
              </div>
              <div class="formulario__acciones"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.albaran.hacer' | t }}</button></div>
            </form>
          } @else {
            <p class="secundario">{{ 'admin.pedido.sin_albaran' | t }}</p>
          }
          @if (d.factura; as f) {
            <p>{{ 'admin.factura' | t }}: <a [routerLink]="['/admin/facturas', f.id]">{{ f.numero }}</a> <app-etiqueta-estado [estado]="f.estado!" /></p>
          }
        </section>

        <section class="panel" aria-labelledby="t-envio">
          <h2 id="t-envio">{{ 'mis_pedidos.envio' | t }}</h2>
          @for (p of d.paquetes; track p.numeroSeguimiento) {
            <p><a [routerLink]="['/seguimiento', p.numeroSeguimiento]"><strong>{{ p.numeroSeguimiento }}</strong></a> <app-etiqueta-estado [estado]="p.estado" /><br />
              {{ 'admin.entrega.' + p.tipoEntrega | t }}: {{ p.destino }}</p>
            @if (p.codigoQr) {
              @if (etiqueta() === p.numeroSeguimiento) {
                <app-etiqueta-qr [datos]="{ codigoQr: p.codigoQr, numero: p.numeroSeguimiento, lineas: [('mis_pedidos.numero' | t: { n: d.resumen.id }), p.destino] }" (cerrar)="etiqueta.set(null)" />
              } @else {
                <button type="button" class="boton" (click)="etiqueta.set(p.numeroSeguimiento)">{{ 'punto.etiqueta' | t }}</button>
              }
            }
          } @empty {<p class="secundario">{{ 'admin.pedido.sin_paquetes' | t }}</p>}
        </section>

        <section class="panel" aria-labelledby="t-pagos">
          <h2 id="t-pagos">{{ 'mis_pedidos.pagos' | t }}</h2>
          @if (d.pagos.length) {
            <div class="tabla-contenedor">
              <table class="tabla">
                <thead><tr><th scope="col">{{ 'mis_pedidos.metodo' | t }}</th><th scope="col">{{ 'admin.col.prevista' | t }}</th>
                  <th scope="col">{{ 'admin.estado' | t }}</th><th scope="col" class="num">{{ 'mis_pedidos.importe' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
                <tbody>
                  @for (p of d.pagos; track p.id) {
                    <tr>
                      <td>{{ 'mis_pedidos.metodo.' + p.metodo | t }}@if (p.numeroPlazo) { ({{ 'mis_pedidos.plazo' | t: { n: p.numeroPlazo } }})}</td>
                      <td>{{ p.fechaPrevista ? (p.fechaPrevista | date: ('formato.fecha' | t)) : '—' }}</td>
                      <td><app-etiqueta-estado [estado]="p.estado" /></td>
                      <td class="num">{{ p.importe | currency }}</td>
                      <td>@if (puedePagos && p.estado === 'pendiente' && p.metodo !== 'tarjeta' && d.resumen.estado !== 'cancelado') {
                        <button type="button" class="boton" [disabled]="ocupado()" (click)="cobrado(p.id, p.importe)">{{ 'admin.pago.marcar_cobrado' | t }}</button>}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {<p class="secundario">{{ 'admin.pedido.sin_pagos' | t }}</p>}
        </section>
      }
    </app-estado-vista>
  `,
  styles: `${ESTILOS_OFICINA} textarea { width: 100%; }`,
})
export class PedidoAdminFicha extends PantallaOficina<PedidoAdminDetalle> {
  readonly id = input.required<string>();
  readonly nuevo = input<string>();
  private readonly confirmacion = inject(Confirmacion);
  private readonly sesion = inject(SesionServicio);
  protected readonly puedePedidos = this.sesion.tienePermiso('pedidos', 'editar');
  protected readonly puedePagos = this.sesion.tienePermiso('pagos', 'editar');
  protected readonly puedeAlbaranes = this.sesion.tienePermiso('albaranes', 'editar');
  protected observaciones = '';
  /** Número del paquete con la etiqueta del QR a la vista. */
  protected readonly etiqueta = signal<string | null>(null);

  constructor() {
    super();
    effect(() => {
      if (this.nuevo()) this.hecho.set(t('admin.pedidos.creado', { n: this.id() }));
      void this.cargar();
    });
  }

  protected url(): string {
    return `/api/admin/pedidos/${this.id()}`;
  }

  protected async confirmar(d: PedidoAdminDetalle): Promise<void> {
    const sinCobrar = d.resumen.formaPago === 'tarjeta' && d.resumen.estadoPago !== 'pagado';
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pedido.confirmar.titulo', { n: d.resumen.id }),
      mensaje: t(sinCobrar ? 'admin.pedido.confirmar.sin_cobrar' : 'admin.pedido.confirmar.mensaje'),
      confirmar: t('admin.pedido.confirmar'),
      peligro: sinCobrar,
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pedidos/${d.resumen.id}/confirmar`, {})), t('admin.pedido.confirmado'));
  }

  protected async cancelar(d: PedidoAdminDetalle): Promise<void> {
    const conTarjeta = d.pagos.some((p) => p.metodo === 'tarjeta' && p.estado === 'pagado');
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pedido.cancelar.titulo', { n: d.resumen.id }),
      mensaje: t(conTarjeta ? 'admin.pedido.cancelar.devolucion' : 'admin.pedido.cancelar.mensaje'),
      confirmar: t('admin.pedido.cancelar'),
      volver: t('mis_pedidos.no_cancelar'),
      peligro: true,
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pedidos/${d.resumen.id}/cancelar`, {})), t('mis_pedidos.cancelado', { n: d.resumen.id }));
  }

  protected async enlacePago(d: PedidoAdminDetalle): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pedido.enlace_pago'),
      mensaje: t('admin.pedido.enlace_pago.mensaje', { email: d.cliente.email }),
      confirmar: t('admin.pedido.enlace_pago.enviar'),
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pedidos/${d.resumen.id}/enlace-pago`, {})), t('admin.pedido.enlace_pago.hecho', { email: d.cliente.email }), false);
  }

  protected async hacerAlbaran(d: PedidoAdminDetalle): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pedidos/${d.resumen.id}/albaran`, { observaciones: this.observaciones.trim() || null })), t('admin.albaran.hecho'));
    this.observaciones = '';
  }

  protected async cobrado(id: number, importe: number): Promise<void> {
    const ok = await this.confirmacion.preguntar({
      titulo: t('admin.pago.marcar_cobrado'), mensaje: t('admin.pago.marcar_cobrado.mensaje', { importe: importe.toFixed(2) }), confirmar: t('admin.pago.marcar_cobrado'),
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/pagos/${id}/cobrado`, {})), t('admin.pago.cobrado'));
  }
}

interface LineaNueva {
  producto: ProductoTienda;
  cantidad: number;
}

/** Pedido que llega por teléfono: cliente, productos, entrega y forma de pago. No se cobra nada en el momento. */
@Component({
  selector: 'app-nuevo-pedido',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, FormsModule, RouterLink, T, Aviso, CampoError],
  template: `
    <a routerLink="/admin/pedidos" class="volver">{{ 'admin.pedidos.volver' | t }}</a>
    <h1>{{ 'admin.pedidos.nuevo' | t }}</h1>
    <p class="intro secundario">{{ 'admin.nuevo.entrada' | t }}</p>
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <section class="panel" aria-labelledby="t-cliente">
      <h2 id="t-cliente">{{ 'admin.nuevo.cliente' | t }}</h2>
      @if (cliente(); as c) {
        <p><strong>{{ c.nombre }}</strong> · {{ c.nifCif }} · {{ c.email }}
          <button type="button" class="boton boton--texto" (click)="cliente.set(null)">{{ 'admin.nuevo.cambiar' | t }}</button></p>
      } @else {
        <form class="barra" (submit)="$event.preventDefault(); buscarClientes()">
          <div><label for="b-cliente">{{ 'admin.nuevo.buscar_cliente' | t }}</label><input id="b-cliente" name="bc" type="search" [(ngModel)]="textoCliente" /></div>
          <button type="submit" class="boton">{{ 'admin.buscar' | t }}</button>
          <a routerLink="/admin/clientes" class="boton boton--texto">{{ 'admin.nuevo.alta_cliente' | t }}</a>
        </form>
        <ul class="opciones">
          @for (c of clientes(); track c.id) {
            <li><button type="button" class="boton" (click)="elegirCliente(c)">{{ c.nombre }} · {{ c.nifCif }}</button></li>
          }
        </ul>
      }
    </section>

    <section class="panel" aria-labelledby="t-productos">
      <h2 id="t-productos">{{ 'mis_pedidos.productos' | t }}</h2>
      <form class="barra" (submit)="$event.preventDefault(); buscarProductos()">
        <div><label for="b-producto">{{ 'admin.nuevo.buscar_producto' | t }}</label><input id="b-producto" name="bp" type="search" [(ngModel)]="textoProducto" /></div>
        <button type="submit" class="boton">{{ 'admin.buscar' | t }}</button>
      </form>
      <ul class="opciones">
        @for (p of productos(); track p.id) {
          <li><button type="button" class="boton" [disabled]="p.disponibilidad === 'agotado'" (click)="anadir(p)">
            {{ 'admin.nuevo.anadir' | t: { nombre: p.nombre, precio: (p.precioConIva | currency) } }}
            @if (p.disponibilidad === 'agotado') { ({{ 'estado.agotado' | t }})}</button></li>
        }
      </ul>
      @if (lineas().length) {
        <div class="tabla-contenedor">
          <table class="tabla">
            <thead><tr><th scope="col">{{ 'admin.col.producto' | t }}</th><th scope="col">{{ 'admin.col.cantidad' | t }}</th>
              <th scope="col" class="num">{{ 'mis_pedidos.importe' | t }}</th><th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th></tr></thead>
            <tbody>
              @for (l of lineas(); track l.producto.id) {
                <tr>
                  <td>{{ l.producto.nombre }}</td>
                  <td><label class="solo-lectores" [for]="'c-' + l.producto.id">{{ 'admin.col.cantidad' | t }}</label>
                    <input [id]="'c-' + l.producto.id" type="number" min="1" max="99" class="cantidad" [ngModel]="l.cantidad" (ngModelChange)="cambiarCantidad(l, $event)" /></td>
                  <td class="num">{{ l.producto.precioConIva * l.cantidad | currency }}</td>
                  <td><button type="button" class="boton boton--texto" (click)="quitar(l)">{{ 'carrito.quitar' | t }}</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <p class="secundario pequeno">{{ 'admin.nuevo.importe' | t: { importe: (subtotal() | currency) } }}</p>
      }
    </section>

    <form class="panel formulario" (submit)="$event.preventDefault(); crear()" aria-labelledby="t-entrega">
      <h2 id="t-entrega">{{ 'admin.nuevo.entrega' | t }}</h2>
      <fieldset>
        <legend class="solo-lectores">{{ 'admin.nuevo.entrega' | t }}</legend>
        <label class="radio"><input type="radio" name="entrega" value="domicilio" [(ngModel)]="entrega" /> {{ 'admin.entrega.domicilio' | t }}</label>
        <label class="radio"><input type="radio" name="entrega" value="punto_recogida" [(ngModel)]="entrega" (ngModelChange)="cargarPuntos()" /> {{ 'admin.entrega.punto_recogida' | t }}</label>
      </fieldset>
      @if (entrega === 'domicilio') {
        <div class="formulario__fila">
          <div><label for="dir">{{ 'admin.campo.direccion' | t }}</label><input id="dir" name="dir" maxlength="200" [(ngModel)]="direccion" autocomplete="off" campoError="direccion" [errores]="errores" /></div>
          <div><label for="ciudad">{{ 'admin.campo.ciudad' | t }}</label><input id="ciudad" name="ciudad" maxlength="100" [(ngModel)]="ciudad" autocomplete="off" campoError="ciudad" [errores]="errores" /></div>
          <div><label for="cp">{{ 'admin.campo.cp' | t }}</label><input id="cp" name="cp" inputmode="numeric" maxlength="5" [(ngModel)]="cp" autocomplete="off" campoError="cp" [errores]="errores" /></div>
        </div>
      } @else {
        <div><label for="punto">{{ 'admin.nuevo.punto' | t }}</label>
          <select id="punto" name="punto" [(ngModel)]="idPunto" campoError="punto" [errores]="errores">
            <option [ngValue]="null">{{ 'admin.elige' | t }}</option>
            @for (p of puntos(); track p.id) {<option [ngValue]="p.id">{{ p.nombre }} · {{ p.direccion }}, {{ p.ciudad }}</option>}
          </select></div>
      }
      <div class="formulario__fila">
        <div><label for="forma">{{ 'admin.col.forma_pago' | t }}</label>
          <select id="forma" name="forma" [(ngModel)]="forma">
            @for (f of formas(); track f) {<option [value]="f">{{ 'admin.forma.' + f | t }}</option>}
          </select></div>
        @if (forma === 'plazos') {
          <div><label for="plazos">{{ 'pedido.plazos' | t }}</label>
            <select id="plazos" name="plazos" [(ngModel)]="plazos">@for (n of [2, 3, 6]; track n) {<option [ngValue]="n">{{ n }}</option>}</select></div>
        }
        @if (forma === 'fecha_indicada') {
          <div><label for="fecha">{{ 'pedido.fecha_pago' | t }}</label><input id="fecha" name="fecha" type="date" [min]="manana" [max]="limite" [(ngModel)]="fechaPago" campoError="fecha" [errores]="errores" /></div>
        }
      </div>
      @if (forma === 'tarjeta' || forma === 'plazos' || forma === 'fraccionado') {<p class="pequeno secundario">{{ 'admin.nuevo.tarjeta' | t }}</p>}
      <div class="formulario__acciones">
        <button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ 'admin.nuevo.crear' | t }}</button>
      </div>
    </form>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .opciones { list-style: none; margin: 0 0 1rem; padding: 0; display: flex; flex-wrap: wrap; gap: 0.5rem; }
    fieldset { border: 0; padding: 0; margin: 0; display: flex; flex-wrap: wrap; gap: 1.5rem; }
    .radio { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }
    .cantidad { width: 5rem; }
  `,
})
export class NuevoPedido extends PantallaOficina<null> {
  private readonly router = inject(Router);
  protected readonly cliente = signal<ClienteFicha | null>(null);
  protected readonly clientes = signal<ClienteFicha[]>([]);
  protected readonly productos = signal<ProductoTienda[]>([]);
  protected readonly lineas = signal<LineaNueva[]>([]);
  protected readonly puntos = signal<PuntoRecogida[]>([]);
  protected readonly subtotal = computed(() => this.lineas().reduce((s, l) => s + l.producto.precioConIva * l.cantidad, 0));
  protected readonly formas = computed(() => ['efectivo', 'tarjeta', ...(this.cliente()?.formasPago ?? [])]);
  protected readonly manana = this.dia(1);
  protected readonly limite = this.dia(30);
  protected textoCliente = '';
  protected textoProducto = '';
  protected entrega: 'domicilio' | 'punto_recogida' = 'domicilio';
  protected readonly errores = new Errores();
  protected direccion = '';
  protected ciudad = '';
  protected cp = '';
  protected idPunto: number | null = null;
  protected forma = 'efectivo';
  protected plazos = 2;
  protected fechaPago = '';

  constructor() {
    super();
    this.cargando.set(false);
  }

  protected url(): string {
    return '';
  }

  protected async buscarClientes(): Promise<void> {
    await this.probar(async () => {
      const r = await firstValueFrom(this.http.get<PaginaDe<ClienteFicha>>('/api/admin/clientes', { params: { q: this.textoCliente.trim(), estado: 'activos' } }));
      this.clientes.set(r.elementos);
      if (!r.elementos.length) this.errorAccion.set(t('admin.nuevo.sin_clientes'));
    });
  }

  protected elegirCliente(c: ClienteFicha): void {
    this.cliente.set(c);
    this.clientes.set([]);
    this.errores.limpiar();
    this.direccion = c.direccion ?? '';
    this.ciudad = c.ciudad ?? '';
    this.cp = c.codigoPostal ?? '';
    this.forma = 'efectivo';
  }

  protected async buscarProductos(): Promise<void> {
    await this.probar(async () => {
      const r = await firstValueFrom(this.http.get<PaginaProductos>('/api/tienda/productos', { params: { q: this.textoProducto.trim() } }));
      this.productos.set(r.productos);
    });
  }

  protected anadir(p: ProductoTienda): void {
    if (!this.lineas().some((l) => l.producto.id === p.id)) this.lineas.update((ls) => [...ls, { producto: p, cantidad: 1 }]);
  }

  protected cambiarCantidad(l: LineaNueva, cantidad: number): void {
    this.lineas.update((ls) => ls.map((x) => (x === l ? { ...x, cantidad: Math.min(99, Math.max(1, Math.trunc(cantidad) || 1)) } : x)));
  }

  protected quitar(l: LineaNueva): void {
    this.lineas.update((ls) => ls.filter((x) => x !== l));
  }

  protected async cargarPuntos(): Promise<void> {
    if (!this.puntos().length) await this.probar(async () => this.puntos.set(await firstValueFrom(this.http.get<PuntoRecogida[]>('/api/publico/puntos'))));
  }

  protected async crear(): Promise<void> {
    const c = this.cliente();
    if (!c) return this.errorAccion.set(t('admin.nuevo.falta_cliente'));
    if (!this.lineas().length) return this.errorAccion.set(t('admin.nuevo.falta_productos'));
    const domicilio = this.entrega === 'domicilio';
    const bien = this.errores.comprobar({
      direccion: domicilio ? revisar(this.direccion, obligatorio) : null,
      ciudad: domicilio ? revisar(this.ciudad, obligatorio) : null,
      cp: domicilio ? revisar(this.cp, obligatorio, codigoPostal) : null,
      punto: domicilio || this.idPunto ? null : t('pedido.falta.punto'),
      fecha: this.forma === 'fecha_indicada' ? revisar(this.fechaPago, obligatorio, fecha({ desde: this.manana, hasta: this.limite })) : null,
    });
    if (!bien) return;
    const pedido = {
      entrega: this.entrega,
      direccion: this.entrega === 'domicilio' ? { direccion: this.direccion, ciudad: this.ciudad, codigoPostal: this.cp, guardar: false } : null,
      idPunto: this.entrega === 'punto_recogida' ? this.idPunto : null,
      formaPago: this.forma,
      plazos: this.forma === 'plazos' ? this.plazos : null,
      fechaPago: this.forma === 'fecha_indicada' ? this.fechaPago || null : null,
    };
    await this.probar(async () => {
      const r = await firstValueFrom(this.http.post<Creado>('/api/admin/pedidos', {
        idCliente: c.id, lineas: this.lineas().map((l) => ({ idProducto: l.producto.id, cantidad: l.cantidad })), pedido,
      }));
      await this.router.navigate(['/admin/pedidos', r.id], { queryParams: { nuevo: 1 } });
    });
  }

  private async probar(hacer: () => Promise<void>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    try {
      await hacer();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }

  private dia(n: number): string {
    const d = new Date();
    d.setDate(d.getDate() + n);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }
}
