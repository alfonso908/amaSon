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

const ORIGEN: Record<ContactoExterno['origen'], string> = {
  correo_recibido: 'Escribió a la empresa',
  punto_recogida: 'Punto de recogida',
  cliente: 'Cliente',
  manual: 'Añadido a mano',
};

type Filtro = 'pendiente' | 'aprobado' | 'rechazado' | 'revocado' | '';

/**
 * Lista de confianza: direcciones de fuera a las que se puede escribir y cuyos correos llegan a la Entrada.
 * Los correos de alguien pendiente se quedan retenidos hasta que se aprueba. Los botones salen con el permiso
 * de editar, pero lo comprueba la API.
 */
@Component({
  selector: 'app-lista-confianza',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, Aviso, EstadoVista, EtiquetaEstado],
  template: `
    <h1>Lista de confianza</h1>
    <p class="intro secundario">
      Direcciones de fuera de amaSón. Solo se puede escribir a las aprobadas, y solo sus correos llegan a la Entrada;
      los de las pendientes se quedan retenidos hasta que alguien las revisa.
    </p>

    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" titulo="No se ha podido hacer">{{ e }}</app-aviso>}

    <div class="barra">
      <div class="filtro">
        <label for="filtro-estado">Mostrar</label>
        <select id="filtro-estado" [ngModel]="filtro()" (ngModelChange)="filtrar($event)">
          <option value="pendiente">Pendientes de revisar</option>
          <option value="aprobado">Aprobadas</option>
          <option value="rechazado">Rechazadas</option>
          <option value="revocado">Revocadas</option>
          <option value="">Todas</option>
        </select>
      </div>

      @if (puedeEditar) {
        <form class="nuevo" (submit)="$event.preventDefault(); anadir()" aria-labelledby="titulo-nuevo">
          <h2 id="titulo-nuevo" class="solo-lectores">Añadir una dirección</h2>
          <div>
            <label for="nuevo-email">Correo</label>
            <input id="nuevo-email" name="email" type="email" autocomplete="off" [(ngModel)]="nuevoEmail" required />
          </div>
          <div>
            <label for="nuevo-nombre">Nombre <span class="secundario">(opcional)</span></label>
            <input id="nuevo-nombre" name="nombre" type="text" autocomplete="off" [(ngModel)]="nuevoNombre" />
          </div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">Añadir y aprobar</button>
        </form>
      }
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="contactos().length === 0"
                      textoVacio="No hay direcciones en este estado." (reintentar)="cargar()">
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
              {{ origen[c.origen] }}, desde el {{ c.fechaAlta | date: "d 'de' MMMM 'de' y" }}.
              @if (c.revisadoPor) {Revisado por {{ c.revisadoPor }} el {{ c.fechaRevision | date: "d 'de' MMMM" }}.}
            </p>

            @if (c.parecidoA) {
              <app-aviso tipo="error" titulo="Se parece a una dirección de amaSón">
                {{ c.email }} se parece a {{ c.parecidoA }}, pero no es la misma. Antes de aprobarla, confirma quién es.
              </app-aviso>
            }

            @if (c.retenidos.length) {
              <details>
                <summary>Ver {{ c.retenidos.length === 1 ? 'el correo retenido' : 'los ' + c.retenidos.length + ' correos retenidos' }}</summary>
                <ul class="retenidos">
                  @for (r of c.retenidos; track r.id) {
                    <li>
                      <p><strong>{{ r.asunto || '(Sin asunto)' }}</strong></p>
                      <p class="pequeno secundario">Para {{ r.para }}, {{ r.fecha | date: "d 'de' MMMM, HH:mm" }}@if (r.adjuntos) {, {{ r.adjuntos }} adjunto(s)}</p>
                      <pre class="cuerpo">{{ r.cuerpo }}</pre>
                    </li>
                  }
                </ul>
              </details>
            }

            @if (puedeEditar) {
              <div class="acciones">
                @if (c.estado !== 'aprobado') {
                  <button type="button" class="boton boton--principal" (click)="cambiar(c, 'aprobado')" [disabled]="ocupado()">Aprobar</button>
                }
                @if (c.estado === 'pendiente') {
                  <button type="button" class="boton boton--peligro" (click)="cambiar(c, 'rechazado')" [disabled]="ocupado()">Rechazar</button>
                }
                @if (c.estado === 'aprobado') {
                  <button type="button" class="boton boton--peligro" (click)="cambiar(c, 'revocado')" [disabled]="ocupado()">Revocar</button>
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
  protected readonly origen = ORIGEN;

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
      this.error.set(mensajeDeError(e, 'No se ha podido cargar la lista.'));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async cambiar(c: ContactoExterno, estado: 'aprobado' | 'rechazado' | 'revocado'): Promise<void> {
    const n = c.retenidos.length;
    const pregunta = {
      aprobado: {
        titulo: `Aprobar ${c.email}`,
        mensaje: n
          ? `Se podrá escribir a esta dirección y ${n === 1 ? "su correo retenido llegará" : `sus ${n} correos retenidos llegarán`} ahora a la Entrada de quien lo recibió.`
          : 'Se podrá escribir a esta dirección y sus correos llegarán a la Entrada.',
        confirmar: 'Aprobar',
        peligro: !!c.parecidoA,
      },
      rechazado: {
        titulo: `Rechazar ${c.email}`,
        mensaje: n
          ? `${n === 1 ? "Su correo retenido se descarta" : `Sus ${n} correos retenidos se descartan`} y no llegará a nadie. Los correos que envíe después también se descartarán.`
          : 'Los correos que envíe se descartarán y no se le podrá escribir.',
        confirmar: 'Rechazar',
        peligro: true,
      },
      revocado: {
        titulo: `Revocar ${c.email}`,
        mensaje: 'Ya no se le podrá escribir y sus correos nuevos se quedarán retenidos.',
        confirmar: 'Revocar',
        peligro: true,
      },
    }[estado];
    if (!(await this.confirmacion.preguntar(pregunta))) return;

    await this.accion(async () => {
      await firstValueFrom(this.http.put(`/api/lista-confianza/${c.id}/estado`, { estado }));
      this.hecho.set(`${c.email}: ${{ aprobado: 'aprobada', rechazado: 'rechazada', revocado: 'revocada' }[estado]}.`);
    });
  }

  protected async anadir(): Promise<void> {
    const email = this.nuevoEmail.trim();
    if (!email) {
      this.errorAccion.set('Escribe el correo que quieres añadir.');
      return;
    }
    await this.accion(async () => {
      await firstValueFrom(this.http.post('/api/lista-confianza', { email, nombre: this.nuevoNombre.trim() || null }));
      this.hecho.set(`${email}: añadida y aprobada.`);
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
