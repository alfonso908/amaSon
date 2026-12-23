import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { cadaSegundos } from '../app/core/refresco';
import { SesionServicio } from '../app/core/sesion';
import { T, t } from '../app/core/textos';
import { PantallaOficina } from '../app/paginas/admin/comun';
import { Aviso } from '../app/ui/aviso';
import { Confirmacion } from '../app/ui/confirmacion';
import { ContactoRepartidor } from '../app/ui/contacto-repartidor';
import { EstadoVista } from '../app/ui/estado-vista';
import { textoEstado } from '../app/ui/etiqueta-estado';
import { Firma } from '../app/ui/firma';
import { ElegirRuta } from './elegir-ruta';
import { EnvioDetalle, Paso, hoy } from './modelos';

const FASES: Paso[] = ['confirmar', 'ruta', 'cargar', 'salir', 'entregar'];

/** Un envío: por dónde va, el único paso que toca ahora y, aparte, lo que se hace de vez en cuando. */
@Component({
  selector: 'app-envio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, FormsModule, RouterLink, Aviso, ContactoRepartidor, ElegirRuta, EstadoVista, Firma, T],
  template: `
    <a routerLink="/envios" class="volver">{{ 'logistica_app.volver_envios' | t }}</a>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        @let e = d.envio;
        <h1>{{ e.numero }}</h1>
        <ol class="fases" [attr.aria-label]="'logistica_app.fases' | t">
          @for (f of fases(); track f.paso) {
            <li [class.hecha]="f.hecha" [class.actual]="f.actual" [attr.aria-current]="f.actual ? 'step' : null">{{ 'logistica_app.fase.' + f.paso | t }}</li>
          }
        </ol>

        <section class="ahora" aria-labelledby="t-ahora">
          <h2 id="t-ahora">{{ titulo() }}</h2>
          @switch (d.siguiente) {
            @case ('confirmar') { <p>{{ 'logistica_app.paso.confirmar' | t }}</p> }
            @case ('ruta') {
              @if (e.fechaRecogida && e.fechaRecogida > hoy) {
                <p>{{ 'logistica_app.paso.ruta_futura' | t: { fecha: (e.fechaRecogida | date: 'dd/MM/yyyy') } }}</p>
              } @else { <app-elegir-ruta [paquetes]="[e.id]" (hecho)="enRuta($event)" /> }
            }
            @case ('cargar') { <p>{{ (e.origen && e.situacion === 'en_calle' ? 'logistica_app.paso.recoger' : 'logistica_app.paso.cargar') | t: { matricula: e.ruta?.matricula, origen: e.origen } }}</p> }
            @case ('salir') { <p>{{ 'logistica_app.paso.salir' | t: { repartidor: e.ruta?.repartidor } }}</p> }
            @case ('dejar') { <p>{{ 'logistica_app.paso.dejar' | t: { punto: e.punto } }}</p> }
            @case ('entregar') {
              <p>{{ 'logistica_app.paso.entregar' | t }}</p>
              <form class="entrega" (ngSubmit)="entregar()">
                <div><label for="codigo">{{ 'logistica_app.codigo' | t }}</label><input id="codigo" name="codigo" inputmode="numeric" maxlength="4" autocomplete="off" [(ngModel)]="codigo" /></div>
                <div><label for="dni">{{ 'logistica_app.dni' | t }}</label><input id="dni" name="dni" maxlength="9" autocomplete="off" [(ngModel)]="dni" /></div>
                <app-firma #firma [etiqueta]="'reparto.entrega.firma' | t" />
                <button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ 'logistica_app.boton.entregar' | t }}</button>
              </form>
            }
            @case ('terminar') { <p>{{ 'logistica_app.paso.terminar' | t: { repartidor: e.ruta?.repartidor } }}</p> }
            @default { <p>{{ 'logistica_app.paso.nada.' + e.situacion | t: { punto: e.punto, telefono: e.telefonoPunto ?? '', fecha: (e.ruta?.fecha | date: 'dd/MM/yyyy') } }}</p> }
          }
          @if (boton(); as b) { <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="hacer(b)">{{ 'logistica_app.boton.' + b | t }}</button> }
        </section>

        <div class="columnas">
          <section class="panel" aria-labelledby="t-datos">
            <h2 id="t-datos">{{ 'logistica_app.datos' | t }}</h2>
            <dl>
              <dt>{{ 'logistica_app.para' | t }}</dt>
              <dd>{{ e.destinatario }}@if (e.telefono) {, <a [href]="'tel:' + e.telefono.replaceAll(' ', '')">{{ e.telefono }}</a>}</dd>
              <dt>{{ (e.punto ? 'logistica_app.punto' : 'seguimiento.direccion') | t }}</dt><dd>{{ e.punto ? e.punto + ', ' : '' }}{{ e.direccion }}</dd>
              @if (e.origen) { <dt>{{ 'logistica_app.origen' | t }}</dt><dd>{{ e.origen }}</dd> }
              @if (e.fechaRecogida) { <dt>{{ 'logistica_app.recogida' | t }}</dt><dd>{{ e.fechaRecogida | date: 'dd/MM/yyyy' }}, {{ 'enviar.franja.' + e.franja | t }}</dd> }
              <dt>{{ 'logistica_app.pedido' | t }}</dt><dd>{{ 'logistica_app.tipo.' + e.tipo | t }}{{ d.cliente ? ', ' + d.cliente : e.tipo === 'empresa' ? ', ' + e.empresa : '' }}</dd>
              @if (d.lineas.length) { <dt>{{ 'logistica_app.contenido' | t }}</dt><dd>@for (l of d.lineas; track $index) { <div>{{ l.cantidad }} × {{ l.producto }}</div> }</dd> }
              <dt>{{ 'logistica_app.peso' | t }}</dt><dd>{{ e.pesoKg | number: '1.0-2' }} kg</dd>
            </dl>
          </section>

          <div>
            @if (e.ruta; as r) {
              <section class="panel" aria-labelledby="t-repartidor">
                <h2 id="t-repartidor">{{ 'logistica_app.repartidor' | t }}</h2>
                <p><strong>{{ r.repartidor }}</strong>, {{ r.matricula }}. {{ 'mapa_logistica.ruta' | t: { id: r.id } }}, {{ r.fecha | date: 'dd/MM/yyyy' }}</p>
                <app-contacto-repartidor [idRepartidor]="r.idRepartidor" [nombre]="r.repartidor" [telefono]="r.telefono" />
              </section>
            }
            <section class="panel" aria-labelledby="t-historia">
              <h2 id="t-historia">{{ 'logistica_app.historial' | t }}</h2>
              <ul class="historia">
                @for (x of d.incidencias; track x.id) { <li><strong class="mal">{{ 'logistica_app.incidencia' | t: { motivo: ('reparto.incidencia.' + x.tipo | t) } }}</strong><br />{{ x.fecha | date: 'dd/MM HH:mm' }} {{ x.quien }}@if (x.descripcion) {. {{ x.descripcion }}}</li> }
                @for (x of eventos(); track $index) { <li><strong>{{ x.texto }}</strong><br />{{ x.fecha | date: 'dd/MM HH:mm' }} {{ x.quien }}</li> }
              </ul>
            </section>
          </div>
        </div>

        @if (puedeFallar() || puedeMoverRecogida() || puedeCancelar()) {
          <details class="panel mas">
            <summary>{{ 'logistica_app.mas' | t }}</summary>
            @if (puedeFallar()) {
              <form (ngSubmit)="fallida()">
                <h3>{{ 'logistica_app.fallida' | t }}</h3>
                <label for="motivo">{{ 'logistica_app.fallida.motivo' | t }}</label>
                <select id="motivo" name="motivo" [(ngModel)]="motivo">@for (m of motivos; track m) { <option [value]="m">{{ 'reparto.incidencia.' + m | t }}</option> }</select>
                <label for="nota">{{ 'logistica_app.fallida.nota' | t }}</label><input id="nota" name="nota" maxlength="255" [(ngModel)]="nota" />
                <button type="submit" class="boton" [disabled]="ocupado()">{{ 'logistica_app.fallida.boton' | t }}</button>
              </form>
            }
            @if (puedeMoverRecogida()) {
              <form (ngSubmit)="moverRecogida()">
                <h3>{{ 'logistica_app.recogida.cambiar' | t }}</h3>
                <label for="dia">{{ 'mapa_logistica.dia' | t }}</label><input id="dia" name="dia" type="date" [min]="hoy" [(ngModel)]="dia" />
                <label for="franja">{{ 'logistica_app.recogida.franja' | t }}</label>
                <select id="franja" name="franja" [(ngModel)]="franja"><option value="manana">{{ 'enviar.franja.manana' | t }}</option><option value="tarde">{{ 'enviar.franja.tarde' | t }}</option></select>
                <button type="submit" class="boton" [disabled]="ocupado() || !dia">{{ 'logistica_app.recogida.boton' | t }}</button>
              </form>
            }
            @if (puedeCancelar()) {
              <div><h3>{{ 'logistica_app.cancelar' | t }}</h3><p>{{ 'logistica_app.cancelar.texto' | t }}</p>
                <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="cancelar()">{{ 'logistica_app.cancelar' | t }}</button></div>
            }
          </details>
        }
      }
    </app-estado-vista>
  `,
  styles: `
    .volver { display: inline-flex; align-items: center; min-height: 44px; }
    app-aviso { display: block; margin-bottom: 1rem; }
    h1 { margin: 0 0 1rem; }
    .fases { list-style: none; margin: 0 0 1.25rem; padding: 0; display: flex; flex-wrap: wrap; gap: 0.25rem; }
    .fases li { flex: 1 1 7rem; padding: 0.5rem 0.25rem; border-top: 5px solid var(--borde); color: var(--texto-secundario); }
    .fases .hecha { border-color: var(--enlace); }
    .fases .actual { border-color: var(--verde-oscuro); color: var(--texto); font-weight: 700; }
    .ahora { background: var(--blanco); border: 2px solid var(--verde-oscuro); border-radius: var(--radio-panel); padding: 1.25rem 1.5rem; margin-bottom: 1.25rem; }
    .ahora h2 { font-size: var(--t-xl); }
    .entrega { display: grid; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); gap: 1rem; max-width: 40rem; }
    .entrega > div { display: grid; gap: 0.25rem; align-content: start; }
    .entrega app-firma { grid-column: 1 / -1; max-width: 26rem; }
    .entrega .boton--principal { justify-self: start; }
    label { font-weight: 500; }
    .columnas { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 22rem), 1fr)); gap: 1.25rem; align-items: start; }
    .panel { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; margin-bottom: 1.25rem; }
    .panel h2 { font-size: var(--t-l); }
    dl { margin: 0; display: grid; grid-template-columns: auto 1fr; gap: 0.5rem 1.25rem; }
    dt { color: var(--texto-secundario); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .historia { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.75rem; }
    .mal { color: var(--error); }
    .mas summary { cursor: pointer; font-weight: 700; padding-block: 0.625rem; }
    .mas > form, .mas > div { display: grid; justify-items: start; gap: 0.5rem; padding-block: 1rem; border-top: 1px solid var(--borde); }
    .mas h3 { font-size: var(--t-l); margin: 0; }
    .mas p { margin: 0; }
  `,
})
export class Envio extends PantallaOficina<EnvioDetalle> {
  readonly numero = input.required<string>();
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  private readonly firma = viewChild<Firma>('firma');
  protected readonly hoy = hoy();
  protected readonly motivos = ['ausente', 'direccion_incorrecta', 'rechazado', 'danado', 'perdido', 'otro'];
  protected codigo = '';
  protected dni = '';
  protected motivo = 'ausente';
  protected nota = '';
  protected dia = '';
  protected franja = 'manana';

