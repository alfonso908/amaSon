import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { ContactoExterno } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { T, t } from '../../core/textos';

type Filtro = 'pendiente' | 'aprobado' | 'rechazado' | 'revocado' | '';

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

      @if (puedeEditar) {
        <form class="nuevo" (submit)="$event.preventDefault(); anadir()" aria-labelledby="titulo-nuevo">
          <h2 id="titulo-nuevo" class="solo-lectores">{{ 'lista_confianza.nueva' | t }}</h2>
          <div>
            <label for="nuevo-email">{{ 'perfil.correo' | t }}</label>
            <input id="nuevo-email" name="email" type="email" autocomplete="off" [(ngModel)]="nuevoEmail" required />
          </div>
          <div>
            <label for="nuevo-nombre">{{ 'perfil.nombre' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
            <input id="nuevo-nombre" name="nombre" type="text" autocomplete="off" [(ngModel)]="nuevoNombre" />
          </div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'lista_confianza.anadir' | t }}</button>
        </form>
      }
    </div>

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
    .nuevo { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; }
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
    .acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
  `,
})
export class ListaConfianza {
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('lista_confianza', 'editar');

  protected readonly filtro = signal<Filtro>('pendiente');
  protected readonly contactos = signal<ContactoExterno[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected nuevoEmail = '';
  protected nuevoNombre = '';

  constructor() {
    void this.cargar();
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

  protected async anadir(): Promise<void> {
    const email = this.nuevoEmail.trim();
    if (!email) {
      this.errorAccion.set(t('lista_confianza.error.sin_email'));
      return;
    }
    await this.accion(async () => {
      await firstValueFrom(this.http.post('/api/lista-confianza', { email, nombre: this.nuevoNombre.trim() || null }));
      this.hecho.set(t('lista_confianza.anadida', { email }));
      this.nuevoEmail = '';
      this.nuevoNombre = '';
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
