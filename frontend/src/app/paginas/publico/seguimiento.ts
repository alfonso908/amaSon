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
import { Escaner } from '../../ui/escaner';
import { Mapa, Marcador } from '../../ui/mapa';
import { T, t } from '../../core/textos';

/** Seguimiento de un envío. Lo que se ve lo decide la API según quién pregunta. */
@Component({
  selector: 'app-seguimiento',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, DatePipe, BarraFases, EtiquetaEstado, EstadoVista, Aviso, Escaner, Mapa, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'seguimiento.titulo' | t }}</h1>
      <form class="buscador" (ngSubmit)="buscar()" role="search">
        <label for="numero-seguimiento">{{ 'inicio.numero' | t }}</label>
        <div class="buscador__fila">
          <input id="numero-seguimiento" name="numero" [(ngModel)]="texto" placeholder="AMS000000001"
                 autocapitalize="characters" spellcheck="false" autocomplete="off" maxlength="64"
                 [attr.aria-invalid]="aviso() ? true : null" [attr.aria-describedby]="aviso() ? 'aviso-numero' : null" />
          <button type="submit" class="boton boton--principal">{{ 'inicio.seguir' | t }}</button>
        </div>
        @if (aviso()) {<p id="aviso-numero" class="error-campo" role="alert">{{ aviso() }}</p>}
      </form>
      <app-escaner class="camara" [soloCamara]="true" (leido)="escaneado($event)" />

      @if (numero()) {
        <app-estado-vista [cargando]="cargando()" [error]="error()" [textoCargando]="'seguimiento.buscando' | t" (reintentar)="cargar()">
          @if (vista(); as v) {
            <article class="envio" aria-live="polite">
              <header class="envio__cabecera">
                <div>
                  <p class="secundario numero">{{ 'seguimiento.envio' | t: { numero: v.numeroSeguimiento } }}</p>
                  <h2>{{ titular() }}</h2>
                </div>
                <app-etiqueta-estado [estado]="v.estado" />
              </header>

              @if (v.estado === 'cancelado' || v.estado === 'devuelto') {
                <app-aviso tipo="alerta">
                  {{ (v.estado === 'cancelado' ? 'seguimiento.aviso.cancelado' : 'seguimiento.aviso.devuelto') | t }}
                </app-aviso>
              } @else {
                <app-barra-fases [eventos]="v.eventos" [tipoEntrega]="v.tipoEntrega" />
              }

              <dl class="datos">
                @if (v.ciudadActual) {
                  <div><dt>{{ 'seguimiento.ultima_ciudad' | t }}</dt><dd>{{ v.ciudadActual }}</dd></div>
                }
                @if (v.fechaEntrega) {
                  <div><dt>{{ 'estado.entregado' | t }}</dt><dd>{{ v.fechaEntrega | date: ('formato.dia_semana_hora' | t) }}@if (v.entregadoEn) { ({{ v.entregadoEn }}) }</dd></div>
                } @else if (v.horaEstimada) {
                  <div><dt>{{ 'seguimiento.llegada' | t }}</dt><dd>{{ 'seguimiento.hoy_hacia' | t: { hora: v.horaEstimada.slice(0, 5) } }}</dd></div>
                } @else if (v.fechaEstimada) {
                  <div><dt>{{ 'seguimiento.entrega_prevista' | t }}</dt><dd>{{ v.fechaEstimada | date: ('formato.dia_semana' | t) }}</dd></div>
                }
                <div><dt>{{ 'seguimiento.entrega' | t }}</dt><dd>{{ 'entrega.' + v.tipoEntrega | t }}</dd></div>
                @if (v.nombreDestinatario) {
                  <div><dt>{{ 'seguimiento.destinatario' | t }}</dt><dd>{{ v.nombreDestinatario }}</dd></div>
                }
                @if (v.direccionDestino) {
                  <div><dt>{{ 'seguimiento.direccion' | t }}</dt><dd>{{ v.direccionDestino }}</dd></div>
                }
              </dl>

              @if (v.codigoRecogida && v.tipoEntrega === 'punto_recogida' && v.estado !== 'entregado') {
                <div class="codigo">
                  <p>{{ 'seguimiento.codigo' | t }}</p>
                  <p class="codigo__valor">{{ v.codigoRecogida }}</p>
                  <p class="pequeno">{{ 'seguimiento.codigo.ayuda' | t }}</p>
                </div>
              }

              @if (v.punto; as p) {
                <section class="punto" aria-labelledby="titulo-punto">
                  <h3 id="titulo-punto">{{ 'seguimiento.punto' | t }}</h3>
                  <p><strong>{{ p.nombre }}</strong><br />{{ p.direccion }}, {{ p.codigoPostal }} {{ p.ciudad }}</p>
                  @if (p.horario) {
                    <p class="secundario">{{ 'seguimiento.horario' | t: { horario: p.horario } }}</p>
                  }
                </section>
              }

              @if (marcadores().length) {
                <app-mapa [marcadores]="marcadores()" [etiqueta]="'seguimiento.mapa' | t" />
              } @else if (v.acceso === 'publico' && !sesion.conSesion()) {
                <p class="secundario">{{ 'seguimiento.inicia.antes' | t }} <a routerLink="/acceso" [queryParams]="{ volver: '/seguimiento/' + v.numeroSeguimiento }">{{ 'seguimiento.inicia.enlace' | t }}</a> {{ 'seguimiento.inicia.despues' | t }}</p>
              }

              <section aria-labelledby="titulo-historial">
                <h3 id="titulo-historial">{{ 'seguimiento.historial' | t }}</h3>
                <ol class="historial">
                  @for (e of historial(); track $index) {
                    <li>
                      <time [attr.datetime]="e.fecha">{{ e.fecha | date: ('formato.dia_corto_hora' | t) }}</time>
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
    .camara { max-width: 34rem; }
    .camara:empty { display: none; }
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
    .punto { margin-top: 0.5rem; }
    .punto h3, .punto p { margin: 0 0 0.25rem; }
    .historial { list-style: none; margin: 0; padding: 0; }
    .historial li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1rem; padding: 0.625rem 0; border-bottom: 1px solid var(--borde); }
    .historial time { min-width: 7.5rem; color: var(--texto-secundario); font-size: var(--t-s); }
    @media (max-width: 30rem) { .buscador__fila { flex-direction: column; } }
  `,
})
export class Seguimiento {
  /** Desde la ruta /seguimiento/:numero. También vale lo que lleva el QR del paquete. */
  readonly numero = input<string>();

  protected readonly sesion = inject(SesionServicio);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected texto = '';
  protected readonly aviso = signal<string | null>(null);
  protected readonly vista = signal<Vista | null>(null);
  protected readonly cargando = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly historial = computed(() => [...(this.vista()?.eventos ?? [])].reverse());

  protected readonly titular = computed(() => {
    const v = this.vista();
    if (!v) return '';
    switch (v.estado) {
      case 'en_preparacion': return t('seguimiento.titular.en_preparacion');
      case 'enviado': return v.ciudadActual ? t('seguimiento.titular.enviado_en', { ciudad: v.ciudadActual }) : t('seguimiento.titular.enviado');
      case 'en_reparto': return t(v.tipoEntrega === 'punto_recogida' ? 'seguimiento.titular.al_punto' : 'seguimiento.titular.llega_hoy');
      case 'en_punto_recogida': return t('seguimiento.titular.en_punto');
      case 'entregado': return t(v.tipoEntrega === 'punto_recogida' ? 'seguimiento.titular.recogido' : 'estado.entregado');
      case 'cancelado': return t('seguimiento.titular.cancelado');
      case 'devuelto': return t('seguimiento.titular.devuelto');
      default: return '';
    }
  });

  protected readonly marcadores = computed<Marcador[]>(() => {
    const v = this.vista();
    if (!v) return [];
    const m: Marcador[] = [];
    if (v.latitud !== null && v.longitud !== null)
      m.push({ id: 'envio', lat: v.latitud, lng: v.longitud, titulo: t(v.estado === 'en_reparto' ? 'seguimiento.furgoneta' : 'seguimiento.ultima_ubicacion'), tipo: v.estado === 'en_reparto' ? 'furgoneta' : 'destacado' });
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
    this.aviso.set(n ? null : t('inicio.falta_numero'));
    if (n) void this.router.navigate(['/seguimiento', n]);
  }

  /** El QR se busca tal cual: no es un número de seguimiento, y la API entiende los dos. */
  protected escaneado(codigo: string): void {
    void this.router.navigate(['/seguimiento', codigo.trim()]);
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
        this.texto = v.numeroSeguimiento;   // si ha llegado con el QR, se enseña el número
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }
}
