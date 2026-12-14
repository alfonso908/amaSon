import { HttpClient } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, inject, signal, viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { ParadaReparto, RepartoHoy, Solicitud } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Linea, Mapa, Marcador } from '../../ui/mapa';

/** Lector de códigos del navegador (Chrome en Android lo trae; si no, se escribe el número a mano). */
interface LectorCodigos {
  detect(fuente: HTMLVideoElement): Promise<{ rawValue: string }[]>;
}
declare const BarcodeDetector: { new (opciones: { formats: string[] }): LectorCodigos } | undefined;

const TIPOS_INCIDENCIA = ['ausente', 'direccion_incorrecta', 'rechazado', 'danado', 'perdido', 'otro'];
const ETIQUETAS_SOLICITUD = ['incidencia', 'cambio_datos', 'otro'];

/**
 * Aplicación del repartidor, pensada para el móvil: su ruta de hoy, empezar y terminar, escanear los paquetes,
 * entregar con código, DNI y firma, recoger devoluciones y escribir a la oficina. Los paquetes cancelados
 * se avisan arriba del todo y en su parada. La API comprueba que todo es de su ruta de hoy.
 */
@Component({
  selector: 'app-reparto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, DecimalPipe, Aviso, EstadoVista, EtiquetaEstado, Mapa, T],
  template: `
    @for (a of avisos(); track a.id) {
      <section class="cancelado" role="alert" [attr.aria-labelledby]="'aviso-' + a.id">
        <h2 [id]="'aviso-' + a.id">{{ 'reparto.cancelado.titulo' | t }}</h2>
        <p>{{ 'reparto.cancelado' | t: { numero: a.numero ?? '' } }}</p>
        <button type="button" class="boton boton--oscuro" (click)="leerAviso(a.id)">{{ 'reparto.cancelado.entendido' | t }}</button>
      </section>
    }

    <h1>{{ 'proximamente.reparto' | t }}</h1>

    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        @if (d.ruta; as r) {
          <section class="ruta" aria-labelledby="titulo-ruta">
            <header class="ruta__cabecera">
              <h2 id="titulo-ruta">{{ 'mapa_logistica.ruta' | t: { id: r.id } }}</h2>
              <app-etiqueta-estado [estado]="r.estado" />
            </header>
            <p class="pequeno">
              {{ 'reparto.vehiculo' | t: { matricula: r.matricula } }}
              @if (r.distanciaKm) { {{ 'mapa_logistica.recorrido' | t: { km: (r.distanciaKm | number: '1.1-1') } }} }
              @if (r.horaInicio) { {{ 'mapa_logistica.salio' | t: { hora: r.horaInicio.slice(0, 5) } }} }
              @if (r.horaFin) { {{ 'mapa_logistica.volvio' | t: { hora: r.horaFin.slice(0, 5) } }} }
            </p>
            <p class="progreso">{{ 'reparto.progreso' | t: { hechas: hechas(), total: r.paradas.length } }}</p>

            @if (r.estado === 'planificada') {
              @if (!r.revisada) { <app-aviso tipo="alerta">{{ 'reparto.sin_revisar' | t }}</app-aviso> }
              <p class="pequeno">{{ 'reparto.cargar' | t }}</p>
              <button type="button" class="boton boton--principal boton--ancho boton--grande" [disabled]="ocupado() || !r.revisada" (click)="empezar(r.id)">{{ 'reparto.empezar' | t }}</button>
            } @else if (r.estado === 'en_curso') {
              <button type="button" class="boton boton--oscuro boton--ancho" [disabled]="ocupado()" (click)="terminar(r.id)">{{ 'reparto.terminar' | t }}</button>
            }
          </section>

          @if (r.estado !== 'finalizada') {
            <section class="escaner" aria-labelledby="titulo-escaner">
              <h2 id="titulo-escaner">{{ 'reparto.escanear' | t }}</h2>
              <p class="pequeno secundario">{{ (r.estado === 'planificada' ? 'reparto.escanear.cargar' : 'reparto.escanear.texto') | t }}</p>
              @if (camara()) {
                <video #video class="escaner__video" playsinline muted [attr.aria-label]="'reparto.camara' | t"></video>
                <button type="button" class="boton boton--ancho" (click)="pararCamara()">{{ 'reparto.camara.cerrar' | t }}</button>
              } @else if (hayLector) {
                <button type="button" class="boton boton--principal boton--ancho boton--grande" [disabled]="ocupado()" (click)="abrirCamara()">{{ 'reparto.camara.abrir' | t }}</button>
              }
              <form class="en-linea" (ngSubmit)="escanear(codigoManual); codigoManual = ''">
                <div class="campo">
                  <label for="codigo-manual">{{ 'reparto.codigo_manual' | t }}</label>
                  <input id="codigo-manual" name="codigo" [(ngModel)]="codigoManual" autocomplete="off" autocapitalize="characters" placeholder="AMS000000001" />
                </div>
                <button type="submit" class="boton" [disabled]="ocupado() || !codigoManual.trim()">{{ 'reparto.registrar' | t }}</button>
              </form>
            </section>
          }

          @if (r.recorrido.length) {
            <app-mapa class="mapa" [marcadores]="marcadores()" [lineas]="lineas()" [etiqueta]="'reparto.mapa' | t" />
          }

          <section aria-labelledby="titulo-paradas">
            <h2 id="titulo-paradas">{{ 'reparto.paradas' | t }}</h2>
            @if (r.paradas.length === 0) { <p class="vacio">{{ 'reparto.sin_paradas' | t }}</p> }
            <ol class="paradas">
              @for (p of r.paradas; track p.tipo + p.id) {
                <li class="parada" [class.parada--cancelada]="p.estado === 'cancelado'" [class.parada--hecha]="hecha(p)">
                  <div class="parada__cabecera">
                    <span class="parada__orden" aria-hidden="true">{{ p.orden }}</span>
                    <div>
                      <p class="parada__numero">{{ p.numero }}</p>
                      <app-etiqueta-estado [estado]="p.estado" />
                    </div>
                  </div>
                  @if (p.estado === 'cancelado') {
                    <p class="parada__alerta">{{ 'reparto.parada_cancelada' | t }}</p>
                  }
                  <p>
                    <strong>{{ (p.tipo === 'devolucion' ? 'rutas.recoger' : 'rutas.entregar') | t }}:</strong>
                    {{ p.destinatario }}@if (p.punto) {, {{ 'reparto.en_punto' | t: { punto: p.punto } }}}
                    <br />{{ p.direccion }}
                  </p>
                  <p class="pequeno secundario">
                    @if (p.horaEstimada) { {{ 'mapa_logistica.llegada' | t: { hora: p.horaEstimada.slice(0, 5) } }} }
                    @if (p.telefono) { <a [href]="'tel:' + p.telefono">{{ 'reparto.llamar' | t: { telefono: p.telefono } }}</a> }
                  </p>

                  @if (r.estado === 'en_curso') {
                    @if (p.tipo === 'paquete' && p.estado === 'en_reparto') {
                      <div class="parada__acciones">
                        @if (p.tipoEntrega === 'domicilio') {
                          <button type="button" class="boton boton--principal" (click)="abrir(p, 'entrega')" [attr.aria-expanded]="abierta() === clave(p, 'entrega')">{{ 'reparto.entregar' | t }}</button>
                        } @else {
                          <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="escanear(p.numero)">{{ 'reparto.dejar_en_punto' | t }}</button>
                        }
                        <button type="button" class="boton" (click)="abrir(p, 'incidencia')" [attr.aria-expanded]="abierta() === clave(p, 'incidencia')">{{ 'reparto.no_entregado' | t }}</button>
                      </div>
                    }
                    @if (p.tipo === 'devolucion' && p.estado === 'pendiente') {
                      <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="recoger(p)">{{ 'reparto.recoger' | t }}</button>
                    }
                  }

                  @if (abierta() === clave(p, 'entrega')) {
                    <form class="formulario entrega" (ngSubmit)="entregar(p)">
                      <h3>{{ 'reparto.entrega.titulo' | t: { numero: p.numero } }}</h3>
                      <div class="campo">
                        <label [for]="'codigo-' + p.id">{{ 'reparto.entrega.codigo' | t }}</label>
                        <input [id]="'codigo-' + p.id" name="codigo" [(ngModel)]="entrega.codigo" inputmode="numeric" maxlength="4" pattern="[0-9]{4}" autocomplete="off" required />
                        <span class="pequeno secundario">{{ 'reparto.entrega.codigo.ayuda' | t }}</span>
                      </div>
                      <div class="campo">
                        <label [for]="'dni-' + p.id">{{ 'reparto.entrega.dni' | t }}</label>
                        <input [id]="'dni-' + p.id" name="dni" [(ngModel)]="entrega.dni" maxlength="9" autocapitalize="characters" autocomplete="off" required />
                      </div>
                      <div class="campo">
                        <span class="campo__etiqueta" [id]="'firma-et-' + p.id">{{ 'reparto.entrega.firma' | t }}</span>
                        <canvas #lienzoFirma class="firma" width="600" height="240" role="img" [attr.aria-labelledby]="'firma-et-' + p.id"
                                (pointerdown)="empezarTrazo($event)" (pointermove)="trazar($event)" (pointerup)="acabarTrazo()" (pointerleave)="acabarTrazo()"></canvas>
                        <button type="button" class="boton boton--texto" (click)="borrarFirma()">{{ 'reparto.entrega.borrar_firma' | t }}</button>
                      </div>
                      <div class="formulario__acciones">
                        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'reparto.entrega.confirmar' | t }}</button>
                        <button type="button" class="boton boton--texto" (click)="abierta.set(null)">{{ 'reparto.cerrar' | t }}</button>
                      </div>
                    </form>
                  }

                  @if (abierta() === clave(p, 'incidencia')) {
                    <form class="formulario entrega" (ngSubmit)="incidencia(p)">
                      <h3>{{ 'reparto.incidencia.titulo' | t: { numero: p.numero } }}</h3>
                      <div class="campo">
                        <label [for]="'tipo-' + p.id">{{ 'reparto.incidencia.que' | t }}</label>
                        <select [id]="'tipo-' + p.id" name="tipo" [(ngModel)]="incidenciaTipo">
                          @for (tipo of tiposIncidencia; track tipo) { <option [value]="tipo">{{ 'reparto.incidencia.' + tipo | t }}</option> }
                        </select>
                      </div>
                      <div class="campo">
                        <label [for]="'desc-' + p.id">{{ 'reparto.incidencia.nota' | t }}</label>
                        <textarea [id]="'desc-' + p.id" name="descripcion" [(ngModel)]="incidenciaNota" maxlength="255"></textarea>
                      </div>
                      <div class="formulario__acciones">
                        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'reparto.incidencia.enviar' | t }}</button>
                        <button type="button" class="boton boton--texto" (click)="abierta.set(null)">{{ 'reparto.cerrar' | t }}</button>
                      </div>
                    </form>
                  }
                </li>
              }
            </ol>
          </section>
        } @else {
          <p class="vacio">{{ 'reparto.sin_ruta' | t }}</p>
        }
      }
    </app-estado-vista>

    <section class="solicitudes" aria-labelledby="titulo-solicitudes">
      <h2 id="titulo-solicitudes">{{ 'reparto.solicitudes' | t }}</h2>
      <p class="pequeno secundario">{{ 'reparto.solicitudes.texto' | t }}</p>
      <form class="formulario" (ngSubmit)="enviarSolicitud()">
        <div class="campo">
          <label for="sol-etiqueta">{{ 'reparto.solicitud.tipo' | t }}</label>
          <select id="sol-etiqueta" name="etiqueta" [(ngModel)]="solicitud.etiqueta">
            @for (e of etiquetasSolicitud; track e) { <option [value]="e">{{ 'reparto.solicitud.' + e | t }}</option> }
          </select>
        </div>
        <div class="campo">
          <label for="sol-asunto">{{ 'reparto.solicitud.asunto' | t }}</label>
          <input id="sol-asunto" name="asunto" [(ngModel)]="solicitud.asunto" maxlength="200" required />
        </div>
        <div class="campo">
          <label for="sol-mensaje">{{ 'reparto.solicitud.mensaje' | t }}</label>
          <textarea id="sol-mensaje" name="mensaje" [(ngModel)]="solicitud.mensaje" maxlength="5000" required></textarea>
        </div>
        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'reparto.solicitud.enviar' | t }}</button>
      </form>
      @if (solicitudes().length === 0) {
        <p class="pequeno secundario">{{ 'reparto.solicitudes.vacio' | t }}</p>
      }
      <ul class="lista-solicitudes">
        @for (s of solicitudes(); track s.id) {
          <li>
            <div class="parada__cabecera"><strong>{{ s.asunto }}</strong> <app-etiqueta-estado [estado]="s.estado" /></div>
            <span class="pequeno secundario">{{ s.fecha | date: 'dd/MM/yyyy HH:mm' }}</span>
            @if (s.respuesta) { <p class="respuesta">{{ s.respuesta }}</p> }
          </li>
        }
      </ul>
    </section>
  `,
  styles: `
    :host { display: grid; gap: 1.25rem; max-width: 44rem; margin-inline: auto; }
    h1, h2, h3, p { margin: 0; }
    h2 { font-size: var(--t-l); }
    h3 { font-size: var(--t-m, 1.125rem); }
    section { display: grid; gap: 0.75rem; }
    .campo { display: grid; gap: 0.25rem; }
    .campo label, .campo__etiqueta { font-weight: 500; }
    .vacio { padding: 1.5rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .boton--grande { min-height: 3.5rem; font-size: 1.125rem; }

    .cancelado {
      padding: 1rem 1.25rem; border-radius: var(--radio-panel);
      background: var(--melocoton); color: var(--verde-oscuro); border: 3px solid var(--verde-oscuro);
    }
    .cancelado h2 { font-size: 1.375rem; font-weight: 800; }

    .ruta { padding: 1rem; border-radius: var(--radio-panel); background: var(--blanco); border: 1px solid var(--borde); }
    .ruta__cabecera, .parada__cabecera { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .progreso { font-size: 1.5rem; font-weight: 800; color: var(--verde-oscuro); }

    .escaner { padding: 1rem; border-radius: var(--radio-panel); background: var(--verde-claro); }
    .escaner__video { width: 100%; max-height: 20rem; border-radius: var(--radio-control); background: var(--verde-oscuro); object-fit: cover; }
    .en-linea { display: flex; gap: 0.5rem; align-items: end; }
    .en-linea .campo { flex: 1; }

    .mapa { --alto-mapa: 16rem; }

    .paradas { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.75rem; }
    .parada { display: grid; gap: 0.5rem; padding: 1rem; border: 1px solid var(--borde); border-left: 6px solid var(--verde-oscuro); border-radius: var(--radio-panel); background: var(--blanco); }
    .parada--hecha { border-left-color: var(--borde); background: var(--fondo, #F3F6EF); }
    .parada--cancelada { border: 3px solid var(--melocoton); border-left-width: 6px; }
    .parada__cabecera { justify-content: flex-start; }
    .parada__orden {
      display: inline-grid; place-items: center; width: 2.5rem; height: 2.5rem; flex: none;
      border-radius: 50%; background: var(--lima); color: var(--verde-oscuro); font-weight: 800;
    }
    .parada__numero { font-weight: 700; letter-spacing: 0.03em; }
    .parada__alerta { font-weight: 800; padding: 0.5rem 0.75rem; background: var(--melocoton-suave); border-radius: var(--radio-control); }
    .parada__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .parada__acciones .boton { flex: 1 1 10rem; }
    .entrega { padding-top: 0.75rem; border-top: 1px solid var(--borde); }
    .firma { width: 100%; aspect-ratio: 5 / 2; height: auto; touch-action: none; border: 2px dashed var(--verde-oscuro); border-radius: var(--radio-control); background: var(--blanco); }

    .solicitudes { padding-top: 1rem; border-top: 1px solid var(--borde); }
    .lista-solicitudes { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .lista-solicitudes li { display: grid; gap: 0.25rem; padding: 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); }
    .respuesta { white-space: pre-line; padding: 0.5rem; background: var(--verde-claro); border-radius: var(--radio-control); }
  `,
})
export class Reparto {
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  private readonly lienzoFirma = viewChild<ElementRef<HTMLCanvasElement>>('lienzoFirma');

