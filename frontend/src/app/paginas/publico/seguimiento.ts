import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { mensajeDeError } from '../../core/errores';
import { Seguimiento as Vista } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { BarraFases } from '../../ui/barra-fases';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { EstadoVista } from '../../ui/estado-vista';
import { Aviso } from '../../ui/aviso';
import { Mapa, Marcador } from '../../ui/mapa';

/** Seguimiento de un envío. Lo que se ve lo decide la API según quién pregunta. */
@Component({
  selector: 'app-seguimiento',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, DatePipe, BarraFases, EtiquetaEstado, EstadoVista, Aviso, Mapa],
  template: `
    <div class="contenedor pagina">
      <h1>Seguimiento de envíos</h1>
      <form class="buscador" (ngSubmit)="buscar()" role="search">
        <label for="numero-seguimiento">Número de seguimiento</label>
        <div class="buscador__fila">
          <input id="numero-seguimiento" name="numero" [(ngModel)]="texto" placeholder="AMS000000001"
                 autocapitalize="characters" spellcheck="false" autocomplete="off" />
          <button type="submit" class="boton boton--principal">Seguir envío</button>
        </div>
      </form>

      @if (numero()) {
        <app-estado-vista [cargando]="cargando()" [error]="error()" textoCargando="Buscando el envío…" (reintentar)="cargar()">
          @if (vista(); as v) {
            <article class="envio" aria-live="polite">
              <header class="envio__cabecera">
                <div>
                  <p class="secundario numero">Envío {{ v.numeroSeguimiento }}</p>
                  <h2>{{ titular() }}</h2>
                </div>
                <app-etiqueta-estado [estado]="v.estado" />
              </header>

              @if (v.estado === 'cancelado' || v.estado === 'devuelto') {
                <app-aviso tipo="alerta">
                  {{ v.estado === 'cancelado' ? 'Este envío se canceló y no se va a entregar.' : 'Este envío se ha devuelto al remitente.' }}
                </app-aviso>
              } @else {
                <app-barra-fases [eventos]="v.eventos" [tipoEntrega]="v.tipoEntrega" />
              }

              <dl class="datos">
                @if (v.ciudadActual) {
                  <div><dt>Última ciudad</dt><dd>{{ v.ciudadActual }}</dd></div>
                }
                @if (v.fechaEntrega) {
                  <div><dt>Entregado</dt><dd>{{ v.fechaEntrega | date: "EEEE d 'de' MMMM, HH:mm" }}@if (v.entregadoEn) { ({{ v.entregadoEn }}) }</dd></div>
                } @else if (v.horaEstimada) {
                  <div><dt>Llegada prevista</dt><dd>Hoy, hacia las {{ v.horaEstimada.slice(0, 5) }}</dd></div>
                } @else if (v.fechaEstimada) {
                  <div><dt>Entrega prevista</dt><dd>{{ v.fechaEstimada | date: "EEEE d 'de' MMMM" }}</dd></div>
                }
                <div><dt>Entrega</dt><dd>{{ v.tipoEntrega === 'punto_recogida' ? 'En punto de recogida' : 'A domicilio' }}</dd></div>
                @if (v.nombreDestinatario) {
                  <div><dt>Destinatario</dt><dd>{{ v.nombreDestinatario }}</dd></div>
                }
                @if (v.direccionDestino) {
                  <div><dt>Dirección</dt><dd>{{ v.direccionDestino }}</dd></div>
                }
              </dl>

              @if (v.codigoRecogida && v.tipoEntrega === 'punto_recogida' && v.estado !== 'entregado') {
                <div class="codigo">
                  <p>Código de recogida</p>
                  <p class="codigo__valor">{{ v.codigoRecogida }}</p>
                  <p class="pequeno">Dalo en el punto junto con tu DNI. No lo compartas con nadie más.</p>
                </div>
              }

              @if (v.punto; as p) {
                <section class="punto" aria-labelledby="titulo-punto">
                  <h3 id="titulo-punto">Punto de recogida</h3>
                  <p><strong>{{ p.nombre }}</strong><br />{{ p.direccion }}, {{ p.codigoPostal }} {{ p.ciudad }}</p>
                  @if (p.horario) {
                    <p class="secundario">Horario: {{ p.horario }}</p>
                  }
                </section>
              }

              @if (marcadores().length) {
                <app-mapa [marcadores]="marcadores()" etiqueta="Mapa con la ubicación del envío" />
              } @else if (v.acceso === 'publico' && !sesion.conSesion()) {
                <p class="secundario">Si el envío es tuyo, <a routerLink="/acceso" [queryParams]="{ volver: '/seguimiento/' + v.numeroSeguimiento }">inicia sesión</a> para ver su ubicación exacta y el código de recogida.</p>
              }

              <section aria-labelledby="titulo-historial">
                <h3 id="titulo-historial">Historial</h3>
                <ol class="historial">
                  @for (e of historial(); track $index) {
                    <li>
                      <time [attr.datetime]="e.fecha">{{ e.fecha | date: "d MMM, HH:mm" }}</time>
                      <app-etiqueta-estado [estado]="e.estado" />
                      <span>{{ e.ciudad }}</span>
                    </li>
                  }
                </ol>
              </section>
            </article>
          }
        </app-estado-vista>
      }
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; max-width: 56rem; }
    h1 { margin: 0; }
    .buscador { display: grid; gap: 0.375rem; max-width: 34rem; }
    .buscador label { font-weight: 500; }
    .buscador__fila { display: flex; gap: 0.5rem; }
    .buscador__fila .boton { flex: none; }
    .envio { display: grid; gap: 1.5rem; }
    .envio__cabecera { display: flex; flex-wrap: wrap; align-items: start; justify-content: space-between; gap: 0.75rem; }
    .envio__cabecera h2 { margin: 0; }
    .numero { margin: 0 0 0.25rem; letter-spacing: 0.04em; }
    .datos { display: grid; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); gap: 1rem; margin: 0; }
    .datos dt { font-size: var(--t-s); color: var(--texto-secundario); }
    .datos dd { margin: 0; font-weight: 500; }
    .datos dd::first-letter { text-transform: uppercase; }
    .codigo { background: var(--verde-oscuro); color: var(--blanco); padding: 1.25rem; border-radius: var(--radio-panel); justify-self: start; }
    .codigo p { margin: 0; }
    .codigo__valor { font-size: var(--t-4xl); font-weight: 700; letter-spacing: 0.2em; color: var(--lima); }
    .punto { border-left: 4px solid var(--lima); padding-left: 1rem; }
    .punto h3, .punto p { margin: 0 0 0.25rem; }
    .historial { list-style: none; margin: 0; padding: 0; }
    .historial li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1rem; padding: 0.625rem 0; border-bottom: 1px solid var(--borde); }
    .historial time { min-width: 7.5rem; color: var(--texto-secundario); font-size: var(--t-s); }
    @media (max-width: 30rem) { .buscador__fila { flex-direction: column; } }
  `,
})
export class Seguimiento {
  /** Desde la ruta /seguimiento/:numero. */
  readonly numero = input<string>();

