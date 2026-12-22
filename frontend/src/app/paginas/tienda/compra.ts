import { HttpClient, HttpParams } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { CarritoServicio } from '../../core/carrito';
import { mensajeDeError } from '../../core/errores';
import { descargar } from '../../core/ficheros';
import {
  DevolucionPedido, FormularioRedsys, OpcionesCompra, PaquetePedido, PedidoCreado, PedidoDetalle, PedidoResumen, PuntoRecogida, ResultadoPago as Resultado, TipoEntrega,
} from '../../core/modelos';
import { T, t } from '../../core/textos';
import { codigoPostal, dia, fecha, obligatorio, revisar, telefono } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { BarraFases, FaseHecha } from '../../ui/barra-fases';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { EtiquetaQr } from '../../ui/etiqueta-qr';
import { Mapa, Marcador } from '../../ui/mapa';

/** Formas de pago que cobran algo con tarjeta en el momento de hacer el pedido. */
const PAGA_AHORA = ['tarjeta', 'plazos', 'fraccionado'];

/** Lleva al navegador a la página de pago de REDSYS con el formulario firmado que da la API. */
export function enviarARedsys(f: FormularioRedsys): void {
  const form = document.createElement('form');
  form.method = 'POST';
  form.action = f.url;
  const campos = { Ds_SignatureVersion: f.ds_SignatureVersion, Ds_MerchantParameters: f.ds_MerchantParameters, Ds_Signature: f.ds_Signature };
  for (const [nombre, valor] of Object.entries(campos)) {
    const campo = document.createElement('input');
    campo.type = 'hidden';
    campo.name = nombre;
    campo.value = valor;
    form.appendChild(campo);
  }
  document.body.appendChild(form);
  form.submit();
}

/** Fecha local AAAA-MM-DD a n días de hoy. */
const dentroDe = (dias: number) => {
  const d = new Date();
  d.setDate(d.getDate() + dias);
  return d.toLocaleDateString('sv-SE');
};

/**
 * Finalizar el pedido: entrega a domicilio o en un punto, destinatario, forma de pago y resumen.
 * La API vuelve a comprobar todo (stock, formas de pago permitidas, plazos y fechas) y calcula los importes.
 */
