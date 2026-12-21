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
import { codigoPostal, iban, maximo, numero, obligatorio, revisar, telefono } from '../core/validar';
import { CampoError, Errores } from '../ui/error-campo';
import { Aviso } from '../ui/aviso';
import { Confirmacion } from '../ui/confirmacion';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Solicitudes } from '../ui/solicitudes';

/** Facturas de la empresa colaboradora, con lo que se le cobrará junto si tiene cobro acumulado, y sus solicitudes. */
@Component({
  selector: 'app-empresa-facturas',
  host: { class: 'contenedor' },
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, Aviso, CampoError, EstadoVista, EtiquetaEstado, Solicitudes, T],
  template: `
    <a routerLink="/cuenta" class="volver">{{ 'empresa.volver' | t }}</a>
    <h1>{{ 'empresa.titulo' | t }}</h1>

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <details>
          <summary>Clave API de seguimiento</summary>
          <p>Generar una clave invalida la anterior. Copia la nueva antes de salir de esta página.</p>
          <button class="boton" (click)="credencial(true)">Generar clave</button>
          <button class="boton" (click)="credencial(false)">Revocar clave</button>
          @if (estadoClave()) { <p role="status" style="overflow-wrap:anywhere">{{ estadoClave() }}</p> }
        </details>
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

        @if (d.modalidad === 'acumulado') {
          <section class="banco" aria-labelledby="titulo-banco">
            <h2 id="titulo-banco">{{ 'empresa.banco' | t }}</h2>
            @if (hecho(); as h) { <app-aviso tipo="exito">{{ h }}</app-aviso> }
            @if (errorBanco(); as e) { <app-aviso tipo="error">{{ e }}</app-aviso> }
            @if (d.domiciliacion; as b) {
              <p>{{ 'empresa.banco.activa' | t: { iban: b.iban, fecha: (b.desde | date: 'dd/MM/yyyy') } }}</p>
              <button type="button" class="boton" [disabled]="guardando()" (click)="quitarBanco()">{{ 'empresa.banco.quitar' | t }}</button>
            } @else {
              <p>{{ 'empresa.banco.texto' | t }}</p>
              <form (ngSubmit)="guardarBanco()" novalidate>
                <div class="campo">
                  <label for="b-iban">{{ 'empresa.banco.iban' | t }}</label>
                  <input id="b-iban" name="iban" autocomplete="off" maxlength="42" [(ngModel)]="iban" campoError="iban" [errores]="errores" />
                </div>
                <label class="autorizo"><input type="checkbox" name="autorizo" [(ngModel)]="autorizo" campoError="autorizo" [errores]="errores" />
                  <span>{{ 'empresa.banco.autorizo' | t }}</span></label>
                <button type="submit" class="boton boton--oscuro" [disabled]="guardando()">{{ 'empresa.banco.guardar' | t }}</button>
              </form>
            }
          </section>
        }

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
    :host { padding-block: 2rem 3rem; }
    :host, app-estado-vista { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; }
    h1, h2, p { margin: 0; }
    h2 { font-size: var(--t-l); margin-bottom: 0.5rem; }
    .volver { justify-self: start; }
    .resumen { padding: 1.25rem; border-radius: var(--radio-panel); background: var(--verde-oscuro); color: var(--blanco); display: grid; gap: 0.25rem; }
    .resumen h2 { color: var(--blanco); }
    .cifra { font-size: 2.25rem; font-weight: 800; color: var(--lima); }
    .banco, .banco form { display: grid; gap: 0.75rem; justify-items: start; }
    .banco p, .autorizo { max-width: 65ch; }
    .campo { display: grid; gap: 0.25rem; width: min(100%, 24rem); }
    .campo label { font-weight: 500; }
    .autorizo { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; min-height: 2.75rem; }
    .autorizo span { flex: 1 1 14rem; }
    .autorizo ::ng-deep .error-campo { order: 1; flex-basis: 100%; }
    .vacio { padding: 1.25rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .separado { display: block; padding-top: 1rem; border-top: 1px solid var(--borde); }
  `,
})
export class EmpresaFacturas {
  protected estadoClave = signal('');
  protected async credencial(generar: boolean) {
    if (!confirm('¿Invalidar la clave actual de esta empresa?')) return;
    this.estadoClave.set('');
    const url = '/api/empresa/credencial';
    try {
      if (generar) this.estadoClave.set((await firstValueFrom(this.http.post<{clave:string}>(url, {}))).clave);
      else {
        await firstValueFrom(this.http.delete(url));
        this.estadoClave.set('Clave revocada.');
      }
    } catch (e) { this.estadoClave.set(mensajeDeError(e)); }
  }

  private readonly http = inject(HttpClient);
  protected readonly datos = signal<FacturasEmpresa | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly errores = new Errores();
  protected readonly guardando = signal(false);
  protected readonly hecho = signal<string | null>(null);
  protected readonly errorBanco = signal<string | null>(null);
  protected iban = '';
  protected autorizo = false;