  protected readonly sesion = inject(SesionServicio);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected texto = '';
  protected readonly vista = signal<Vista | null>(null);
  protected readonly cargando = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly historial = computed(() => [...(this.vista()?.eventos ?? [])].reverse());

  protected readonly titular = computed(() => {
    const v = this.vista();
    if (!v) return '';
    switch (v.estado) {
      case 'en_preparacion': return 'Estamos preparando el envío';
      case 'enviado': return v.ciudadActual ? `En camino, ahora en ${v.ciudadActual}` : 'En camino';
      case 'en_reparto': return v.tipoEntrega === 'punto_recogida' ? 'De camino al punto de recogida' : 'Llega hoy';
      case 'en_punto_recogida': return 'Ya puedes recogerlo en el punto';
      case 'entregado': return v.tipoEntrega === 'punto_recogida' ? 'Recogido' : 'Entregado';
      case 'cancelado': return 'Envío cancelado';
      case 'devuelto': return 'Envío devuelto';
      default: return '';
    }
  });

  protected readonly marcadores = computed<Marcador[]>(() => {
    const v = this.vista();
    if (!v) return [];
    const m: Marcador[] = [];
    if (v.latitud !== null && v.longitud !== null)
      m.push({ id: 'envio', lat: v.latitud, lng: v.longitud, titulo: v.estado === 'en_reparto' ? 'Furgoneta de reparto' : 'Última ubicación', tipo: v.estado === 'en_reparto' ? 'vehiculo' : 'destacado' });
    if (m.length && v.punto?.latitud && v.punto.longitud)
      m.push({ id: 'punto', lat: v.punto.latitud, lng: v.punto.longitud, titulo: v.punto.nombre });
    return m;
  });

  constructor() {
    effect(() => {
      this.texto = this.numero() ?? '';
      this.cargar();
    });
  }

  protected buscar(): void {
    const n = this.texto.trim().toUpperCase();
    if (n) void this.router.navigate(['/seguimiento', n]);
  }

  protected cargar(): void {
    const n = this.numero();
    if (!n) return;
    this.cargando.set(true);
    this.error.set(null);
    this.vista.set(null);
    this.http.get<Vista>(`/api/seguimiento/${encodeURIComponent(n)}`).subscribe({
      next: (v) => {
        this.vista.set(v);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }
}
