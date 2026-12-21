import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { seVe, verFichero } from '../../core/ficheros';
import { cadaSegundos } from '../../core/refresco';
import { MensajeCorreo, ResumenMensaje } from '../../core/modelos';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { SesionServicio } from '../../core/sesion';
import { DestinoArchivos } from '../admin/destino-archivos';
import { CARPETAS, CarpetasCorreo, CorreoServicio, tamano } from './correo-comun';
import { T, t } from '../../core/textos';

const RECIBIDOS = ['entrada', 'archivados', 'papelera'];

/**
 * Bandeja del correo de la empresa: carpetas, lista y el correo abierto.
 * Los correos de fuera se muestran siempre como texto (interpolación), nunca como HTML.
 * En el móvil se ve la lista o el correo, no los dos a la vez.
 */
@Component({
  selector: 'app-bandeja',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, RouterLink, Aviso, DestinoArchivos, EstadoVista, CarpetasCorreo, T],
  template: `
    <div class="cabecera">
      <h1>{{ 'correo.titulo' | t }}</h1>
      @if (correo.estado(); as e) {
        <p class="secundario">
          {{ e.email ?? ('correo.sin_cuenta' | t) }}
          @if (e.direccionExterna) {<br />{{ 'correo.direccion_externa' | t: { email: e.direccionExterna } }}}
        </p>
      }
      <button type="button" class="boton" (click)="revisar()" [disabled]="revisando()">
        {{ (revisando() ? 'correo.revisando' : 'correo.revisar') | t }}
      </button>
    </div>

    @if (correo.aviso(); as a) {
      <app-aviso tipo="exito" [titulo]="a" />
    }
    @if (errorAccion(); as e) {
      <app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>
    }
    @if (correo.estado()?.activa === false) {
      <app-aviso tipo="alerta" [titulo]="'correo.inactiva' | t">
        {{ 'correo.inactiva.texto' | t }}
      </app-aviso>
    }

    <div class="correo" [class.correo--leyendo]="id()">
      <app-carpetas-correo class="carpetas" />

      <section class="lista" [attr.aria-label]="'correo.lista' | t: { carpeta: nombreCarpeta() }">
        <h2>{{ nombreCarpeta() }}</h2>
        <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="mensajes().length === 0"
                          [textoVacio]="'correo.vacia' | t: { carpeta: nombreCarpeta().toLowerCase() }" (reintentar)="cargar()">
          <ul>
            @for (m of mensajes(); track m.id) {
              <li>
                <a [routerLink]="enlace(m)" [queryParams]="carpeta() === 'borradores' ? { borrador: m.id } : null"
                   class="fila" [class.fila--nueva]="!m.leido" [class.fila--abierta]="m.id === id()"
                   [attr.aria-current]="m.id === id() ? 'true' : null">
                  <span class="fila__quien">
                    @if (!m.leido) {<span class="nuevo">{{ 'correo.no_leido' | t }}</span>}
                    {{ enviado() ? ('correo.para_lista' | t: { nombres: nombres(m) }) : m.de.nombre }}
                  </span>
                  <span class="fila__fecha">{{ m.fecha | date: (fechaCorta(m.fecha) | t) }}</span>
                  <span class="fila__asunto">{{ m.asunto || ('correo.sin_asunto' | t) }}</span>
                  <span class="fila__extracto">{{ m.extracto }}</span>
                  @if (m.externo || m.adjuntos) {
                    <span class="fila__marcas">
                      @if (m.externo) {<span class="marca-texto">{{ 'correo.de_fuera' | t }}</span>}
                      @if (m.adjuntos) {<span class="marca-texto">{{ (m.adjuntos === 1 ? 'correo.adjunto' : 'correo.adjuntos.n') | t: { n: m.adjuntos } }}</span>}
                    </span>
                  }
                </a>
              </li>
            }
          </ul>
        </app-estado-vista>
      </section>

      <section class="lectura" [attr.aria-label]="'correo.abierto' | t">
        @if (id()) {
          <a [routerLink]="['/correo', carpeta()]" class="volver boton boton--texto">{{ 'correo.volver_a' | t: { carpeta: nombreCarpeta().toLowerCase() } }}</a>
          <app-estado-vista [cargando]="cargandoMensaje()" [error]="errorMensaje()" (reintentar)="abrir()">
            @if (mensaje(); as m) {
              <article>
                <h2 class="asunto">{{ m.asunto || ('correo.sin_asunto' | t) }}</h2>
                <dl class="datos">
                  <div>
                    <dt>{{ 'correo.de' | t }}</dt>
                    <dd>{{ m.de.nombre }} &lt;{{ m.de.email }}&gt;
                      @if (m.externo) {<span class="marca-texto">{{ 'correo.de_fuera_amason' | t }}</span>}
                    </dd>
                  </div>
                  @if (m.para.length) {
                    <div><dt>{{ 'correo.para' | t }}</dt><dd>{{ lista(m.para) }}</dd></div>
                  }
                  <div><dt>{{ 'correo.fecha' | t }}</dt><dd>{{ m.fecha | date: ('formato.fecha_larga_hora' | t) }}</dd></div>
                </dl>

                @if (m.parecidoA) {
                  <app-aviso tipo="error" [titulo]="'correo.parecido' | t">
                    {{ 'correo.parecido.texto' | t: { email: m.de.email, parecido: m.parecidoA } }}
                  </app-aviso>
                } @else if (m.externo) {
                  <app-aviso tipo="alerta" [titulo]="'correo.externo' | t">
                    {{ 'correo.externo.texto' | t }}
                  </app-aviso>
                }
                @if (m.carpeta === 'pendientes') {
                  <app-aviso tipo="info" [titulo]="'correo.retenido' | t">
                    {{ 'correo.retenido.texto' | t: { estado: ('estado.' + (m.estadoContacto ?? 'pendiente') | t) } }}
                  </app-aviso>
                }

                <pre class="cuerpo">{{ m.cuerpo }}</pre>
                @if (incidencia(m.cuerpo); as id) {
                  <a class="boton" routerLink="/logistica/pruebas-entrega" [queryParams]="{incidencia: id}">Abrir justificante</a>
                }

                @if (hilo().length > 1) {
                  <section class="hilo" [attr.aria-label]="'correo.hilo' | t">
                    <h3 class="pequeno">{{ 'correo.hilo.texto' | t: { n: hilo().length } }}</h3>
                    <ol>
                      @for (h of hilo(); track h.id) {
                        <li>
                          @if (h.id === m.id) {
                            <p class="hilo-este">
                              <strong>{{ h.de.nombre }}</strong> · {{ h.fecha | date: ('formato.fecha_larga_hora' | t) }}
                              <span class="secundario">({{ 'correo.hilo.este' | t }})</span>
                            </p>
                          } @else {
                            <details>
                              <summary><strong>{{ h.de.nombre }}</strong> · {{ h.fecha | date: ('formato.fecha_larga_hora' | t) }}</summary>
                              <pre class="cuerpo">{{ h.cuerpo }}</pre>
                            </details>
                          }
                        </li>
                      }
                    </ol>
                  </section>
                }

                @if (m.adjuntos.length) {
                  <h3 class="pequeno">{{ 'correo.adjuntos' | t }}</h3>
                  <ul class="adjuntos">
                    @for (a of m.adjuntos; track a.id) {
                      <li>
                        @if (seVe(a.nombre)) {
                          <button type="button" class="boton boton--oscuro" (click)="ver(a.id, a.nombre)" [attr.aria-label]="'archivos.ver_de' | t: { nombre: a.nombre }">{{ 'oficina.ver' | t }}</button>
                        }
                        <button type="button" class="boton" (click)="descargar(a.id, a.nombre)">
                          {{ 'correo.descargar' | t: { nombre: a.nombre } }} <span class="secundario">({{ tamano(a.tamanoBytes) }})</span>
                        </button>
                        @if (puedeArchivar && m.carpeta !== 'pendientes') {
                          <button type="button" class="boton" [attr.aria-expanded]="archivando()?.id === a.id" (click)="elegirDestino(a)"
                                  [attr.aria-label]="'correo.adjunto.guardar_de' | t: { nombre: a.nombre }">{{ 'correo.adjunto.guardar' | t }}</button>
                        }
                      </li>
                    }
                  </ul>
                  @if (archivando(); as a) {
                    <section class="guardar" [attr.aria-label]="'correo.adjunto.guardar_de' | t: { nombre: a.nombre }">
                      <p><strong>{{ 'correo.adjunto.guardar_de' | t: { nombre: a.nombre } }}</strong></p>
                      <app-destino-archivos #destino id="adjunto-destino" />
                      @if (errorArchivo()) {<p class="error-campo" role="alert">{{ errorArchivo() }}</p>}
                      <div class="botones">
                        <button type="button" class="boton boton--oscuro" [disabled]="guardando()" (click)="archivar(a)">{{ (guardando() ? 'comun.guardando' : 'correo.adjunto.guardar_aqui') | t }}</button>
                        <button type="button" class="boton" (click)="archivando.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
                      </div>
                    </section>
                  }
                  @if (archivado(); as texto) {
                    <p role="status">{{ texto }} <a routerLink="/admin/documentos">{{ 'archivos.destino.ir' | t }}</a></p>
                  }
                }

                @if (puedeResponder(m) || recibido(m) || enEnviados(m)) {
                  <div class="acciones">
                    @if (puedeResponder(m)) {
                      <a class="boton boton--principal" routerLink="/correo/escribir" [queryParams]="{ responder: m.id }">{{ 'correo.responder' | t }}</a>
                      @if (m.para.length > 1) {
                        <a class="boton" routerLink="/correo/escribir" [queryParams]="{ responder: m.id, todos: 1 }">{{ 'correo.responder_todos' | t }}</a>
                      }
                    }
                    @if (recibido(m) && !propio(m)) {
                      <button type="button" class="boton" (click)="noLeido(m)">{{ 'correo.marcar_no_leido' | t }}</button>
                    }
                    @if (recibido(m) || enEnviados(m)) {
                      @if (m.carpeta !== 'archivados') {
                        <button type="button" class="boton" (click)="mover(m, 'archivados')">{{ 'correo.archivar' | t }}</button>
                      }
                      @if (propio(m)) {
                        @if (m.carpeta !== 'enviados') {
                          <button type="button" class="boton" (click)="mover(m, 'enviados')">{{ 'correo.a_enviados' | t }}</button>
                        }
                      } @else if (m.carpeta !== 'entrada') {
                        <button type="button" class="boton" (click)="mover(m, 'entrada')">{{ 'correo.a_entrada' | t }}</button>
                      }
                      @if (m.carpeta !== 'papelera') {
                        <button type="button" class="boton" (click)="mover(m, 'papelera')">{{ 'correo.a_papelera' | t }}</button>
                      }
                    }
                  </div>
                }
              </article>
            }
          </app-estado-vista>
        } @else {
          <p class="nada secundario">{{ 'correo.elige' | t }}</p>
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
    .hilo { margin-top: 1.5rem; border-top: 1px solid var(--borde); padding-top: 1rem; }
    .hilo ol { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .hilo summary, .hilo-este { min-height: 44px; display: flex; align-items: center; flex-wrap: wrap; gap: 0 0.375rem; margin: 0; padding: 0 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); }
    .hilo summary { cursor: pointer; }
    .hilo-este { background: var(--fondo, #F3F6EF); }
    .hilo details .cuerpo { padding: 0.75rem; }
    .cuerpo { margin: 0; white-space: pre-wrap; overflow-wrap: anywhere; font-family: inherit; font-size: 1rem; line-height: 1.6; }
    h3 { margin: 0; }
    .adjuntos { display: grid; gap: 0.5rem; }
    .adjuntos li, .botones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .guardar { display: grid; gap: 0.75rem; padding: 0.75rem 0; border-block: 1px solid var(--borde); }
    .guardar p { margin: 0; overflow-wrap: anywhere; }
    .error-campo { color: var(--error); font-weight: 500; }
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
  /** La conversación del correo abierto, de la más antigua a la más nueva. */
  protected readonly hilo = signal<MensajeCorreo[]>([]);
  protected readonly cargandoMensaje = signal(false);
  protected readonly errorMensaje = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly revisando = signal(false);

  /** Guardar un adjunto en Archivos: el elegido, y lo que ha pasado. */
  protected readonly puedeArchivar = inject(SesionServicio).tienePermiso('documentos', 'editar');
  protected readonly archivando = signal<{ id: number; nombre: string } | null>(null);
  protected readonly guardando = signal(false);
  protected readonly archivado = signal<string | null>(null);
  protected readonly errorArchivo = signal<string | null>(null);
  private readonly destino = viewChild<DestinoArchivos>('destino');

  protected readonly nombreCarpeta = computed(() => t(CARPETAS.find((c) => c.ruta === this.carpeta())?.texto ?? 'correo.carpeta.entrada'));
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
    // La API mira el buzón cada minuto; aquí se enseña lo que haya llegado sin tener que pedirlo
    cadaSegundos(15, () => void this.actualizar());
  }

  /** Pone al día la lista y los contadores sin tocar el correo abierto. Si falla, se queda lo que había hasta la próxima vez. */
  private async actualizar(): Promise<void> {
    if (this.cargando() || this.cargandoMensaje() || this.revisando()) return;
    const carpeta = this.carpeta(), antes = this.mensajes();
    this.correo.refrescar();
    try {
      const nuevos = await firstValueFrom(this.http.get<ResumenMensaje[]>(`/api/correo/carpetas/${carpeta}`));
      // Si mientras tanto se ha cambiado de carpeta, o se ha leído o movido un correo, esta respuesta ya es vieja
      if (carpeta !== this.carpeta() || antes !== this.mensajes()) return;
      this.mensajes.set(nuevos);
      this.error.set(null);
    } catch {
      // Se vuelve a intentar sola
    }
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
      this.error.set(mensajeDeError(e, t('correo.error.carpeta')));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async abrir(): Promise<void> {
    const id = this.id();
    this.mensaje.set(null);
    this.hilo.set([]);
    this.archivando.set(null);
    this.archivado.set(null);
    this.errorAccion.set(null);
    if (!id) return;
    this.correo.aviso.set(null);
    this.cargandoMensaje.set(true);
    this.errorMensaje.set(null);
    try {
      const url = this.carpeta() === 'pendientes' ? `/api/correo/pendientes/${id}` : `/api/correo/mensajes/${id}`;
      const m = await firstValueFrom(this.http.get<MensajeCorreo>(url));
      this.mensaje.set(m);
      if (this.carpeta() !== 'pendientes' && m.carpeta !== 'borradores') {
        // Sin la conversación el correo se sigue leyendo: si falla, solo no sale
        this.http.get<MensajeCorreo[]>(`/api/correo/mensajes/${id}/hilo`).subscribe({ next: (h) => this.hilo.set(h), error: () => this.hilo.set([]) });
      }
      // Ya está leído: se actualiza la lista sin volver a pedirla
      this.mensajes.update((l) => l.map((m) => (m.id === id ? { ...m, leido: true } : m)));
      this.correo.refrescar();
    } catch (e) {
      this.errorMensaje.set(mensajeDeError(e, t('correo.error.abrir')));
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
      this.correo.aviso.set(r.nuevos ? t('correo.nuevos', { n: r.nuevos }) : t('correo.sin_nuevos'));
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
      this.correo.aviso.set(t('correo.movido', { carpeta: t(`correo.carpeta.${destino}`) }));
      this.correo.refrescar();
      void this.router.navigate(['/correo', this.carpeta()]);
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected readonly seVe = seVe;

  protected async ver(id: number, nombre: string): Promise<void> {
    this.errorAccion.set(null);
    try {
      await verFichero(this.http, `/api/correo/adjuntos/${id}`, nombre);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e, t('correo.error.adjunto')));
    }
  }

  protected async descargar(id: number, nombre: string): Promise<void> {
    this.errorAccion.set(null);
    try {
      await this.correo.descargar(id, nombre);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e, t('correo.error.adjunto')));
    }
  }

  protected elegirDestino(a: { id: number; nombre: string }): void {
    this.errorArchivo.set(null);
    this.archivado.set(null);
    this.archivando.set(this.archivando()?.id === a.id ? null : a);
  }

  protected async archivar(a: { id: number; nombre: string }): Promise<void> {
    const destino = this.destino()?.valor();
    if (!destino) return;
    this.guardando.set(true);
    this.errorArchivo.set(null);
    try {
      await firstValueFrom(this.http.post(`/api/correo/adjuntos/${a.id}/archivar`, destino));
      this.archivando.set(null);
      this.archivado.set(t('correo.adjunto.guardado', { nombre: a.nombre, carpeta: destino.carpeta || t('archivos.destino.principal') }));
    } catch (e) {
      this.errorArchivo.set(mensajeDeError(e));
    } finally {
      this.guardando.set(false);
    }
  }

  protected incidencia(cuerpo: string) {
    return /^Justificante \/logistica\/pruebas-entrega\?incidencia=(\d+)$/.exec(cuerpo)?.[1];
  }

  protected enlace(m: ResumenMensaje): unknown[] {
    return this.carpeta() === 'borradores' ? ['/correo/escribir'] : ['/correo', this.carpeta(), m.id];
  }

  /** Lo ha escrito quien lo está leyendo. */
  protected propio(m: MensajeCorreo): boolean {
    return m.de.email.toLowerCase() === this.correo.estado()?.email?.toLowerCase();
  }

  protected enEnviados(m: MensajeCorreo): boolean {
    return m.carpeta === 'enviados';
  }

  protected async noLeido(m: MensajeCorreo): Promise<void> {
    this.errorAccion.set(null);
    try {
      await firstValueFrom(this.http.post(`/api/correo/mensajes/${m.id}/no-leido`, {}));
      this.correo.aviso.set(t('correo.marcado_no_leido'));
      this.correo.refrescar();
      void this.router.navigate(['/correo', this.carpeta()]);
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected recibido(m: MensajeCorreo): boolean {
    return RECIBIDOS.includes(m.carpeta);
  }

  protected puedeResponder(m: MensajeCorreo): boolean {
    return this.recibido(m) && !!this.correo.estado()?.puedeEscribir;
  }

  protected nombres(m: ResumenMensaje): string {
    return m.para.map((p) => p.nombre || p.email).join(', ') || t('correo.sin_destinatarios');
  }

  protected lista(personas: { nombre: string; email: string }[]): string {
    return personas.map((p) => (p.nombre && p.nombre !== p.email ? `${p.nombre} <${p.email}>` : p.email)).join(', ');
  }

  /** Clave del formato: hoy, solo la hora; antes, el día. */
  protected fechaCorta(fecha: string): string {
    return new Date(fecha).toDateString() === new Date().toDateString() ? 'formato.hora' : 'formato.dia_corto';
  }
}
