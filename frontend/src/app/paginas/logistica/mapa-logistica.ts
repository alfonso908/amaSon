import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom, Subscription } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { EstadoSimulador, MapaLogistica as DatosMapa, ParadaMapa, RutaMapa } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Ficha, Linea, Mapa, Marcador } from '../../ui/mapa';
import { coloresDeRutas, rumboDe } from '../../ui/mapa-iconos';
import { T, t, TextosServicio } from '../../core/textos';

const enTexto = (d: Date) => d.toLocaleDateString('sv-SE');   // AAAA-MM-DD en hora local
const hoy = () => enTexto(new Date());
/** 2026-12-17T10:12:00 -> 17/12/2026, 10:12 */
const diaYHora = (f: string) => `${diaCorto(f)}, ${f.slice(11, 16)}`;
const diaCorto = (f: string) => f.slice(0, 10).split('-').reverse().join('/');

const PENDIENTES = ['en_preparacion', 'enviado', 'en_reparto'];

const TEXTOS_TRAZADO = {
  es: { previsto: 'Itinerario previsto', huella: 'Posiciones registradas', sinTrazado: 'Trazado por calles no disponible' },
  en: { previsto: 'Planned route', huella: 'Recorded positions', sinTrazado: 'Street route unavailable' },
};

/** Lo que se calcula de cada ruta para enseñarla: como en la app móvil. */
interface RutaVista extends RutaMapa {
  color: string;
  terminada: boolean;
  hechos: number;
  total: number;
}

/**
 * Panel de logística: dónde está cada furgoneta, qué le queda por entregar y si se ha salido de su ruta.
 * El mapa es como el de la app móvil: un color por ruta (las terminadas, en tonos claros y discontinuas), y al tocar
 * una entrega, una parada o un punto de recogida se ven sus datos. Hoy salen también las rutas atrasadas.
 * Se refresca solo mientras se mira el día de hoy. Los botones de acción solo salen con el permiso de editar rutas,
 * pero es la API la que lo comprueba.
 */
