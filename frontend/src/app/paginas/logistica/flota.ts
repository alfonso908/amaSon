import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { codigoPostal, maximo, numero, obligatorio, revisar } from '../../core/validar';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { CampoError, Errores } from '../../ui/error-campo';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { ESTILOS_OFICINA, PantallaOficina } from '../admin/comun';

interface BaseFlota {
  id: number;
  nombre: string;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  activa: boolean;
  enMapa: boolean;
  vehiculos: number;
  rutas: number;
}
interface VehiculoFlota {
  id: number;
  matricula: string;
  tipo: string;
  capacidadKg: number;
  kilometros: number;
  estado: string;
  idBase: number | null;
  base: string | null;
  rutas: number;
  proximaRuta: string | null;
}

/** Bases y vehículos: altas, cambios y bajas. Las reglas (matrícula repetida, base con vehículos…) las decide la API. */
@Component({
  selector: 'app-flota',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, FormsModule, Aviso, CampoError, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'flota.titulo' | t }}</h1>
    <p class="intro">{{ 'flota.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <app-estado-vista [cargando]="cargando() && !datos()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <section aria-labelledby="t-bases">
          <div class="cabecera-ficha">
            <h2 id="t-bases">{{ 'flota.bases' | t }}</h2>
            @if (puedeEditar()) { <button type="button" class="boton boton--oscuro" (click)="abrirBase()">{{ 'flota.base.nueva' | t }}</button> }
          </div>
          @if (base(); as b) {
            <form class="panel formulario" (ngSubmit)="guardarBase()" [attr.aria-label]="(b.id ? 'flota.base.editar' : 'flota.base.nueva') | t">
              <div><label for="b-nombre">{{ 'oficina.empleados.nombre' | t }}</label><input id="b-nombre" name="nombre" maxlength="100" [(ngModel)]="b.nombre" campoError="nombre" [errores]="errores" /></div>
              <div><label for="b-dir">{{ 'altas.direccion' | t }}</label><input id="b-dir" name="direccion" maxlength="255" autocomplete="street-address" [(ngModel)]="b.direccion" campoError="direccion" [errores]="errores" /></div>
              <div><label for="b-ciudad">{{ 'campo.ciudad' | t }}</label><input id="b-ciudad" name="ciudad" maxlength="100" [(ngModel)]="b.ciudad" campoError="ciudad" [errores]="errores" /></div>
              <div><label for="b-cp">{{ 'campo.codigo_postal' | t }}</label><input id="b-cp" name="cp" maxlength="5" inputmode="numeric" [(ngModel)]="b.codigoPostal" campoError="codigoPostal" [errores]="errores" /></div>
              <label class="casilla"><input type="checkbox" name="activa" [(ngModel)]="b.activa" /> {{ 'flota.base.activa' | t }}</label>
              <div class="acciones">
                <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'admin.guardar') | t }}</button>
                <button type="button" class="boton" [disabled]="ocupado()" (click)="base.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
              </div>
            </form>
          }
          <div class="tabla-contenedor">
            <table class="tabla tabla--tarjetas">
              <caption class="solo-lectores">{{ 'flota.bases' | t }}</caption>
              <thead>
                <tr>
                  <th scope="col">{{ 'oficina.empleados.nombre' | t }}</th><th scope="col">{{ 'altas.direccion' | t }}</th>
                  <th scope="col">{{ 'mapa_logistica.vehiculos' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th>
                  @if (puedeEditar()) { <th scope="col">{{ 'oficina.acciones' | t }}</th> }
                </tr>
              </thead>
              <tbody>
                @for (b of d.bases; track b.id) {
                  <tr>
                    <td>{{ b.nombre }}</td>
                    <td [attr.data-etiqueta]="'altas.direccion' | t">{{ b.direccion }}, {{ b.codigoPostal }} {{ b.ciudad }}@if (!b.enMapa) { <br /><span class="pequeno">{{ 'flota.base.sin_mapa' | t }}</span> }</td>
                    <td [attr.data-etiqueta]="'mapa_logistica.vehiculos' | t">{{ b.vehiculos }}</td>
                    <td><app-etiqueta-estado [estado]="b.activa ? 'activo' : 'baja'" /></td>
                    @if (puedeEditar()) {
                      <td><div class="acciones">
                        <button type="button" class="boton" [attr.aria-label]="('admin.editar' | t) + ' ' + b.nombre" (click)="abrirBase(b)">{{ 'admin.editar' | t }}</button>
                        <button type="button" class="boton boton--peligro" [disabled]="ocupado()" [attr.aria-label]="('oficina.documentos.eliminar' | t) + ' ' + b.nombre" (click)="borrar('bases', b.id, b.nombre)">{{ 'oficina.documentos.eliminar' | t }}</button>
                      </div></td>
                    }
                  </tr>
                } @empty { <tr><td colspan="5">{{ 'flota.bases.vacio' | t }}</td></tr> }
              </tbody>
            </table>
          </div>
        </section>

        <section aria-labelledby="t-vehiculos">
          <div class="cabecera-ficha">
            <h2 id="t-vehiculos">{{ 'mapa_logistica.vehiculos' | t }}</h2>
            @if (puedeEditar()) { <button type="button" class="boton boton--oscuro" (click)="abrirVehiculo()">{{ 'flota.vehiculo.nuevo' | t }}</button> }
          </div>
          @if (vehiculo(); as v) {
            <form class="panel formulario" (ngSubmit)="guardarVehiculo()" [attr.aria-label]="(v.id ? 'flota.vehiculo.editar' : 'flota.vehiculo.nuevo') | t">
              <div><label for="v-mat">{{ 'mapa_logistica.col.matricula' | t }}</label><input id="v-mat" name="matricula" maxlength="10" autocapitalize="characters" autocomplete="off" placeholder="1234BCD" [(ngModel)]="v.matricula" campoError="matricula" [errores]="errores" /></div>
              <div><label for="v-tipo">{{ 'flota.tipo' | t }}</label>
                <select id="v-tipo" name="tipo" [(ngModel)]="v.tipo" campoError="tipo" [errores]="errores">
                  @for (x of tiposDe(v.tipoActual); track x) { <option [value]="x">{{ 'flota.tipo.' + x | t }}</option> }
                </select></div>
              <div><label for="v-base">{{ 'flota.base' | t }}</label>
                <select id="v-base" name="base" [(ngModel)]="v.idBase" campoError="idBase" [errores]="errores">
                  @for (b of d.bases; track b.id) { @if (b.activa || b.id === v.idBase) { <option [ngValue]="b.id">{{ b.nombre }}</option> } }
                </select></div>
              <div><label for="v-carga">{{ 'flota.carga' | t }}</label><input id="v-carga" name="carga" type="number" min="1" max="10000" inputmode="decimal" [(ngModel)]="v.capacidadKg" campoError="capacidadKg" [errores]="errores" /></div>
              <div><label for="v-km">{{ 'flota.kilometros' | t }}</label><input id="v-km" name="km" type="number" min="0" step="1" inputmode="numeric" [(ngModel)]="v.kilometros" campoError="kilometros" [errores]="errores" /></div>
              @if (v.id) { <label class="casilla"><input type="checkbox" name="baja" [(ngModel)]="v.deBaja" /> {{ 'flota.vehiculo.baja' | t }}</label> }
              <div class="acciones">
                <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'admin.guardar') | t }}</button>
                <button type="button" class="boton" [disabled]="ocupado()" (click)="vehiculo.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
              </div>
            </form>
          }
          <div class="tabla-contenedor">
            <table class="tabla tabla--tarjetas">
              <caption class="solo-lectores">{{ 'mapa_logistica.vehiculos' | t }}</caption>
              <thead>
                <tr>
                  <th scope="col">{{ 'mapa_logistica.col.matricula' | t }}</th><th scope="col">{{ 'flota.tipo' | t }}</th><th scope="col">{{ 'flota.base' | t }}</th>
                  <th scope="col">{{ 'flota.carga' | t }}</th><th scope="col">{{ 'flota.proxima' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th>
                  @if (puedeEditar()) { <th scope="col">{{ 'oficina.acciones' | t }}</th> }
                </tr>
              </thead>
              <tbody>
                @for (v of d.vehiculos; track v.id) {
                  <tr>
                    <td>{{ v.matricula }}</td>
                    <td [attr.data-etiqueta]="'flota.tipo' | t">{{ 'flota.tipo.' + v.tipo | t }}</td>
                    <td [attr.data-etiqueta]="'flota.base' | t">{{ v.base ?? ('flota.sin_base' | t) }}</td>
                    <td [attr.data-etiqueta]="'flota.carga' | t">{{ v.capacidadKg | number: '1.0-2' }}</td>
                    <td [attr.data-etiqueta]="'flota.proxima' | t">{{ v.proximaRuta ? (v.proximaRuta | date: 'dd/MM/yyyy') : ('flota.sin_ruta' | t) }}</td>
                    <td><app-etiqueta-estado [estado]="v.estado" /></td>
                    @if (puedeEditar()) {
                      <td><div class="acciones">
                        <button type="button" class="boton" [attr.aria-label]="('admin.editar' | t) + ' ' + v.matricula" (click)="abrirVehiculo(v)">{{ 'admin.editar' | t }}</button>
                        <button type="button" class="boton boton--peligro" [disabled]="ocupado()" [attr.aria-label]="('oficina.documentos.eliminar' | t) + ' ' + v.matricula" (click)="borrar('vehiculos', v.id, v.matricula)">{{ 'oficina.documentos.eliminar' | t }}</button>
                      </div></td>
                    }
                  </tr>
                } @empty { <tr><td colspan="7">{{ 'flota.vehiculos.vacio' | t }}</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    section + section { margin-top: 2rem; }
    h2 { margin: 0; }
    .formulario { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0.75rem 1rem; align-items: start; }
    .formulario > div:not(.acciones) { display: grid; gap: 0.375rem; }
    .formulario .acciones { grid-column: 1 / -1; }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; }
  `,
})
export class Flota extends PantallaOficina<{ bases: BaseFlota[]; vehiculos: VehiculoFlota[] }> {
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly errores = new Errores();
  protected readonly base = signal<{ id: number | null; nombre: string; direccion: string; ciudad: string; codigoPostal: string; activa: boolean } | null>(null);
  protected readonly vehiculo = signal<{
    id: number | null; tipoActual: string | null; matricula: string; tipo: string; capacidadKg: number | null; kilometros: number | null; idBase: number | null; deBaja: boolean;
  } | null>(null);

  constructor() {
    super();
    this.cargar();
  }

  protected url(): string {
    return '/api/logistica/flota';
  }
  protected puedeEditar(): boolean {
    return this.sesion.tienePermiso('vehiculos', 'editar');
  }
  /** Solo se dan de alta furgonetas y monovolúmenes; los camiones y motos que ya había conservan su tipo. */
  protected tiposDe(actual: string | null): string[] {
    return [...new Set(['furgoneta', 'monovolumen', ...(actual ? [actual] : [])])];
  }

  protected abrirBase(b?: BaseFlota): void {
    this.errores.limpiar();
    this.vehiculo.set(null);
    this.base.set(b ? { ...b } : { id: null, nombre: '', direccion: '', ciudad: '', codigoPostal: '', activa: true });
    this.alPrimerCampo('b-nombre');
  }

  protected abrirVehiculo(v?: VehiculoFlota): void {
    this.errores.limpiar();
    this.base.set(null);
    this.vehiculo.set(v ? { ...v, tipoActual: v.tipo, deBaja: v.estado === 'baja' }
      : { id: null, tipoActual: null, matricula: '', tipo: 'furgoneta', capacidadKg: null, kilometros: 0, idBase: this.datos()?.bases.find((b) => b.activa)?.id ?? null, deBaja: false });
    this.alPrimerCampo('v-mat');
  }

  /** El formulario se abre encima de la tabla: en el móvil quedaría fuera de la vista. */
  private alPrimerCampo(id: string): void {
    setTimeout(() => document.getElementById(id)?.focus());
  }

  protected async guardarBase(): Promise<void> {
    const b = this.base()!;
    if (!this.errores.comprobar({
      nombre: revisar(b.nombre, obligatorio, maximo(100)), direccion: revisar(b.direccion, obligatorio, maximo(255)),
      ciudad: revisar(b.ciudad, obligatorio, maximo(100)), codigoPostal: revisar(b.codigoPostal, obligatorio, codigoPostal),
    })) return;
    if (await this.guardar('bases', b.id, b, b.nombre)) this.base.set(null);
  }

  protected async guardarVehiculo(): Promise<void> {
    const v = this.vehiculo()!;
    if (!this.errores.comprobar({
      matricula: revisar(v.matricula, obligatorio), tipo: revisar(v.tipo, obligatorio), idBase: revisar(v.idBase, obligatorio),
      capacidadKg: revisar(v.capacidadKg, obligatorio, numero({ min: 1, max: 10000, decimales: 2 })),
      kilometros: revisar(v.kilometros, obligatorio, numero({ min: 0, max: 2000000 })),
    })) return;
    if (await this.guardar('vehiculos', v.id, v, v.matricula)) this.vehiculo.set(null);
  }

  private guardar(que: 'bases' | 'vehiculos', id: number | null, cuerpo: object, nombre: string): Promise<boolean> {
    const url = `/api/logistica/flota/${que}`;
    return this.accion(() => firstValueFrom(id ? this.http.put(`${url}/${id}`, cuerpo) : this.http.post(url, cuerpo)), t('admin.guardado', { nombre }));
  }

  protected async borrar(que: 'bases' | 'vehiculos', id: number, nombre: string): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('flota.borrar.titulo', { nombre }), mensaje: t('flota.borrar.mensaje'), confirmar: t('oficina.documentos.eliminar'), peligro: true,
    });
    if (si) await this.accion(() => firstValueFrom(this.http.delete(`/api/logistica/flota/${que}/${id}`)), t('flota.borrado', { nombre }));
  }
}