  protected readonly titulo = computed(() => {
    const d = this.datos()!;
    return d.siguiente ? t(`logistica_app.ahora.${d.siguiente}`) : t(`situacion.${d.envio.situacion}`);
  });
  /** El botón del paso; elegir ruta y entregar llevan el suyo dentro de su formulario. */
  protected readonly boton = computed(() => {
    const s = this.datos()?.siguiente;
    return s && s !== 'ruta' && s !== 'entregar' ? s : null;
  });
  protected readonly fases = computed(() => {
    const d = this.datos();
    if (!d || ['cancelado', 'devuelto', 'sin_pagar'].includes(d.envio.situacion)) return [];
    const paso = d.siguiente === 'dejar' ? 'entregar' : d.siguiente;
    const fases = d.envio.tipo === 'compra' ? FASES : FASES.slice(1);
    const hechas = d.envio.situacion === 'entregado' || d.envio.situacion === 'en_punto' ? fases.length
      : d.envio.situacion === 'preparado' && !paso ? fases.indexOf('cargar')
      // Lo que se recoge por el camino se carga con la ruta ya en la calle
      : fases.indexOf(paso as Paso);
    return fases.map((f, i) => ({ paso: f, hecha: i < hechas, actual: i === hechas }));
  });
  protected readonly eventos = computed(() => (this.datos()?.eventos ?? []).map((x) => ({ ...x, texto: textoEstado(x.estado) })).reverse());
  protected readonly puedeFallar = computed(() => this.datos()?.siguiente === 'entregar' || this.datos()?.siguiente === 'dejar');
  protected readonly puedeMoverRecogida = computed(() => {
    const e = this.datos()?.envio;
    return !!e?.fechaRecogida && e.situacion === 'sin_ruta' && e.estado === 'en_preparacion';
  });
  protected readonly puedeCancelar = computed(() => {
    const e = this.datos()?.envio;
    return !!e?.idPedido && e.estado === 'en_preparacion' && this.sesion.tienePermiso('paquetes', 'total');
  });