@Component({
  selector: 'app-mapa-logistica',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, Aviso, EstadoVista, EtiquetaEstado, Mapa, T],
  template: `
    @if (!soloMapa()) {
    <div class="cabecera">
      <h1>{{ 'mapa_logistica.titulo' | t }}</h1>
      <div class="fecha">
        <label for="fecha-mapa">{{ 'mapa_logistica.dia' | t }}</label>
        <div class="fecha__dias">
          <button type="button" class="boton" (click)="moverDia(-1)" [attr.aria-label]="'mapa_logistica.dia_anterior' | t">‹</button>
          <input id="fecha-mapa" type="date" [ngModel]="fecha()" (ngModelChange)="cambiarFecha($event)" />
          <button type="button" class="boton" (click)="moverDia(1)" [attr.aria-label]="'mapa_logistica.dia_siguiente' | t">›</button>
          @if (!esHoy()) { <button type="button" class="boton" (click)="irAHoy()">{{ 'mapa_logistica.hoy' | t }}</button> }
        </div>
      </div>
    </div>
    }

    @if (!soloMapa() && simulador(); as s) {
      <details class="plegable simulador-plegable" [open]="s.activo">
      <summary>{{ 'mapa_logistica.simulador' | t }}: {{ (s.activo ? 'mapa_logistica.simulador.en_marcha' : 'mapa_logistica.simulador.parado') | t }}</summary>
      <section class="simulador" [class.simulador--activo]="s.activo" aria-labelledby="titulo-simulador">
        <div>
          <h2 id="titulo-simulador">{{ 'mapa_logistica.simulador' | t }}</h2>
          <p class="pequeno">
            {{ 'mapa_logistica.simulador.texto' | t: { estado: ((s.activo ? 'mapa_logistica.simulador.en_marcha' : 'mapa_logistica.simulador.parado') | t), velocidad: s.velocidadKmh, veces: s.aceleracion, km: (s.desvioMaxKm | number: '1.0-1') } }}
          </p>
        </div>
        @if (puedeEditar()) {
          <button type="button" class="boton" [class.boton--principal]="!s.activo" [disabled]="ocupado()" (click)="activarSimulador(!s.activo)">
            {{ (s.activo ? 'mapa_logistica.simulador.parar' : 'mapa_logistica.simulador.arrancar') | t }}
          </button>
        }
      </section>
      </details>
    }

    @if (errorAccion()) {
      <app-aviso tipo="error">{{ errorAccion() }}</app-aviso>
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        @if (!soloMapa() && d.rutas.length) {
          <p class="pequeno resumen">
            {{ 'mapa_logistica.resumen' | t: resumen() }}
            @if (esHoy()) { <strong>{{ 'mapa_logistica.directo' | t: { n: enDirecto() } }}</strong> }
          </p>
        }
        @if (desviadas().length; as n) {
          <button type="button" class="desvio" (click)="verDesviada()">
            {{ (n === 1 ? 'mapa_logistica.desvio.una' : 'mapa_logistica.desvio.varias') | t: { n, repartidor: desviadas()[0].repartidor, lista: nombresDesviadas() } }}
          </button>
        }
        <div class="panel" [class.panel--solo]="soloMapa()">
          <div class="panel__mapa">
            <app-mapa suave [versionBase]="versionBase()" [marcadores]="marcadores()" [lineas]="lineas()" [foco]="elegida()" (elegir)="elegirDesdeMapa($event)"
                      (elegirGrupo)="elegida.set(+$event)" [etiqueta]="'mapa_logistica.mapa' | t" />
            <div class="leyenda pequeno">
              @if (lineas().some(esPrevista)) { <span class="leyenda__prevista">{{ textosTrazado().previsto }}</span> }
              @if (lineas().some(esHuella)) { <span class="leyenda__huella">{{ textosTrazado().huella }}</span> }
              @if (rutasSinTrazado()) { <span>{{ textosTrazado().sinTrazado }}</span> }
            </div>
            <div class="panel__botones">
              @if (elegida() !== null) {
                <button type="button" class="boton" (click)="elegida.set(null)">{{ 'mapa_logistica.ver_todas' | t }}</button>
              }
              <button type="button" class="boton" (click)="soloMapa.set(!soloMapa())">{{ (soloMapa() ? 'mapa_logistica.mostrar_paneles' : 'mapa_logistica.solo_mapa') | t }}</button>
            </div>
          </div>

          @if (!soloMapa()) {
          <div class="rutas">
            @if (d.rutas.length === 0) {
              <p class="vacio">{{ 'mapa_logistica.sin_rutas' | t }}</p>
            }
            @for (r of rutas(); track r.id) {
              <article class="ruta" [class.ruta--elegida]="r.id === elegida()" [class.ruta--desviada]="r.desviada" [style.--color-ruta]="r.color"
                       [attr.aria-labelledby]="'ruta-' + r.id">
                <header class="ruta__cabecera">
                  <h2 [id]="'ruta-' + r.id">
                    <button type="button" class="ruta__nombre" (click)="elegida.set(r.id === elegida() ? null : r.id)"
                            [attr.aria-pressed]="r.id === elegida()"><span class="ruta__color" aria-hidden="true"></span>{{ r.repartidor }}</button>
                  </h2>
                  @if (r.terminada && r.estado !== 'finalizada') {
                    <strong class="pequeno">{{ 'mapa_logistica.terminada' | t }}</strong>
                  } @else {
                    <app-etiqueta-estado [estado]="r.estado" />
                  }
                </header>
                <p class="pequeno secundario">{{ 'mapa_logistica.ruta' | t: { id: r.id } }}. {{ r.matricula }}, {{ r.tipoVehiculo }}</p>
                @if (r.atrasada) { <p class="pequeno atrasada">{{ 'mapa_logistica.atrasada' | t: { fecha: dia(r.fecha) } }}</p> }
                @if (r.total) {
                  <div class="progreso">
                    <progress [max]="r.total" [value]="r.hechos" [attr.aria-label]="'mapa_logistica.progreso' | t: { hechos: r.hechos, total: r.total }"></progress>
                    <span class="pequeno">{{ 'mapa_logistica.progreso' | t: { hechos: r.hechos, total: r.total } }}</span>
                  </div>
                }

                @if (r.desviada) {
                  <app-aviso tipo="alerta" [titulo]="'mapa_logistica.fuera' | t">
                    {{ 'mapa_logistica.fuera.texto' | t: { km: (r.desvioKm | number: '1.1-1') } }}
                  </app-aviso>
                }

                <!-- Lo demás, solo de la ruta elegida: así las tarjetas ocupan poco, como en la app -->
                @if (r.id === elegida()) {
                <p class="pequeno secundario">
                  @if (r.horaInicio) { {{ 'mapa_logistica.salio' | t: { hora: r.horaInicio.slice(0, 5) } }} }
                  @if (r.horaFin) { {{ 'mapa_logistica.volvio' | t: { hora: r.horaFin.slice(0, 5) } }} }
                  @if (r.distanciaKm) { {{ 'mapa_logistica.recorrido' | t: { km: (r.distanciaKm | number: '1.1-1') } }} }
                  @if (r.ultima) { {{ (r.ultima.simulada ? 'mapa_logistica.ultima.simulada' : 'mapa_logistica.ultima') | t: { hora: r.ultima.fechaHora.slice(11, 19) } }} }
                </p>

                @if (siguiente(r); as p) {
                  <p class="siguiente"><strong>{{ 'mapa_logistica.siguiente' | t }}</strong> {{ p.destinatario }}, {{ p.direccion }}@if (p.horaEstimada) {. {{ 'mapa_logistica.llegada' | t: { hora: p.horaEstimada.slice(0, 5) } }}}</p>
                }
                @if (r.paradas.length) {
                  <details class="plegable">
                  <summary>{{ 'rutas.ver_paradas' | t: { n: r.paradas.length } }}</summary>
                  <ol class="paradas">
                    @for (p of r.paradas; track p.numeroSeguimiento) {
                      <li>
                        <span class="paradas__numero">{{ p.numeroSeguimiento }}</span>
                        <app-etiqueta-estado [estado]="p.estado" />
                        <span>{{ p.destinatario }}, {{ p.direccion }}</span>
                        <span class="pequeno secundario">{{ 'mapa_logistica.de' | t: { empresa: p.empresa } }}@if (p.horaEstimada && p.estado === 'en_reparto') {. {{ 'mapa_logistica.llegada' | t: { hora: p.horaEstimada.slice(0, 5) } }}}</span>
                      </li>
                    }
                  </ol>
                  </details>
                }
                }

                @if (puedeEditar() && esHoy()) {
                  <div class="ruta__acciones">
                    @if (r.estado === 'planificada') {
                      <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="iniciar(r)">{{ 'mapa_logistica.iniciar' | t }}</button>
                    }
                    @if (r.estado === 'en_curso' && !r.atrasada && simulador()?.activo && r.ultima?.simulada !== false) {
                      <button type="button" class="boton" [disabled]="ocupado()" (click)="accionSimulador(r, 'desvio')">{{ 'mapa_logistica.simular_desvio' | t }}</button>
                      <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="accionSimulador(r, 'reiniciar')">{{ 'mapa_logistica.reiniciar' | t }}</button>
                    }
                  </div>
                }
              </article>
            }
          </div>
          }
        </div>

        @if (!soloMapa()) {
        <details class="plegable vehiculos">
          <summary><h2 id="titulo-vehiculos">{{ 'mapa_logistica.vehiculos' | t }}</h2></summary>
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">{{ 'mapa_logistica.vehiculos.tabla' | t }}</caption>
              <thead><tr><th scope="col">{{ 'mapa_logistica.col.matricula' | t }}</th><th scope="col">{{ 'mapa_logistica.col.tipo' | t }}</th><th scope="col">{{ 'mapa_logistica.col.capacidad' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th></tr></thead>
              <tbody>
                @for (v of d.vehiculos; track v.id) {
                  <tr>
                    <td>{{ v.matricula }}</td>
                    <td>{{ v.tipo }}</td>
                    <td>{{ v.capacidadKg | number: '1.0-0' }} kg</td>
                    <td><app-etiqueta-estado [estado]="v.estado" /></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </details>
        }
      }
    </app-estado-vista>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    .cabecera { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 1rem; }
    h1 { margin: 0; }
    .fecha { display: grid; gap: 0.25rem; }
    .fecha label { font-weight: 500; }
    .fecha__dias { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .fecha__dias input { width: auto; flex: 1 1 9rem; }
    .fecha__dias .boton { padding-inline: 0.875rem; }
    .resumen { margin: 0 0 0.75rem; }
    .resumen strong { white-space: nowrap; }
    .desvio {
      display: block; width: 100%; min-height: 44px; margin-bottom: 0.75rem; padding: 0.5rem 1rem; cursor: pointer; text-align: left;
      font: inherit; font-weight: 700; color: var(--texto); background: var(--melocoton-suave);
      border: 1px solid var(--melocoton); border-left: 5px solid var(--error); border-radius: var(--radio-control);
    }
    .desvio:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .simulador {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem;
      padding: 1rem 1.25rem; border-radius: var(--radio-panel); border: 1px dashed #b8c4b5; background: var(--blanco);
    }
    .simulador--activo { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); }
    .simulador h2 { font-size: var(--t-l); margin: 0 0 0.25rem; }
    .simulador p { margin: 0; max-width: 60ch; }

    .panel { display: grid; grid-template-columns: minmax(0, 2.2fr) minmax(16rem, 1fr); gap: 1.25rem; align-items: start; }
    .panel--solo { grid-template-columns: minmax(0, 1fr); }
    .panel__mapa { --alto-mapa: min(40rem, 80vh); position: sticky; top: 1rem; }
    .panel--solo .panel__mapa { --alto-mapa: max(22rem, calc(100vh - 10rem)); }
    .panel__botones { position: absolute; left: 0.75rem; bottom: 1.75rem; z-index: 1; display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .panel__botones .boton { background: var(--blanco); border-color: var(--verde-oscuro); color: var(--verde-oscuro); }
    .leyenda { display: flex; flex-wrap: wrap; gap: 0.25rem 1rem; padding: 0.375rem 0.125rem 0; }
    .leyenda:empty { display: none; }
    .leyenda__prevista::before, .leyenda__huella::before {
      content: ''; display: inline-block; vertical-align: middle; width: 1.5rem; margin-inline-end: 0.375rem;
    }
    .leyenda__prevista::before { border-top: 3px solid var(--verde-medio); }
    .leyenda__huella::before { border-top: 3px dotted #16241d; }
    .rutas { display: grid; gap: 0.75rem; }
    .vacio { padding: 1.5rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; margin: 0; }

    .ruta { display: grid; gap: 0.375rem; padding: 0.625rem 0.875rem; border: 1px solid var(--borde); border-left: 5px solid var(--color-ruta); border-radius: var(--radio-panel); }
    .ruta--elegida { border-color: var(--color-ruta); background: var(--verde-claro); }
    .ruta--desviada { border-color: var(--melocoton); border-left-color: var(--color-ruta); }
    .ruta__color { flex: none; width: 0.75rem; height: 0.75rem; margin-right: 0.5rem; border-radius: 50%; background: var(--color-ruta); }
    .atrasada { font-weight: 700; color: var(--error); }
    .progreso { display: grid; gap: 0.125rem; }
    progress { width: 100%; height: 6px; border: 0; border-radius: 999px; overflow: hidden; background: var(--borde); accent-color: var(--color-ruta); appearance: none; }
    progress::-webkit-progress-bar { background: var(--borde); }
    progress::-webkit-progress-value { background: var(--color-ruta); }
    progress::-moz-progress-bar { background: var(--color-ruta); }
    .ruta__cabecera { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .ruta__cabecera h2 { margin: 0; font-size: var(--t-m); }
    .ruta__nombre { all: unset; cursor: pointer; min-height: 44px; display: inline-flex; align-items: center; color: var(--verde-oscuro); }
    .ruta__nombre:hover { text-decoration: underline; }
    .ruta__nombre:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .ruta p { margin: 0; }
    .ruta__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }

    .paradas { margin: 0; padding-left: 1.5rem; display: grid; gap: 0.5rem; }
    .paradas li { display: grid; gap: 0.125rem; justify-items: start; }
    .paradas__numero { font-weight: 700; letter-spacing: 0.03em; }

    .vehiculos h2 { font-size: var(--t-l); margin: 0; }
    .plegable summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; gap: 0.5rem; font-weight: 500; color: var(--verde-medio); }
    .plegable[open] > summary { margin-bottom: 0.5rem; }
    .siguiente { padding: 0.5rem 0.75rem; background: var(--verde-claro); border-radius: var(--radio-control); }

    @media (max-width: 60rem) {
      .panel { grid-template-columns: 1fr; }
      .panel__mapa { --alto-mapa: 24rem; position: relative; top: 0; }
    }
  `,
})
export class MapaLogistica {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  private readonly idioma = inject(TextosServicio).idioma;

