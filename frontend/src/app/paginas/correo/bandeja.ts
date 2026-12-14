import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { MensajeCorreo, ResumenMensaje } from '../../core/modelos';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { CARPETAS, CarpetasCorreo, CorreoServicio, tamano } from './correo-comun';

const RECIBIDOS = ['entrada', 'archivados', 'papelera'];

/**
 * Bandeja del correo de la empresa: carpetas, lista y el correo abierto.
 * Los correos de fuera se muestran siempre como texto (interpolación), nunca como HTML.
 * En el móvil se ve la lista o el correo, no los dos a la vez.
 */
@Component({
  selector: 'app-bandeja',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, Aviso, EstadoVista, CarpetasCorreo],
  template: `
    <div class="cabecera">
      <h1>Correo</h1>
      @if (correo.estado(); as e) {
        <p class="secundario">{{ e.email ?? 'Sin cuenta de correo' }}</p>
      }
      <button type="button" class="boton" (click)="revisar()" [disabled]="revisando()">
        {{ revisando() ? 'Revisando…' : 'Revisar correo nuevo' }}
      </button>
    </div>

    @if (correo.aviso(); as a) {
      <app-aviso tipo="exito" [titulo]="a" />
    }
    @if (errorAccion(); as e) {
      <app-aviso tipo="error" titulo="No se ha podido hacer">{{ e }}</app-aviso>
    }
    @if (correo.estado()?.activa === false) {
      <app-aviso tipo="alerta" titulo="Tu cuenta de correo no está activa">
        Pide a Administración que la active para poder leer y enviar correos.
      </app-aviso>
    }

    <div class="correo" [class.correo--leyendo]="id()">
      <app-carpetas-correo class="carpetas" />

      <section class="lista" [attr.aria-label]="'Correos de ' + nombreCarpeta()">
        <h2>{{ nombreCarpeta() }}</h2>
        <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="mensajes().length === 0"
                          [textoVacio]="'No hay correos en ' + nombreCarpeta().toLowerCase() + '.'" (reintentar)="cargar()">
          <ul>
            @for (m of mensajes(); track m.id) {
              <li>
                <a [routerLink]="enlace(m)" [queryParams]="carpeta() === 'borradores' ? { borrador: m.id } : null"
                   class="fila" [class.fila--nueva]="!m.leido" [class.fila--abierta]="m.id === id()"
                   [attr.aria-current]="m.id === id() ? 'true' : null">
                  <span class="fila__quien">
                    @if (!m.leido) {<span class="nuevo">Sin leer</span>}
                    {{ enviado() ? 'Para: ' + nombres(m) : m.de.nombre }}
                  </span>
                  <span class="fila__fecha">{{ m.fecha | date: fechaCorta(m.fecha) }}</span>
                  <span class="fila__asunto">{{ m.asunto || '(Sin asunto)' }}</span>
                  <span class="fila__extracto">{{ m.extracto }}</span>
                  @if (m.externo || m.adjuntos) {
                    <span class="fila__marcas">
                      @if (m.externo) {<span class="marca-texto">De fuera</span>}
                      @if (m.adjuntos) {<span class="marca-texto">{{ m.adjuntos }} {{ m.adjuntos === 1 ? 'adjunto' : 'adjuntos' }}</span>}
                    </span>
                  }
                </a>
              </li>
            }
          </ul>
        </app-estado-vista>
      </section>

      <section class="lectura" aria-label="Correo abierto">
        @if (id()) {
          <a [routerLink]="['/correo', carpeta()]" class="volver boton boton--texto">Volver a {{ nombreCarpeta().toLowerCase() }}</a>
          <app-estado-vista [cargando]="cargandoMensaje()" [error]="errorMensaje()" (reintentar)="abrir()">
            @if (mensaje(); as m) {
              <article>
                <h2 class="asunto">{{ m.asunto || '(Sin asunto)' }}</h2>
                <dl class="datos">
                  <div>
                    <dt>De</dt>
                    <dd>{{ m.de.nombre }} &lt;{{ m.de.email }}&gt;
                      @if (m.externo) {<span class="marca-texto">De fuera de amaSón</span>}
                    </dd>
                  </div>
                  @if (m.para.length) {
                    <div><dt>Para</dt><dd>{{ lista(m.para) }}</dd></div>
                  }
                  <div><dt>Fecha</dt><dd>{{ m.fecha | date: "d 'de' MMMM 'de' y, HH:mm" }}</dd></div>
                </dl>

                @if (m.parecidoA) {
                  <app-aviso tipo="error" titulo="Cuidado: la dirección se parece a la de un compañero">
                    {{ m.de.email }} se parece a {{ m.parecidoA }}, que es de amaSón, pero no es la misma.
                    Puede ser un engaño: no respondas con datos ni abras los adjuntos sin confirmarlo antes por otra vía.
                  </app-aviso>
                } @else if (m.externo) {
                  <app-aviso tipo="alerta" titulo="Correo de fuera de amaSón">
                    No abras adjuntos ni enlaces que no esperabas.
                  </app-aviso>
                }
                @if (m.carpeta === 'pendientes') {
                  <app-aviso tipo="info" titulo="Correo retenido">
                    El remitente no está aprobado en la lista de confianza
                    (estado: {{ m.estadoContacto ?? 'pendiente' }}). Si lo aprueban, el correo pasará a tu Entrada y podrás responder.
                  </app-aviso>
                }

                <pre class="cuerpo">{{ m.cuerpo }}</pre>

                @if (m.adjuntos.length) {
                  <h3 class="pequeno">Adjuntos</h3>
                  <ul class="adjuntos">
                    @for (a of m.adjuntos; track a.id) {
                      <li>
                        <button type="button" class="boton" (click)="descargar(a.id, a.nombre)">
                          Descargar {{ a.nombre }} <span class="secundario">({{ tamano(a.tamanoBytes) }})</span>
                        </button>
                      </li>
                    }
                  </ul>
                }

                @if (puedeResponder(m) || recibido(m)) {
                  <div class="acciones">
                    @if (puedeResponder(m)) {
                      <a class="boton boton--principal" routerLink="/correo/escribir" [queryParams]="{ responder: m.id }">Responder</a>
                      @if (m.para.length > 1) {
                        <a class="boton" routerLink="/correo/escribir" [queryParams]="{ responder: m.id, todos: 1 }">Responder a todos</a>
                      }
                    }
                    @if (recibido(m)) {
                      @if (m.carpeta !== 'archivados') {
                        <button type="button" class="boton" (click)="mover(m, 'archivados')">Archivar</button>
                      }
                      @if (m.carpeta !== 'entrada') {
                        <button type="button" class="boton" (click)="mover(m, 'entrada')">Mover a la entrada</button>
                      }
                      @if (m.carpeta !== 'papelera') {
                        <button type="button" class="boton" (click)="mover(m, 'papelera')">Mover a la papelera</button>
                      }
                    }
                  </div>
                }
              </article>
            }
          </app-estado-vista>
        } @else {
          <p class="nada secundario">Elige un correo de la lista para leerlo.</p>
        }
      </section>
    </div>
  `,
  styles: `
    .cabecera { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.5rem 1rem; margin-bottom: 1rem; }
    .cabecera h1 { margin: 0; }
    .cabecera button { margin-left: auto; }
    app-aviso { display: block; margin-bottom: 1rem; }
    .correo { display: grid; grid-template-columns: 13rem minmax(16rem, 24rem) 1fr; gap: 1.25rem; align-items: start; }
    h2 { font-size: var(--t-l); margin: 0 0 0.75rem; }
    ul { list-style: none; margin: 0; padding: 0; }
    .lista ul { border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); overflow: hidden; }
    .lista li + li { border-top: 1px solid var(--borde); }
    .fila {
      display: grid; grid-template-columns: 1fr auto; gap: 0.125rem 0.75rem; padding: 0.75rem 1rem;
      color: var(--texto); text-decoration: none; min-height: 44px;
    }
    .fila:hover { background: var(--verde-claro); }
    .fila--abierta { background: var(--verde-claro); box-shadow: inset 4px 0 0 var(--verde-oscuro); }
    .fila__quien { font-weight: 500; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .fila--nueva .fila__quien, .fila--nueva .fila__asunto { font-weight: 700; }
    .fila__fecha { font-size: var(--t-s); color: var(--texto-secundario); }
    .fila__asunto, .fila__extracto { grid-column: 1 / -1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .fila__extracto { font-size: var(--t-s); color: var(--texto-secundario); }
    .fila__marcas { grid-column: 1 / -1; display: flex; gap: 0.5rem; }
    .nuevo, .marca-texto {
      display: inline-block; font-size: var(--t-s); font-weight: 700; padding: 0 0.375rem; border-radius: 999px;
    }
    .nuevo { background: var(--lima); color: var(--verde-oscuro); margin-right: 0.25rem; }
    .marca-texto { border: 1px solid var(--borde); color: var(--texto-secundario); font-weight: 500; }
    .lectura { min-width: 0; }
    .lectura article { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; display: grid; gap: 1rem; }
    .asunto { margin: 0; font-size: var(--t-xl, 1.5rem); overflow-wrap: anywhere; }
    .datos { margin: 0; display: grid; gap: 0.25rem; }
    .datos div { display: grid; grid-template-columns: 3.5rem 1fr; gap: 0.5rem; align-items: baseline; }
    .datos dt { font-weight: 700; }
    .datos dd { margin: 0; overflow-wrap: anywhere; display: flex; gap: 0.5rem; flex-wrap: wrap; align-items: center; }
    .lectura app-aviso { margin: 0; }
    .cuerpo { margin: 0; white-space: pre-wrap; overflow-wrap: anywhere; font-family: inherit; font-size: 1rem; line-height: 1.6; }
    h3 { margin: 0; }
    .adjuntos { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; padding-top: 0.5rem; border-top: 1px solid var(--borde); }
    .volver { display: none; }
    .nada { padding: 2rem 1rem; border: 1px dashed var(--borde); border-radius: var(--radio-panel); text-align: center; }

    @media (max-width: 64rem) {
      .correo { grid-template-columns: 12rem 1fr; }
      .lectura { grid-column: 2; }
      .correo--leyendo .lista { display: none; }
      .correo:not(.correo--leyendo) .lectura { display: none; }
      .volver { display: inline-flex; margin-bottom: 0.75rem; }
    }
    @media (max-width: 48rem) {
      .correo { grid-template-columns: 1fr; }
      .lectura { grid-column: auto; }
      .cabecera button { margin-left: 0; }
    }
  `,
})
export class Bandeja {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly correo = inject(CorreoServicio);
  protected readonly tamano = tamano;