  constructor() {
    super();
    effect(() => {
      this.numero();
      untracked(() => void this.cargar());
    });
    cadaSegundos(15, () => {
      if (!this.ocupado() && this.datos()?.siguiente !== 'ruta') void this.cargar();
    });
  }

  protected url(): string {
    return `/api/logistica/envios/${encodeURIComponent(this.numero())}`;
  }

  private mandar(ruta: string, cuerpo: unknown = null): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/logistica/${ruta}`, cuerpo));
  }

  protected async hacer(paso: Paso): Promise<void> {
    const e = this.datos()!.envio;
    const rutas: Partial<Record<Paso, string>> = {
      confirmar: `envios/${e.id}/confirmar`, cargar: `envios/${e.id}/escanear`, dejar: `envios/${e.id}/escanear`,
      salir: `rutas/${e.ruta?.id}/salir`, terminar: `rutas/${e.ruta?.id}/terminar`,
    };
    await this.accion(() => this.mandar(rutas[paso]!), t(`logistica_app.hecho.${paso}`));
  }

  protected enRuta(texto: string): void {
    this.hecho.set(texto);
    void this.cargar();
  }

  protected async entregar(): Promise<void> {
    const firma = this.firma();
    if (!this.codigo.trim() || !this.dni.trim() || !firma || firma.vacia()) return this.errorAccion.set(t('logistica_app.entrega.falta'));
    const id = this.datos()!.envio.id;
    if (await this.accion(() => this.mandar(`envios/${id}/entregar`, { codigo: this.codigo, dni: this.dni, firma: firma.png() }), t('logistica_app.hecho.entregar')))
      this.codigo = this.dni = '';
  }

  protected async fallida(): Promise<void> {
    const id = this.datos()!.envio.id;
    if (await this.accion(() => this.mandar(`envios/${id}/incidencia`, { tipo: this.motivo, descripcion: this.nota || null }), t('logistica_app.hecho.fallida'))) this.nota = '';
  }

  protected async moverRecogida(): Promise<void> {
    const id = this.datos()!.envio.id;
    await this.accion(() => firstValueFrom(this.http.put(`/api/logistica/envios/${id}/recogida`, { fecha: this.dia, franja: this.franja })), t('logistica_app.hecho.recogida'));
  }

  protected async cancelar(): Promise<void> {
    const e = this.datos()!.envio;
    if (await this.confirmacion.preguntar({ titulo: t('logistica_app.cancelar.titulo', { numero: e.numero }), mensaje: t('logistica_app.cancelar.texto'), confirmar: t('logistica_app.cancelar'), peligro: true }))
      await this.accion(() => this.mandar(`envios/${e.id}/cancelar`), t('logistica_app.hecho.cancelar'));
  }
}