  protected readonly textosTrazado = computed(() => TEXTOS_TRAZADO[this.idioma()]);
  protected readonly versionBase = signal(0);
  protected readonly fecha = signal(hoy());
  protected readonly datos = signal<DatosMapa | null>(null);
  protected readonly simulador = signal<EstadoSimulador | null>(null);
  protected readonly elegida = signal<number | null>(null);
  protected readonly soloMapa = signal(false);
  protected readonly dia = diaCorto;
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  /** La primera parada que aún está en reparto: lo que más interesa de cada furgoneta. */
  protected siguiente(r: RutaMapa) {
    return r.estado === 'en_curso' ? r.paradas.find((p) => p.estado === 'en_reparto') ?? null : null;
  }

  protected readonly esHoy = computed(() => this.fecha() === hoy());
  protected readonly puedeEditar = computed(() => this.sesion.tienePermiso('rutas', 'editar'));

  /** Las rutas con su color y su progreso; las terminadas, al final. */
  protected readonly rutas = computed<RutaVista[]>(() => {
    const vistas = (this.datos()?.rutas ?? []).map((r) => {
      const hechos = r.paradas.filter((p) => p.estado === 'entregado' || p.estado === 'en_punto_recogida').length;
      const pendientes = r.paradas.filter((p) => PENDIENTES.includes(p.estado)).length;
      // Finalizada, o sin nada pendiente aunque nadie la haya cerrado
      const terminada = r.estado === 'finalizada' || (!r.atrasada && pendientes === 0 && (hechos > 0 || r.fecha < hoy()));
      return { ...r, terminada, hechos, total: hechos + pendientes, color: '' };
    }).sort((a, b) => Number(a.terminada) - Number(b.terminada));
    const colores = coloresDeRutas(vistas);
    return vistas.map((r) => ({ ...r, color: colores.get(r.id)! }));
  });

