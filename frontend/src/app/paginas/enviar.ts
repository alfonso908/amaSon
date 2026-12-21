import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { FormularioRedsys, PuntoRecogida } from '../core/modelos';
import { T, t } from '../core/textos';
import { codigoPostal, correo, fecha, numero, obligatorio, revisar, telefono } from '../core/validar';
import { Aviso } from '../ui/aviso';
import { CampoError, Errores, irAlPrimerError } from '../ui/error-campo';
import { EstadoVista } from '../ui/estado-vista';
import { enviarARedsys } from './tienda/compra';

type Contenido = 'carta' | 'regalo' | 'otro';

interface Tarifa {
  id: number;
  tipo: 'carta' | 'paquete';
  tamano: string;
  pesoMaxKg: number;
  precio: number;
}

interface OpcionesEnvio {
  tarifas: Tarifa[];
  costeRecogida: number;
  ivaPorcentaje: number;
  almacen: string | null;
  recogidaDesde: string;
  recogidaHasta: string;
  nombre: string;
  telefono: string | null;
  direcciones: { id: number; direccion: string; ciudad: string; codigoPostal: string }[];
  /** Cuándo se cobraría si va a la cuenta de la empresa. Null si no puede. */
  cobroACuenta: string | null;
}

const extremo = () => ({ nombre: '', telefono: '', direccion: '', ciudad: '', codigoPostal: '' });

/** Lo que se va a pagar, redondeado como la API: la tarifa, la recogida si la hay y el IVA de las dos. */
export function precioEnvio(tarifa: number, recogida: number, iva: number): { base: number; iva: number; total: number } {
  const base = tarifa + recogida;
  const cuota = Math.round(base * iva + Number.EPSILON * 100) / 100;
  return { base, iva: cuota, total: base + cuota };
}

/**
 * Contratar un envío: qué es y cuánto pesa, quién lo envía, quién lo recibe y si pasamos a recogerlo. Se paga con tarjeta o,
 * si la empresa tiene cobro acumulado, se carga a su cuenta; el precio de verdad lo pone la API con la tarifa.
 */
