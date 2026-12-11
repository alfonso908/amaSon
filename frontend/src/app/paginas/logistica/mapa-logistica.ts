import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { EstadoSimulador, MapaLogistica as DatosMapa, RutaMapa } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Linea, Mapa, Marcador } from '../../ui/mapa';

const hoy = () => new Date().toLocaleDateString('sv-SE');   // AAAA-MM-DD en hora local

/**
 * Panel de logística: dónde está cada furgoneta, qué le queda por entregar y si se ha salido de su ruta.
 * Se refresca solo mientras se mira el día de hoy. Los botones de acción solo salen con el permiso de editar rutas,
 * pero es la API la que lo comprueba.
 */
@Component({
  selector: 'app-mapa-logistica',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, Aviso, EstadoVista, EtiquetaEstado, Mapa],
  template: `
    <div class="cabecera">
      <h1>Mapa de logística</h1>
      <div class="fecha">
        <label for="fecha-mapa">Día</label>
        <input id="fecha-mapa" type="date" [ngModel]="fecha()" (ngModelChange)="cambiarFecha($event)" />
      </div>
    </div>

    @if (simulador(); as s) {
      <section class="simulador" [class.simulador--activo]="s.activo" aria-labelledby="titulo-simulador">
        <div>
          <h2 id="titulo-simulador">Simulador de furgonetas</h2>
          <p class="pequeno">
            {{ s.activo ? 'En marcha' : 'Parado' }}. Mueve las rutas de hoy en curso a {{ s.velocidadKmh }} km/h,
            {{ s.aceleracion }} veces más rápido que la realidad. Avisa si una furgoneta se aleja más de
            {{ s.desvioMaxKm | number: '1.0-1' }} km de su ruta.
          </p>
        </div>
        @if (puedeEditar()) {
          <button type="button" class="boton" [class.boton--principal]="!s.activo" [disabled]="ocupado()" (click)="activarSimulador(!s.activo)">
            {{ s.activo ? 'Parar el simulador' : 'Poner en marcha el simulador' }}
          </button>
        }
      </section>
    }

    @if (errorAccion()) {
      <app-aviso tipo="error">{{ errorAccion() }}</app-aviso>
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <div class="panel">
          <app-mapa class="panel__mapa" [marcadores]="marcadores()" [lineas]="lineas()" [seleccionado]="'r' + elegida()"
                    (elegir)="elegirDesdeMapa($event)" etiqueta="Mapa con las furgonetas y sus rutas" />

          <div class="rutas">
            @if (d.rutas.length === 0) {
              <p class="vacio">No hay rutas este día.</p>
            }
            @for (r of d.rutas; track r.id) {
              <article class="ruta" [class.ruta--elegida]="r.id === elegida()" [class.ruta--desviada]="r.desviada"
                       [attr.aria-labelledby]="'ruta-' + r.id">
                <header class="ruta__cabecera">
                  <h2 [id]="'ruta-' + r.id">
                    <button type="button" class="ruta__nombre" (click)="elegida.set(r.id === elegida() ? null : r.id)"
                            [attr.aria-pressed]="r.id === elegida()">Ruta {{ r.id }}</button>
                  </h2>
                  <app-etiqueta-estado [estado]="r.estado" />
                </header>
                <p class="ruta__quien">{{ r.repartidor }}<br /><span class="secundario">{{ r.matricula }}, {{ r.tipoVehiculo }}</span></p>

                @if (r.desviada) {
                  <app-aviso tipo="alerta" titulo="Fuera de ruta">
                    Está a {{ r.desvioKm | number: '1.1-1' }} km del recorrido previsto. Logística ya tiene el aviso.
                  </app-aviso>
                }

                <p class="pequeno secundario">
                  @if (r.horaInicio) { Salió a las {{ r.horaInicio.slice(0, 5) }}. }
                  @if (r.horaFin) { Volvió a las {{ r.horaFin.slice(0, 5) }}. }
                  @if (r.distanciaKm) { Recorrido de {{ r.distanciaKm | number: '1.1-1' }} km. }
                  @if (r.ultima) { Última posición a las {{ r.ultima.fechaHora.slice(11, 16) }}{{ r.ultima.simulada ? ' (simulada)' : '' }}. }
                </p>

                @if (r.paradas.length) {
                  <ol class="paradas">
                    @for (p of r.paradas; track p.numeroSeguimiento) {
                      <li>
                        <span class="paradas__numero">{{ p.numeroSeguimiento }}</span>
                        <app-etiqueta-estado [estado]="p.estado" />
                        <span>{{ p.destinatario }}, {{ p.direccion }}</span>
                        <span class="pequeno secundario">De {{ p.empresa }}@if (p.horaEstimada && p.estado === 'en_reparto') {. Llegada prevista hacia las {{ p.horaEstimada.slice(0, 5) }}}</span>
                      </li>
                    }
                  </ol>
                }

                @if (puedeEditar() && esHoy()) {
                  <div class="ruta__acciones">
                    @if (r.estado === 'planificada') {
                      <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="iniciar(r)">Iniciar ruta</button>
                    }
                    @if (r.estado === 'en_curso' && simulador()?.activo) {
                      <button type="button" class="boton" [disabled]="ocupado()" (click)="accionSimulador(r, 'desvio')">Simular un desvío</button>
                      <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="accionSimulador(r, 'reiniciar')">Volver a la salida</button>
                    }
                  </div>
                }
              </article>
            }
          </div>
        </div>

        <section class="vehiculos" aria-labelledby="titulo-vehiculos">
          <h2 id="titulo-vehiculos">Vehículos</h2>
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">Estado de los vehículos</caption>
              <thead><tr><th scope="col">Matrícula</th><th scope="col">Tipo</th><th scope="col">Capacidad</th><th scope="col">Estado</th></tr></thead>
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
        </section>
      }
    </app-estado-vista>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    .cabecera { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 1rem; }
    h1 { margin: 0; }
    .fecha { display: grid; gap: 0.25rem; }
    .fecha label { font-weight: 500; }
    .simulador {
      display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem;
      padding: 1rem 1.25rem; border-radius: var(--radio-panel); border: 1px dashed #b8c4b5; background: var(--blanco);
    }
    .simulador--activo { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); }
    .simulador h2 { font-size: var(--t-l); margin: 0 0 0.25rem; }
    .simulador p { margin: 0; max-width: 60ch; }

    .panel { display: grid; grid-template-columns: minmax(0, 1.5fr) minmax(0, 1fr); gap: 1.25rem; align-items: start; }
    .panel__mapa { --alto-mapa: 36rem; position: sticky; top: 1rem; }
    .rutas { display: grid; gap: 1rem; }
    .vacio { padding: 1.5rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; margin: 0; }

    .ruta { display: grid; gap: 0.625rem; padding: 1rem; border: 1px solid var(--borde); border-left: 5px solid var(--borde); border-radius: var(--radio-panel); }
    .ruta--elegida { border-left-color: var(--lima); background: var(--verde-claro); }
    .ruta--desviada { border-left-color: var(--melocoton); }
    .ruta__cabecera { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .ruta__cabecera h2 { margin: 0; font-size: var(--t-l); }
    .ruta__nombre { all: unset; cursor: pointer; min-height: 44px; display: inline-flex; align-items: center; color: var(--verde-oscuro); }
    .ruta__nombre:hover { text-decoration: underline; }
    .ruta__nombre:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .ruta__quien, .ruta p { margin: 0; }
    .ruta__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }

    .paradas { margin: 0; padding-left: 1.5rem; display: grid; gap: 0.5rem; }
    .paradas li { display: grid; gap: 0.125rem; justify-items: start; }
    .paradas__numero { font-weight: 700; letter-spacing: 0.03em; }

    .vehiculos h2 { font-size: var(--t-l); }

    @media (max-width: 60rem) {
      .panel { grid-template-columns: 1fr; }
      .panel__mapa { --alto-mapa: 22rem; position: static; }
    }
  `,
})
export class MapaLogistica {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);

  protected readonly fecha = signal(hoy());
  protected readonly datos = signal<DatosMapa | null>(null);
  protected readonly simulador = signal<EstadoSimulador | null>(null);
  protected readonly elegida = signal<number | null>(null);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly esHoy = computed(() => this.fecha() === hoy());
  protected readonly puedeEditar = computed(() => this.sesion.tienePermiso('rutas', 'editar'));

  protected readonly lineas = computed<Linea[]>(() => {
    const elegida = this.elegida();
    return (this.datos()?.rutas ?? []).flatMap((r) => {
      const apagada = elegida !== null && elegida !== r.id;
      return [
        { tipo: 'prevista' as const, puntos: r.recorridoPrevisto, apagada },
        { tipo: 'real' as const, puntos: r.recorrido.map((p): [number, number] => [p.latitud, p.longitud]), apagada },
      ];
    });
  });

  protected readonly marcadores = computed<Marcador[]>(() =>
    (this.datos()?.rutas ?? []).flatMap((r) => {
      const m: Marcador[] = r.paradas
        .filter((p) => p.latitud !== null && p.longitud !== null && p.estado === 'en_reparto')
        .map((p) => ({ id: `p${p.numeroSeguimiento}`, lat: p.latitud!, lng: p.longitud!, titulo: `${p.numeroSeguimiento}: ${p.destinatario}`, tipo: 'parada' }));
      if (r.ultima && r.estado === 'en_curso')
        m.push({
          id: `r${r.id}`, lat: r.ultima.latitud, lng: r.ultima.longitud,
          titulo: `Ruta ${r.id}: ${r.matricula}, ${r.repartidor}${r.desviada ? ' (fuera de ruta)' : ''}`,
          tipo: r.desviada ? 'alerta' : 'vehiculo',
        });
      return m;
    }),
  );

  constructor() {
    this.cargar();
    this.cargarSimulador();
    // Refresco mientras se mira hoy: es lo que ve logística en tiempo real
    const reloj = setInterval(() => {
      if (this.esHoy() && !this.ocupado()) this.cargar(true);
    }, (this.simulador()?.intervaloSeg ?? 5) * 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(reloj));
  }

  protected cambiarFecha(fecha: string): void {
    if (!fecha) return;
    this.fecha.set(fecha);
    this.elegida.set(null);
    this.cargar();
  }

  protected elegirDesdeMapa(id: string | number): void {
    if (typeof id === 'string' && id.startsWith('r')) this.elegida.set(+id.slice(1));
  }

  protected cargar(enSilencio = false): void {
    if (!enSilencio) {
      this.cargando.set(true);
      this.error.set(null);
    }
    this.http.get<DatosMapa>('/api/logistica/mapa', { params: { fecha: this.fecha() } }).subscribe({
      next: (d) => {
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
      titulo: `Iniciar la ruta ${r.id}`,
      mensaje: `La furgoneta ${r.matricula} sale ahora con ${r.repartidor}. La ruta pasa a estar en curso.`,
      confirmar: 'Iniciar ruta',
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