  protected readonly resumen = computed(() => {
    const rutas = this.rutas();
    const entregados = rutas.reduce((n, r) => n + r.hechos, 0);
    return {
      rutas: rutas.length, terminadas: rutas.filter((r) => r.terminada).length, atrasadas: rutas.filter((r) => r.atrasada).length,
      pendientes: rutas.reduce((n, r) => n + r.total, 0) - entregados, entregados,
    };
  });

  /** Las furgonetas solo se ven si el día es hoy y hoy han enviado su posición: son las que están repartiendo ahora. */
  private readonly repartiendo = computed(() =>
    this.esHoy() ? this.rutas().filter((r) => r.estado === 'en_curso' && r.ultima?.fechaHora.startsWith(hoy())) : []);
  protected readonly enDirecto = computed(() => this.repartiendo().length);
  protected readonly desviadas = computed(() => this.repartiendo().filter((r) => r.desviada));
  protected readonly nombresDesviadas = computed(() => this.desviadas().map((r) => r.repartidor).join(', '));

  protected readonly lineas = computed<Linea[]>(() =>
    [...this.rutas()].reverse().flatMap((r) => {
      const lineas: Linea[] = [];
      if (r.recorridoPrevisto.length >= 2)
        lineas.push({ puntos: r.recorridoPrevisto, color: r.color, discontinua: r.terminada, grupo: r.id });
      // Une las posiciones reales o simuladas de la ruta elegida.
      if (r.id === this.elegida() && r.recorrido.length >= 2)
        lineas.push({ puntos: r.recorrido.map((p): [number, number] => [p.latitud, p.longitud]), color: '#16241d', huella: true, grupo: r.id });
      return lineas;
    }),
  );
  protected readonly esPrevista = (l: Linea) => !l.huella;
  protected readonly esHuella = (l: Linea) => l.huella;
  protected readonly rutasSinTrazado = computed(() =>
    this.rutas().some(r => (this.elegida() === null || r.id === this.elegida()) && r.recorridoPrevisto.length < 2));