  constructor() {
    this.cargar();
  }

  protected async guardarBanco(): Promise<void> {
    if (!this.errores.comprobar({ iban: revisar(this.iban, obligatorio, iban), autorizo: this.autorizo ? null : t('empresa.banco.autorizo.falta') })) return;
    await this.cambiarBanco(() => firstValueFrom(this.http.put('/api/empresa/domiciliacion', { iban: this.iban, autorizo: this.autorizo })), t('empresa.banco.guardada'));
  }

  protected async quitarBanco(): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('empresa.banco.quitar'), mensaje: t('empresa.banco.quitar.mensaje'), confirmar: t('empresa.banco.quitar'), peligro: true,
    });
    if (si) await this.cambiarBanco(() => firstValueFrom(this.http.delete('/api/empresa/domiciliacion')), t('empresa.banco.quitada'));
  }

  private async cambiarBanco(hacer: () => Promise<unknown>, exito: string): Promise<void> {
    this.guardando.set(true);
    this.errorBanco.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      this.iban = '';
      this.autorizo = false;
      this.hecho.set(exito);
      this.cargar();
    } catch (e) {
      this.errorBanco.set(mensajeDeError(e));
    } finally {
      this.guardando.set(false);
    }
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

/** Datos de un punto que logística puede corregir desde su ficha. */
interface FichaPunto {
  nombre: string;
  telefono: string;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  horario: string;
  comision: string;
}