  protected readonly tiposIncidencia = TIPOS_INCIDENCIA;
  protected readonly etiquetasSolicitud = ETIQUETAS_SOLICITUD;
  protected readonly hayLector = typeof BarcodeDetector !== 'undefined' && !!navigator.mediaDevices?.getUserMedia;

  protected readonly datos = signal<RepartoHoy | null>(null);
  protected readonly solicitudes = signal<Solicitud[]>([]);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly camara = signal(false);
  /** Formulario abierto: "entrega-paquete-4" o "incidencia-paquete-4". */
  protected readonly abierta = signal<string | null>(null);

  protected codigoManual = '';
  protected entrega = { codigo: '', dni: '' };
  protected incidenciaTipo = 'ausente';
  protected incidenciaNota = '';
  protected solicitud = { etiqueta: 'incidencia', asunto: '', mensaje: '' };

  private flujo: MediaStream | null = null;
  private firmado = false;
  private dibujando = false;

  protected readonly avisos = computed(() => this.datos()?.avisos ?? []);
  protected readonly hechas = computed(() => (this.datos()?.ruta?.paradas ?? []).filter((p) => this.hecha(p)).length);

  protected readonly lineas = computed<Linea[]>(() => {
    const r = this.datos()?.ruta;
    return r ? [{ tipo: 'prevista', puntos: r.recorrido }] : [];
  });