  protected readonly marcadores = computed<Marcador[]>(() => {
    const d = this.datos();
    if (!d) return [];
    const m: Marcador[] = (d.puntos ?? []).map((p) => ({
      id: `c${p.id}`, lat: p.latitud, lng: p.longitud, titulo: p.nombre, tipo: 'punto', fuera: true,
      ficha: {
        titulo: p.nombre,
        lineas: [
          p.direccion, p.horario && t('mapa_logistica.ficha.horario', { horario: p.horario }),
          t('mapa_logistica.ficha.paquetes', { aqui: p.enElPunto, camino: p.enCamino }),
          p.telefono && t('mapa_logistica.ficha.telefono', { telefono: p.telefono }),
        ],
      },
    }));
    if (d.almacen) m.push({ id: 'almacen', lat: d.almacen[0], lng: d.almacen[1], titulo: t('rutas.almacen'), tipo: 'almacen' });
    for (const r of this.rutas()) {
      for (const p of r.paradas) {
        const sitio = p.entrega ?? (PENDIENTES.includes(p.estado) ? p : null);
        if (sitio?.latitud == null || sitio.longitud == null) continue;
        m.push({
          id: `p${p.numeroSeguimiento}`, lat: sitio.latitud, lng: sitio.longitud, titulo: `${p.numeroSeguimiento}: ${p.destinatario}`,
          tipo: !p.entrega ? 'parada' : p.punto ? 'entrega_punto' : 'entrega', color: r.color, grupo: r.id, ficha: this.ficha(r, p),
        });
      }
    }
    for (const r of this.repartiendo())
      m.push({
        id: `r${r.id}`, lat: r.ultima!.latitud, lng: r.ultima!.longitud, tipo: 'furgoneta', origenGps: r.ultima!.simulada ? 'simulado' : 'real', color: r.color, grupo: r.id,
        rumbo: rumboDe(r.recorrido), alerta: r.desviada, etiqueta: `${r.repartidor.split(' ')[0]} · ${r.matricula}`,
        titulo: t(r.desviada ? 'mapa_logistica.marcador.fuera' : 'mapa_logistica.marcador', { id: r.id, matricula: r.matricula, repartidor: r.repartidor }),
      });
    return m;
  });

