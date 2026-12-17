import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { ContactoExterno, RetenidoContacto, TrabajadorCorreo } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { T, t } from '../../core/textos';
import { irAlPrimerError } from '../../ui/error-campo';
import { CamposAlta, FichaAlta, RolEmpleado, cuerpoAlta, erroresAlta, fichaVacia, textoAltaHecha } from './campos-alta';

type Filtro = 'pendiente' | 'aprobado' | 'rechazado' | 'revocado' | '';


/**
 * Lista de confianza: direcciones de fuera a las que se puede escribir y cuyos correos llegan a la Entrada.
 * Los correos de alguien pendiente se quedan retenidos hasta que se aprueba. Los botones salen con el permiso
 * de editar, pero lo comprueba la API.
 */
@Component({
  selector: 'app-lista-confianza',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, Aviso, CamposAlta, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'lista_confianza.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'lista_confianza.entrada' | t }}</p>

    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <div class="barra">
      <div class="filtro">
        <label for="filtro-estado">{{ 'lista_confianza.mostrar' | t }}</label>
        <select id="filtro-estado" [ngModel]="filtro()" (ngModelChange)="filtrar($event)">
          <option value="pendiente">{{ 'lista_confianza.filtro.pendiente' | t }}</option>
          <option value="aprobado">{{ 'lista_confianza.filtro.aprobado' | t }}</option>
          <option value="rechazado">{{ 'lista_confianza.filtro.rechazado' | t }}</option>
          <option value="revocado">{{ 'lista_confianza.filtro.revocado' | t }}</option>
          <option value="">{{ 'lista_confianza.filtro.todas' | t }}</option>
        </select>
      </div>

    </div>

    @if (puedeEditar) {
      <form class="panel-alta" (ngSubmit)="anadir()" novalidate aria-labelledby="titulo-nuevo">
        <h2 id="titulo-nuevo">{{ 'lista_confianza.nueva' | t }}</h2>
        <p class="secundario">{{ 'lista_confianza.alta.intro_rol' | t }}</p>
        <p class="secundario">{{ 'lista_confianza.alta.ya_en_lista' | t }}</p>
        <div class="campos">
          <div>
            <label for="nuevo-email">{{ 'perfil.correo' | t }}</label>
            <input id="nuevo-email" name="email" type="email" autocomplete="off" maxlength="150" [(ngModel)]="nuevo.email"
                   [attr.aria-invalid]="err('email') ? true : null" [attr.aria-describedby]="err('email') ? 'e-email' : null" />
            @if (err('email'); as e) {<p id="e-email" class="error-campo">{{ e }}</p>}
          </div>
        </div>
        <app-campos-alta [ficha]="nuevo" [errores]="errores()" [roles]="roles()" [puedeCliente]="puedeCliente" [puedeEmpleado]="puedeEmpleado" (cambiaRol)="errores.set({})" />
        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.enviando' : 'lista_confianza.alta.crear') | t }}</button>
      </form>
    }

    <!-- Aprobar (o dar un rol a un aprobado sin cuenta): solo con un rol. Volver (o Esc) cierra sin tocar nada -->
    <dialog #ventanaAprobar class="ventana" aria-labelledby="aprobar-titulo" (cancel)="$event.preventDefault(); volverSinAprobar()">
      @if (aprobando(); as c) {
        <form (ngSubmit)="aprobar()" novalidate>
          <h2 id="aprobar-titulo">{{ (soloRol() ? 'lista_confianza.rol.titulo' : 'lista_confianza.aprobar.titulo') | t: { email: c.email } }}</h2>
          @if (c.parecidoA) {
            <app-aviso tipo="error" [titulo]="'lista_confianza.parecido' | t">
              {{ 'lista_confianza.parecido.texto' | t: { email: c.email, parecido: c.parecidoA } }}
            </app-aviso>
          }
          @if (c.rol) {
            <p>{{ 'lista_confianza.aprobar.ya_tiene' | t: { rol: c.rol } }}</p>
          } @else {
            <p class="secundario">{{ (soloRol() ? 'lista_confianza.rol.intro' : 'lista_confianza.aprobar.intro') | t }}</p>
            <app-campos-alta prefijo="v-" [ficha]="ficha" [errores]="erroresVentana()" [roles]="roles()"
                             [puedeCliente]="puedeCliente" [puedeEmpleado]="puedeEmpleado"
                             (cambiaRol)="erroresVentana.set({}); errorVentana.set(null)" />
          }
          @if (!soloRol()) {<p class="pequeno secundario">{{ mensajeAprobar(c) }}</p>}
          @if (errorVentana(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
          <div class="acciones-ventana">
            <button type="button" class="boton" (click)="volverSinAprobar()" [disabled]="ocupado()">{{ (soloRol() ? 'lista_confianza.rol.volver' : 'lista_confianza.aprobar.volver') | t }}</button>
            <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">
              {{ (ocupado() ? 'comun.enviando' : soloRol() ? 'lista_confianza.rol.crear' : c.rol ? 'lista_confianza.aprobar.con_su_rol' : 'lista_confianza.alta.crear') | t }}
            </button>
          </div>
        </form>
      }
    </dialog>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="contactos().length === 0"
                      [textoVacio]="'lista_confianza.vacia' | t" (reintentar)="cargar()">
      <ul class="contactos">
        @for (c of contactos(); track c.id) {
          <li class="contacto">
            <div class="contacto__cabecera">
              <div>
                <p class="contacto__email">{{ c.email }}</p>
                @if (c.nombre) {<p class="secundario">{{ c.nombre }}</p>}
              </div>
              <app-etiqueta-estado [estado]="c.estado" />
            </div>
            <p class="pequeno secundario">
              {{ 'lista_confianza.origen' | t: { origen: ('lista_confianza.origen.' + c.origen | t), fecha: (c.fechaAlta | date: ('formato.fecha_larga' | t)) } }}
              @if (c.revisadoPor) { {{ 'lista_confianza.revisado' | t: { quien: c.revisadoPor, fecha: (c.fechaRevision | date: ('formato.dia' | t)) } }} }
            </p>
            @if (c.solicitadoPor) {
              <p class="pequeno">{{ 'lista_confianza.solicitado' | t: { quien: c.solicitadoPor, motivo: c.motivo ?? '' } }}</p>
            }

            @if (c.parecidoA) {
              <app-aviso tipo="error" [titulo]="'lista_confianza.parecido' | t">
                {{ 'lista_confianza.parecido.texto' | t: { email: c.email, parecido: c.parecidoA } }}
              </app-aviso>
            }

            @if (c.retenidos.length) {
              <details>
                <summary>{{ (c.retenidos.length === 1 ? 'lista_confianza.ver_retenido' : 'lista_confianza.ver_retenidos') | t: { n: c.retenidos.length } }}</summary>
                <ul class="retenidos">
                  @for (r of c.retenidos; track r.id) {
                    <li>
                      <p><strong>{{ r.asunto || ('correo.sin_asunto' | t) }}</strong></p>
                      <p class="pequeno secundario">{{ 'lista_confianza.retenido.para' | t: { para: r.para, fecha: (r.fecha | date: ('formato.dia_hora' | t)) } }}@if (r.adjuntos) {, {{ (r.adjuntos === 1 ? 'correo.adjunto' : 'correo.adjuntos.n') | t: { n: r.adjuntos } }}}</p>
                      <pre class="cuerpo">{{ r.cuerpo }}</pre>
                      @if (r.sinDestinatario && c.estado === 'aprobado' && puedeEditar) {
                        <form class="entregar" (submit)="$event.preventDefault(); entregar(r, elegido.value)">
                          <div>
                            <label [for]="'entregar-' + r.id">{{ 'lista_confianza.entregar_a' | t }}</label>
                            <select #elegido [id]="'entregar-' + r.id">
                              @for (p of trabajadores(); track p.id) {<option [value]="p.id">{{ p.nombre }} ({{ p.email }})</option>}
                            </select>
                          </div>
                          <button type="submit" class="boton" [disabled]="ocupado() || !trabajadores().length">{{ 'lista_confianza.entregar' | t }}</button>
                        </form>
                      }
                      @if (puedeEditar) {
                        <button type="button" class="boton boton--peligro" (click)="descartar(r)" [disabled]="ocupado()">{{ 'lista_confianza.descartar' | t }}</button>
                      }
                    </li>
                  }
                </ul>
              </details>
            }

            @if (puedeEditar) {
              <div class="acciones">
                @if (c.estado !== 'aprobado') {
                  <button type="button" class="boton boton--principal" (click)="abrirAprobar(c)" [disabled]="ocupado()">{{ (c.estado === 'revocado' ? 'lista_confianza.aprobar.otra_vez' : 'lista_confianza.aprobado') | t }}</button>
                }
                @if (c.estado === 'pendiente') {
                  <button type="button" class="boton boton--peligro" (click)="cambiar(c, 'rechazado')" [disabled]="ocupado()">{{ 'lista_confianza.rechazado' | t }}</button>
                }
                @if (c.estado === 'aprobado' && !c.rol) {
                  <button type="button" class="boton boton--principal" (click)="abrirAprobar(c, true)" [disabled]="ocupado()">{{ 'lista_confianza.rol.boton' | t }}</button>
                }
                @if (c.estado === 'aprobado') {
                  <button type="button" class="boton boton--peligro" (click)="cambiar(c, 'revocado')" [disabled]="ocupado()">{{ 'lista_confianza.revocado' | t }}</button>
                }
              </div>
            }
          </li>
        }
      </ul>
    </app-estado-vista>
  `,
  styles: `
    h1 { margin: 0 0 0.5rem; }
    .intro { max-width: 60ch; margin: 0 0 1.25rem; }
    app-aviso { display: block; margin-bottom: 1rem; }
    .barra { display: flex; flex-wrap: wrap; gap: 1rem 2rem; align-items: end; justify-content: space-between; margin-bottom: 1.25rem; }
    .filtro, .nuevo div { display: grid; gap: 0.375rem; }
    label { font-weight: 500; }
    .panel-alta { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; margin-bottom: 1.5rem; display: grid; gap: 1rem; }
    .panel-alta h2 { font-size: var(--t-l); margin: 0; }
    .panel-alta > p { margin: 0; max-width: 65ch; }
    .campos { display: grid; grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); gap: 0.75rem 1rem; border: 0; margin: 0; padding: 0; }
    .campos > div { display: grid; gap: 0.375rem; align-content: start; }
    .campos .ancho { grid-column: 1 / -1; }
    legend { font-weight: 700; margin-bottom: 0.5rem; padding: 0; }
    .con-sufijo { display: flex; align-items: center; gap: 0.375rem; }
    .con-sufijo input { flex: 1; min-width: 0; }
    .error-campo { margin: 0; color: var(--error); font-weight: 500; }
    .panel-alta .boton { justify-self: start; }
    ul { list-style: none; margin: 0; padding: 0; }
    .contactos { display: grid; gap: 0.75rem; }
    .contacto { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1rem 1.25rem; display: grid; gap: 0.5rem; }
    .contacto app-aviso { margin: 0; }
    .contacto p { margin: 0; }
    .contacto__cabecera { display: flex; justify-content: space-between; gap: 1rem; align-items: start; }
    .contacto__email { font-weight: 700; overflow-wrap: anywhere; }
    summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; font-weight: 500; color: var(--verde-medio); text-decoration: underline; }
    .retenidos { display: grid; gap: 0.75rem; padding-left: 1rem; border-left: 4px solid var(--borde); }
    .cuerpo { margin: 0.25rem 0 0; white-space: pre-wrap; overflow-wrap: anywhere; font-family: inherit; max-height: 12rem; overflow: auto; }
    .acciones, .entregar { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: end; }
    .entregar div { display: grid; gap: 0.375rem; }
    .ventana { width: min(46rem, calc(100vw - 2rem)); max-height: calc(100vh - 2rem); padding: 1.5rem; border: 1px solid var(--borde);
      border-radius: var(--radio-panel); color: var(--texto); box-shadow: 0 1rem 3rem rgba(15, 61, 46, 0.18); }
    .ventana::backdrop { background: rgba(22, 36, 29, 0.45); }
    .ventana form { display: grid; gap: 1rem; }
    .ventana h2 { font-size: var(--t-xl); margin: 0; overflow-wrap: anywhere; }
    .ventana p { margin: 0; }
    .acciones-ventana { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 0.75rem; }
  `,
})
export class ListaConfianza {
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('lista_confianza', 'editar');

  protected readonly filtro = signal<Filtro>('pendiente');
  protected readonly contactos = signal<ContactoExterno[]>([]);
  protected readonly trabajadores = signal<TrabajadorCorreo[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  private readonly sesion = inject(SesionServicio);
  protected readonly puedeCliente = this.sesion.tienePermiso('clientes', 'editar');
  protected readonly puedeEmpleado = this.sesion.tienePermiso('empleados', 'editar');
  protected readonly roles = signal<RolEmpleado[]>([]);
  protected readonly errores = signal<Record<string, string>>({});
  protected nuevo = fichaVacia();

  /** El contacto que se está aprobando en la ventana del rol, y lo que se escribe en ella. */
  protected readonly aprobando = signal<ContactoExterno | null>(null);
  /** La ventana se abre para dar un rol a un aprobado sin cuenta (sin cambiar su estado), no para aprobar. */
  protected readonly soloRol = signal(false);
  protected ficha: FichaAlta = fichaVacia();
  protected readonly erroresVentana = signal<Record<string, string>>({});
  protected readonly errorVentana = signal<string | null>(null);
  private readonly ventana = viewChild.required<ElementRef<HTMLDialogElement>>('ventanaAprobar');

  constructor() {
    void this.cargar();
    if (this.puedeEditar && this.puedeEmpleado)
      this.http.get<RolEmpleado[]>('/api/lista-confianza/roles').subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
    if (this.puedeEditar)
      this.http.get<TrabajadorCorreo[]>('/api/lista-confianza/trabajadores').subscribe({ next: (l) => this.trabajadores.set(l), error: () => undefined });
  }

  /** Un correo de un contacto aprobado que llegó sin una etiqueta válida: se entrega a quien se elija. */
  protected async entregar(r: RetenidoContacto, idUsuario: string): Promise<void> {
    const quien = this.trabajadores().find((p) => p.id === Number(idUsuario));
    if (!quien) return;
    await this.accion(async () => {
      await firstValueFrom(this.http.post(`/api/lista-confianza/retenidos/${r.id}/entregar`, { idUsuario: quien.id }));
      this.hecho.set(t('lista_confianza.entregado', { nombre: quien.nombre }));
    });
  }

  /** Este correo no se entrega a nadie; el contacto sigue como estaba. */
  protected async descartar(r: RetenidoContacto): Promise<void> {
    const pregunta = { titulo: t('lista_confianza.descartar.titulo'), mensaje: t('lista_confianza.descartar.mensaje', { asunto: r.asunto }), confirmar: t('lista_confianza.descartar'), peligro: true };
    if (!(await this.confirmacion.preguntar(pregunta))) return;
    await this.accion(async () => {
      await firstValueFrom(this.http.post(`/api/lista-confianza/retenidos/${r.id}/descartar`, {}));
      this.hecho.set(t('lista_confianza.descartado'));
    });
  }

  protected filtrar(f: Filtro): void {
    this.filtro.set(f);
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const params = this.filtro() ? { estado: this.filtro() } : undefined;
      this.contactos.set(await firstValueFrom(this.http.get<ContactoExterno[]>('/api/lista-confianza', { params })));
    } catch (e) {
      this.error.set(mensajeDeError(e, t('lista_confianza.error.cargar')));
    } finally {
      this.cargando.set(false);
    }
  }

  /**
   * Aprobar abre una ventana de la que no se sale sin dar un rol: a quien no tiene cuenta se le da de alta (cliente o
   * empleado) a la vez que se aprueba; a quien ya la tiene se le aprueba con su rol. Hasta que la API responde bien,
   * el contacto sigue pendiente (la API también lo exige).
   */
  protected abrirAprobar(c: ContactoExterno, soloRol = false): void {
    this.errorAccion.set(null);
    this.hecho.set(null);
    if (!c.rol && !this.puedeCliente && !(this.puedeEmpleado && this.roles().length)) {
      this.errorAccion.set(t('lista_confianza.aprobar.sin_permiso'));
      return;
    }
    this.ficha = fichaVacia(c.email);
    // "Alfonso Mata Ruiz" → nombre "Alfonso", apellidos "Mata Ruiz" (se puede cambiar; si se elige empresa, se juntan)
    const [nombre = '', ...apellidos] = (c.nombre ?? '').trim().split(/\s+/);
    this.ficha.nombre = nombre;
    this.ficha.apellidos = apellidos.join(' ');
    this.erroresVentana.set({});
    this.errorVentana.set(null);
    this.soloRol.set(soloRol);
    this.aprobando.set(c);
    this.ventana().nativeElement.showModal();
  }

  protected mensajeAprobar(c: ContactoExterno): string {
    const n = c.retenidos.length;
    return t(`lista_confianza.aprobado.mensaje${!n ? '' : n === 1 ? '.uno' : '.varios'}`, { n });
  }

  protected async aprobar(): Promise<void> {
    const c = this.aprobando();
    if (!c) return;
    const f = this.ficha;
    if (!c.rol) {
      const errores = erroresAlta(f);
      this.erroresVentana.set(errores);
      if (Object.keys(errores).length) {
        this.errorVentana.set(t('lista_confianza.alta.revisa'));
        irAlPrimerError();
        return;
      }
    }
    this.ocupado.set(true);
    this.errorVentana.set(null);
    try {
      if (this.soloRol()) await firstValueFrom(this.http.post(`/api/lista-confianza/${c.id}/rol`, cuerpoAlta(f)));
      else await firstValueFrom(this.http.put(`/api/lista-confianza/${c.id}/estado`, { estado: 'aprobado', ...(c.rol ? {} : cuerpoAlta(f)) }));
    } catch (e) {
      this.errorVentana.set(mensajeDeError(e));   // sigue pendiente y la ventana, abierta
      return;
    } finally {
      this.ocupado.set(false);
    }
    this.ventana().nativeElement.close();
    this.aprobando.set(null);
    this.hecho.set(c.rol ? t('lista_confianza.aprobado.hecho', { email: c.email }) : textoAltaHecha(f));
    await this.cargar();
  }

  /** Cierra la ventana sin tocar nada: el contacto sigue como estaba (pendiente). Con Esc pasa lo mismo. */
  protected volverSinAprobar(): void {
    if (this.ocupado()) return;   // mientras la API responde no se cierra: quedaría sin saber si se aprobó
    this.ventana().nativeElement.close();
    this.aprobando.set(null);
  }

  protected async cambiar(c: ContactoExterno, estado: 'rechazado' | 'revocado'): Promise<void> {
    const n = c.retenidos.length;
    // Textos lista_confianza.<estado>.mensaje, con .uno o .varios si hay correos retenidos (no en revocar)
    const sufijo = estado === 'revocado' || !n ? '' : n === 1 ? '.uno' : '.varios';
    const pregunta = {
      titulo: t(`lista_confianza.${estado}.titulo`, { email: c.email }),
      mensaje: t(`lista_confianza.${estado}.mensaje${sufijo}`, { n }),
      confirmar: t(`lista_confianza.${estado}`),
      peligro: true,
    };
    if (!(await this.confirmacion.preguntar(pregunta))) return;

    await this.accion(async () => {
      await firstValueFrom(this.http.put(`/api/lista-confianza/${c.id}/estado`, { estado }));
      this.hecho.set(t(`lista_confianza.${estado}.hecho`, { email: c.email }));
    });
  }

  protected err(campo: string): string | null {
    return this.errores()[campo] ?? null;
  }

  protected async anadir(): Promise<void> {
    const n = this.nuevo;
    const errores = erroresAlta(n);
    this.errores.set(errores);
    if (Object.keys(errores).length) {
      this.errorAccion.set(t('lista_confianza.alta.revisa'));
      irAlPrimerError();
      return;
    }
    const cuerpo = { email: n.email.trim(), nombre: n.nombre.trim() || null, ...cuerpoAlta(n) };
    await this.accion(async () => {
      // Si ya estaba en la lista (pidió contacto o se quitó), queda aprobado; si ya tenía cuenta, con el rol que tenía
      const r = await firstValueFrom(this.http.post<{ conSuRol: boolean }>('/api/lista-confianza', cuerpo));
      this.hecho.set(r.conSuRol ? t('lista_confianza.aprobado.hecho', { email: n.email.trim() }) : textoAltaHecha(n));
      this.nuevo = fichaVacia();
      this.errores.set({});
    });
  }

  private async accion(hacer: () => Promise<void>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
