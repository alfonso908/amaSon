import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { SesionServicio } from '../core/sesion';
import { T, t } from '../core/textos';
import { codigoPostal, maximo, obligatorio, revisar, telefono } from '../core/validar';
import { Aviso } from './aviso';
import { CampoError, Errores } from './error-campo';

interface MisDatos {
  tipo: string;
  nombre: string;
  apellidos: string | null;
  nifCif: string;
  email: string;
  telefono: string | null;
  direccion: string | null;
  ciudad: string | null;
  codigoPostal: string | null;
}

/** Mi cuenta del cliente: su teléfono y su dirección, y el botón para corregirlos (también el nombre). El NIF y el correo no cambian. */
@Component({
  selector: 'app-mis-datos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, CampoError, T],
  template: `
    @if (datos(); as d) {
      <section aria-labelledby="titulo-mis-datos">
        @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
        @if (error()) { <app-aviso tipo="error">{{ error() }}</app-aviso> }
        @if (editando()) {
          <h2 id="titulo-mis-datos">{{ 'admin.editar' | t }}: {{ 'perfil.titulo' | t }}</h2>
          <form class="rejilla" (ngSubmit)="guardar()">
            <div class="campo">
              <label for="mis-nombre">{{ (empresa() ? 'registro.razon_social' : 'perfil.nombre') | t }}</label>
              <input id="mis-nombre" name="nombre" [(ngModel)]="ficha.nombre" maxlength="100" [attr.autocomplete]="empresa() ? 'organization' : 'given-name'" campoError="misNombre" [errores]="errores" />
            </div>
            @if (!empresa()) {
              <div class="campo">
                <label for="mis-apellidos">{{ 'registro.apellidos' | t }}</label>
                <input id="mis-apellidos" name="apellidos" [(ngModel)]="ficha.apellidos" maxlength="150" autocomplete="family-name" campoError="misApellidos" [errores]="errores" />
              </div>
            }
            <div class="campo">
              <label for="mis-telefono">{{ 'admin.campo.telefono' | t }}</label>
              <input id="mis-telefono" name="telefono" type="tel" [(ngModel)]="ficha.telefono" maxlength="20" autocomplete="tel" campoError="misTelefono" [errores]="errores" />
            </div>
            <div class="campo ancho">
              <label for="mis-direccion">{{ 'altas.direccion' | t }}</label>
              <input id="mis-direccion" name="direccion" [(ngModel)]="ficha.direccion" maxlength="255" autocomplete="street-address" aria-describedby="mis-direccion-ayuda" campoError="misDireccion" [errores]="errores" />
              <span id="mis-direccion-ayuda" class="pequeno secundario">{{ 'registro.direccion.ayuda' | t }}</span>
            </div>
            <div class="campo">
              <label for="mis-cp">{{ 'campo.codigo_postal' | t }}</label>
              <input id="mis-cp" name="codigoPostal" [(ngModel)]="ficha.codigoPostal" inputmode="numeric" maxlength="5" autocomplete="postal-code" campoError="misCp" [errores]="errores" />
            </div>
            <div class="campo">
              <label for="mis-ciudad">{{ 'campo.ciudad' | t }}</label>
              <input id="mis-ciudad" name="ciudad" [(ngModel)]="ficha.ciudad" maxlength="100" autocomplete="address-level2" campoError="misCiudad" [errores]="errores" />
            </div>
            <div class="botones ancho">
              <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.guardar' | t }}</button>
              <button type="button" class="boton" [disabled]="ocupado()" (click)="editando.set(false)">{{ 'oficina.documentos.cancelar' | t }}</button>
            </div>
          </form>
        } @else {
          <h2 id="titulo-mis-datos" class="solo-lectores">{{ 'perfil.titulo' | t }}</h2>
          <dl class="datos">
            <div><dt>{{ (empresa() ? 'campo.cif' : 'registro.dni') | t }}</dt><dd>{{ d.nifCif }}</dd></div>
            <div><dt>{{ 'admin.campo.telefono' | t }}</dt><dd>{{ d.telefono ?? '-' }}</dd></div>
            <div><dt>{{ 'altas.direccion' | t }}</dt><dd>{{ d.direccion ? d.direccion + ', ' + d.codigoPostal + ' ' + d.ciudad : '-' }}</dd></div>
          </dl>
          <button type="button" class="boton editar" (click)="editar(d)">{{ 'admin.editar' | t }}</button>
        }
      </section>
    }
  `,
  styles: `
    section { display: grid; gap: 1rem; }
    h2 { font-size: var(--t-l); margin: 0; }
    .datos { display: grid; gap: 1rem 1.5rem; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); margin: 0; }
    .datos div { min-width: 0; }
    .datos dt { font-size: var(--t-s); color: var(--texto-secundario); }
    .datos dd { margin: 0; font-weight: 500; overflow-wrap: anywhere; }
    .editar { justify-self: start; }
    .rejilla { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0.75rem; align-items: start; }
    .campo { display: grid; gap: 0.25rem; }
    .campo label { font-weight: 500; }
    .campo input { width: 100%; }
    .ancho { grid-column: 1 / -1; }
    .botones { display: flex; flex-wrap: wrap; gap: 0.75rem; }
  `,
})
export class MisDatosCliente {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);

  protected readonly datos = signal<MisDatos | null>(null);
  protected readonly editando = signal(false);
  protected readonly ocupado = signal(false);
  protected readonly hecho = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly errores = new Errores();
  protected ficha = { nombre: '', apellidos: '', telefono: '', direccion: '', ciudad: '', codigoPostal: '' };
  protected readonly empresa = () => this.datos()?.tipo === 'empresa';

  constructor() {
    this.http.get<MisDatos>('/api/cuenta/datos').subscribe({
      next: (d) => this.datos.set(d),
      error: (e) => this.error.set(mensajeDeError(e)),
    });
  }

  protected editar(d: MisDatos): void {
    this.errores.limpiar();
    this.hecho.set(null);
    this.error.set(null);
    this.ficha = {
      nombre: d.nombre,
      apellidos: d.apellidos ?? '',
      telefono: d.telefono ?? '',
      direccion: d.direccion ?? '',
      ciudad: d.ciudad ?? '',
      codigoPostal: d.codigoPostal ?? '',
    };
    this.editando.set(true);
  }

  protected async guardar(): Promise<void> {
    const f = this.ficha;
    const bien = this.errores.comprobar({
      misNombre: revisar(f.nombre, obligatorio, maximo(100)),
      misApellidos: this.empresa() ? null : revisar(f.apellidos, obligatorio, maximo(150)),
      misTelefono: revisar(f.telefono, telefono),
      misDireccion: revisar(f.direccion, obligatorio, maximo(255)),
      misCp: revisar(f.codigoPostal, obligatorio, codigoPostal),
      misCiudad: revisar(f.ciudad, obligatorio, maximo(100)),
    });
    if (!bien) return;
    this.ocupado.set(true);
    this.error.set(null);
    try {
      const d = await firstValueFrom(this.http.put<MisDatos>('/api/cuenta/datos', f));
      this.datos.set(d);
      this.editando.set(false);
      this.hecho.set(t('admin.guardado', { nombre: [d.nombre, d.apellidos].filter(Boolean).join(' ') }));
      // El nombre del menú y de «Hola, …» sale del perfil de la sesión
      void this.sesion.actualizarPerfil().catch(() => undefined);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