  private ficha(r: RutaVista, p: ParadaMapa): Ficha {
    const comunes = [
      t('mapa_logistica.ficha.para', { destinatario: p.destinatario }),
      t('mapa_logistica.marcador', { id: r.id, matricula: r.matricula, repartidor: r.repartidor }),
      t('mapa_logistica.ficha.paquete', { numero: p.numeroSeguimiento }),
    ];
    const enlace = { texto: t('mapa_logistica.ficha.seguimiento'), url: `/seguimiento/${encodeURIComponent(p.numeroSeguimiento)}` };
    return p.entrega
      ? {
          titulo: t(p.punto ? 'mapa_logistica.ficha.punto' : 'mapa_logistica.ficha.domicilio'), enlace,
          lineas: [p.punto, p.punto ? null : p.direccion, diaYHora(p.entrega.fechaHora), ...comunes, p.entrega.aproximada ? t('mapa_logistica.ficha.aproximada') : null],
        }
      : {
          titulo: t('mapa_logistica.ficha.parada', { n: p.orden }), enlace,
          lineas: [p.punto, p.punto ? null : p.direccion, p.horaEstimada && t('mapa_logistica.llegada', { hora: p.horaEstimada.slice(0, 5) }), ...comunes],
        };
  }

  private peticion?: Subscription;