@Component({
  selector: 'app-enviar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule, RouterLink, Aviso, CampoError, EstadoVista, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'enviar.titulo' | t }}</h1>
      <p class="entrada">{{ 'enviar.entrada' | t }}</p>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (opciones(); as o) {
          <form class="rejilla" (ngSubmit)="contratar()">
            <div class="pasos">
              <fieldset class="paso">
                <legend>{{ 'enviar.que' | t }}</legend>
                <div class="opciones opciones--fila">
                  @for (c of contenidos; track c) {
                    <label class="opcion opcion--bloque"><input type="radio" name="contenido" [value]="c" [(ngModel)]="contenido" (ngModelChange)="cambiarContenido()" /> {{ 'enviar.contenido.' + c | t }}</label>
                  }
                </div>
                <div class="formulario__fila">
                  <div class="campo"><label for="e-tamano">{{ 'enviar.tamano' | t }}</label>
                    <select id="e-tamano" name="tamano" [(ngModel)]="idTarifa" campoError="tarifa" [errores]="errores">
                      <option [ngValue]="null">{{ 'enviar.elige' | t }}</option>
                      @for (x of tarifas(); track x.id) {
                        <option [ngValue]="x.id">{{ 'enviar.tarifa' | t: { tamano: x.tamano, peso: (x.pesoMaxKg | number: '1.0-2') ?? '', precio: (x.precio | currency) ?? '' } }}</option>
                      }
                    </select></div>
                  <div class="campo"><label for="e-peso">{{ 'enviar.peso' | t }}</label>
                    <input id="e-peso" name="peso" type="number" min="0.01" step="0.01" inputmode="decimal" [(ngModel)]="peso" campoError="peso" [errores]="errores" /></div>
                </div>
              </fieldset>

              <fieldset class="paso">
                <legend>{{ 'enviar.origen' | t }}</legend>
                <div class="campo"><label for="o-punto">{{ 'enviar.desde' | t }}</label>
                  <select id="o-punto" name="opunto" [(ngModel)]="puntoOrigen">
                    <option [ngValue]="null">{{ 'enviar.desde.direccion' | t }}</option>
                    @for (p of puntos(); track p.id) { <option [ngValue]="p.id">{{ 'enviar.punto' | t: { nombre: p.nombre, direccion: p.direccion, ciudad: p.ciudad } }}</option> }
                  </select></div>
                @if (puntoOrigen === null && o.direcciones.length > 1) {
                  <div class="campo"><label for="e-guardada">{{ 'enviar.guardada' | t }}</label>
                    <select id="e-guardada" name="guardada" [ngModel]="guardada" (ngModelChange)="usarDireccion($event)">
                      @for (d of o.direcciones; track d.id) {<option [ngValue]="d.id">{{ d.direccion }}, {{ d.codigoPostal }} {{ d.ciudad }}</option>}
                    </select></div>
                }
                <div class="formulario__fila">
                  <div class="campo"><label for="o-nombre">{{ 'perfil.nombre' | t }}</label><input id="o-nombre" name="onombre" maxlength="150" autocomplete="name" [(ngModel)]="origen.nombre" campoError="o-nombre" [errores]="errores" /></div>
                  <div class="campo"><label for="o-tel">{{ 'contacto.telefono' | t }}</label><input id="o-tel" name="otel" type="tel" maxlength="20" autocomplete="tel" [(ngModel)]="origen.telefono" campoError="o-telefono" [errores]="errores" /></div>
                </div>
                @if (puntoOrigen === null) {
                <div class="campo"><label for="o-dir">{{ 'seguimiento.direccion' | t }}</label><input id="o-dir" name="odir" maxlength="150" autocomplete="street-address" [(ngModel)]="origen.direccion" campoError="o-direccion" [errores]="errores" /></div>
                <div class="formulario__fila">
                  <div class="campo"><label for="o-ciudad">{{ 'campo.ciudad' | t }}</label><input id="o-ciudad" name="ociudad" maxlength="100" autocomplete="address-level2" [(ngModel)]="origen.ciudad" campoError="o-ciudad" [errores]="errores" /></div>
                  <div class="campo"><label for="o-cp">{{ 'campo.codigo_postal' | t }}</label><input id="o-cp" name="ocp" maxlength="5" inputmode="numeric" autocomplete="postal-code" [(ngModel)]="origen.codigoPostal" campoError="o-codigoPostal" [errores]="errores" /></div>
                </div>
                }
              </fieldset>

              <fieldset class="paso">
                <legend>{{ 'enviar.destino' | t }}</legend>
                <div class="campo"><label for="d-punto">{{ 'enviar.hasta' | t }}</label>
                  <select id="d-punto" name="dpunto" [(ngModel)]="puntoDestino" campoError="d-punto" [errores]="errores">
                    <option [ngValue]="null">{{ 'enviar.hasta.direccion' | t }}</option>
                    @for (p of puntos(); track p.id) { <option [ngValue]="p.id">{{ 'enviar.punto' | t: { nombre: p.nombre, direccion: p.direccion, ciudad: p.ciudad } }}</option> }
                  </select></div>
                <div class="formulario__fila">
                  <div class="campo"><label for="d-nombre">{{ 'perfil.nombre' | t }}</label><input id="d-nombre" name="dnombre" maxlength="150" autocomplete="off" [(ngModel)]="destino.nombre" campoError="d-nombre" [errores]="errores" /></div>
                  <div class="campo"><label for="d-tel">{{ 'contacto.telefono' | t }}</label><input id="d-tel" name="dtel" type="tel" maxlength="20" autocomplete="off" [(ngModel)]="destino.telefono" campoError="d-telefono" [errores]="errores" /></div>
                </div>
                @if (puntoDestino === null) {
                <div class="campo"><label for="d-dir">{{ 'seguimiento.direccion' | t }}</label><input id="d-dir" name="ddir" maxlength="150" autocomplete="off" [(ngModel)]="destino.direccion" campoError="d-direccion" [errores]="errores" /></div>
                <div class="formulario__fila">
                  <div class="campo"><label for="d-ciudad">{{ 'campo.ciudad' | t }}</label><input id="d-ciudad" name="dciudad" maxlength="100" autocomplete="off" [(ngModel)]="destino.ciudad" campoError="d-ciudad" [errores]="errores" /></div>
                  <div class="campo"><label for="d-cp">{{ 'campo.codigo_postal' | t }}</label><input id="d-cp" name="dcp" maxlength="5" inputmode="numeric" autocomplete="off" [(ngModel)]="destino.codigoPostal" campoError="d-codigoPostal" [errores]="errores" /></div>
                </div>
                }
                <div class="campo"><label for="d-email">{{ 'perfil.correo' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                  <input id="d-email" name="demail" type="email" maxlength="150" autocomplete="off" aria-describedby="d-email-ayuda" [(ngModel)]="email" campoError="email" [errores]="errores" />
                  <span id="d-email-ayuda" class="pequeno secundario">{{ 'enviar.email.ayuda' | t }}</span></div>
              </fieldset>

              <fieldset class="paso">
                <legend>{{ 'enviar.como' | t }}</legend>
                @if (puntoOrigen !== null) {
                  <p>{{ 'enviar.en_punto' | t }}</p>
                } @else {
                <div class="opciones">
                  <label class="opcion opcion--bloque"><input type="radio" name="recoger" [value]="true" [(ngModel)]="recoger" />
                    <span><strong>{{ 'enviar.recoger' | t }}</strong><br /><span class="pequeno secundario">{{ (o.costeRecogida ? 'enviar.recoger.coste' : 'enviar.recoger.gratis') | t: { precio: (o.costeRecogida | currency) ?? '' } }}</span></span></label>
                  <label class="opcion opcion--bloque"><input type="radio" name="recoger" [value]="false" [(ngModel)]="recoger" />
                    <span><strong>{{ 'enviar.llevar' | t }}</strong>@if (o.almacen) {<br /><span class="pequeno secundario">{{ 'enviar.llevar.texto' | t: { direccion: o.almacen } }}</span>}</span></label>
                </div>
                @if (errores.de('recoger'); as e) {<p class="error-campo" role="alert">{{ e }}</p>}
                @if (recoger) {
                  <div class="formulario__fila">
                    <div class="campo"><label for="e-dia">{{ 'enviar.dia' | t }}</label>
                      <input id="e-dia" name="dia" type="date" [min]="o.recogidaDesde" [max]="o.recogidaHasta" [(ngModel)]="dia" campoError="dia" [errores]="errores" /></div>
                    <div class="campo"><label for="e-franja">{{ 'enviar.franja' | t }}</label>
                      <select id="e-franja" name="franja" [(ngModel)]="franja" campoError="franja" [errores]="errores">
                        <option value="">{{ 'enviar.elige' | t }}</option>
                        <option value="manana">{{ 'enviar.franja.manana' | t }}</option><option value="tarde">{{ 'enviar.franja.tarde' | t }}</option>
                      </select></div>
                  </div>
                }
                }
              </fieldset>

              @if (o.cobroACuenta) {
                <fieldset class="paso">
                  <legend>{{ 'enviar.pago' | t }}</legend>
                  <div class="opciones">
                    <label class="opcion opcion--bloque"><input type="radio" name="aCuenta" [value]="false" [(ngModel)]="aCuenta" /> <strong>{{ 'enviar.pago.tarjeta' | t }}</strong></label>
                    <label class="opcion opcion--bloque"><input type="radio" name="aCuenta" [value]="true" [(ngModel)]="aCuenta" />
                      <span><strong>{{ 'enviar.pago.cuenta' | t }}</strong><br /><span class="pequeno secundario">{{ 'enviar.pago.cuenta.texto' | t: { fecha: (o.cobroACuenta | date: 'dd/MM/yyyy') ?? '' } }}</span></span></label>
                  </div>
                </fieldset>
              }
            </div>

            <aside class="resumen" [attr.aria-label]="'enviar.resumen' | t">
              <h2>{{ 'enviar.resumen' | t }}</h2>
              @if (tarifa(); as x) {
                @let p = precio();
                <dl class="importes">
                  <div><dt>{{ 'enviar.contenido.' + contenido | t }}, {{ x.tamano }}</dt><dd>{{ x.precio | currency }}</dd></div>
                  @if (seRecoge()) {<div><dt>{{ 'enviar.recogida' | t }}</dt><dd>{{ o.costeRecogida | currency }}</dd></div>}
                  <div><dt>{{ 'carrito.iva' | t }}</dt><dd>{{ p.iva | currency }}</dd></div>
                  <div class="total"><dt>{{ 'carrito.total' | t }}</dt><dd>{{ p.total | currency }}</dd></div>
                </dl>
              } @else {<p class="secundario">{{ 'enviar.resumen.vacio' | t }}</p>}
              @if (errorEnvio(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}
              <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">{{ (enviando() ? 'comun.enviando' : aCuenta ? 'enviar.contratar' : 'enviar.pagar') | t }}</button>
              @if (!aCuenta) {<p class="pequeno secundario">{{ 'enviar.pagar.texto' | t }}</p>}
              <p class="pequeno secundario">{{ 'enviar.acepto' | t }} <a routerLink="/terminos" target="_blank">{{ 'comun.pie.terminos' | t }}</a>.</p>
            </aside>
          </form>
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1, h2, p { margin: 0; }
    .entrada { max-width: 65ch; }
    .rejilla { display: grid; grid-template-columns: minmax(0, 1fr) 20rem; gap: 2rem; align-items: start; }
    .pasos { display: grid; gap: 2rem; }
    .paso { display: grid; gap: 0.75rem; }
    legend { font-size: var(--t-xl); font-weight: 700; margin-bottom: 0.75rem; }
    .campo { display: grid; gap: 0.375rem; align-content: start; }
    .campo label { font-weight: 500; }
    .opciones { display: grid; gap: 0.5rem; }
    .opciones--fila { grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr)); }
    .opcion { display: flex; gap: 0.625rem; align-items: flex-start; min-height: 44px; cursor: pointer; }
    .opcion--bloque { padding: 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); }
    .opcion--bloque:has(input:checked) { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); padding: calc(0.75rem - 1px); }
    .opcion input { flex: none; margin-top: 0.2rem; }
    .resumen { display: grid; gap: 1rem; padding: 1.25rem; background: var(--verde-claro); border-radius: var(--radio-panel); position: sticky; top: 6rem; }
    .resumen h2 { font-size: var(--t-l); }
    .importes { margin: 0; display: grid; gap: 0.375rem; }
    .importes div { display: flex; justify-content: space-between; gap: 1rem; }
    .importes dd { margin: 0; }
    .importes .total { padding-top: 0.5rem; border-top: 1px solid var(--borde); font-size: var(--t-l); font-weight: 700; }
    @media (max-width: 56rem) {
      .rejilla { grid-template-columns: minmax(0, 1fr); }
      .resumen { position: static; }
    }
  `,
})
export class Enviar {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly contenidos: Contenido[] = ['carta', 'regalo', 'otro'];
  protected readonly opciones = signal<OpcionesEnvio | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorEnvio = signal<string | null>(null);
  protected readonly enviando = signal(false);
  protected readonly errores = new Errores();

  protected contenido: Contenido = 'regalo';
  protected idTarifa: number | null = null;
  protected peso: number | null = null;
  protected guardada: number | null = null;
  protected origen = extremo();
  protected destino = extremo();
  protected email = '';
  protected recoger: boolean | null = null;
  protected readonly puntos = signal<PuntoRecogida[]>([]);
  protected puntoOrigen: number | null = null;
  protected puntoDestino: number | null = null;
  protected dia = '';
  protected franja: '' | 'manana' | 'tarde' = '';
  protected aCuenta = false;

  constructor() {
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const [o, puntos] = await Promise.all([
        firstValueFrom(this.http.get<OpcionesEnvio>('/api/tienda/envios/opciones')), firstValueFrom(this.http.get<PuntoRecogida[]>('/api/publico/puntos')),
      ]);
      this.puntos.set(puntos);
      this.opciones.set(o);
      this.origen.nombre ||= o.nombre;
      this.origen.telefono ||= o.telefono ?? '';
      if (!this.origen.direccion && o.direcciones.length) this.usarDireccion(o.direcciones[0].id);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  /** Una carta tiene sus tarifas; un regalo y lo demás, las de paquete. */
  protected tarifas(): Tarifa[] {
    const tipo = this.contenido === 'carta' ? 'carta' : 'paquete';
    return this.opciones()?.tarifas.filter((x) => x.tipo === tipo) ?? [];
  }

  protected tarifa(): Tarifa | null {
    return this.tarifas().find((x) => x.id === this.idTarifa) ?? null;
  }

  /** Si pasamos a por él a su dirección. Lo que se deja en un punto no lleva recogida. */
  protected seRecoge(): boolean {
    return this.puntoOrigen === null && this.recoger === true;
  }

  protected precio() {
    const o = this.opciones()!;
    return precioEnvio(this.tarifa()?.precio ?? 0, this.seRecoge() ? o.costeRecogida : 0, o.ivaPorcentaje);
  }

  protected cambiarContenido(): void {
    if (!this.tarifa()) this.idTarifa = null;
  }

  protected usarDireccion(id: number): void {
    const d = this.opciones()?.direcciones.find((x) => x.id === id);
    if (!d) return;
    this.guardada = id;
    this.origen = { ...this.origen, direccion: d.direccion, ciudad: d.ciudad, codigoPostal: d.codigoPostal };
    for (const campo of ['direccion', 'ciudad', 'codigoPostal']) this.errores.quitar('o-' + campo);
  }

  private revisarExtremo(prefijo: string, e: ReturnType<typeof extremo>, enPunto: boolean): Record<string, string | null> {
    const quien = { [prefijo + 'nombre']: revisar(e.nombre, obligatorio), [prefijo + 'telefono']: revisar(e.telefono, obligatorio, telefono) };
    return enPunto ? quien : {
      ...quien,
      [prefijo + 'direccion']: revisar(e.direccion, obligatorio), [prefijo + 'ciudad']: revisar(e.ciudad, obligatorio),
      [prefijo + 'codigoPostal']: revisar(e.codigoPostal, obligatorio, codigoPostal),
    };
  }

  protected async contratar(): Promise<void> {
    const o = this.opciones()!;
    this.errorEnvio.set(null);
    const tarifa = this.tarifa();
    const recoger = this.seRecoge();
    const bien = this.errores.comprobar({
      tarifa: tarifa ? null : t('enviar.tamano.falta'),
      peso: revisar(this.peso, obligatorio, numero({ min: 0.01, max: tarifa?.pesoMaxKg, decimales: 2 })),
      ...this.revisarExtremo('o-', this.origen, this.puntoOrigen !== null), ...this.revisarExtremo('d-', this.destino, this.puntoDestino !== null),
      'd-punto': this.puntoDestino !== null && this.puntoDestino === this.puntoOrigen ? t('enviar.punto.igual') : null,
      email: revisar(this.email, correo),
      recoger: this.puntoOrigen === null && this.recoger === null ? t('enviar.como.falta') : null,
      dia: recoger ? revisar(this.dia, obligatorio, fecha({ desde: o.recogidaDesde, hasta: o.recogidaHasta })) : null,
      franja: recoger ? revisar(this.franja, obligatorio) : null,
    });
    if (!bien) return irAlPrimerError();
    this.enviando.set(true);
    try {
      const r = await firstValueFrom(this.http.post<{ idPedido: number; pago: FormularioRedsys | null }>('/api/tienda/envios', {
        contenido: this.contenido, idTarifa: this.idTarifa, pesoKg: this.peso, origen: this.origen, destino: this.destino,
        emailDestino: this.email.trim() || null, fechaRecogida: recoger ? this.dia : null, franjaRecogida: recoger ? this.franja : null, aCuenta: this.aCuenta,
        idPuntoOrigen: this.puntoOrigen, idPuntoDestino: this.puntoDestino,
      }));
      if (r.pago) enviarARedsys(r.pago);
      else await this.router.navigate(['/cuenta/pedidos', r.idPedido]);
    } catch (e) {
      this.errorEnvio.set(mensajeDeError(e));
      this.enviando.set(false);
    }
  }
}
