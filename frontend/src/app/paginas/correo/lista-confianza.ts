import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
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

type Filtro = 'pendiente' | 'aprobado' | 'rechazado' | 'revocado' | '';

/** Lo que se escribe en el formulario de añadir: alta es '', 'cliente' o 'rol-<id>'. */
function fichaVacia() {
  return {
    email: '', nombre: '', alta: '', tipo: 'particular', apellidos: '', nifCif: '', direccion: '', ciudad: '', codigoPostal: '',
    cuenta: '', puesto: '', telefono: '', password: '',
  };
}

const LETRAS_DNI = 'TRWAGMYFPDXBNJZSQVHLCKE';

/** DNI o NIE con su letra bien calculada. */
export function esDniONie(v: string): boolean {
  const x = v.trim().toUpperCase();
  if (!/^([0-9]{8}|[XYZ][0-9]{7})[A-Z]$/.test(x)) return false;
  const numero = Number('XYZ'.includes(x[0]) ? 'XYZ'.indexOf(x[0]) + x.slice(1, 8) : x.slice(0, 8));
  return LETRAS_DNI[numero % 23] === x[8];
}

/** Los mismos controles que hace la API, para avisar en cada campo antes de enviar. */
export function erroresAlta(n: ReturnType<typeof fichaVacia>): Record<string, string> {
  const e: Record<string, string> = {};
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(n.email.trim())) e['email'] = t('lista_confianza.alta.e.email');
  else if (n.email.trim().toLowerCase().endsWith('@amason.com')) e['email'] = t('lista_confianza.alta.e.interno');
  if (!n.alta) return e;
  const empresa = n.alta === 'cliente' && n.tipo === 'empresa';
  if (!n.nombre.trim()) e['nombre'] = t('lista_confianza.alta.e.obligatorio');
  if (!empresa && !n.apellidos.trim()) e['apellidos'] = t('lista_confianza.alta.e.obligatorio');
  if (n.telefono.trim() && !/^\+?[0-9 ]{9,15}$/.test(n.telefono.trim())) e['telefono'] = t('lista_confianza.alta.e.telefono');
  if (n.password.length < 8 || !/[a-zA-ZñÑ]/.test(n.password) || !/\d/.test(n.password)) e['password'] = t('acceso.password.letras_numeros');
  if (n.alta === 'cliente') {
    const nif = n.nifCif.trim().toUpperCase();
    if (empresa ? !/^[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J]$/.test(nif) : !esDniONie(nif))
      e['nifCif'] = t(empresa ? 'lista_confianza.alta.e.cif' : 'lista_confianza.alta.e.dni');
    if (!n.direccion.trim()) e['direccion'] = t('lista_confianza.alta.e.obligatorio');
    if (!n.ciudad.trim()) e['ciudad'] = t('lista_confianza.alta.e.obligatorio');
    if (!/^[0-9]{5}$/.test(n.codigoPostal.trim())) e['codigoPostal'] = t('lista_confianza.alta.e.cp');
  } else if (!/^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$/.test(n.cuenta.trim().toLowerCase())) {
    e['cuenta'] = t('lista_confianza.alta.e.cuenta');
  }
  return e;
}

/**
 * Lista de confianza: direcciones de fuera a las que se puede escribir y cuyos correos llegan a la Entrada.
 * Los correos de alguien pendiente se quedan retenidos hasta que se aprueba. Los botones salen con el permiso
 * de editar, pero lo comprueba la API.
 */