  readonly carpeta = input('entrada');
  readonly id = input(undefined, { transform: (v: string | number | undefined) => (v === undefined || v === '' ? undefined : Number(v)) });

  protected readonly mensajes = signal<ResumenMensaje[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly mensaje = signal<MensajeCorreo | null>(null);
  protected readonly cargandoMensaje = signal(false);
  protected readonly errorMensaje = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly revisando = signal(false);

  protected readonly nombreCarpeta = computed(() => CARPETAS.find((c) => c.ruta === this.carpeta())?.texto ?? 'Entrada');
  protected readonly enviado = computed(() => this.carpeta() === 'enviados' || this.carpeta() === 'borradores');

  constructor() {
    this.correo.refrescar();
    effect(() => {
      this.carpeta();
      untracked(() => this.cargar());
    });
    effect(() => {
      this.id();
      untracked(() => this.abrir());
    });
  }

  protected async cargar(): Promise<void> {
    if (!CARPETAS.some((c) => c.ruta === this.carpeta())) {
      void this.router.navigate(['/correo', 'entrada']);
      return;
    }
    this.cargando.set(true);
    this.error.set(null);
    try {
      this.mensajes.set(await firstValueFrom(this.http.get<ResumenMensaje[]>(`/api/correo/carpetas/${this.carpeta()}`)));
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido cargar la carpeta.'));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async abrir(): Promise<void> {
    const id = this.id();
    this.mensaje.set(null);
    this.errorAccion.set(null);
    if (!id) return;
    this.correo.aviso.set(null);
    this.cargandoMensaje.set(true);
    this.errorMensaje.set(null);
    try {
      const url = this.carpeta() === 'pendientes' ? `/api/correo/pendientes/${id}` : `/api/correo/mensajes/${id}`;
      this.mensaje.set(await firstValueFrom(this.http.get<MensajeCorreo>(url)));
      // Ya está leído: se actualiza la lista sin volver a pedirla
      this.mensajes.update((l) => l.map((m) => (m.id === id ? { ...m, leido: true } : m)));
      this.correo.refrescar();
    } catch (e) {
      this.errorMensaje.set(mensajeDeError(e, 'No se ha podido abrir el correo.'));
    } finally {
      this.cargandoMensaje.set(false);
    }
  }

  protected async revisar(): Promise<void> {
    this.revisando.set(true);
    this.errorAccion.set(null);
    this.correo.aviso.set(null);
    try {
      const r = await firstValueFrom(this.http.post<{ nuevos: number }>('/api/correo/revisar', {}));
      this.correo.aviso.set(r.nuevos ? `Han llegado ${r.nuevos} correos nuevos.` : 'No hay correo nuevo.');
      this.correo.refrescar();
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.revisando.set(false);
    }
  }

  protected async mover(m: MensajeCorreo, destino: string): Promise<void> {
    this.errorAccion.set(null);
    try {
      await firstValueFrom(this.http.put(`/api/correo/mensajes/${m.id}/carpeta`, { carpeta: destino }));
      const texto = CARPETAS.find((c) => c.ruta === destino)?.texto ?? destino;
      this.correo.aviso.set(`Correo movido a ${texto}.`);
      this.correo.refrescar();
      void this.router.navigate(['/correo', this.carpeta()]);
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async descargar(id: number, nombre: string): Promise<void> {
    this.errorAccion.set(null);
    try {
      await this.correo.descargar(id, nombre);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e, 'No se ha podido descargar el adjunto.'));
    }
  }

  protected enlace(m: ResumenMensaje): unknown[] {
    return this.carpeta() === 'borradores' ? ['/correo/escribir'] : ['/correo', this.carpeta(), m.id];
  }

  protected recibido(m: MensajeCorreo): boolean {
    return RECIBIDOS.includes(m.carpeta);
  }

  protected puedeResponder(m: MensajeCorreo): boolean {
    return this.recibido(m) && !!this.correo.estado()?.puedeEscribir;
  }

  protected nombres(m: ResumenMensaje): string {
    return m.para.map((p) => p.nombre || p.email).join(', ') || '(sin destinatarios)';
  }

  protected lista(personas: { nombre: string; email: string }[]): string {
    return personas.map((p) => (p.nombre && p.nombre !== p.email ? `${p.nombre} <${p.email}>` : p.email)).join(', ');
  }

  /** Hoy, solo la hora; antes, el día. */
  protected fechaCorta(fecha: string): string {
    return new Date(fecha).toDateString() === new Date().toDateString() ? 'HH:mm' : 'd MMM';
  }
}