  protected readonly marcadores = computed<Marcador[]>(() => {
    const r = this.datos()?.ruta;
    if (!r) return [];
    const m: Marcador[] = r.recorrido.length ? [{ id: 'almacen', lat: r.recorrido[0][0], lng: r.recorrido[0][1], titulo: t('rutas.almacen'), tipo: 'destacado' }] : [];
    for (const p of r.paradas)
      if (p.latitud !== null && p.longitud !== null)
        m.push({ id: `${p.tipo}-${p.id}`, lat: p.latitud, lng: p.longitud, titulo: `${p.orden}. ${p.destinatario}`, tipo: this.hecha(p) ? 'normal' : 'parada' });
    return m;
  });

  constructor() {
    this.cargar();
    this.cargarSolicitudes();
    inject(DestroyRef).onDestroy(() => this.pararCamara());
  }

  protected hecha(p: ParadaReparto): boolean {
    return p.tipo === 'devolucion' ? p.estado !== 'pendiente' : ['entregado', 'en_punto_recogida', 'cancelado', 'devuelto'].includes(p.estado);
  }

  protected clave(p: ParadaReparto, que: string): string {
    return `${que}-${p.tipo}-${p.id}`;
  }

  protected cargar(): void {
    this.error.set(null);
    this.http.get<RepartoHoy>('/api/reparto/hoy').subscribe({
      next: (d) => {
        this.datos.set(d);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  private cargarSolicitudes(): void {
    this.http.get<Solicitud[]>('/api/solicitudes/mias').subscribe({ next: (s) => this.solicitudes.set(s), error: () => undefined });
  }

  protected abrir(p: ParadaReparto, que: 'entrega' | 'incidencia'): void {
    const clave = this.clave(p, que);
    this.abierta.set(this.abierta() === clave ? null : clave);
    this.entrega = { codigo: '', dni: '' };
    this.incidenciaTipo = 'ausente';
    this.incidenciaNota = '';
    this.firmado = false;
  }

  protected async empezar(idRuta: number): Promise<void> {
    const si = await this.confirmacion.preguntar({ titulo: t('reparto.empezar.titulo'), mensaje: t('reparto.empezar.mensaje'), confirmar: t('reparto.empezar') });
    if (!si) return;
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ sinCargar: string[] }>(`/api/reparto/rutas/${idRuta}/empezar`, null));
      return r.sinCargar.length ? t('reparto.empezada.sin_cargar', { lista: r.sinCargar.join(', ') }) : t('reparto.empezada');
    });
  }

