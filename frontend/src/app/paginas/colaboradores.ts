import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { FacturasEmpresa, PuntoAlta } from '../core/modelos';
import { SesionServicio } from '../core/sesion';
import { T, t } from '../core/textos';
import { numero, obligatorio, revisar } from '../core/validar';
import { CampoError, Errores } from '../ui/error-campo';
import { Aviso } from '../ui/aviso';
import { Confirmacion } from '../ui/confirmacion';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Solicitudes } from '../ui/solicitudes';

/** Facturas de la empresa colaboradora, con lo que se le cobrará junto si tiene cobro acumulado, y sus solicitudes. */
@Component({
  selector: 'app-empresa-facturas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, RouterLink, EstadoVista, EtiquetaEstado, Solicitudes, T],
  template: `
    <a routerLink="/cuenta" class="volver">{{ 'empresa.volver' | t }}</a>
    <h1>{{ 'empresa.titulo' | t }}</h1>

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <section class="resumen" aria-labelledby="titulo-cobro">
          <h2 id="titulo-cobro">{{ 'empresa.cobro' | t }}</h2>
          @if (d.modalidad === 'acumulado' && d.proximoCobro) {
            <p class="cifra">{{ d.pendiente | currency: 'EUR' }}</p>
            <p>{{ 'empresa.cobro.acumulado' | t: { dia: d.diaCobro, fecha: (d.proximoCobro | date: 'dd/MM/yyyy') } }}</p>
          } @else {
            <p class="cifra">{{ d.pendiente | currency: 'EUR' }}</p>
            <p>{{ 'empresa.cobro.inmediato' | t }}</p>
          }
        </section>

        <section aria-labelledby="titulo-facturas">
          <h2 id="titulo-facturas">{{ 'empresa.facturas' | t }}</h2>
          @if (d.facturas.length === 0) {
            <p class="vacio">{{ 'empresa.facturas.vacio' | t }}</p>
          } @else {
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'empresa.facturas' | t }}</caption>
                <thead>
                  <tr>
                    <th scope="col">{{ 'empresa.col.numero' | t }}</th><th scope="col">{{ 'punto.col.fecha' | t }}</th>
                    <th scope="col">{{ 'empresa.col.total' | t }}</th><th scope="col">{{ 'empresa.col.pagado' | t }}</th>
                    <th scope="col">{{ 'empresa.col.vence' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (f of d.facturas; track f.id) {
                    <tr>
                      <td>{{ f.numero }}</td>
                      <td>{{ f.fecha | date: 'dd/MM/yyyy' }}</td>
                      <td>{{ f.total | currency: 'EUR' }}</td>
                      <td>{{ f.pagado | currency: 'EUR' }}</td>
                      <td>{{ f.vencimiento ? (f.vencimiento | date: 'dd/MM/yyyy') : '-' }}</td>
                      <td><app-etiqueta-estado [estado]="f.estado" /></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      }
    </app-estado-vista>

    <app-solicitudes class="separado" [etiquetas]="['presupuesto', 'incidencia', 'cambio_datos', 'otro']" />
  `,
  styles: `
    :host { display: grid; gap: 1.5rem; }
    h1, h2, p { margin: 0; }
    h2 { font-size: var(--t-l); margin-bottom: 0.5rem; }
    .volver { justify-self: start; }
    .resumen { padding: 1.25rem; border-radius: var(--radio-panel); background: var(--verde-oscuro); color: var(--blanco); display: grid; gap: 0.25rem; }
    .resumen h2 { color: var(--blanco); }
    .cifra { font-size: 2.25rem; font-weight: 800; color: var(--lima); }
    .vacio { padding: 1.25rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .separado { display: block; padding-top: 1rem; border-top: 1px solid var(--borde); }
  `,
})
export class EmpresaFacturas {
  private readonly http = inject(HttpClient);
  protected readonly datos = signal<FacturasEmpresa | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<FacturasEmpresa>('/api/empresa/facturas').subscribe({
      next: (d) => {
        this.datos.set(d);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }
}

/** Logística aprueba o rechaza las solicitudes de los puntos de recogida. La API comprueba el permiso de puntos. */
@Component({
  selector: 'app-alta-puntos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, CampoError, EstadoVista, EtiquetaEstado, T],
  template: `
    <div class="cabecera">
      <div>
        <h1>{{ 'altas.titulo' | t }}</h1>
        <p class="secundario">{{ 'altas.entrada' | t }}</p>
      </div>
      <div class="campo">
        <label for="filtro-estado">{{ 'comun.estado' | t }}</label>
        <select id="filtro-estado" [ngModel]="estado()" (ngModelChange)="estado.set($event); cargar()">
          <option value="pendiente">{{ 'estado.pendiente' | t }}</option>
          <option value="aprobada">{{ 'estado.aprobada' | t }}</option>
          <option value="rechazada">{{ 'estado.rechazada' | t }}</option>
          <option value="">{{ 'altas.todos' | t }}</option>
        </select>
      </div>
    </div>

    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="puntos().length === 0" [textoVacio]="'altas.vacio' | t" (reintentar)="cargar()">
      <ul class="lista">
        @for (p of puntos(); track p.id) {
          <li class="punto" [attr.aria-labelledby]="'punto-' + p.id">
            <div class="punto__cabecera">
              <h2 [id]="'punto-' + p.id">{{ p.nombre }}</h2>
              <app-etiqueta-estado [estado]="p.estado" />
            </div>
            <dl class="datos">
              <dt>{{ 'altas.cif' | t }}</dt><dd>{{ p.cif }}</dd>
              <dt>{{ 'altas.direccion' | t }}</dt><dd>{{ p.direccion }}, {{ p.codigoPostal }} {{ p.ciudad }}</dd>
              <dt>{{ 'altas.contacto' | t }}</dt><dd>{{ p.email }}@if (p.telefono) {, {{ p.telefono }}}</dd>
              @if (p.horario) { <dt>{{ 'altas.horario' | t }}</dt><dd>{{ p.horario }}</dd> }
              <dt>{{ 'altas.solicitud' | t }}</dt><dd>{{ p.fechaSolicitud | date: 'dd/MM/yyyy' }}</dd>
              @if (p.aprobadoPor) { <dt>{{ 'altas.aprobado_por' | t }}</dt><dd>{{ p.aprobadoPor }}, {{ p.fechaAprobacion | date: 'dd/MM/yyyy' }}</dd> }
              @if (p.estado === 'aprobada') {
                <dt>{{ 'altas.comision' | t }}</dt><dd>{{ p.propio ? ('altas.propio' | t) : (p.porcentajeComision ?? 0) + ' %' }}</dd>
                <dt>{{ 'altas.mapa' | t }}</dt><dd>{{ (p.enMapa ? 'altas.mapa.si' : 'altas.mapa.no') | t }}</dd>
              }
            </dl>
            @if (puedeEditar() && p.estado !== 'aprobada') {
              <form class="acciones" (ngSubmit)="aprobar(p, comision.value)">
                <div class="campo" [hidden]="p.propio">
                  <label [for]="'comision-' + p.id">{{ 'altas.comision' | t }} (%)</label>
                  <input #comision [id]="'comision-' + p.id" type="number" min="0" max="100" step="0.5" [value]="p.porcentajeComision ?? 10" [campoError]="'comision-' + p.id" [errores]="errores" />
                </div>
                <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'altas.aprobar' | t }}</button>
                @if (p.estado === 'pendiente') {
                  <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="rechazar(p)">{{ 'altas.rechazar' | t }}</button>
                }
              </form>
            }
          </li>
        }
      </ul>
    </app-estado-vista>
  `,
  styles: `
    :host { display: grid; gap: 1.25rem; }
    h1, h2, p { margin: 0; }
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 1rem; }
    .campo { display: grid; gap: 0.25rem; }
    .campo label { font-weight: 500; }
    .lista { list-style: none; margin: 0; padding: 0; display: grid; gap: 1rem; }
    .punto { display: grid; gap: 0.75rem; padding: 1rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); }
    .punto__cabecera { display: flex; justify-content: space-between; gap: 0.75rem; align-items: center; }
    .punto__cabecera h2 { font-size: var(--t-l); }
    .datos { display: grid; grid-template-columns: max-content 1fr; gap: 0.25rem 1rem; margin: 0; }
    .datos dt { font-weight: 700; color: var(--texto-secundario); }
    .datos dd { margin: 0; }
    .acciones { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; }
    .acciones .campo { width: 9rem; }
  `,
})
export class AltaPuntos {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);

  protected readonly estado = signal('pendiente');
  protected readonly puntos = signal<PuntoAlta[]>([]);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly errores = new Errores();
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly puedeEditar = () => this.sesion.tienePermiso('puntos', 'editar');

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    const params: Record<string, string> = this.estado() ? { estado: this.estado() } : {};
    this.http.get<PuntoAlta[]>('/api/logistica/puntos', { params }).subscribe({
      next: (p) => {
        this.puntos.set(p);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected async aprobar(p: PuntoAlta, comision: string): Promise<void> {
    const porcentaje = p.propio ? null : Number(comision);
    if (!this.errores.comprobar({ ['comision-' + p.id]: p.propio ? null : revisar(comision, obligatorio, numero({ min: 0, max: 100, decimales: 2 })) })) return;
    const si = await this.confirmacion.preguntar({
      titulo: t('altas.aprobar.titulo', { nombre: p.nombre }),
      mensaje: t('altas.aprobar.mensaje'),
      confirmar: t('altas.aprobar'),
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/puntos/${p.id}/aprobar`, { porcentajeComision: porcentaje })), t('altas.aprobado', { nombre: p.nombre }));
  }

  protected async rechazar(p: PuntoAlta): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('altas.rechazar.titulo', { nombre: p.nombre }),
      mensaje: t('altas.rechazar.mensaje'),
      confirmar: t('altas.rechazar'),
      peligro: true,
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/puntos/${p.id}/rechazar`, null)), t('altas.rechazado', { nombre: p.nombre }));
  }

  private async accion(hacer: () => Promise<unknown>, exito: string): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      this.hecho.set(exito);
      this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