@Component({
  selector: 'app-lista-confianza',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, Aviso, EstadoVista, EtiquetaEstado, T],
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
        <p class="secundario">{{ 'lista_confianza.alta.intro' | t }}</p>
        <div class="campos">
          <div>
            <label for="nuevo-email">{{ 'perfil.correo' | t }}</label>
            <input id="nuevo-email" name="email" type="email" autocomplete="off" maxlength="150" [(ngModel)]="nuevo.email"
                   [attr.aria-invalid]="err('email') ? true : null" [attr.aria-describedby]="err('email') ? 'e-email' : null" />
            @if (err('email'); as e) {<p id="e-email" class="error-campo">{{ e }}</p>}
          </div>
          <div>
            <label for="nuevo-alta">{{ 'lista_confianza.alta.como' | t }}</label>
            <select id="nuevo-alta" name="alta" [(ngModel)]="nuevo.alta" (ngModelChange)="errores.set({})">
              <option value="">{{ 'lista_confianza.alta.solo_correo' | t }}</option>
              @if (puedeCliente) {<option value="cliente">{{ 'lista_confianza.alta.cliente' | t }}</option>}
              @if (puedeEmpleado && roles().length) {
                <optgroup [label]="'lista_confianza.alta.empleado' | t">
                  @for (r of roles(); track r.id) {<option [value]="'rol-' + r.id">{{ r.nombre }} ({{ r.departamento }})</option>}
                </optgroup>
              }
            </select>
          </div>
        </div>

        @if (!nuevo.alta) {
          <div class="campos">
            <div>
              <label for="nuevo-nombre">{{ 'perfil.nombre' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
              <input id="nuevo-nombre" name="nombre" type="text" autocomplete="off" maxlength="150" [(ngModel)]="nuevo.nombre" />
            </div>
          </div>
        } @else {
          <fieldset class="campos">
            <legend>{{ (nuevo.alta === 'cliente' ? 'lista_confianza.alta.datos_cliente' : 'lista_confianza.alta.datos_empleado') | t }}</legend>
            @if (nuevo.alta === 'cliente') {
              <div>
                <label for="c-tipo">{{ 'lista_confianza.alta.tipo' | t }}</label>
                <select id="c-tipo" name="ctipo" [(ngModel)]="nuevo.tipo">
                  <option value="particular">{{ 'lista_confianza.alta.particular' | t }}</option>
                  <option value="empresa">{{ 'lista_confianza.alta.empresa' | t }}</option>
                </select>
              </div>
            }
            <div>
              <label for="a-nombre">{{ (nuevo.alta === 'cliente' && nuevo.tipo === 'empresa' ? 'lista_confianza.alta.razon_social' : 'perfil.nombre') | t }}</label>
              <input id="a-nombre" name="anombre" maxlength="100" [(ngModel)]="nuevo.nombre" (ngModelChange)="proponerCuenta()"
                     [attr.aria-invalid]="err('nombre') ? true : null" [attr.aria-describedby]="err('nombre') ? 'e-nombre' : null" />
              @if (err('nombre'); as e) {<p id="e-nombre" class="error-campo">{{ e }}</p>}
            </div>
            @if (nuevo.alta !== 'cliente' || nuevo.tipo === 'particular') {
              <div>
                <label for="a-apellidos">{{ 'lista_confianza.alta.apellidos' | t }}</label>
                <input id="a-apellidos" name="aapellidos" maxlength="150" [(ngModel)]="nuevo.apellidos" (ngModelChange)="proponerCuenta()"
                       [attr.aria-invalid]="err('apellidos') ? true : null" [attr.aria-describedby]="err('apellidos') ? 'e-apellidos' : null" />
                @if (err('apellidos'); as e) {<p id="e-apellidos" class="error-campo">{{ e }}</p>}
              </div>
            }
            @if (nuevo.alta === 'cliente') {
              <div>
                <label for="c-nif">{{ (nuevo.tipo === 'empresa' ? 'lista_confianza.alta.cif' : 'lista_confianza.alta.dni') | t }}</label>
                <input id="c-nif" name="cnif" maxlength="9" autocapitalize="characters" [(ngModel)]="nuevo.nifCif"
                       [attr.aria-invalid]="err('nifCif') ? true : null" [attr.aria-describedby]="err('nifCif') ? 'e-nif' : null" />
                @if (err('nifCif'); as e) {<p id="e-nif" class="error-campo">{{ e }}</p>}
              </div>
              <div class="ancho">
                <label for="c-dir">{{ 'lista_confianza.alta.direccion' | t }}</label>
                <input id="c-dir" name="cdir" maxlength="255" autocomplete="off" [(ngModel)]="nuevo.direccion"
                       [attr.aria-invalid]="err('direccion') ? true : null" [attr.aria-describedby]="err('direccion') ? 'e-dir' : null" />
                @if (err('direccion'); as e) {<p id="e-dir" class="error-campo">{{ e }}</p>}
              </div>
              <div>
                <label for="c-ciudad">{{ 'lista_confianza.alta.ciudad' | t }}</label>
                <input id="c-ciudad" name="cciudad" maxlength="100" [(ngModel)]="nuevo.ciudad"
                       [attr.aria-invalid]="err('ciudad') ? true : null" [attr.aria-describedby]="err('ciudad') ? 'e-ciudad' : null" />
                @if (err('ciudad'); as e) {<p id="e-ciudad" class="error-campo">{{ e }}</p>}
              </div>
              <div>
                <label for="c-cp">{{ 'lista_confianza.alta.cp' | t }}</label>
                <input id="c-cp" name="ccp" maxlength="5" inputmode="numeric" [(ngModel)]="nuevo.codigoPostal"
                       [attr.aria-invalid]="err('codigoPostal') ? true : null" [attr.aria-describedby]="err('codigoPostal') ? 'e-cp' : null" />
                @if (err('codigoPostal'); as e) {<p id="e-cp" class="error-campo">{{ e }}</p>}
              </div>
            } @else {
              <div>
                <label for="e-cuenta">{{ 'lista_confianza.alta.cuenta' | t }}</label>
                <div class="con-sufijo">
                  <input id="e-cuenta" name="ecuenta" maxlength="64" autocomplete="off" [(ngModel)]="nuevo.cuenta" (ngModelChange)="cuentaTocada = true"
                         [attr.aria-invalid]="err('cuenta') ? true : null" [attr.aria-describedby]="err('cuenta') ? 'e-e-cuenta' : 'ayuda-cuenta'" />
                  <span aria-hidden="true">&#64;amason.com</span>
                </div>
                @if (err('cuenta'); as e) {<p id="e-e-cuenta" class="error-campo">{{ e }}</p>}
                @else {<p id="ayuda-cuenta" class="pequeno secundario">{{ 'lista_confianza.alta.cuenta.ayuda' | t: { cuenta: (nuevo.cuenta || '…') + '@amason.com' } }}</p>}
              </div>
              <div>
                <label for="e-puesto">{{ 'lista_confianza.alta.puesto' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                <input id="e-puesto" name="epuesto" maxlength="100" [(ngModel)]="nuevo.puesto" />
              </div>
            }
            <div>
              <label for="a-tel">{{ 'lista_confianza.alta.telefono' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
              <input id="a-tel" name="atel" type="tel" maxlength="20" [(ngModel)]="nuevo.telefono"
                     [attr.aria-invalid]="err('telefono') ? true : null" [attr.aria-describedby]="err('telefono') ? 'e-tel' : null" />
              @if (err('telefono'); as e) {<p id="e-tel" class="error-campo">{{ e }}</p>}
            </div>
            <div>
              <label for="a-pass">{{ 'lista_confianza.alta.password' | t }}</label>
              <input id="a-pass" name="apass" type="text" autocomplete="off" maxlength="100" [(ngModel)]="nuevo.password"
                     [attr.aria-invalid]="err('password') ? true : null" [attr.aria-describedby]="err('password') ? 'e-pass' : 'ayuda-pass'" />
              @if (err('password'); as e) {<p id="e-pass" class="error-campo">{{ e }}</p>}
              @else {<p id="ayuda-pass" class="pequeno secundario">{{ 'lista_confianza.alta.password.ayuda' | t }}</p>}
            </div>
          </fieldset>
        }
        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.enviando' : nuevo.alta ? 'lista_confianza.alta.crear' : 'lista_confianza.anadir') | t }}</button>
      </form>
    }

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
                  <button type="button" class="boton boton--principal" (click)="cambiar(c, 'aprobado')" [disabled]="ocupado()">{{ 'lista_confianza.aprobado' | t }}</button>
                }
                @if (c.estado === 'pendiente') {
                  <button type="button" class="boton boton--peligro" (click)="cambiar(c, 'rechazado')" [disabled]="ocupado()">{{ 'lista_confianza.rechazado' | t }}</button>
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
  protected readonly roles = signal<{ id: number; nombre: string; departamento: string }[]>([]);
  protected readonly errores = signal<Record<string, string>>({});
  protected nuevo = fichaVacia();
  protected cuentaTocada = false;

  constructor() {
    void this.cargar();
    if (this.puedeEditar && this.puedeEmpleado)
      this.http.get<{ id: number; nombre: string; departamento: string }[]>('/api/lista-confianza/roles').subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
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

  protected async cambiar(c: ContactoExterno, estado: 'aprobado' | 'rechazado' | 'revocado'): Promise<void> {
    const n = c.retenidos.length;
    // Textos lista_confianza.<estado>.mensaje, con .uno o .varios si hay correos retenidos (no en revocar)
    const sufijo = estado === 'revocado' || !n ? '' : n === 1 ? '.uno' : '.varios';
    const pregunta = {
      titulo: t(`lista_confianza.${estado}.titulo`, { email: c.email }),
      mensaje: t(`lista_confianza.${estado}.mensaje${sufijo}`, { n }),
      confirmar: t(`lista_confianza.${estado}`),
      peligro: estado !== 'aprobado' || !!c.parecidoA,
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

  /** La cuenta amaSón sale del nombre y el primer apellido (sin acentos) mientras no se escriba otra. */
  protected proponerCuenta(): void {
    if (this.cuentaTocada || !this.nuevo.alta.startsWith('rol-')) return;
    const limpio = (x: string) => x.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '');
    this.nuevo.cuenta = [limpio(this.nuevo.nombre.split(' ')[0] ?? ''), limpio(this.nuevo.apellidos.split(' ')[0] ?? '')].filter(Boolean).join('.');
  }

  protected async anadir(): Promise<void> {
    const n = this.nuevo;
    const errores = erroresAlta(n);
    this.errores.set(errores);
    if (Object.keys(errores).length) {
      this.errorAccion.set(t('lista_confianza.alta.revisa'));
      return;
    }
    const email = n.email.trim();
    const cuerpo: Record<string, unknown> = { email, nombre: n.nombre.trim() || null };
    if (n.alta === 'cliente') {
      cuerpo['alta'] = 'cliente';
      cuerpo['cliente'] = {
        tipo: n.tipo, nombre: n.nombre.trim(), apellidos: n.tipo === 'particular' ? n.apellidos.trim() : null, nifCif: n.nifCif.trim().toUpperCase(),
        email, password: n.password, telefono: n.telefono.trim() || null, direccion: n.direccion.trim(), ciudad: n.ciudad.trim(),
        codigoPostal: n.codigoPostal.trim(), provincia: null,
      };
    } else if (n.alta) {
      cuerpo['alta'] = 'empleado';
      cuerpo['empleado'] = {
        nombre: n.nombre.trim(), apellidos: n.apellidos.trim(), dni: null, telefono: n.telefono.trim() || null, cuenta: n.cuenta.trim().toLowerCase(),
        nombreUsuario: null, password: n.password, idRol: Number(n.alta.slice(4)), puesto: n.puesto.trim() || null,
      };
    }
    await this.accion(async () => {
      await firstValueFrom(this.http.post('/api/lista-confianza', cuerpo));
      this.hecho.set(
        n.alta === 'cliente' ? t('lista_confianza.alta.hecho_cliente', { email })
        : n.alta ? t('lista_confianza.alta.hecho_empleado', { email, cuenta: n.cuenta.trim().toLowerCase() + '@amason.com' })
        : t('lista_confianza.anadida', { email }),
      );
      this.nuevo = fichaVacia();
      this.cuentaTocada = false;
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