  protected async terminar(idRuta: number): Promise<void> {
    const quedan = (this.datos()?.ruta?.paradas ?? []).filter((p) => !this.hecha(p)).length;
    const si = await this.confirmacion.preguntar({
      titulo: t('reparto.terminar.titulo'),
      mensaje: quedan ? t('reparto.terminar.quedan', { n: quedan }) : t('reparto.terminar.mensaje'),
      confirmar: t('reparto.terminar'),
      peligro: quedan > 0,
    });
    if (!si) return;
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ sinEntregar: string[]; devolucionesRecibidas: number }>(`/api/reparto/rutas/${idRuta}/terminar`, null));
      return t('reparto.terminada', { sin: r.sinEntregar.length, devoluciones: r.devolucionesRecibidas });
    });
  }

  protected async escanear(codigo: string): Promise<void> {
    if (!codigo.trim()) return;
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ numero: string; estado: string }>('/api/reparto/escanear', { codigo: codigo.trim() }));
      return t('reparto.escaneado', { numero: r.numero, estado: t('estado.' + r.estado) });
    });
  }

  protected async entregar(p: ParadaReparto): Promise<void> {
    const lienzo = this.lienzoFirma()?.nativeElement;
    if (!/^\d{4}$/.test(this.entrega.codigo.trim())) return this.errorAccion.set(t('reparto.entrega.falta_codigo'));
    if (!this.entrega.dni.trim()) return this.errorAccion.set(t('reparto.entrega.falta_dni'));
    if (!lienzo || !this.firmado) return this.errorAccion.set(t('reparto.entrega.falta_firma'));
    const cuerpo = { codigo: this.entrega.codigo.trim(), dni: this.entrega.dni.trim(), firma: lienzo.toDataURL('image/png') };
    await this.accion(async () => {
      await firstValueFrom(this.http.post<void>(`/api/reparto/paquetes/${p.id}/entregar`, cuerpo));
      this.abierta.set(null);
      return t('reparto.entregado', { numero: p.numero });
    });
  }

  protected async incidencia(p: ParadaReparto): Promise<void> {
    await this.accion(async () => {
      await firstValueFrom(this.http.post<void>(`/api/reparto/paquetes/${p.id}/incidencia`, { tipo: this.incidenciaTipo, descripcion: this.incidenciaNota }));
      this.abierta.set(null);
      return t('reparto.incidencia.enviada');
    });
  }

  protected async recoger(p: ParadaReparto): Promise<void> {
    await this.accion(async () => {
      await firstValueFrom(this.http.post<void>(`/api/reparto/devoluciones/${p.id}/recoger`, null));
      return t('reparto.recogida', { numero: p.numero });
    });
  }

  protected async leerAviso(id: number): Promise<void> {
    await this.accion(async () => {
      await firstValueFrom(this.http.post<void>(`/api/reparto/avisos/${id}/leido`, null));
      return null;
    });
  }

  protected async enviarSolicitud(): Promise<void> {
    if (!this.solicitud.asunto.trim() || !this.solicitud.mensaje.trim()) return this.errorAccion.set(t('reparto.solicitud.falta'));
    await this.accion(async () => {
      await firstValueFrom(this.http.post('/api/solicitudes', this.solicitud));
      this.solicitud = { etiqueta: 'incidencia', asunto: '', mensaje: '' };
      this.cargarSolicitudes();
      return t('reparto.solicitud.enviada');
    });
  }

  // Cámara y lectura del QR

  protected async abrirCamara(): Promise<void> {
    this.errorAccion.set(null);
    try {
      this.flujo = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
    } catch {
      this.errorAccion.set(t('reparto.camara.sin_permiso'));
      return;
    }
    this.camara.set(true);
    // El vídeo aparece en la siguiente vuelta del render
    setTimeout(() => this.leer(), 0);
  }

  private async leer(): Promise<void> {
    const video = this.video()?.nativeElement;
    if (!video || !this.flujo || typeof BarcodeDetector === 'undefined') return;
    video.srcObject = this.flujo;
    await video.play().catch(() => undefined);
    const lector = new BarcodeDetector({ formats: ['qr_code'] });
    while (this.camara()) {
      try {
        const [codigo] = await lector.detect(video);
        if (codigo?.rawValue) {
          this.pararCamara();
          await this.escanear(codigo.rawValue);
          return;
        }
      } catch {
        // el vídeo aún no tiene imagen
      }
      await new Promise((r) => setTimeout(r, 300));
    }
  }

  protected pararCamara(): void {
    this.flujo?.getTracks().forEach((pista) => pista.stop());
    this.flujo = null;
    this.camara.set(false);
  }

  // Firma en pantalla (dedo, lápiz o ratón)

  protected empezarTrazo(e: PointerEvent): void {
    const ctx = this.contexto();
    if (!ctx) return;
    (e.target as HTMLElement).setPointerCapture?.(e.pointerId);
    this.dibujando = true;
    const [x, y] = this.punto(e);
    ctx.beginPath();
    ctx.moveTo(x, y);
  }

  protected trazar(e: PointerEvent): void {
    const ctx = this.contexto();
    if (!this.dibujando || !ctx) return;
    const [x, y] = this.punto(e);
    ctx.lineTo(x, y);
    ctx.stroke();
    this.firmado = true;
  }

  protected acabarTrazo(): void {
    this.dibujando = false;
  }

  protected borrarFirma(): void {
    const lienzo = this.lienzoFirma()?.nativeElement;
    lienzo?.getContext('2d')?.clearRect(0, 0, lienzo.width, lienzo.height);
    this.firmado = false;
  }

  private contexto(): CanvasRenderingContext2D | null {
    const ctx = this.lienzoFirma()?.nativeElement.getContext('2d') ?? null;
    if (ctx) {
      ctx.lineWidth = 4;
      ctx.lineCap = 'round';
      ctx.lineJoin = 'round';
      ctx.strokeStyle = '#16241D';
    }
    return ctx;
  }

  /** El lienzo se ve más pequeño que su tamaño real: se pasa la posición a sus coordenadas. */
  private punto(e: PointerEvent): [number, number] {
    const lienzo = e.target as HTMLCanvasElement;
    const caja = lienzo.getBoundingClientRect();
    return [((e.clientX - caja.left) / caja.width) * lienzo.width, ((e.clientY - caja.top) / caja.height) * lienzo.height];
  }

  private async accion(hacer: () => Promise<string | null>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      this.hecho.set(await hacer());
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
      this.cargar();
    }
  }
}
