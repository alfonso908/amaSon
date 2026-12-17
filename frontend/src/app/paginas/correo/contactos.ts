import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { T, t } from '../../core/textos';
import { correo, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { CarpetasCorreo, CorreoServicio } from './correo-comun';

interface SolicitudContacto {
  id: number;
  email: string;
  nombre: string | null;
  motivo: string | null;
  estado: 'pendiente' | 'aprobado' | 'rechazado' | 'revocado';
  fecha: string;
  fechaRevision: string | null;
}

/**
 * Un trabajador con permiso de correo externo pide que se añada un contacto a la lista de confianza y dice por qué.
 * Lo decide administración; aquí ve cómo van sus peticiones. Es la API la que comprueba el permiso.
 */
@Component({
  selector: 'app-contactos-correo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, Aviso, CampoError, EstadoVista, EtiquetaEstado, CarpetasCorreo, T],
  template: `
    <h1>{{ 'contactos.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'contactos.intro' | t }}</p>

    <div class="correo">
      <app-carpetas-correo />

      <div class="contenido">
        @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
        @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

        @if (correo.estado()?.puedeEscribirFuera) {
          <form class="formulario" (submit)="$event.preventDefault(); pedir()" aria-labelledby="titulo-pedir">
            <h2 id="titulo-pedir">{{ 'contactos.pedir' | t }}</h2>
            <div>
              <label for="contacto-email">{{ 'perfil.correo' | t }}</label>
              <input id="contacto-email" name="email" type="email" autocomplete="off" [(ngModel)]="email" required maxlength="150" campoError="email" [errores]="errores" />
            </div>
            <div>
              <label for="contacto-nombre">{{ 'perfil.nombre' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
              <input id="contacto-nombre" name="nombre" type="text" autocomplete="off" [(ngModel)]="nombre" maxlength="150" />
            </div>
            <div>
              <label for="contacto-motivo">{{ 'contactos.motivo' | t }}</label>
              <textarea id="contacto-motivo" name="motivo" rows="3" [(ngModel)]="motivo" required maxlength="255" campoError="motivo" [errores]="errores"></textarea>
            </div>
            <button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ 'contactos.enviar' | t }}</button>
          </form>
        } @else {
          <app-aviso tipo="info" [titulo]="'contactos.sin_permiso' | t" />
        }

        <h2>{{ 'contactos.mias' | t }}</h2>
        <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="solicitudes().length === 0"
                          [textoVacio]="'contactos.vacio' | t" (reintentar)="cargar()">
          <ul class="lista">
            @for (s of solicitudes(); track s.id) {
              <li>
                <div class="fila">
                  <div>
                    <p class="email">{{ s.email }}</p>
                    @if (s.nombre) {<p class="secundario">{{ s.nombre }}</p>}
                  </div>
                  <app-etiqueta-estado [estado]="s.estado" />
                </div>
                @if (s.motivo) {<p class="pequeno">{{ 'contactos.motivo_dado' | t: { motivo: s.motivo } }}</p>}
                <p class="pequeno secundario">{{ 'contactos.pedido_el' | t: { fecha: (s.fecha | date: ('formato.dia' | t)) } }}</p>
              </li>
            }
          </ul>
        </app-estado-vista>
      </div>
    </div>
  `,
  styles: `
    h1 { margin: 0 0 0.5rem; }
    h2 { font-size: var(--t-l); margin: 1.5rem 0 0.75rem; }
    .intro { max-width: 60ch; margin: 0 0 1.25rem; }
    .correo { display: grid; grid-template-columns: 13rem 1fr; gap: 1.25rem; align-items: start; }
    .contenido { max-width: 40rem; }
    app-aviso { display: block; margin-bottom: 1rem; }
    .formulario { display: grid; gap: 0.75rem; background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1rem 1.25rem; }
    .formulario h2 { margin: 0; }
    .formulario div { display: grid; gap: 0.375rem; }
    .formulario button { justify-self: start; }
    label { font-weight: 500; }
    textarea { font: inherit; }
    .lista { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.75rem; }
    .lista li { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 0.75rem 1rem; display: grid; gap: 0.25rem; }
    .lista p { margin: 0; }
    .fila { display: flex; justify-content: space-between; gap: 1rem; align-items: start; }
    .email { font-weight: 700; overflow-wrap: anywhere; }
    @media (max-width: 48rem) { .correo { grid-template-columns: 1fr; } }
  `,
})
export class ContactosCorreo {
  private readonly http = inject(HttpClient);
  protected readonly correo = inject(CorreoServicio);

  protected readonly solicitudes = signal<SolicitudContacto[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly errores = new Errores();
  protected email = '';
  protected nombre = '';
  protected motivo = '';

  constructor() {
    this.correo.refrescar();   // el permiso de escribir fuera viene en el estado del correo
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      this.solicitudes.set(await firstValueFrom(this.http.get<SolicitudContacto[]>('/api/correo/contactos/solicitudes')));
    } catch (e) {
      this.error.set(mensajeDeError(e, t('contactos.error.cargar')));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async pedir(): Promise<void> {
    this.errorAccion.set(null);
    this.hecho.set(null);
    const email = this.email.trim();
    const interno = email.toLowerCase().endsWith('@amason.com') ? t('lista_confianza.alta.e.interno') : null;
    if (!this.errores.comprobar({ email: revisar(email, obligatorio, correo) ?? interno, motivo: revisar(this.motivo, obligatorio) })) return;
    this.ocupado.set(true);
    try {
      await firstValueFrom(this.http.post('/api/correo/contactos/solicitudes', { email, nombre: this.nombre.trim() || null, motivo: this.motivo.trim() }));
      this.hecho.set(t('contactos.pedido', { email }));
      this.email = '';
      this.nombre = '';
      this.motivo = '';
      await this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
