import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import {
  ChangeDetectionStrategy, Component, computed, inject, signal, viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { ParadaReparto, RepartoHoy } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { codigoEntrega, dni, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Linea, Mapa, Marcador } from '../../ui/mapa';
import { Escaner } from '../../ui/escaner';
import { Firma } from '../../ui/firma';
import { Solicitudes } from '../../ui/solicitudes';

const TIPOS_INCIDENCIA = ['ausente', 'direccion_incorrecta', 'rechazado', 'danado', 'perdido', 'otro'];

/**
 * Aplicación del repartidor, pensada para el móvil: su ruta de hoy, empezar y terminar, escanear los paquetes,
 * entregar con código, DNI y firma, recoger devoluciones y escribir a la oficina. Los paquetes cancelados
 * se avisan arriba del todo y en su parada. La API comprueba que todo es de su ruta de hoy.
 */
@Component({
  selector: 'app-reparto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, Aviso, CampoError, EstadoVista, EtiquetaEstado, Mapa, Escaner, Firma, Solicitudes, T],
  template: `
    @for (a of avisos(); track a.id) {
      <section class="cancelado" role="alert" [attr.aria-labelledby]="'aviso-' + a.id">
        <h2 [id]="'aviso-' + a.id">{{ (a.claveTexto === 'alerta.logistica.mensaje' ? 'reparto.aviso.titulo' : 'reparto.cancelado.titulo') | t }}</h2>
        <p>{{ a.claveTexto === 'alerta.logistica.mensaje' ? a.mensaje : ('reparto.cancelado' | t: { numero: a.numero ?? '' }) }}</p>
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
              <app-escaner [ocupado]="ocupado()" (leido)="escanear($event)" />
            </section>
          }

          @if (r.recorrido.length) {
            <details class="plegable">
              <summary>{{ 'reparto.ver_mapa' | t }}</summary>
              <app-mapa class="mapa" [marcadores]="marcadores()" [lineas]="lineas()" [etiqueta]="'reparto.mapa' | t" />
            </details>
          }

          <section aria-labelledby="titulo-paradas">
            <h2 id="titulo-paradas">{{ 'reparto.paradas' | t }}</h2>
            @if (r.paradas.length === 0) { <p class="vacio">{{ 'reparto.sin_paradas' | t }}</p> }
            <ol class="paradas">
              @for (p of pendientes(); track p.tipo + p.id; let primera = $first) {
                <li class="parada" [class.parada--siguiente]="primera && r.estado === 'en_curso'" [class.parada--cancelada]="p.estado === 'cancelado'" [class.parada--hecha]="hecha(p)">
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
                    <strong>{{ (p.tipo === 'devolucion' ? 'rutas.recoger' : p.tipo === 'recogida' ? 'rutas.recoger_paquete' : 'rutas.entregar') | t }}:</strong>
                    {{ p.destinatario }}@if (p.punto) {, {{ 'reparto.en_punto' | t: { punto: p.punto } }}}
                    <br />{{ p.direccion }}
                  </p>
                  <p class="pequeno secundario">
                    @if (p.franja) { <strong>{{ 'enviar.franja.' + p.franja | t }}.</strong> &ngsp;}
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
                    @if (p.tipo === 'recogida' && p.estado === 'pendiente') {
                      <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="escanear(p.numero)">{{ 'reparto.recoger' | t }}</button>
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
                        <input [id]="'codigo-' + p.id" name="codigo" [(ngModel)]="entrega.codigo" inputmode="numeric" maxlength="4" autocomplete="off" required campoError="codigo" [errores]="errores" />
                        <span class="pequeno secundario">{{ 'reparto.entrega.codigo.ayuda' | t }}</span>
                      </div>
                      <div class="campo">
                        <label [for]="'dni-' + p.id">{{ 'reparto.entrega.dni' | t }}</label>
                        <input [id]="'dni-' + p.id" name="dni" [(ngModel)]="entrega.dni" maxlength="9" autocapitalize="characters" autocomplete="off" required campoError="dni" [errores]="errores" />
                      </div>
                      <app-firma #firma [etiqueta]="'reparto.entrega.firma' | t" campoError="firma" [errores]="errores" (pointerdown)="errores.quitar('firma')" />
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
                      <div class="campo">
                        <label [for]="'foto-' + p.id">{{ 'reparto.incidencia.foto' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                        <input [id]="'foto-' + p.id" type="file" accept="image/jpeg,image/png" capture="environment" (change)="elegirFoto($event)" campoError="foto" [errores]="errores" />
                        @if (incidenciaFoto(); as f) { <img class="foto" [src]="f" [alt]="'reparto.incidencia.foto.alt' | t" /> }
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
            @if (terminadas().length) {
              <details class="plegable">
                <summary>{{ 'reparto.hechas' | t: { n: terminadas().length } }}</summary>
                <ol class="paradas">
                  @for (p of terminadas(); track p.tipo + p.id) {
                      <li class="parada parada--hecha">
                        <div class="parada__cabecera">
                          <span class="parada__orden" aria-hidden="true">{{ p.orden }}</span>
                          <div><p class="parada__numero">{{ p.numero }}</p><app-etiqueta-estado [estado]="p.estado" /></div>
                        </div>
                        <p>{{ p.destinatario }}, {{ p.direccion }}</p>
                      </li>
                  }
                </ol>
              </details>
            }
          </section>
        } @else {
          <p class="vacio">{{ 'reparto.sin_ruta' | t }}</p>
        }
      }
    </app-estado-vista>

    <app-solicitudes class="solicitudes" />
  `,
  styles: `
    .foto { width: 100%; max-width: 16rem; border: 1px solid var(--borde); border-radius: var(--radio-control); }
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

    .parada--siguiente { border: 2px solid var(--verde-oscuro); border-left-width: 6px; box-shadow: 0 0 0 3px var(--lima); }
    .plegable summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; font-weight: 500; color: var(--verde-medio); }
    .plegable[open] > summary { margin-bottom: 0.5rem; }
    .solicitudes { display: block; padding-top: 1rem; border-top: 1px solid var(--borde); }
  `,
})
export class Reparto {
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  private readonly firma = viewChild<Firma>('firma');

  protected readonly tiposIncidencia = TIPOS_INCIDENCIA;

  protected readonly datos = signal<RepartoHoy | null>(null);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  /** Formulario abierto: "entrega-paquete-4" o "incidencia-paquete-4". */
  protected readonly abierta = signal<string | null>(null);

  protected readonly errores = new Errores();
  protected entrega = { codigo: '', dni: '' };
  protected incidenciaTipo = 'ausente';
  protected incidenciaNota = '';
  protected readonly incidenciaFoto = signal<string | null>(null);

  protected readonly avisos = computed(() => this.datos()?.avisos ?? []);
  /** Lo que queda por hacer, en orden: la primera es la siguiente parada. */
  protected readonly pendientes = computed(() => (this.datos()?.ruta?.paradas ?? []).filter((p) => !this.hecha(p) || p.estado === 'cancelado'));
  /** Las ya hechas, que se pliegan (las canceladas se quedan a la vista por su aviso). */
  protected readonly terminadas = computed(() => (this.datos()?.ruta?.paradas ?? []).filter((p) => this.hecha(p) && p.estado !== 'cancelado'));
  protected readonly hechas = computed(() => (this.datos()?.ruta?.paradas ?? []).filter((p) => this.hecha(p)).length);

  protected readonly lineas = computed<Linea[]>(() => {
    const r = this.datos()?.ruta;
    return r ? [{ puntos: r.recorrido, discontinua: r.estado === 'finalizada' }] : [];
  });

  protected readonly marcadores = computed<Marcador[]>(() => {
    const r = this.datos()?.ruta;
    if (!r) return [];
    const m: Marcador[] = r.recorrido.length ? [{ id: 'almacen', lat: r.recorrido[0][0], lng: r.recorrido[0][1], titulo: t('rutas.almacen'), tipo: 'almacen' }] : [];
    for (const p of r.paradas)
      if (p.latitud !== null && p.longitud !== null)
        m.push({ id: `${p.tipo}-${p.id}`, lat: p.latitud, lng: p.longitud, titulo: `${p.orden}. ${p.destinatario}`, tipo: this.hecha(p) ? 'entrega' : 'parada' });
    return m;
  });

  constructor() {
    this.cargar();
  }

  protected hecha(p: ParadaReparto): boolean {
    return p.tipo !== 'paquete' ? p.estado !== 'pendiente' : ['entregado', 'en_punto_recogida', 'cancelado', 'devuelto'].includes(p.estado);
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

  protected abrir(p: ParadaReparto, que: 'entrega' | 'incidencia'): void {
    const clave = this.clave(p, que);
    this.abierta.set(this.abierta() === clave ? null : clave);
    this.errores.limpiar();
    this.entrega = { codigo: '', dni: '' };
    this.incidenciaTipo = 'ausente';
    this.incidenciaNota = '';
    this.incidenciaFoto.set(null);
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
    const firma = this.firma();
    const bien = this.errores.comprobar({
      codigo: revisar(this.entrega.codigo, obligatorio, codigoEntrega), dni: revisar(this.entrega.dni, obligatorio, dni),
      firma: !firma || firma.vacia() ? t('reparto.entrega.falta_firma') : null,
    });
    if (!bien || !firma) return;
    const cuerpo = { codigo: this.entrega.codigo.trim(), dni: this.entrega.dni.trim(), firma: firma.png() };
    await this.accion(async () => {
      await firstValueFrom(this.http.post<void>(`/api/reparto/paquetes/${p.id}/entregar`, cuerpo));
      this.abierta.set(null);
      return t('reparto.entregado', { numero: p.numero });
    });
  }

  /** Se reduce antes de mandarla: la de un móvil pesa varios MB y el repartidor va con datos. */
  protected async elegirFoto(e: Event): Promise<void> {
    const fichero = (e.target as HTMLInputElement).files?.[0];
    this.incidenciaFoto.set(null);
    this.errores.quitar('foto');
    if (!fichero) return;
    try {
      const imagen = await createImageBitmap(fichero);
      const escala = Math.min(1, 1600 / Math.max(imagen.width, imagen.height));
      const lienzo = document.createElement('canvas');
      lienzo.width = Math.round(imagen.width * escala);
      lienzo.height = Math.round(imagen.height * escala);
      lienzo.getContext('2d')!.drawImage(imagen, 0, 0, lienzo.width, lienzo.height);
      this.incidenciaFoto.set(lienzo.toDataURL('image/jpeg', 0.85));
    } catch {
      this.errores.comprobar({ foto: t('reparto.incidencia.foto.mal') });
    }
  }

  protected async incidencia(p: ParadaReparto): Promise<void> {
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ avisada: boolean }>(`/api/reparto/paquetes/${p.id}/incidencia`,
        { tipo: this.incidenciaTipo, descripcion: this.incidenciaNota, foto: this.incidenciaFoto() }));
      this.abierta.set(null);
      return t(r.avisada ? 'reparto.incidencia.avisada' : 'reparto.incidencia.enviada');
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
