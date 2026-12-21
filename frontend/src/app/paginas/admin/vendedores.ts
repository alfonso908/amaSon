import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { obligatorio, revisar } from '../../core/validar';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { CampoError, Errores } from '../../ui/error-campo';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { ESTILOS_OFICINA, PantallaOficina } from './comun';

interface VendedorFicha {
  id: number;
  nombre: string;
  cif: string;
  email: string;
  telefono: string | null;
  /** Null si solo es una cuenta de empresa por aprobar, sin solicitud para vender. */
  descripcion: string | null;
  direccion: string;
  estado: 'pendiente' | 'aprobada' | 'rechazada';
  fechaSolicitud: string;
  fechaRevision: string | null;
  revisadoPor: string | null;
  motivoRechazo: string | null;
  vinculada: string | null;
  productos: number;
}

/** Empresas recién registradas y las que piden vender en la tienda: la oficina las aprueba o las rechaza. La API comprueba el permiso de empresas. */
@Component({
  selector: 'app-vendedores',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, Aviso, CampoError, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'vendedores.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'vendedores.entrada_todas' | t }}</p>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <div class="barra">
      <div><label for="filtro-estado">{{ 'comun.estado' | t }}</label>
        <select id="filtro-estado" [(ngModel)]="estado" (ngModelChange)="cargar()">
          @for (e of ['pendiente', 'aprobada', 'rechazada']; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
          <option value="">{{ 'altas.todos' | t }}</option>
        </select></div>
    </div>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.length" [textoVacio]="'vendedores.vacio' | t" (reintentar)="cargar()">
      <ul class="lista">
        @for (v of datos(); track v.id) {
          <li class="panel">
            <div class="cabecera-ficha"><h2>{{ v.nombre }}</h2><app-etiqueta-estado [estado]="v.estado" /></div>
            <p class="texto">{{ v.descripcion ?? ('vendedores.solo_cuenta' | t) }}</p>
            <dl class="datos">
              <div><dt>{{ 'altas.cif' | t }}</dt><dd>{{ v.cif }}</dd></div>
              <div><dt>{{ 'altas.contacto' | t }}</dt><dd>{{ v.email }}@if (v.telefono) {, {{ v.telefono }}}</dd></div>
              <div><dt>{{ (v.descripcion === null ? 'altas.direccion' : 'vendedores.almacen') | t }}</dt><dd>{{ v.direccion }}</dd></div>
              <div><dt>{{ 'altas.solicitud' | t }}</dt><dd>{{ v.fechaSolicitud | date: 'dd/MM/yyyy' }}</dd></div>
              @if (v.revisadoPor) {<div><dt>{{ 'vendedores.revisado' | t }}</dt><dd>{{ v.revisadoPor }}, {{ v.fechaRevision | date: 'dd/MM/yyyy' }}</dd></div>}
              @if (v.estado === 'aprobada') {<div><dt>{{ 'vendedores.productos' | t }}</dt><dd>{{ v.productos }}</dd></div>}
              @if (v.motivoRechazo) {<div><dt>{{ 'vendedores.motivo' | t }}</dt><dd>{{ v.motivoRechazo }}</dd></div>}
            </dl>
            @if (puedeEditar && v.estado !== 'aprobada') {
              @if (v.vinculada) {<app-aviso tipo="alerta">{{ 'vendedores.vinculada' | t: { empresa: v.vinculada } }}</app-aviso>}
              @if (rechazando() === v.id) {
                <form class="rechazo" (ngSubmit)="rechazar(v)">
                  <label [for]="'motivo-' + v.id">{{ 'vendedores.motivo' | t }}</label>
                  <input [id]="'motivo-' + v.id" name="motivo" maxlength="255" autocomplete="off" [(ngModel)]="motivo" campoError="motivo" [errores]="errores" />
                  <span class="pequeno secundario">{{ 'vendedores.motivo.ayuda' | t }}</span>
                  <div class="acciones">
                    <button type="submit" class="boton boton--peligro" [disabled]="ocupado()">{{ 'altas.rechazar' | t }}</button>
                    <button type="button" class="boton boton--texto" (click)="rechazando.set(null)">{{ 'vender.cerrar' | t }}</button>
                  </div>
                </form>
              } @else {
                <div class="acciones">
                  <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="aprobar(v)">{{ 'altas.aprobar' | t }}<span class="solo-lectores"> {{ v.nombre }}</span></button>
                  @if (v.estado === 'pendiente' && v.descripcion !== null) {
                    <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="empezarRechazo(v)">{{ 'altas.rechazar' | t }}<span class="solo-lectores"> {{ v.nombre }}</span></button>
                  }
                </div>
              }
            }
          </li>
        }
      </ul>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    .lista { list-style: none; margin: 0; padding: 0; }
    .panel h2 { margin: 0; }
    .texto { white-space: pre-line; margin: 0 0 1rem; max-width: 65ch; overflow-wrap: anywhere; }
    .acciones, .rechazo { margin-top: 1rem; }
    .rechazo { display: grid; gap: 0.375rem; max-width: 40rem; }
    .panel app-aviso { margin: 1rem 0 0; }
  `,
})
export class Vendedores extends PantallaOficina<VendedorFicha[]> {
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('empresas', 'editar');
  protected readonly rechazando = signal<number | null>(null);
  protected readonly errores = new Errores();
  protected estado = 'pendiente';
  protected motivo = '';

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/vendedores';
  }

  protected override parametros(): Record<string, string> {
    return { estado: this.estado };
  }

  protected async aprobar(v: VendedorFicha): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('altas.aprobar.titulo', { nombre: v.nombre }),
      mensaje: t(v.descripcion === null ? 'vendedores.aprobar_cuenta.mensaje' : 'vendedores.aprobar.mensaje'),
      detalles: v.vinculada ? [t('vendedores.vinculada', { empresa: v.vinculada })] : undefined,
      confirmar: t('altas.aprobar'),
      peligro: !!v.vinculada,
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post(`/api/admin/vendedores/${v.id}/aprobar`, null)), t(v.descripcion === null ? 'vendedores.cuenta_aprobada' : 'vendedores.aprobada', { nombre: v.nombre }));
  }

  protected empezarRechazo(v: VendedorFicha): void {
    this.motivo = '';
    this.errores.limpiar();
    this.rechazando.set(v.id);
  }

  protected async rechazar(v: VendedorFicha): Promise<void> {
    if (!this.errores.comprobar({ motivo: revisar(this.motivo, obligatorio) })) return;
    if (await this.accion(() => firstValueFrom(this.http.post(`/api/admin/vendedores/${v.id}/rechazar`, { motivo: this.motivo.trim() })), t('vendedores.rechazada', { nombre: v.nombre })))
      this.rechazando.set(null);
  }
}