  constructor() {
    this.cargar();
    this.cargarSimulador();
    // Refresco mientras se mira hoy: es lo que ve logística en tiempo real
    let completo = Date.now();
    const reloj = setInterval(() => {
      if (document.hidden || this.fecha() !== hoy() || this.ocupado() || this.peticion?.closed === false) return;
      const enCurso = this.datos()?.rutas.some(r => r.estado === 'en_curso');
      if (Date.now() - completo >= (enCurso ? 15000 : 5000)) {
        completo = Date.now();
        this.cargar(true);
      } else if (enCurso) {
        this.actualizarPosiciones();
      }
    }, 500);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(reloj);
      this.peticion?.unsubscribe();
    });
  }

  private actualizarPosiciones(): void {
    type Cambio = Pick<RutaMapa, 'id' | 'ultima' | 'desvioKm' | 'desviada'>;
    this.peticion = this.http.get<Cambio[]>('/api/logistica/mapa/posiciones').subscribe({
      next: cambios => {
        const d = this.datos();
        if (!d || d.fecha !== hoy()) return;
        const porId = new Map(cambios.map(c => [c.id, c]));
        const rutas = d.rutas.map(r => {
          const cambio = porId.get(r.id);
          const p = cambio?.ultima;
          if (!p || (r.ultima?.fechaHora === p.fechaHora && r.ultima.latitud === p.latitud
              && r.ultima.longitud === p.longitud && r.ultima.simulada === p.simulada)) return r;
          return { ...r, ...cambio, recorrido: [...r.recorrido, p] };
        });
        if (rutas.some((r, i) => r !== d.rutas[i])) this.datos.set({ ...d, rutas });
      },
      error: () => undefined, // conservar el mapa hasta el siguiente refresco
    });
  }

  protected cambiarFecha(fecha: string): void {
    if (!fecha) return;
    this.fecha.set(fecha);
    this.elegida.set(null);
    this.datos.set(null);   // que no se confundan las del día anterior mientras cargan
    this.cargar();
  }

  protected moverDia(dias: number): void {
    const [a, m, d] = this.fecha().split('-').map(Number);
    this.cambiarFecha(enTexto(new Date(a, m - 1, d + dias)));
  }

  protected irAHoy(): void {
    this.cambiarFecha(hoy());
  }

  /** Acerca el mapa a la furgoneta desviada; si hay varias, va pasando de una a otra. */
  protected verDesviada(): void {
    const d = this.desviadas();
    const actual = d.findIndex((r) => r.id === this.elegida());
    this.elegida.set(d[(actual + 1) % d.length].id);
  }

  protected elegirDesdeMapa(id: string | number): void {
    if (typeof id === 'string' && id.startsWith('r')) this.elegida.set(+id.slice(1));
  }

  protected cargar(enSilencio = false): void {
    if (!enSilencio) {
      this.cargando.set(true);
      this.error.set(null);
    }
    const fecha = this.fecha();
    this.peticion?.unsubscribe();
    this.peticion = this.http.get<DatosMapa>('/api/logistica/mapa', { params: { fecha } }).subscribe({
      next: (d) => {
        if (fecha !== this.fecha()) return;   // ya se ha elegido otro día
        this.versionBase.update(v => v + 1);
        this.datos.set(d);
        this.cargando.set(false);
      },
      error: (e) => {
        // Un fallo en un refresco no borra lo que ya se ve
        if (!enSilencio || !this.datos()) this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  private cargarSimulador(): void {
    this.http.get<EstadoSimulador>('/api/logistica/simulador').subscribe({ next: (s) => this.simulador.set(s), error: () => undefined });
  }

  protected async activarSimulador(activo: boolean): Promise<void> {
    await this.accion(async () => this.simulador.set(await firstValueFrom(this.http.post<EstadoSimulador>('/api/logistica/simulador', { activo }))));
  }

  protected async iniciar(r: RutaMapa): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('mapa_logistica.iniciar.titulo', { id: r.id }),
      mensaje: t('mapa_logistica.iniciar.mensaje', { matricula: r.matricula, repartidor: r.repartidor }),
      confirmar: t('mapa_logistica.iniciar'),
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/rutas/${r.id}/iniciar`, null)));
  }

  protected async accionSimulador(r: RutaMapa, accion: 'desvio' | 'reiniciar'): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/simulador/rutas/${r.id}/${accion}`, null)));
  }

  private async accion(hacer: () => Promise<unknown>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    try {
      await hacer();
      this.cargar(true);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