@Component({
  selector: 'app-pedido',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, T, Aviso, CampoError, EstadoVista, Mapa],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'pedido.titulo' | t }}</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!hayAlgo()" [textoVacio]="'pedido.vacio' | t" (reintentar)="cargar()">
        <a vacio routerLink="/carrito" class="boton">{{ 'pedido.volver_carrito' | t }}</a>
        @if (opciones(); as o) {
          <form class="rejilla" (ngSubmit)="confirmar()" novalidate>
            <div class="pasos">
              <fieldset class="paso">
                <legend>{{ 'pedido.entrega' | t }}</legend>
                <div class="opciones">
                  @for (e of entregas; track e) {
                    <label class="opcion">
                      <input type="radio" name="entrega" [value]="e" [checked]="entrega() === e" (change)="elegirEntrega(e)" />
                      {{ 'carrito.entrega.' + e | t }}
                    </label>
                  }
                </div>

                @if (entrega() === 'domicilio') {
                  <div class="opciones">
                    @for (d of o.direcciones; track d.id) {
                      <label class="opcion opcion--bloque">
                        <input type="radio" name="direccion" [value]="d.id" [(ngModel)]="idDireccion" />
                        <span>{{ d.direccion }}, {{ d.codigoPostal }} {{ d.ciudad }}@if (d.principal) {<span class="secundario"> ({{ 'pedido.principal' | t }})</span>}</span>
                      </label>
                    }
                    <label class="opcion">
                      <input type="radio" name="direccion" [value]="0" [(ngModel)]="idDireccion" />
                      {{ 'pedido.otra_direccion' | t }}
                    </label>
                  </div>
                  @if (idDireccion === 0) {
                    <div class="formulario">
                      <label class="campo">{{ 'seguimiento.direccion' | t }}<input name="nueva-direccion" autocomplete="street-address" [(ngModel)]="nueva.direccion" maxlength="200" required campoError="direccion" [errores]="errores" /></label>
                      <div class="formulario__fila">
                        <label class="campo">{{ 'campo.ciudad' | t }}<input name="nueva-ciudad" autocomplete="address-level2" [(ngModel)]="nueva.ciudad" maxlength="100" required campoError="ciudad" [errores]="errores" /></label>
                        <label class="campo">{{ 'campo.codigo_postal' | t }}<input name="nueva-cp" inputmode="numeric" autocomplete="postal-code" [(ngModel)]="nueva.codigoPostal" maxlength="5" required campoError="codigoPostal" [errores]="errores" /></label>
                        <label class="campo">{{ 'campo.provincia' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span><input name="nueva-provincia" autocomplete="address-level1" [(ngModel)]="nueva.provincia" maxlength="100" /></label>
                      </div>
                      <label class="opcion"><input type="checkbox" name="guardar" [(ngModel)]="nueva.guardar" />{{ 'pedido.guardar_direccion' | t }}</label>
                    </div>
                  }
                } @else {
                  <div class="buscar-punto">
                    <label for="buscar-punto" class="solo-lectores">{{ 'puntos.buscar' | t }}</label>
                    <input id="buscar-punto" name="buscar-punto" type="search" [(ngModel)]="buscarPunto" [placeholder]="'puntos.buscar' | t"
                           (keydown.enter)="$event.preventDefault(); cargarPuntos()" />
                    <button type="button" class="boton" (click)="cargarPuntos()">{{ 'comun.buscar' | t }}</button>
                  </div>
                  <app-estado-vista [cargando]="cargandoPuntos()" [error]="errorPuntos()" [vacio]="puntos().length === 0"
                                    [textoVacio]="'pedido.sin_puntos' | t" (reintentar)="cargarPuntos()">
                    <div class="puntos">
                      <app-mapa class="puntos__mapa" [marcadores]="marcadores()" [seleccionado]="idPunto()" (elegir)="idPunto.set(+$event)"
                                [etiqueta]="'comun.mapa' | t" />
                      <div class="opciones puntos__lista">
                        @for (p of puntos(); track p.id) {
                          <label class="opcion opcion--bloque">
                            <input type="radio" name="punto" [value]="p.id" [checked]="idPunto() === p.id" (change)="idPunto.set(p.id)" />
                            <span><strong>{{ p.nombre }}</strong><br /><span class="pequeno">{{ p.direccion }}, {{ p.codigoPostal }} {{ p.ciudad }}</span>
                              @if (p.horario) {<br /><span class="pequeno secundario">{{ p.horario }}</span>}</span>
                          </label>
                        }
                      </div>
                    </div>
                  </app-estado-vista>
                }
              </fieldset>

              <fieldset class="paso">
                <legend>{{ 'pedido.destinatario' | t }}</legend>
                <div class="formulario__fila">
                  <label class="campo">{{ 'perfil.nombre' | t }}<input name="nombre" autocomplete="name" [(ngModel)]="nombre" maxlength="150" required campoError="nombre" [errores]="errores" /></label>
                  <label class="campo">{{ 'contacto.telefono' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span><input name="telefono" type="tel" autocomplete="tel" [(ngModel)]="telefono" maxlength="20" campoError="telefono" [errores]="errores" /></label>
                </div>
              </fieldset>

              <fieldset class="paso">
                <legend>{{ 'pedido.pago' | t }}</legend>
                <div class="opciones">
                  @for (f of o.formasPago; track f) {
                    <label class="opcion opcion--bloque">
                      <input type="radio" name="forma" [value]="f" [(ngModel)]="formaPago" />
                      <span><strong>{{ 'pedido.forma.' + f | t }}</strong><br /><span class="pequeno secundario">{{ 'pedido.forma.' + f + '.texto' | t }}</span></span>
                    </label>
                  }
                </div>
                @if (formaPago === 'plazos') {
                  <label class="campo campo--corto">{{ 'pedido.plazos' | t }}
                    <select name="plazos" [(ngModel)]="plazos">
                      @for (n of [2, 3, 6]; track n) {<option [ngValue]="n">{{ 'pedido.plazos.n' | t: { n: n, importe: ((total() / n) | currency) } }}</option>}
                    </select>
                  </label>
                }
                @if (formaPago === 'fecha_indicada') {
                  <label class="campo campo--corto">{{ 'pedido.fecha_pago' | t }}
                    <input name="fecha" type="date" [min]="manana" [max]="limite" [(ngModel)]="fechaPago" required campoError="fecha" [errores]="errores" />
                  </label>
                }
              </fieldset>
            </div>

            <aside class="resumen" [attr.aria-label]="'carrito.resumen' | t">
              <h2>{{ 'pedido.resumen' | t }}</h2>
              @if (carrito.vista(); as v) {
                <ul class="lineas">
                  @for (l of seleccion(); track l.idProducto) {
                    <li><span>{{ l.cantidad }} × {{ l.nombre }}</span><span>{{ l.importeConIva | currency }}</span></li>
                  }
                </ul>
                <dl class="importes">
                  <div><dt>{{ 'carrito.subtotal' | t }}</dt><dd>{{ v.importes.subtotal | currency }}</dd></div>
                  <div><dt>{{ 'carrito.envio' | t }}</dt><dd>{{ v.importes.costeEnvio | currency }}</dd></div>
                  <div><dt>{{ 'carrito.iva' | t }}</dt><dd>{{ v.importes.impuestos | currency }}</dd></div>
                  <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ v.importes.total | currency }}</dd></div>
                </dl>
                @if (formaPago && pagaAhora(formaPago)) {
                  <p class="pequeno">{{ 'pedido.ahora' | t: { importe: (ahora() | currency) } }}</p>
                }
              }
              @if (errorPedido(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}
              <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
                {{ (enviando() ? 'comun.enviando' : formaPago && pagaAhora(formaPago) ? 'pedido.confirmar_pagar' : 'pedido.confirmar') | t }}
              </button>
              <p class="pequeno secundario">{{ 'pedido.acepto' | t }} <a routerLink="/terminos" target="_blank">{{ 'comun.pie.terminos' | t }}</a>.</p>
            </aside>
          </form>
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; gap: 1.5rem; }
    h1 { margin: 0; }
    .rejilla { display: grid; grid-template-columns: minmax(0, 1fr) 20rem; gap: 2rem; align-items: start; }
    .pasos { display: grid; gap: 2rem; }
    .paso { border: 0; margin: 0; padding: 0; display: grid; gap: 0.75rem; }
    legend { font-size: var(--t-xl); font-weight: 700; padding: 0; margin-bottom: 0.75rem; }
    .opciones { display: grid; gap: 0.5rem; }
    .opcion { display: flex; gap: 0.625rem; align-items: center; min-height: 44px; cursor: pointer; }
    .opcion--bloque { align-items: flex-start; padding: 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); }
    .opcion--bloque:has(input:checked) { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); padding: calc(0.75rem - 1px); }
    .opcion--bloque input { margin-top: 0.2rem; flex: none; }
    .opcion:has(input:disabled) { opacity: 0.55; cursor: not-allowed; }
    .campo { display: grid; gap: 0.375rem; font-weight: 500; }
    .campo--corto { max-width: 20rem; }
    .buscar-punto { display: flex; gap: 0.5rem; }
    .puntos { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); gap: 1rem; }
    .puntos__mapa { min-height: 20rem; }
    .puntos__lista { max-height: 24rem; overflow: auto; align-content: start; grid-auto-rows: max-content; }
    .aviso { color: var(--error); font-weight: 500; margin: 0; }
    .resumen { display: grid; gap: 1rem; padding: 1.25rem; background: var(--verde-claro); border-radius: var(--radio-panel); position: sticky; top: 1rem; }
    .resumen h2 { margin: 0; font-size: var(--t-l); }
    .resumen p { margin: 0; }
    .lineas { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.375rem; font-size: var(--t-s); }
    .lineas li, .importes div { display: flex; justify-content: space-between; gap: 1rem; }
    .importes { margin: 0; display: grid; gap: 0.375rem; }
    .importes dd { margin: 0; }
    .importes .total { padding-top: 0.5rem; border-top: 1px solid var(--borde); font-size: var(--t-l); font-weight: 700; }
    @media (max-width: 56rem) {
      .rejilla, .puntos { grid-template-columns: 1fr; }
      .resumen { position: static; }
    }
  `,
})
export class Pedido {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly carrito = inject(CarritoServicio);
  protected readonly entregas: TipoEntrega[] = ['domicilio', 'punto_recogida'];
  protected readonly entrega = this.carrito.entrega;
  protected readonly opciones = signal<OpcionesCompra | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly seleccion = computed(() => this.carrito.vista()?.lineas.filter((l) => l.seleccionado && !l.aviso) ?? []);
  protected readonly hayAlgo = computed(() => this.seleccion().length > 0);
  protected readonly total = computed(() => this.carrito.vista()?.importes.total ?? 0);

  protected readonly puntos = signal<PuntoRecogida[]>([]);
  protected readonly cargandoPuntos = signal(false);
  protected readonly errorPuntos = signal<string | null>(null);
  protected readonly idPunto = signal<number | null>(null);
  protected readonly marcadores = computed<Marcador[]>(() =>
    this.puntos().filter((p) => p.latitud !== null && p.longitud !== null)
      .map((p) => ({ id: p.id, lat: p.latitud!, lng: p.longitud!, titulo: p.nombre })));
  protected buscarPunto = '';

  protected idDireccion: number | null = null;
  protected readonly errores = new Errores();
  protected nueva = { direccion: '', ciudad: '', codigoPostal: '', provincia: '', guardar: true };
  protected nombre = '';
  protected telefono = '';
  protected formaPago: string | null = null;
  protected plazos = 3;
  protected fechaPago = '';
  protected readonly manana = dentroDe(1);
  protected readonly limite = dentroDe(30);
  protected readonly enviando = signal(false);
  protected readonly errorPedido = signal<string | null>(null);

  constructor() {
    void this.cargar();
  }

  protected pagaAhora(forma: string): boolean {
    return PAGA_AHORA.includes(forma);
  }

  /** Lo que se cobra ahora con tarjeta, solo como aviso: el importe de verdad lo pone la API. */
  protected ahora(): number {
    const total = this.total();
    if (this.formaPago === 'plazos') return Math.round((total / this.plazos) * 100) / 100;
    if (this.formaPago === 'fraccionado') return Math.round((total / 2) * 100) / 100;
    return total;
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const [o] = await Promise.all([firstValueFrom(this.http.get<OpcionesCompra>('/api/tienda/compra')), this.carrito.cargar()]);
      this.opciones.set(o);
      this.nombre ||= o.nombre;
      this.telefono ||= o.telefono ?? '';
      this.idDireccion ??= o.direcciones[0]?.id ?? 0;
      this.formaPago ??= 'tarjeta';
      if (this.entrega() === 'punto_recogida') this.cargarPuntos();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async elegirEntrega(e: TipoEntrega): Promise<void> {
    this.entrega.set(e);
    if (e === 'punto_recogida' && this.puntos().length === 0) this.cargarPuntos();
    await this.carrito.cargar().catch(() => undefined);
  }

  protected cargarPuntos(): void {
    let params = new HttpParams();
    if (this.buscarPunto.trim()) params = params.set('buscar', this.buscarPunto.trim());
    this.cargandoPuntos.set(true);
    this.errorPuntos.set(null);
    this.http.get<PuntoRecogida[]>('/api/publico/puntos', { params }).subscribe({
      next: (p) => {
        this.puntos.set(p);
        if (!p.some((x) => x.id === this.idPunto())) this.idPunto.set(p[0]?.id ?? null);
        this.cargandoPuntos.set(false);
      },
      error: (e) => {
        this.errorPuntos.set(mensajeDeError(e));
        this.cargandoPuntos.set(false);
      },
    });
  }

  protected async confirmar(): Promise<void> {
    this.errorPedido.set(null);
    if (!this.errores.comprobar(this.revisarCampos())) return;
    const falta = this.comprobar();
    if (falta) {
      this.errorPedido.set(t(falta));
      return;
    }
    const domicilio = this.entrega() === 'domicilio';
    const peticion = {
      entrega: this.entrega(),
      idDireccion: domicilio && this.idDireccion ? this.idDireccion : null,
      direccion: domicilio && !this.idDireccion ? { ...this.nueva, provincia: this.nueva.provincia || null } : null,
      idPunto: domicilio ? null : this.idPunto(),
      nombreDestinatario: this.nombre.trim(),
      telefono: this.telefono.trim() || null,
      formaPago: this.formaPago,
      plazos: this.formaPago === 'plazos' ? this.plazos : null,
      fechaPago: this.formaPago === 'fecha_indicada' ? this.fechaPago : null,
    };
    this.enviando.set(true);
    try {
      const r = await firstValueFrom(this.http.post<PedidoCreado>('/api/tienda/pedidos', peticion));
      await this.carrito.recargar();
      if (r.pago) enviarARedsys(r.pago);
      else void this.router.navigate(['/cuenta/pedidos', r.idPedido], { queryParams: { nuevo: 1 } });
    } catch (e) {
      this.errorPedido.set(mensajeDeError(e));
      this.enviando.set(false);
    }
  }

  /** Los campos que se ven, cada uno con lo que le falla. Solo es una ayuda: la API lo vuelve a comprobar. */
  private revisarCampos(): Record<string, string | null> {
    const escribeDireccion = this.entrega() === 'domicilio' && !this.idDireccion;
    const d = this.nueva;
    return {
      direccion: escribeDireccion ? revisar(d.direccion, obligatorio) : null,
      ciudad: escribeDireccion ? revisar(d.ciudad, obligatorio) : null,
      codigoPostal: escribeDireccion ? revisar(d.codigoPostal, obligatorio, codigoPostal) : null,
      nombre: revisar(this.nombre, obligatorio),
      telefono: revisar(this.telefono, telefono),
      fecha: this.formaPago === 'fecha_indicada' ? revisar(this.fechaPago, obligatorio, fecha({ desde: this.manana, hasta: this.limite })) : null,
    };
  }

  /** Lo que falta por elegir (clave del texto) o null. */
  private comprobar(): string | null {
    if (this.entrega() === 'punto_recogida' && !this.idPunto()) return 'pedido.falta.punto';
    return this.formaPago ? null : 'pedido.falta.pago';
  }
}

/** Vuelta del navegador desde REDSYS: la API comprueba la firma y dice si el pago se ha hecho. */
@Component({
  selector: 'app-resultado-pago',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T, Aviso, EstadoVista],
  template: `
    <section class="contenedor caja">
      <h1>{{ 'pedido_resultado.titulo' | t }}</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="comprobar()">
        @if (resultado(); as r) {
          @if (r.autorizado) {
            <app-aviso tipo="exito" [titulo]="'pedido_resultado.ok' | t">
              @if (r.seguimiento) {{{ 'pedido_resultado.envio' | t }} <a [routerLink]="['/seguimiento', r.seguimiento]"><strong>{{ r.seguimiento }}</strong></a>.}
              @else {{{ 'pedido_resultado.ok.texto' | t: { n: r.idPedido } }}}
            </app-aviso>
          } @else {
            <app-aviso tipo="error" [titulo]="'pedido_resultado.ko' | t">{{ 'pedido_resultado.ko.texto' | t }}</app-aviso>
          }
          <div class="acciones">
            <a [routerLink]="['/cuenta/pedidos', r.idPedido]" class="boton boton--principal">{{ 'pedido_resultado.ver' | t }}</a>
            <a routerLink="/productos" class="boton">{{ 'pedido_resultado.seguir' | t }}</a>
          </div>
        }
      </app-estado-vista>
    </section>
  `,
  styles: `
    .caja { max-width: 36rem; padding-block: 3rem; display: grid; gap: 1.25rem; }
    h1 { margin: 0; }
    .acciones { display: flex; flex-wrap: wrap; gap: 0.75rem; margin-top: 1rem; }
  `,
})
export class ResultadoPago {
  readonly Ds_SignatureVersion = input<string>();
  readonly Ds_MerchantParameters = input<string>();
  readonly Ds_Signature = input<string>();
  private readonly http = inject(HttpClient);
  private readonly carrito = inject(CarritoServicio);
  protected readonly resultado = signal<Resultado | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      this.Ds_MerchantParameters();
      untracked(() => void this.comprobar());
    });
  }

  protected async comprobar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      this.resultado.set(await firstValueFrom(this.http.post<Resultado>('/api/tienda/redsys/respuesta', {
        ds_SignatureVersion: this.Ds_SignatureVersion() ?? null,
        ds_MerchantParameters: this.Ds_MerchantParameters() ?? null,
        ds_Signature: this.Ds_Signature() ?? null,
      })));
      await this.carrito.recargar();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }
}

/** Mis pedidos: lista y detalle con sus envíos y pagos. Se puede pagar lo pendiente y cancelar antes del envío. */
@Component({
  selector: 'app-mis-pedidos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, CurrencyPipe, DatePipe, T, Aviso, BarraFases, CampoError, EstadoVista, EtiquetaEstado, EtiquetaQr],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'mis_pedidos.titulo' | t }}</h1>
      @if (nuevo() && id() && !hecho()) {<app-aviso tipo="exito" [titulo]="'mis_pedidos.creado' | t" />}
      @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
      @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

      <div class="rejilla" [class.rejilla--detalle]="id()">
        <section class="lista" [attr.aria-label]="'mis_pedidos.lista' | t">
          <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="pedidos().length === 0"
                            [textoVacio]="'mis_pedidos.vacio' | t" (reintentar)="cargar()">
            <a vacio routerLink="/productos" class="boton boton--principal">{{ 'cuenta.ir_tienda' | t }}</a>
            <ul>
              @for (p of pedidos(); track p.id) {
                <li>
                  <a [routerLink]="['/cuenta/pedidos', p.id]" class="pedido" [class.pedido--abierto]="+(id() ?? 0) === p.id"
                     [attr.aria-current]="+(id() ?? 0) === p.id ? 'true' : null">
                    <span class="pedido__numero">{{ 'mis_pedidos.numero' | t: { n: p.id } }}</span>
                    <span class="pedido__total">{{ p.total | currency }}</span>
                    <span class="pequeno secundario">{{ p.fecha | date: ('formato.fecha' | t) }} · {{ (p.tipo === 'envio' ? 'mis_pedidos.es_envio' : p.articulos === 1 ? 'mis_pedidos.articulo' : 'mis_pedidos.articulos') | t: { n: p.articulos } }}</span>
                    <span class="pedido__estados"><app-etiqueta-estado [estado]="p.estado" /><app-etiqueta-estado [estado]="p.estadoPago" /></span>
                  </a>
                </li>
              }
            </ul>
          </app-estado-vista>
        </section>

        <section class="detalle" [attr.aria-label]="'mis_pedidos.detalle' | t">
          @if (id()) {
            <a routerLink="/cuenta/pedidos" class="volver boton boton--texto">{{ 'mis_pedidos.volver' | t }}</a>
            <app-estado-vista [cargando]="cargandoDetalle()" [error]="errorDetalle()" (reintentar)="abrir()">
              @if (detalle(); as d) {
                @let r = d.resumen;
                <article>
                  <header class="cabecera">
                    <h2>{{ 'mis_pedidos.numero' | t: { n: r.id } }}</h2>
                    <span class="secundario">{{ r.fecha | date: ('formato.fecha_larga_hora' | t) }}</span>
                  </header>
                  <p class="estados"><app-etiqueta-estado [estado]="r.estado" /><app-etiqueta-estado [estado]="r.estadoPago" />
                    <span class="secundario">{{ 'pedido.forma.' + r.formaPago | t }}</span></p>

                  @if (r.puedePagar || r.puedeCancelar) {
                    <div class="acciones">
                      @if (r.puedePagar) {
                        <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="pagar(r)">
                          {{ (d.importeAPagar ? 'mis_pedidos.pagar_importe' : 'mis_pedidos.pagar') | t: { importe: (d.importeAPagar | currency) } }}
                        </button>
                      }
                      @if (r.puedeCancelar) {
                        <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="cancelar(r)">{{ 'mis_pedidos.cancelar' | t }}</button>
                      }
                    </div>
                  }

                  @if (d.lineas.length) {
                  <h3>{{ 'mis_pedidos.productos' | t }}</h3>
                  <div class="tabla-contenedor">
                    <table class="tabla">
                      <thead><tr><th scope="col">{{ 'titulo.producto' | t }}</th><th scope="col">{{ 'producto.cantidad' | t }}</th><th scope="col">{{ 'mis_pedidos.importe' | t }}</th></tr></thead>
                      <tbody>
                        @for (l of d.lineas; track l.idProducto) {
                          <tr><td><a [routerLink]="['/productos', l.idProducto]">{{ l.nombre }}</a></td><td>{{ l.cantidad }}</td><td>{{ l.importeConIva | currency }}</td></tr>
                        }
                      </tbody>
                    </table>
                  </div>
                  }
                  <dl class="importes">
                    @if (d.lineas.length) {<div><dt>{{ 'carrito.subtotal' | t }}</dt><dd>{{ d.subtotal | currency }}</dd></div>}
                    <div><dt>{{ 'carrito.envio' | t }}</dt><dd>{{ d.costeEnvio | currency }}</dd></div>
                    <div><dt>{{ 'carrito.iva' | t }}</dt><dd>{{ d.impuestos | currency }}</dd></div>
                    <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ r.total | currency }}</dd></div>
                  </dl>

                  @if (d.paquetes.length) {
                    <h3>{{ 'mis_pedidos.envio' | t }}</h3>
                    @for (p of d.paquetes; track p.numeroSeguimiento) {
                      <div class="paquete">
                        <p><a [routerLink]="['/seguimiento', p.numeroSeguimiento]">{{ p.numeroSeguimiento }}</a> <app-etiqueta-estado [estado]="p.estado" /></p>
                        @if (p.origen; as o) {
                          <p class="pequeno">{{ 'enviar.contenido.' + o.contenido | t }}, {{ 'mis_pedidos.envio.desde' | t: { direccion: o.direccion } }}</p>
                          @if (p.estado === 'en_preparacion') {
                            <p>{{ o.fechaRecogida ? ('mis_pedidos.envio.recogida' | t: { fecha: (o.fechaRecogida | date: ('formato.fecha' | t)) ?? '', franja: ('enviar.franja.' + o.franjaRecogida | t) }) : ('mis_pedidos.envio.llevar' | t) }}</p>
                            <p class="pequeno secundario">{{ (r.estado === 'pendiente' ? 'mis_pedidos.envio.sin_pagar' : 'mis_pedidos.envio.etiqueta') | t }}</p>
                          }
                        }
                        <p class="pequeno">{{ 'carrito.entrega.' + p.tipoEntrega | t }}: {{ p.destino }}</p>
                        @if (p.fechaEstimada) {<p class="pequeno">{{ 'cuenta.prevista' | t: { fecha: (p.fechaEstimada | date: ('formato.fecha' | t)) } }}</p>}
                        @if (p.codigoRecogida) {<p class="pequeno">{{ (p.origen ? 'mis_pedidos.envio.codigo' : 'mis_pedidos.codigo') | t }} <strong class="codigo">{{ p.codigoRecogida }}</strong></p>}

                        @if (p.devolucion; as dv) {
                          <p>{{ 'mis_pedidos.devolucion' | t }} <app-etiqueta-estado [estado]="dv.estado" /></p>
                          <app-barra-fases [eventos]="hitos(dv)" [paradas]="paradas(dv)" />
                          @if (dv.motivo) {<p class="pequeno secundario">{{ 'mis_pedidos.devolucion.motivo' | t }}: {{ dv.motivo }}</p>}
                          @if (dv.efectivo; as ef) {
                            <p><strong>{{ 'mis_pedidos.devolucion.efectivo' | t: { importe: (ef.importe | currency) } }}</strong>
                              @if (ef.punto) { {{ 'mis_pedidos.devolucion.efectivo.punto' | t: { punto: ef.punto } }} }
                              <a routerLink="/puntos">{{ 'mis_pedidos.devolver.ver_puntos' | t }}</a></p>
                            <p class="pequeno">{{ 'mis_pedidos.devolucion.efectivo.codigo' | t: { numero: p.numeroSeguimiento } }} <strong class="codigo">{{ ef.codigo }}</strong></p>
                          } @else {
                            <p class="pequeno">{{ queToca(dv) }}
                              @if (dv.estado === 'pendiente' && !dv.punto && !dv.fechaRecogida) {<a routerLink="/puntos">{{ 'mis_pedidos.devolver.ver_puntos' | t }}</a>}</p>
                          }
                          @if (dv.estado === 'pendiente') {
                            <div><button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="etiqueta(r, p)">{{ 'mis_pedidos.devolucion.etiqueta' | t }}</button></div>
                          }
                        }
                        @if (p.devolver && devolviendo() !== p.numeroSeguimiento) {
                          <div><button type="button" class="boton" (click)="abrirDevolucion(p)">{{ 'mis_pedidos.devolver' | t }}</button></div>
                        }
                        @if (p.devolver === 'domicilio' && devolviendo() === p.numeroSeguimiento) {
                          <form class="devolver" (ngSubmit)="devolver(r, p)">
                            @if (p.devolver === 'domicilio') {
                              <fieldset>
                                <legend>{{ 'mis_pedidos.devolver.como' | t }}</legend>
                                <label class="opcion"><input type="radio" name="como" value="domicilio" [(ngModel)]="como" /> {{ 'mis_pedidos.devolver.casa' | t: { direccion: p.destino } }}</label>
                                <label class="opcion"><input type="radio" name="como" value="punto_recogida" [(ngModel)]="como" /> {{ 'mis_pedidos.devolver.llevar' | t }}</label>
                              </fieldset>
                              @if (como === 'domicilio') {
                                <div class="cuando">
                                  <div><label for="dia-devolucion">{{ 'enviar.dia' | t }}</label>
                                    <input id="dia-devolucion" name="dia" type="date" required [min]="desde" [max]="hasta" [(ngModel)]="dia" campoError="dia" [errores]="errores" /></div>
                                  <div><label for="franja-devolucion">{{ 'enviar.franja' | t }}</label>
                                    <select id="franja-devolucion" name="franja" [(ngModel)]="franja">
                                      <option value="manana">{{ 'enviar.franja.manana' | t }}</option><option value="tarde">{{ 'enviar.franja.tarde' | t }}</option>
                                    </select></div>
                                </div>
                              }
                            } @else {
                              <p class="pequeno">{{ 'mis_pedidos.devolver.solo_punto' | t }} <a routerLink="/puntos">{{ 'mis_pedidos.devolver.ver_puntos' | t }}</a></p>
                            }
                            <p class="pequeno">{{ 'mis_pedidos.devolver.despues' | t }}</p>
                            <label for="motivo-devolucion">{{ 'mis_pedidos.devolver.motivo' | t }}</label>
                            <input id="motivo-devolucion" name="motivo" maxlength="255" required autocomplete="off" [(ngModel)]="motivo" campoError="motivo" [errores]="errores" />
                            <div class="acciones">
                              <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'mis_pedidos.devolver.enviar' | t }}</button>
                              <button type="button" class="boton boton--texto" (click)="devolviendo.set(null)">{{ 'mis_pedidos.devolver.no' | t }}</button>
                            </div>
                          </form>
                        }
                        @if (p.codigoQr) {
                          @if (conQr() === p.numeroSeguimiento) {
                            <p class="pequeno">{{ (p.origen ? 'mis_pedidos.envio.etiqueta' : 'mis_pedidos.qr.texto') | t }}</p>
                            <app-etiqueta-qr [datos]="{ codigoQr: p.codigoQr, numero: p.numeroSeguimiento, lineas: [(p.devolucion ? 'mis_pedidos.devolucion' : 'mis_pedidos.numero') | t: { n: r.id }] }" (cerrar)="conQr.set(null)" />
                          } @else {
                            <div><button type="button" class="boton" (click)="conQr.set(p.numeroSeguimiento)">{{ 'mis_pedidos.devolucion.qr' | t }}</button></div>
                          }
                        }
                      </div>
                    }
                  }

                  @if (d.pagos.length) {
                    <h3>{{ 'mis_pedidos.pagos' | t }}</h3>
                    <div class="tabla-contenedor">
                      <table class="tabla">
                        <thead><tr><th scope="col">{{ 'correo.fecha' | t }}</th><th scope="col">{{ 'mis_pedidos.importe' | t }}</th><th scope="col">{{ 'mis_pedidos.metodo' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th></tr></thead>
                        <tbody>
                          @for (g of d.pagos; track g.id) {
                            <tr>
                              <td>{{ (g.fechaPrevista ?? g.fecha) | date: ('formato.fecha' | t) }}@if (g.numeroPlazo) { <span class="secundario">({{ 'mis_pedidos.plazo' | t: { n: g.numeroPlazo } }})</span>}</td>
                              <td>{{ g.importe | currency }}</td>
                              <td>{{ 'mis_pedidos.metodo.' + g.metodo | t }}</td>
                              <td><app-etiqueta-estado [estado]="g.estado" /></td>
                            </tr>
                          }
                        </tbody>
                      </table>
                    </div>
                  }
                </article>
              }
            </app-estado-vista>
          } @else {
            <p class="nada secundario">{{ 'mis_pedidos.elige' | t }}</p>
          }
        </section>
      </div>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; gap: 1.25rem; }
    h1 { margin: 0; }
    .rejilla { display: grid; grid-template-columns: minmax(16rem, 22rem) minmax(0, 1fr); gap: 1.5rem; align-items: start; }
    ul { list-style: none; margin: 0; padding: 0; }
    .lista ul { border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); overflow: hidden; }
    .lista li + li { border-top: 1px solid var(--borde); }
    .pedido { display: grid; grid-template-columns: 1fr auto; gap: 0.25rem 0.75rem; padding: 0.875rem 1rem; color: var(--texto); text-decoration: none; }
    .pedido:hover { background: var(--verde-claro); }
    .pedido--abierto { background: var(--verde-claro); box-shadow: inset 4px 0 0 var(--verde-oscuro); }
    .pedido__numero, .pedido__total { font-weight: 700; }
    .pedido > .pequeno, .pedido__estados { grid-column: 1 / -1; }
    .pedido__estados, .estados { display: flex; flex-wrap: wrap; gap: 0.375rem; align-items: center; }
    .detalle article { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; display: grid; gap: 1rem; }
    .detalle p, .detalle h2, .detalle h3 { margin: 0; }
    .cabecera { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.5rem; }
    h3 { font-size: var(--t-l); padding-top: 0.5rem; border-top: 1px solid var(--borde); }
    .acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .importes { margin: 0; display: grid; gap: 0.25rem; max-width: 20rem; margin-left: auto; width: 100%; }
    .importes div { display: flex; justify-content: space-between; gap: 1rem; }
    .importes dd { margin: 0; }
    .importes .total { font-weight: 700; font-size: var(--t-l); }
    .paquete { display: grid; gap: 0.375rem; }
    .devolver { display: grid; gap: 0.5rem; padding: 1rem; border-radius: var(--radio-control); background: var(--verde-claro); }
    .devolver label { font-weight: 500; }
    .devolver fieldset { border: 0; margin: 0; padding: 0; }
    .devolver legend { font-weight: 700; padding: 0; }
    .opcion { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; }
    .cuando { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0.75rem; }
    .cuando > div { display: grid; gap: 0.375rem; align-content: start; }
    .codigo { font-size: var(--t-l); letter-spacing: 0.15em; }
    .volver { display: none; }
    .nada { padding: 2rem 1rem; border: 1px dashed var(--borde); border-radius: var(--radio-panel); text-align: center; }
    @media (max-width: 56rem) {
      .rejilla { grid-template-columns: 1fr; }
      .rejilla--detalle .lista { display: none; }
      .rejilla:not(.rejilla--detalle) .detalle { display: none; }
      .volver { display: inline-flex; margin-bottom: 0.75rem; }
    }
  `,
})
export class MisPedidos {
  readonly id = input<string>();
  readonly nuevo = input<string>();
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly pedidos = signal<PedidoResumen[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly detalle = signal<PedidoDetalle | null>(null);
  protected readonly cargandoDetalle = signal(false);
  protected readonly errorDetalle = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly hecho = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  /** Número del paquete con el formulario de devolución abierto, y del que enseña su QR. */
  protected readonly devolviendo = signal<string | null>(null);
  protected readonly conQr = signal<string | null>(null);
  protected readonly errores = new Errores();
  protected motivo = '';
  protected como: TipoEntrega = 'domicilio';
  protected dia = '';
  protected franja = 'manana';
  /** Los mismos días que admite la API: desde mañana y dos semanas. */
  protected readonly desde = dia(1);
  protected readonly hasta = dia(14);

  constructor() {
    void this.cargar();
    effect(() => {
      this.id();
      untracked(() => void this.abrir());
    });
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      this.pedidos.set(await firstValueFrom(this.http.get<PedidoResumen[]>('/api/tienda/pedidos')));
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async abrir(): Promise<void> {
    this.detalle.set(null);
    this.devolviendo.set(null);
    this.conQr.set(null);
    const id = this.id();
    if (!id) return;
    this.cargandoDetalle.set(true);
    this.errorDetalle.set(null);
    try {
      const d = await firstValueFrom(this.http.get<PedidoDetalle>(`/api/tienda/pedidos/${id}`));
      this.detalle.set(d);
      // Recién hecho el pedido, su QR sale ya abierto
      if (this.nuevo()) this.conQr.set(d.paquetes[0]?.numeroSeguimiento ?? null);
    } catch (e) {
      this.errorDetalle.set(mensajeDeError(e));
    } finally {
      this.cargandoDetalle.set(false);
    }
  }

  protected async pagar(r: PedidoResumen): Promise<void> {
    await this.accion(async () => enviarARedsys(await firstValueFrom(this.http.post<FormularioRedsys>(`/api/tienda/pedidos/${r.id}/pagar`, {}))));
  }

  protected abrirDevolucion(p: PaquetePedido): void {
    this.motivo = '';
    this.como = p.devolver ?? 'punto_recogida';
    this.dia = this.desde;
    this.franja = 'manana';
    this.devolviendo.set(p.numeroSeguimiento);
    setTimeout(() => document.getElementById('motivo-devolucion')?.focus());
  }

  protected async devolver(r: PedidoResumen, p: PaquetePedido): Promise<void> {
    const casa = this.como === 'domicilio';
    if (!this.errores.comprobar({
      motivo: this.motivo.trim() ? null : t('mis_pedidos.devolver.falta'),
      dia: casa ? revisar(this.dia, obligatorio, fecha({ desde: this.desde, hasta: this.hasta })) : null,
    })) return;
    await this.accion(async () => {
      await firstValueFrom(this.http.post(`/api/tienda/pedidos/${r.id}/devolucion`, {
        numeroSeguimiento: p.numeroSeguimiento, motivo: this.motivo, fechaRecogida: casa ? this.dia : null, franjaRecogida: casa ? this.franja : null,
      }));
      this.hecho.set(t('mis_pedidos.devolver.pedida', { numero: p.numeroSeguimiento }));
      await this.abrir();
    });
  }

  protected async etiqueta(r: PedidoResumen, p: PaquetePedido): Promise<void> {
    await this.accion(async () => {
      await descargar(this.http, `/api/tienda/pedidos/${r.id}/devolucion/${p.numeroSeguimiento}/etiqueta`, `devolucion_${p.numeroSeguimiento}.pdf`);
    });
  }

  /** Las paradas de la vuelta: si la recogen en casa no pasa por un punto. */
  protected paradas(d: DevolucionPedido): string[] {
    return ['solicitada', ...(d.punto || !d.fechaRecogida ? ['en_punto'] : []), 'recogida', 'recibida', 'reembolsada'];
  }

  /** Hasta dónde ha llegado. Solo se guarda la fecha de la solicitud y la del reembolso. */
  protected hitos(d: DevolucionPedido): FaseHecha[] {
    const ahora = d.estado === 'pendiente' ? (d.punto ? 'en_punto' : 'solicitada') : d.estado;
    const hasta = this.paradas(d).slice(0, this.paradas(d).indexOf(ahora) + 1);
    return hasta.map((estado) => ({ estado, fecha: estado === 'solicitada' ? d.fecha : estado === 'reembolsada' ? (d.fechaReembolso ?? '') : '' }));
  }

  protected queToca(d: DevolucionPedido): string {
    if (d.estado === 'recogida') return t('mis_pedidos.devolucion.de_camino');
    if (d.estado === 'recibida') return t('mis_pedidos.devolucion.comprobando');
    if (d.estado === 'reembolsada') return t('mis_pedidos.devolucion.reembolsada', { importe: (d.reembolso ?? 0).toLocaleString('es-ES', { style: 'currency', currency: 'EUR' }) });
    if (d.punto) return t('mis_pedidos.devolucion.en_punto', { punto: d.punto });
    if (!d.fechaRecogida) return t('mis_pedidos.devolucion.llevar');
    return t('mis_pedidos.devolucion.recogida', { fecha: new Date(d.fechaRecogida + 'T00:00').toLocaleDateString('es-ES'), franja: t('enviar.franja.' + d.franjaRecogida).toLowerCase() });
  }

  protected async cancelar(r: PedidoResumen): Promise<void> {
    const pagado = r.estadoPago === 'pagado' || r.estadoPago === 'pagado_en_parte';
    const si = await this.confirmacion.preguntar({
      titulo: t('mis_pedidos.cancelar.titulo', { n: r.id }),
      mensaje: t(pagado ? 'mis_pedidos.cancelar.devolucion' : 'mis_pedidos.cancelar.mensaje'),
      confirmar: t('mis_pedidos.cancelar'),
      volver: t('mis_pedidos.no_cancelar'),
      peligro: true,
    });
    if (!si) return;
    await this.accion(async () => {
      await firstValueFrom(this.http.post(`/api/tienda/pedidos/${r.id}/cancelar`, {}));
      this.hecho.set(t('mis_pedidos.cancelado', { n: r.id }));
      await Promise.all([this.cargar(), this.abrir()]);
    });
  }

  private async accion(hacer: () => Promise<void>): Promise<void> {
    this.ocupado.set(true);
    this.hecho.set(null);
    this.errorAccion.set(null);
    try {
      await hacer();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