/** Logística aprueba, rechaza y corrige los puntos de recogida. La API comprueba el permiso de puntos. */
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
              <p>{{ 'flota.servicios' | t }} · {{ p.servicios.length }} · Entregados {{ p.entregados }} · Recogidos {{ p.recogidos }}</p>
              @for (s of p.servicios; track s.codigo) {
                <p>#{{ s.codigo }} {{ s.nombre }}
                  @if (puedeEditar()) { <button class="boton" (click)="servicio(p, s.codigo, s.nombre)">{{ 'admin.editar' | t }}</button> }
                  @if (puedeBorrar()) { <button class="boton" (click)="quitar(p,s.codigo)">{{ 'flota.eliminar' | t }}</button> }
                </p>
              }
              @if (puedeEditar() && p.activo) { <button class="boton" (click)="servicio(p)">Añadir servicio</button> }
              @if (puedeBorrar() && p.estado === 'aprobada' && p.activo) {
                <button class="boton" [disabled]="ocupado()" (click)="baja(p)">Dar de baja</button>
              }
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
            @if (editando() === p.id) {
              <form class="edicion" (ngSubmit)="guardar(p)" [attr.aria-label]="('admin.editar' | t) + ' ' + p.nombre">
                <div class="campo campo--ancho">
                  <label [for]="'nombre-' + p.id">{{ 'registro.nombre_comercio' | t }}</label>
                  <input [id]="'nombre-' + p.id" name="nombre" [(ngModel)]="ficha.nombre" maxlength="150" autocomplete="organization" [campoError]="'nombre'" [errores]="errores" />
                </div>
                <div class="campo campo--ancho">
                  <label [for]="'direccion-' + p.id">{{ 'altas.direccion' | t }}</label>
                  <input [id]="'direccion-' + p.id" name="direccion" [(ngModel)]="ficha.direccion" maxlength="255" autocomplete="street-address" [campoError]="'direccion'" [errores]="errores" />
                </div>
                <div class="campo">
                  <label [for]="'cp-' + p.id">{{ 'campo.codigo_postal' | t }}</label>
                  <input [id]="'cp-' + p.id" name="codigoPostal" [(ngModel)]="ficha.codigoPostal" inputmode="numeric" maxlength="5" autocomplete="postal-code" [campoError]="'codigoPostal'" [errores]="errores" />
                </div>
                <div class="campo">
                  <label [for]="'ciudad-' + p.id">{{ 'campo.ciudad' | t }}</label>
                  <input [id]="'ciudad-' + p.id" name="ciudad" [(ngModel)]="ficha.ciudad" maxlength="100" autocomplete="address-level2" [campoError]="'ciudad'" [errores]="errores" />
                </div>
                <div class="campo">
                  <label [for]="'telefono-' + p.id">{{ 'admin.campo.telefono' | t }}</label>
                  <input [id]="'telefono-' + p.id" name="telefono" type="tel" [(ngModel)]="ficha.telefono" maxlength="20" autocomplete="tel" [campoError]="'telefono'" [errores]="errores" />
                </div>
                <div class="campo">
                  <label [for]="'horario-' + p.id">{{ 'registro.horario' | t }}</label>
                  <input [id]="'horario-' + p.id" name="horario" [(ngModel)]="ficha.horario" maxlength="100" [placeholder]="'registro.horario.ayuda' | t" [campoError]="'horario'" [errores]="errores" />
                </div>
                @if (p.estado === 'aprobada' && !p.propio) {
                  <div class="campo">
                    <label [for]="'comision-editar-' + p.id">{{ 'altas.comision' | t }} (%)</label>
                    <input [id]="'comision-editar-' + p.id" name="comision" type="number" min="0" max="100" step="0.5" [(ngModel)]="ficha.comision" [campoError]="'comisionEditar'" [errores]="errores" />
                  </div>
                }
                <div class="edicion__botones">
                  <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.guardar' | t }}</button>
                  <button type="button" class="boton" [disabled]="ocupado()" (click)="cancelarEdicion()">{{ 'oficina.documentos.cancelar' | t }}</button>
                </div>
              </form>
            } @else if (puedeEditar()) {
              <div class="acciones">
                <button type="button" class="boton" [disabled]="ocupado()" (click)="editar(p)">{{ 'admin.editar' | t }}<span class="solo-lectores"> {{ p.nombre }}</span></button>
              </div>
            }
            @if (puedeEditar() && p.estado !== 'aprobada' && editando() !== p.id) {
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
    .edicion { display: grid; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); gap: 0.75rem; align-items: end; padding-top: 0.75rem; border-top: 1px solid var(--borde); }
    .edicion input { width: 100%; }
    .campo--ancho { grid-column: 1 / -1; }
    .edicion__botones { grid-column: 1 / -1; display: flex; flex-wrap: wrap; gap: 0.75rem; }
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
  protected readonly editando = signal<number | null>(null);
  protected ficha: FichaPunto = { nombre: '', telefono: '', direccion: '', ciudad: '', codigoPostal: '', horario: '', comision: '' };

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

  protected baja(p: PuntoAlta) {
    if (confirm('¿Dar de baja ' + p.nombre + '?')) void this.accion(() => firstValueFrom(this.http.delete('/api/logistica/puntos/'+p.id)), 'Punto dado de baja.');
  }
  protected puedeBorrar = () => this.sesion.tienePermiso('puntos', 'total');
  protected servicio(p: PuntoAlta, codigo?: number, anterior = '') {
    const nombre = prompt('Nombre del servicio', anterior)?.trim();
    if (!nombre) return;
    const url = '/api/logistica/puntos/' + p.id + '/servicios';
    void this.accion(() => firstValueFrom(codigo ? this.http.put(url+'/'+codigo,{nombre}) : this.http.post(url,{nombre})), 'Servicio guardado.');
  }
  protected quitar(p: PuntoAlta, codigo: number) {
    if (confirm('¿Eliminar el servicio ' + codigo + '?')) void this.accion(() => firstValueFrom(this.http.delete('/api/logistica/puntos/'+p.id+'/servicios/'+codigo)), 'Servicio eliminado.');
  }

  protected editar(p: PuntoAlta): void {
    this.errores.limpiar();
    this.ficha = {
      nombre: p.nombre,
      telefono: p.telefono ?? '',
      direccion: p.direccion,
      ciudad: p.ciudad,
      codigoPostal: p.codigoPostal,
      horario: p.horario ?? '',
      comision: String(p.porcentajeComision ?? 0),
    };
    this.editando.set(p.id);
  }

  protected cancelarEdicion(): void {
    this.errores.limpiar();
    this.editando.set(null);
  }

  /** Guarda los cambios. Si la dirección nueva no se encuentra en el mapa, se guarda igual y se avisa. */
  protected async guardar(p: PuntoAlta): Promise<void> {
    const f = this.ficha;
    const conComision = p.estado === 'aprobada' && !p.propio;
    const bien = this.errores.comprobar({
      nombre: revisar(f.nombre, obligatorio, maximo(150)),
      direccion: revisar(f.direccion, obligatorio, maximo(255)),
      codigoPostal: revisar(f.codigoPostal, obligatorio, codigoPostal),
      ciudad: revisar(f.ciudad, obligatorio, maximo(100)),
      telefono: revisar(f.telefono, obligatorio, telefono),
      horario: revisar(f.horario, obligatorio, maximo(100)),
      comisionEditar: conComision ? revisar(f.comision, obligatorio, numero({ min: 0, max: 100, decimales: 2 })) : null,
    });
    if (!bien) return;
    const cuerpo = {
      nombreComercial: f.nombre.trim(),
      telefono: f.telefono.trim(),
      direccion: f.direccion.trim(),
      ciudad: f.ciudad.trim(),
      codigoPostal: f.codigoPostal.trim(),
      horario: f.horario.trim(),
      porcentajeComision: conComision ? Number(f.comision) : null,
    };
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.put<{ enMapa: boolean }>(`/api/logistica/puntos/${p.id}`, cuerpo));
      this.editando.set(null);
      if (!r.enMapa) this.errorAccion.set(`${cuerpo.nombreComercial} · ${t('altas.mapa')}: ${t('altas.mapa.no')}`);
    }, t('admin.guardado', { nombre: cuerpo.nombreComercial }));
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
