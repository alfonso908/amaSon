import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { SesionServicio } from '../core/sesion';
import { T, t } from '../core/textos';
import { Aviso } from '../ui/aviso';
import { Confirmacion } from '../ui/confirmacion';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Creado, ESTILOS_OFICINA, PantallaOficina, Paginador } from './admin/comun';

/** Descarga con la sesión puesta: un enlace normal no llevaría el token. */
async function descargar(http: HttpClient, url: string, nombre: string): Promise<void> {
  const blob = await firstValueFrom(http.get(url, { responseType: 'blob' }));
  const enlace = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = enlace;
  a.download = nombre;
  a.click();
  setTimeout(() => URL.revokeObjectURL(enlace), 1000);
}

// ---------------------------------------------------------------------------------------------------------------
// Documentos
// ---------------------------------------------------------------------------------------------------------------

interface DocumentoVista {
  id: number;
  nombre: string;
  tipo: string;
  idDepartamento: number;
  departamento: string;
  subidoPor: string;
  fecha: string;
  version: number;
  eliminado: boolean;
}
interface DocumentosDe {
  documentos: DocumentoVista[];
  departamentos: { id: number; nombre: string }[];
  veTodos: boolean;
}
interface Historial {
  versiones: { version: number; subidoPor: string; fecha: string; comentario: string | null }[];
  accesos: { fecha: string; usuario: string | null; accion: string; resultado: string }[];
}

const TIPOS_DOCUMENTO = ['otro', 'factura', 'albaran', 'reclamacion'];

@Component({
  selector: 'app-documentos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'oficina.documentos.titulo' | t }}</h1>
    <p class="intro">{{ (datos()?.veTodos ? 'oficina.documentos.intro_todos' : 'oficina.documentos.intro') | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    @if (puede('editar')) {
      <form class="panel" (ngSubmit)="subir(ficheroNuevo)">
        <h2>{{ 'oficina.documentos.subir' | t }}</h2>
        <div class="barra">
          <div><label for="doc-nombre">{{ 'oficina.documentos.nombre' | t }}</label><input id="doc-nombre" name="nombre" [(ngModel)]="nuevo.nombre" maxlength="150" required /></div>
          <div>
            <label for="doc-tipo">{{ 'oficina.documentos.tipo' | t }}</label>
            <select id="doc-tipo" name="tipo" [(ngModel)]="nuevo.tipo">
              @for (tp of tipos; track tp) { <option [value]="tp">{{ 'oficina.documentos.tipo.' + tp | t }}</option> }
            </select>
          </div>
          @if (datos()?.veTodos) {
            <div>
              <label for="doc-dep">{{ 'oficina.documentos.departamento' | t }}</label>
              <select id="doc-dep" name="departamento" [(ngModel)]="nuevo.departamento">
                @for (d of datos()?.departamentos ?? []; track d.id) { <option [ngValue]="d.id">{{ d.nombre }}</option> }
              </select>
            </div>
          }
          <div><label for="doc-fichero">{{ 'oficina.documentos.fichero' | t }}</label><input #ficheroNuevo id="doc-fichero" type="file" /></div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.documentos.subir' | t }}</button>
        </div>
      </form>
    }

    <div class="barra">
      <div>
        <label for="filtro-dep">{{ 'oficina.documentos.departamento' | t }}</label>
        <select id="filtro-dep" [(ngModel)]="filtro.departamento" (ngModelChange)="cargar()">
          <option [ngValue]="null">{{ 'oficina.todos' | t }}</option>
          @for (d of datos()?.departamentos ?? []; track d.id) { <option [ngValue]="d.id">{{ d.nombre }}</option> }
        </select>
      </div>
      <div><label for="filtro-buscar">{{ 'oficina.buscar' | t }}</label><input id="filtro-buscar" type="search" [(ngModel)]="filtro.buscar" (keyup.enter)="cargar()" /></div>
      <label class="casilla"><input type="checkbox" [(ngModel)]="filtro.eliminados" (ngModelChange)="cargar()" /> {{ 'oficina.documentos.ver_eliminados' | t }}</label>
      <button type="button" class="boton" (click)="cargar()">{{ 'oficina.buscar' | t }}</button>
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="(datos()?.documentos?.length ?? 0) === 0" [textoVacio]="'oficina.documentos.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'oficina.documentos.titulo' | t }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'oficina.documentos.nombre' | t }}</th><th scope="col">{{ 'oficina.documentos.tipo' | t }}</th>
              <th scope="col">{{ 'oficina.documentos.departamento' | t }}</th><th scope="col">{{ 'oficina.documentos.version' | t }}</th>
              <th scope="col">{{ 'oficina.documentos.subido' | t }}</th><th scope="col">{{ 'oficina.acciones' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (d of datos()?.documentos ?? []; track d.id) {
              <tr>
                <td>{{ d.nombre }} @if (d.eliminado) { <app-etiqueta-estado estado="eliminado" /> }</td>
                <td>{{ 'oficina.documentos.tipo.' + d.tipo | t }}</td>
                <td>{{ d.departamento }}</td>
                <td class="num">{{ d.version }}</td>
                <td>{{ d.subidoPor }}, {{ d.fecha | date: 'dd/MM/yyyy HH:mm' }}</td>
                <td>
                  <div class="acciones">
                    <button type="button" class="boton" (click)="bajar(d)">{{ 'oficina.descargar' | t }}</button>
                    <button type="button" class="boton" [attr.aria-expanded]="abierto() === d.id" (click)="verHistorial(d)">{{ 'oficina.documentos.historial' | t }}</button>
                    @if (puede('editar') && !d.eliminado) {
                      <label class="boton boton--fichero">
                        {{ 'oficina.documentos.nueva_version' | t }}
                        <input type="file" class="solo-lectores" (change)="nuevaVersion(d, $event)" />
                      </label>
                    }
                    @if (puede('total')) {
                      <button type="button" class="boton" [class.boton--peligro]="!d.eliminado" (click)="eliminar(d)">
                        {{ (d.eliminado ? 'oficina.documentos.recuperar' : 'oficina.documentos.eliminar') | t }}
                      </button>
                    }
                  </div>
                </td>
              </tr>
              @if (abierto() === d.id) {
                <tr>
                  <td colspan="6">
                    @if (historial(); as h) {
                      <div class="historial">
                        <section>
                          <h3>{{ 'oficina.documentos.versiones' | t }}</h3>
                          <ul>
                            @for (v of h.versiones; track v.version) {
                              <li>
                                <button type="button" class="boton boton--texto" (click)="bajar(d, v.version)">{{ 'oficina.documentos.version_n' | t: { n: v.version } }}</button>
                                {{ v.subidoPor }}, {{ v.fecha | date: 'dd/MM/yyyy HH:mm' }}
                              </li>
                            }
                          </ul>
                        </section>
                        <section>
                          <h3>{{ 'oficina.documentos.accesos' | t }}</h3>
                          @if (h.accesos.length === 0) { <p>{{ 'oficina.documentos.sin_accesos' | t }}</p> }
                          <ul>
                            @for (a of h.accesos; track $index) {
                              <li>{{ a.fecha | date: 'dd/MM/yyyy HH:mm' }}: {{ a.usuario ?? ('oficina.sistema' | t) }}, {{ a.accion }} <app-etiqueta-estado [estado]="a.resultado" /></li>
                            }
                          </ul>
                        </section>
                      </div>
                    } @else {
                      <p role="status">{{ 'comun.cargando' | t }}</p>
                    }
                  </td>
                </tr>
              }
            }
          </tbody>
        </table>
      </div>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-weight: 400; }
    .boton--fichero { cursor: pointer; }
    .boton--fichero:focus-within { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .historial { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: 1rem; }
    .historial h3 { font-size: var(--t-m); margin: 0 0 0.5rem; }
    .historial ul { margin: 0; padding-left: 1.25rem; display: grid; gap: 0.25rem; }
  `,
})
export class Documentos extends PantallaOficina<DocumentosDe> {
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly tipos = TIPOS_DOCUMENTO;
  protected readonly abierto = signal<number | null>(null);
  protected readonly historial = signal<Historial | null>(null);
  protected filtro = { departamento: null as number | null, buscar: '', eliminados: false };
  protected nuevo = { nombre: '', tipo: 'otro', departamento: null as number | null };

  constructor() {
    super();
    this.cargar();
  }

  protected url(): string {
    return '/api/documentos';
  }
  protected override parametros() {
    return { departamento: this.filtro.departamento ?? '', buscar: this.filtro.buscar, eliminados: this.filtro.eliminados };
  }

  protected puede(nivel: 'editar' | 'total'): boolean {
    return this.sesion.tienePermiso('documentos', nivel);
  }

  protected async subir(campo: HTMLInputElement): Promise<void> {
    const fichero = campo.files?.[0];
    if (!this.nuevo.nombre.trim() || !fichero) return this.errorAccion.set(t('oficina.documentos.falta'));
    const datos = new FormData();
    datos.set('nombre', this.nuevo.nombre);
    datos.set('tipo', this.nuevo.tipo);
    if (this.nuevo.departamento) datos.set('departamento', String(this.nuevo.departamento));
    datos.set('fichero', fichero);
    if (await this.accion(() => firstValueFrom(this.http.post<Creado>('/api/documentos', datos)), t('oficina.documentos.subido_ok', { nombre: this.nuevo.nombre }))) {
      this.nuevo = { nombre: '', tipo: 'otro', departamento: null };
      campo.value = '';
    }
  }

  protected async nuevaVersion(d: DocumentoVista, evento: Event): Promise<void> {
    const campo = evento.target as HTMLInputElement;
    const fichero = campo.files?.[0];
    if (!fichero) return;
    const datos = new FormData();
    datos.set('fichero', fichero);
    await this.accion(() => firstValueFrom(this.http.post(`/api/documentos/${d.id}/version`, datos)), t('oficina.documentos.version_ok', { nombre: d.nombre }));
    campo.value = '';
    if (this.abierto() === d.id) await this.leerHistorial(d.id);
  }

  protected async eliminar(d: DocumentoVista): Promise<void> {
    if (!d.eliminado) {
      const si = await this.confirmacion.preguntar({
        titulo: t('oficina.documentos.eliminar.titulo', { nombre: d.nombre }),
        mensaje: t('oficina.documentos.eliminar.mensaje'),
        confirmar: t('oficina.documentos.eliminar'),
        peligro: true,
      });
      if (!si) return;
    }
    await this.accion(
      () => firstValueFrom(this.http.put(`/api/documentos/${d.id}/eliminado`, { eliminado: !d.eliminado })),
      t(d.eliminado ? 'oficina.documentos.recuperado_ok' : 'oficina.documentos.eliminado_ok', { nombre: d.nombre }),
    );
  }

  protected async bajar(d: DocumentoVista, version?: number): Promise<void> {
    this.errorAccion.set(null);
    try {
      await descargar(this.http, `/api/documentos/${d.id}/fichero${version ? '?version=' + version : ''}`, d.nombre);
      if (this.abierto() === d.id) await this.leerHistorial(d.id);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async verHistorial(d: DocumentoVista): Promise<void> {
    if (this.abierto() === d.id) return this.abierto.set(null);
    this.abierto.set(d.id);
    await this.leerHistorial(d.id);
  }

  private async leerHistorial(id: number): Promise<void> {
    this.historial.set(null);
    try {
      const [versiones, accesos] = await Promise.all([
        firstValueFrom(this.http.get<Historial['versiones']>(`/api/documentos/${id}/versiones`)),
        firstValueFrom(this.http.get<Historial['accesos']>(`/api/documentos/${id}/accesos`)),
      ]);
      this.historial.set({ versiones, accesos });
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      this.abierto.set(null);
    }
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Informes
// ---------------------------------------------------------------------------------------------------------------

interface InformeVista {
  id: number;
  tipo: 'historial_pedidos' | 'historial_ventas';
  desde: string;
  hasta: string;
  numeroPedidos: number;
  totalVentas: number;
  generadoPor: string;
  fecha: string;
}
interface InformeDetalle {
  informe: InformeVista;
  filas: { clave: string; fecha: string | null; cliente: string | null; estado: string | null; importe: number }[];
}

@Component({
  selector: 'app-informes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, CurrencyPipe, Aviso, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'oficina.informes.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.informes.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    @if (puedeGenerar()) {
      <form class="panel" (ngSubmit)="generar()">
        <h2>{{ 'oficina.informes.nuevo' | t }}</h2>
        <div class="barra">
          <div>
            <label for="inf-tipo">{{ 'oficina.informes.tipo' | t }}</label>
            <select id="inf-tipo" name="tipo" [(ngModel)]="nuevo.tipo">
              <option value="historial_pedidos">{{ 'oficina.informes.tipo.historial_pedidos' | t }}</option>
              <option value="historial_ventas">{{ 'oficina.informes.tipo.historial_ventas' | t }}</option>
            </select>
          </div>
          <div><label for="inf-desde">{{ 'oficina.desde' | t }}</label><input id="inf-desde" name="desde" type="date" [(ngModel)]="nuevo.desde" required /></div>
          <div><label for="inf-hasta">{{ 'oficina.hasta' | t }}</label><input id="inf-hasta" name="hasta" type="date" [(ngModel)]="nuevo.hasta" required /></div>
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.informes.generar' | t }}</button>
        </div>
      </form>
    }

    @if (detalle(); as d) {
      <section class="panel" aria-labelledby="titulo-detalle">
        <div class="cabecera-ficha">
          <h2 id="titulo-detalle">{{ 'oficina.informes.tipo.' + d.informe.tipo | t }}: {{ d.informe.desde | date: 'dd/MM/yyyy' }} - {{ d.informe.hasta | date: 'dd/MM/yyyy' }}</h2>
          <div class="acciones">
            <button type="button" class="boton boton--oscuro" (click)="csv(d.informe)">{{ 'oficina.informes.csv' | t }}</button>
            <button type="button" class="boton boton--texto" (click)="detalle.set(null)">{{ 'reparto.cerrar' | t }}</button>
          </div>
        </div>
        <p>{{ 'oficina.informes.resumen' | t: { n: d.informe.numeroPedidos, total: (d.informe.totalVentas | currency: 'EUR') } }}</p>
        @if (d.filas.length === 0) {
          <p>{{ 'oficina.informes.sin_filas' | t }}</p>
        } @else {
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">{{ 'oficina.informes.tipo.' + d.informe.tipo | t }}</caption>
              <thead>
                @if (d.informe.tipo === 'historial_pedidos') {
                  <tr><th scope="col">{{ 'oficina.informes.pedido' | t }}</th><th scope="col">{{ 'punto.col.fecha' | t }}</th><th scope="col">{{ 'oficina.informes.cliente' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th><th scope="col" class="num">{{ 'empresa.col.total' | t }}</th></tr>
                } @else {
                  <tr><th scope="col">{{ 'oficina.informes.producto' | t }}</th><th scope="col" class="num">{{ 'punto.col.importe' | t }}</th></tr>
                }
              </thead>
              <tbody>
                @for (f of d.filas; track f.clave) {
                  <tr>
                    <td>{{ f.clave }}</td>
                    @if (d.informe.tipo === 'historial_pedidos') {
                      <td>{{ f.fecha }}</td><td>{{ f.cliente }}</td><td><app-etiqueta-estado [estado]="f.estado ?? ''" /></td>
                    }
                    <td class="num">{{ f.importe | currency: 'EUR' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="(datos()?.length ?? 0) === 0" [textoVacio]="'oficina.informes.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'oficina.informes.guardados' | t }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'oficina.informes.tipo' | t }}</th><th scope="col">{{ 'oficina.informes.periodo' | t }}</th>
              <th scope="col" class="num">{{ 'oficina.informes.pedidos' | t }}</th><th scope="col" class="num">{{ 'empresa.col.total' | t }}</th>
              <th scope="col">{{ 'oficina.informes.generado' | t }}</th><th scope="col">{{ 'oficina.acciones' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (i of datos() ?? []; track i.id) {
              <tr>
                <td>{{ 'oficina.informes.tipo.' + i.tipo | t }}</td>
                <td>{{ i.desde | date: 'dd/MM/yyyy' }} - {{ i.hasta | date: 'dd/MM/yyyy' }}</td>
                <td class="num">{{ i.numeroPedidos }}</td>
                <td class="num">{{ i.totalVentas | currency: 'EUR' }}</td>
                <td>{{ i.generadoPor }}, {{ i.fecha | date: 'dd/MM/yyyy HH:mm' }}</td>
                <td>
                  <div class="acciones">
                    <button type="button" class="boton" (click)="ver(i.id)">{{ 'oficina.ver' | t }}</button>
                    <button type="button" class="boton" (click)="csv(i)">{{ 'oficina.informes.csv' | t }}</button>
                  </div>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA,
})
export class Informes extends PantallaOficina<InformeVista[]> {
  private readonly sesion = inject(SesionServicio);
  protected readonly detalle = signal<InformeDetalle | null>(null);
  protected nuevo = { tipo: 'historial_pedidos', desde: '', hasta: '' };

  constructor() {
    super();
    const hoy = new Date();
    this.nuevo.desde = new Date(hoy.getFullYear(), hoy.getMonth(), 1).toLocaleDateString('sv');
    this.nuevo.hasta = hoy.toLocaleDateString('sv');
    this.cargar();
  }

  protected url(): string {
    return '/api/informes';
  }

  protected puedeGenerar(): boolean {
    return this.sesion.tienePermiso('informes', 'editar');
  }

  protected async generar(): Promise<void> {
    if (!this.nuevo.desde || !this.nuevo.hasta) return this.errorAccion.set(t('oficina.informes.falta'));
    let id = 0;
    const ok = await this.accion(async () => (id = (await firstValueFrom(this.http.post<Creado>('/api/informes', this.nuevo))).id), t('oficina.informes.generado_ok'));
    if (ok) await this.ver(id);
  }

  protected async ver(id: number): Promise<void> {
    this.errorAccion.set(null);
    try {
      this.detalle.set(await firstValueFrom(this.http.get<InformeDetalle>(`/api/informes/${id}`)));
      setTimeout(() => document.getElementById('titulo-detalle')?.scrollIntoView({ block: 'start' }), 0);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async csv(i: InformeVista): Promise<void> {
    this.errorAccion.set(null);
    try {
      await descargar(this.http, `/api/informes/${i.id}/csv`, `${i.tipo}_${i.desde}_${i.hasta}.csv`);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Bandeja de solicitudes
// ---------------------------------------------------------------------------------------------------------------

interface SolicitudBandeja {
  id: number;
  etiqueta: string;
  asunto: string;
  mensaje: string;
  fecha: string;
  estado: string;
  respuesta: string | null;
  fechaRespuesta: string | null;
  de: string;
  rol: string;
  respondidoPor: string | null;
}

@Component({
  selector: 'app-bandeja-solicitudes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'oficina.solicitudes.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.solicitudes.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <div class="barra">
      <div>
        <label for="sol-etiqueta-f">{{ 'reparto.solicitud.tipo' | t }}</label>
        <select id="sol-etiqueta-f" [(ngModel)]="filtro.etiqueta" (ngModelChange)="cargar()">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (e of etiquetas; track e) { <option [value]="e">{{ 'reparto.solicitud.' + e | t }}</option> }
        </select>
      </div>
      <div>
        <label for="sol-estado-f">{{ 'comun.estado' | t }}</label>
        <select id="sol-estado-f" [(ngModel)]="filtro.estado" (ngModelChange)="cargar()">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (e of estados; track e) { <option [value]="e">{{ 'estado.' + e | t }}</option> }
        </select>
      </div>
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="(datos()?.length ?? 0) === 0" [textoVacio]="'oficina.solicitudes.vacio' | t" (reintentar)="cargar()">
      <ul class="lista">
        @for (s of datos() ?? []; track s.id) {
          <li class="panel">
            <div class="cabecera-ficha">
              <h2>{{ s.asunto }}</h2>
              <app-etiqueta-estado [estado]="s.estado" />
            </div>
            <p class="secundario">{{ 'oficina.solicitudes.de' | t: { de: s.de, rol: s.rol } }}. {{ 'reparto.solicitud.' + s.etiqueta | t }}, {{ s.fecha | date: 'dd/MM/yyyy HH:mm' }}</p>
            <p class="texto">{{ s.mensaje }}</p>
            @if (s.respuesta) {
              <div class="respuesta">
                <p class="secundario">{{ 'oficina.solicitudes.respondida_por' | t: { quien: s.respondidoPor ?? '', fecha: (s.fechaRespuesta | date: 'dd/MM/yyyy HH:mm') ?? '' } }}</p>
                <p class="texto">{{ s.respuesta }}</p>
              </div>
            } @else if (puedeEditar()) {
              <form class="responder" (ngSubmit)="responder(s)">
                <label [for]="'resp-' + s.id">{{ 'oficina.solicitudes.respuesta' | t }}</label>
                <textarea [id]="'resp-' + s.id" [name]="'resp-' + s.id" [(ngModel)]="respuestas[s.id]" maxlength="5000"></textarea>
                <div class="acciones">
                  <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.solicitudes.responder' | t }}</button>
                  @if (s.estado === 'enviada') {
                    <button type="button" class="boton" [disabled]="ocupado()" (click)="enCurso(s)">{{ 'oficina.solicitudes.en_curso' | t }}</button>
                  }
                </div>
              </form>
            }
          </li>
        }
      </ul>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    .lista { list-style: none; margin: 0; padding: 0; }
    .lista h2 { margin: 0; }
    .lista p { margin: 0 0 0.5rem; }
    .texto { white-space: pre-line; }
    .respuesta { padding: 0.75rem; background: var(--verde-claro); border-radius: var(--radio-control); }
    .responder { display: grid; gap: 0.5rem; }
  `,
})
export class BandejaSolicitudes extends PantallaOficina<SolicitudBandeja[]> {
  private readonly sesion = inject(SesionServicio);
  protected readonly etiquetas = ['presupuesto', 'cambio_datos', 'incidencia', 'otro'];
  protected readonly estados = ['enviada', 'en_curso', 'respondida'];
  protected filtro = { etiqueta: '', estado: '' };
  protected respuestas: Record<number, string> = {};

  constructor() {
    super();
    this.cargar();
  }

  protected url(): string {
    return '/api/bandeja-solicitudes';
  }
  protected override parametros() {
    return this.filtro;
  }

  protected puedeEditar(): boolean {
    return this.sesion.tienePermiso('solicitudes', 'editar');
  }

  protected enCurso(s: SolicitudBandeja): Promise<boolean> {
    return this.accion(() => firstValueFrom(this.http.post(`/api/bandeja-solicitudes/${s.id}/en-curso`, null)), t('oficina.solicitudes.en_curso_ok', { asunto: s.asunto }));
  }

  protected async responder(s: SolicitudBandeja): Promise<void> {
    const respuesta = this.respuestas[s.id]?.trim();
    if (!respuesta) return this.errorAccion.set(t('oficina.solicitudes.falta'));
    if (await this.accion(() => firstValueFrom(this.http.post(`/api/bandeja-solicitudes/${s.id}/responder`, { respuesta })), t('oficina.solicitudes.respondida_ok', { asunto: s.asunto })))
      delete this.respuestas[s.id];
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Caja negra (solo lectura)
// ---------------------------------------------------------------------------------------------------------------

interface RegistroCajaNegra {
  id: number;
  fecha: string;
  idUsuario: number | null;
  usuario: string | null;
  accion: string;
  tabla: string | null;
  idAfectado: number | null;
  detalle: string | null;
  resultado: string;
}

@Component({
  selector: 'app-caja-negra',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, EstadoVista, EtiquetaEstado, Paginador, T],
  template: `
    <h1>{{ 'oficina.caja.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.caja.intro' | t }}</p>
    <form class="barra" (ngSubmit)="buscar()">
      <div><label for="cn-desde">{{ 'oficina.desde' | t }}</label><input id="cn-desde" name="desde" type="date" [(ngModel)]="filtro.desde" /></div>
      <div><label for="cn-hasta">{{ 'oficina.hasta' | t }}</label><input id="cn-hasta" name="hasta" type="date" [(ngModel)]="filtro.hasta" /></div>
      <div>
        <label for="cn-resultado">{{ 'oficina.caja.resultado' | t }}</label>
        <select id="cn-resultado" name="resultado" [(ngModel)]="filtro.resultado">
          <option value="">{{ 'oficina.todos' | t }}</option>
          <option value="correcto">{{ 'estado.correcto' | t }}</option>
          <option value="error">{{ 'estado.error' | t }}</option>
        </select>
      </div>
      <div><label for="cn-tabla">{{ 'oficina.caja.tabla' | t }}</label><input id="cn-tabla" name="tabla" [(ngModel)]="filtro.tabla" placeholder="documento" /></div>
      <button type="submit" class="boton boton--oscuro">{{ 'oficina.buscar' | t }}</button>
    </form>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="(datos()?.registros?.length ?? 0) === 0" [textoVacio]="'oficina.caja.vacio' | t" (reintentar)="cargar()">
      <p class="secundario">{{ 'oficina.caja.total' | t: { n: datos()?.total ?? 0 } }}</p>
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'oficina.caja.titulo' | t }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'punto.col.fecha' | t }}</th><th scope="col">{{ 'oficina.caja.usuario' | t }}</th>
              <th scope="col">{{ 'oficina.caja.accion' | t }}</th><th scope="col">{{ 'oficina.caja.tabla' | t }}</th>
              <th scope="col">{{ 'oficina.caja.detalle' | t }}</th><th scope="col">{{ 'oficina.caja.resultado' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (r of datos()?.registros ?? []; track r.id) {
              <tr>
                <td>{{ r.fecha | date: 'dd/MM/yyyy HH:mm:ss' }}</td>
                <td>{{ r.usuario ?? ('oficina.sistema' | t) }}</td>
                <td>{{ r.accion }}</td>
                <td>{{ r.tabla }}@if (r.idAfectado !== null) { #{{ r.idAfectado }} }</td>
                <td class="detalle">{{ r.detalle }}</td>
                <td><app-etiqueta-estado [estado]="r.resultado" /></td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <app-paginador [pagina]="pagina" [paginas]="paginas()" (cambiar)="irA($event)" />
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + ` .detalle { max-width: 30rem; overflow-wrap: anywhere; font-size: var(--t-s); }`,
})
export class CajaNegra extends PantallaOficina<{ registros: RegistroCajaNegra[]; total: number }> {
  protected filtro = { desde: '', hasta: '', resultado: '', tabla: '' };
  protected pagina = 1;
  private readonly tamano = 50;

  constructor() {
    super();
    this.cargar();
  }

  protected url(): string {
    return '/api/caja-negra';
  }
  protected override parametros() {
    return { ...this.filtro, pagina: this.pagina, tamano: this.tamano };
  }
  protected paginas(): number {
    return Math.max(1, Math.ceil((this.datos()?.total ?? 0) / this.tamano));
  }
  protected buscar(): void {
    this.pagina = 1;
    this.cargar();
  }
  protected irA(pagina: number): void {
    this.pagina = pagina;
    this.cargar();
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Empleados
// ---------------------------------------------------------------------------------------------------------------

interface EmpleadoVista {
  id: number;
  nombre: string;
  usuario: string | null;
  email: string | null;
  rol: string;
  departamento: string;
  puesto: string | null;
  activo: boolean;
  bloqueado: boolean;
  debeCambiarPassword: boolean;
  ultimoAcceso: string | null;
  permisos: number;
}
interface PermisoEmpleado {
  codigo: string;
  modulo: string;
  descripcion: string | null;
  nivel: string | null;
  plantilla: string | null;
}

/** Estado de la cuenta, siempre con texto. */
@Component({
  selector: 'app-estado-cuenta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [EtiquetaEstado],
  template: `
    <span class="estados">
      <app-etiqueta-estado [estado]="e().activo ? 'activo' : 'inactivo'" />
      @if (e().bloqueado) { <app-etiqueta-estado estado="bloqueado" /> }
      @if (e().debeCambiarPassword) { <app-etiqueta-estado estado="provisional" /> }
    </span>
  `,
  styles: `.estados { display: inline-flex; flex-wrap: wrap; gap: 0.25rem; }`,
})
export class EstadoCuenta {
  readonly e = input.required<EmpleadoVista>();
}

@Component({
  selector: 'app-empleados',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, RouterLink, Aviso, EstadoVista, EstadoCuenta, T],
  template: `
    <h1>{{ 'oficina.empleados.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.empleados.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    @if (puedeEditar()) {
      <details class="panel" [open]="abierto()" (toggle)="abierto.set($any($event.target).open)">
        <summary><h2>{{ 'oficina.empleados.alta' | t }}</h2></summary>
        <form class="alta" (ngSubmit)="crear()">
          <div><label for="emp-nombre">{{ 'oficina.empleados.nombre' | t }}</label><input id="emp-nombre" name="nombre" [(ngModel)]="nuevo.nombre" required autocomplete="off" /></div>
          <div><label for="emp-apellidos">{{ 'oficina.empleados.apellidos' | t }}</label><input id="emp-apellidos" name="apellidos" [(ngModel)]="nuevo.apellidos" autocomplete="off" /></div>
          <div><label for="emp-dni">{{ 'oficina.empleados.dni' | t }}</label><input id="emp-dni" name="dni" [(ngModel)]="nuevo.dni" maxlength="9" autocomplete="off" /></div>
          <div><label for="emp-telefono">{{ 'oficina.empleados.telefono' | t }}</label><input id="emp-telefono" name="telefono" type="tel" [(ngModel)]="nuevo.telefono" autocomplete="off" /></div>
          <div>
            <label for="emp-cuenta">{{ 'oficina.empleados.cuenta' | t }}</label>
            <span class="cuenta"><input id="emp-cuenta" name="cuenta" [(ngModel)]="nuevo.cuenta" required autocomplete="off" aria-describedby="emp-cuenta-ayuda" /><span>&#64;amason.com</span></span>
            <span id="emp-cuenta-ayuda" class="pequeno secundario">{{ 'oficina.empleados.cuenta.ayuda' | t }}</span>
          </div>
          <div><label for="emp-usuario">{{ 'oficina.empleados.usuario' | t }}</label><input id="emp-usuario" name="usuario" [(ngModel)]="nuevo.nombreUsuario" autocomplete="off" /></div>
          <div>
            <label for="emp-rol">{{ 'oficina.empleados.rol' | t }}</label>
            <select id="emp-rol" name="rol" [(ngModel)]="nuevo.idRol" required>
              @for (r of roles(); track r.id) { <option [ngValue]="r.id">{{ r.nombre }} ({{ r.departamento }})</option> }
            </select>
          </div>
          <div><label for="emp-puesto">{{ 'oficina.empleados.puesto' | t }}</label><input id="emp-puesto" name="puesto" [(ngModel)]="nuevo.puesto" autocomplete="off" /></div>
          <div>
            <label for="emp-password">{{ 'oficina.empleados.password' | t }}</label>
            <input id="emp-password" name="password" type="password" [(ngModel)]="nuevo.password" required autocomplete="new-password" aria-describedby="emp-password-ayuda" />
            <span id="emp-password-ayuda" class="pequeno secundario">{{ 'oficina.empleados.password.ayuda' | t }}</span>
          </div>
          <label class="casilla"><input type="checkbox" name="copiar" [(ngModel)]="nuevo.copiarPermisos" /> {{ 'oficina.empleados.copiar' | t }}</label>
          <div class="acciones"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.empleados.crear' | t }}</button></div>
        </form>
      </details>
    }

    <form class="barra" (ngSubmit)="cargar()">
      <div><label for="emp-buscar">{{ 'oficina.buscar' | t }}</label><input id="emp-buscar" name="buscar" type="search" [(ngModel)]="buscar" /></div>
      <button type="submit" class="boton">{{ 'oficina.buscar' | t }}</button>
    </form>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="(datos()?.length ?? 0) === 0" [textoVacio]="'oficina.empleados.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ 'oficina.empleados.titulo' | t }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'oficina.empleados.nombre' | t }}</th><th scope="col">{{ 'oficina.empleados.cuenta' | t }}</th>
              <th scope="col">{{ 'oficina.empleados.rol' | t }}</th><th scope="col">{{ 'oficina.empleados.estado' | t }}</th>
              <th scope="col">{{ 'oficina.empleados.ultimo_acceso' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (e of datos() ?? []; track e.id) {
              <tr>
                <td><a [routerLink]="['/admin/empleados', e.id]">{{ e.nombre }}</a></td>
                <td>{{ e.email }}@if (e.usuario) { ({{ e.usuario }}) }</td>
                <td>{{ e.rol }}, {{ e.departamento }}</td>
                <td><app-estado-cuenta [e]="e" /></td>
                <td>{{ e.ultimoAcceso ? (e.ultimoAcceso | date: 'dd/MM/yyyy HH:mm') : ('oficina.empleados.nunca' | t) }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    summary { cursor: pointer; min-height: 44px; padding: 0.5rem 0; }
    summary h2 { display: inline; margin: 0; }
    .alta { display: grid; grid-template-columns: repeat(auto-fit, minmax(15rem, 1fr)); gap: 0.75rem 1rem; margin-top: 1rem; align-items: start; }
    .alta > div { display: grid; gap: 0.375rem; }
    .cuenta { display: flex; align-items: center; gap: 0.25rem; }
    .cuenta input { flex: 1; min-width: 0; }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-weight: 400; }
  `,
})
export class Empleados extends PantallaOficina<EmpleadoVista[]> {
  private readonly sesion = inject(SesionServicio);
  protected readonly roles = signal<{ id: number; nombre: string; departamento: string }[]>([]);
  protected readonly abierto = signal(false);
  protected buscar = '';
  protected nuevo = this.vacio();

  constructor() {
    super();
    this.cargar();
    this.http.get<{ id: number; nombre: string; departamento: string }[]>('/api/empleados/roles').subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
  }

  protected url(): string {
    return '/api/empleados';
  }
  protected override parametros() {
    return { buscar: this.buscar };
  }
  protected puedeEditar(): boolean {
    return this.sesion.tienePermiso('empleados', 'editar');
  }

  private vacio() {
    return { nombre: '', apellidos: '', dni: '', telefono: '', cuenta: '', nombreUsuario: '', idRol: null as number | null, puesto: '', password: '', copiarPermisos: true };
  }

  protected async crear(): Promise<void> {
    if (!this.nuevo.nombre.trim() || !this.nuevo.cuenta.trim() || !this.nuevo.idRol || !this.nuevo.password) return this.errorAccion.set(t('oficina.empleados.falta'));
    const nombre = this.nuevo.nombre;
    if (await this.accion(() => firstValueFrom(this.http.post<Creado>('/api/empleados', this.nuevo)), t('oficina.empleados.creado_ok', { nombre }))) {
      this.nuevo = this.vacio();
      this.abierto.set(false);
    }
  }
}

@Component({
  selector: 'app-empleado-ficha',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, RouterLink, Aviso, EstadoVista, EstadoCuenta, T],
  template: `
    <a routerLink="/admin/empleados" class="volver">{{ 'oficina.empleados.volver' | t }}</a>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <div class="cabecera-ficha">
          <h1>{{ d.empleado.nombre }} <app-estado-cuenta [e]="d.empleado" /></h1>
        </div>
        <section class="panel" aria-labelledby="titulo-cuenta">
          <h2 id="titulo-cuenta">{{ 'oficina.empleados.cuenta_titulo' | t }}</h2>
          <dl class="datos">
            <div><dt>{{ 'oficina.empleados.cuenta' | t }}</dt><dd>{{ d.empleado.email }}</dd></div>
            <div><dt>{{ 'oficina.empleados.usuario' | t }}</dt><dd>{{ d.empleado.usuario ?? '-' }}</dd></div>
            <div><dt>{{ 'oficina.empleados.rol' | t }}</dt><dd>{{ d.empleado.rol }}, {{ d.empleado.departamento }}</dd></div>
            <div><dt>{{ 'oficina.empleados.puesto' | t }}</dt><dd>{{ d.empleado.puesto ?? '-' }}</dd></div>
            <div><dt>{{ 'oficina.empleados.ultimo_acceso' | t }}</dt><dd>{{ d.empleado.ultimoAcceso ? (d.empleado.ultimoAcceso | date: 'dd/MM/yyyy HH:mm') : ('oficina.empleados.nunca' | t) }}</dd></div>
          </dl>
          @if (esYo()) {
            <p class="secundario">{{ 'oficina.empleados.tu_cuenta' | t }}</p>
          } @else {
            <div class="acciones separado">
              @if (puede('total')) {
                <button type="button" class="boton" [class.boton--peligro]="d.empleado.activo" [disabled]="ocupado()" (click)="activar(!d.empleado.activo)">
                  {{ (d.empleado.activo ? 'oficina.empleados.desactivar' : 'oficina.empleados.activar') | t }}
                </button>
              }
              @if (puede('editar') && d.empleado.bloqueado) {
                <button type="button" class="boton" [disabled]="ocupado()" (click)="desbloquear()">{{ 'oficina.empleados.desbloquear' | t }}</button>
              }
            </div>
            @if (puede('editar')) {
              <form class="barra separado" (ngSubmit)="provisional()">
                <div>
                  <label for="ficha-password">{{ 'oficina.empleados.password_nueva' | t }}</label>
                  <input id="ficha-password" name="password" type="password" [(ngModel)]="password" autocomplete="new-password" aria-describedby="ficha-password-ayuda" />
                  <span id="ficha-password-ayuda" class="pequeno secundario">{{ 'oficina.empleados.password.ayuda' | t }}</span>
                </div>
                <button type="submit" class="boton" [disabled]="ocupado()">{{ 'oficina.empleados.poner_password' | t }}</button>
              </form>
            }
          }
        </section>

        <section class="panel" aria-labelledby="titulo-permisos">
          <div class="cabecera-ficha">
            <h2 id="titulo-permisos">{{ 'oficina.empleados.permisos' | t }}</h2>
            @if (puede('editar') && !esYo()) {
              <button type="button" class="boton" [disabled]="ocupado()" (click)="plantilla()">{{ 'oficina.empleados.copiar_plantilla' | t }}</button>
            }
          </div>
          <p class="secundario">{{ 'oficina.empleados.permisos.intro' | t }}</p>
          <form (ngSubmit)="guardarPermisos()">
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'oficina.empleados.permisos' | t }}</caption>
                <thead>
                  <tr><th scope="col">{{ 'oficina.empleados.permiso' | t }}</th><th scope="col">{{ 'oficina.empleados.modulo' | t }}</th><th scope="col">{{ 'oficina.empleados.nivel' | t }}</th><th scope="col">{{ 'oficina.empleados.plantilla' | t }}</th></tr>
                </thead>
                <tbody>
                  @for (p of d.permisos; track p.codigo) {
                    <tr>
                      <th scope="row">{{ p.descripcion ?? p.codigo }}</th>
                      <td>{{ p.modulo }}</td>
                      <td>
                        <label class="solo-lectores" [for]="'nivel-' + p.codigo">{{ 'oficina.empleados.nivel_de' | t: { permiso: p.descripcion ?? p.codigo } }}</label>
                        <select [id]="'nivel-' + p.codigo" [name]="'nivel-' + p.codigo" [(ngModel)]="niveles[p.codigo]" [disabled]="!puede('editar') || esYo()">
                          <option [ngValue]="null">{{ 'oficina.empleados.sin_permiso' | t }}</option>
                          @for (n of nivelesPosibles; track n) { <option [ngValue]="n">{{ 'oficina.empleados.nivel.' + n | t }}</option> }
                        </select>
                      </td>
                      <td>{{ p.plantilla ? ('oficina.empleados.nivel.' + p.plantilla | t) : '-' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (puede('editar') && !esYo()) {
              <div class="acciones separado"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.empleados.guardar_permisos' | t }}</button></div>
            }
          </form>
        </section>
      }
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + ` .separado { margin-top: 1rem; } .cabecera-ficha h2 { margin: 0; } th[scope='row'] { font-weight: 500; text-align: left; }`,
})
export class EmpleadoFicha extends PantallaOficina<{ empleado: EmpleadoVista; permisos: PermisoEmpleado[] }> {
  readonly id = input.required<string>();
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly nivelesPosibles = ['leer', 'editar', 'total'];
  protected niveles: Record<string, string | null> = {};
  protected password = '';

  constructor() {
    super();
    effect(() => void (this.id() && this.cargar()));
  }

  protected url(): string {
    return `/api/empleados/${this.id()}`;
  }

  override async cargar(): Promise<void> {
    await super.cargar();
    this.niveles = Object.fromEntries((this.datos()?.permisos ?? []).map((p) => [p.codigo, p.nivel]));
  }

  protected puede(nivel: 'editar' | 'total'): boolean {
    return this.sesion.tienePermiso('empleados', nivel);
  }
  protected esYo(): boolean {
    return this.sesion.perfil()?.id === Number(this.id());
  }

  protected async activar(activo: boolean): Promise<void> {
    const nombre = this.datos()?.empleado.nombre ?? '';
    if (!activo) {
      const si = await this.confirmacion.preguntar({
        titulo: t('oficina.empleados.desactivar.titulo', { nombre }),
        mensaje: t('oficina.empleados.desactivar.mensaje'),
        confirmar: t('oficina.empleados.desactivar'),
        peligro: true,
      });
      if (!si) return;
    }
    await this.accion(() => firstValueFrom(this.http.put(`/api/empleados/${this.id()}/activo`, { activo })), t(activo ? 'oficina.empleados.activado_ok' : 'oficina.empleados.desactivado_ok', { nombre }));
  }

  protected desbloquear(): Promise<boolean> {
    return this.accion(() => firstValueFrom(this.http.post(`/api/empleados/${this.id()}/desbloquear`, null)), t('oficina.empleados.desbloqueado_ok'));
  }

  protected async provisional(): Promise<void> {
    if (!this.password) return this.errorAccion.set(t('oficina.empleados.falta_password'));
    const si = await this.confirmacion.preguntar({
      titulo: t('oficina.empleados.password.titulo'),
      mensaje: t('oficina.empleados.password.mensaje'),
      confirmar: t('oficina.empleados.poner_password'),
    });
    if (!si) return;
    if (await this.accion(() => firstValueFrom(this.http.post(`/api/empleados/${this.id()}/password`, { password: this.password })), t('oficina.empleados.password_ok')))
      this.password = '';
  }

  protected async plantilla(): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('oficina.empleados.copiar_plantilla'),
      mensaje: t('oficina.empleados.copiar_plantilla.mensaje', { rol: this.datos()?.empleado.rol ?? '' }),
      confirmar: t('oficina.empleados.copiar_plantilla'),
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post(`/api/empleados/${this.id()}/permisos/plantilla`, null)), t('oficina.empleados.permisos_ok'));
  }

  protected guardarPermisos(): Promise<boolean> {
    const permisos = Object.entries(this.niveles).map(([codigo, nivel]) => ({ codigo, nivel }));
    return this.accion(() => firstValueFrom(this.http.put(`/api/empleados/${this.id()}/permisos`, { permisos })), t('oficina.empleados.permisos_ok'));
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Ajustes
// ---------------------------------------------------------------------------------------------------------------

interface Ajustes {
  generales: { clave: string; valor: string; descripcion: string | null; modificadoPor: string | null; fecha: string }[];
  tarifas: { id: number; tipoEnvio: string; tamano: string; pesoMaxKg: number; precio: number; activa: boolean }[];
}

@Component({
  selector: 'app-ajustes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, EstadoVista, T],
  template: `
    <h1>{{ 'oficina.ajustes.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.ajustes.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <section class="panel" aria-labelledby="titulo-tarifas">
          <h2 id="titulo-tarifas">{{ 'oficina.ajustes.tarifas' | t }}</h2>
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">{{ 'oficina.ajustes.tarifas' | t }}</caption>
              <thead>
                <tr><th scope="col">{{ 'oficina.ajustes.envio' | t }}</th><th scope="col">{{ 'oficina.ajustes.peso' | t }}</th><th scope="col">{{ 'oficina.ajustes.precio' | t }}</th><th scope="col">{{ 'oficina.ajustes.activa' | t }}</th><th scope="col">{{ 'oficina.acciones' | t }}</th></tr>
              </thead>
              <tbody>
                @for (tf of tarifas; track tf.id) {
                  <tr>
                    <th scope="row">{{ 'oficina.ajustes.envio.' + tf.tipoEnvio | t }} {{ tf.tamano }}</th>
                    <td><label class="solo-lectores" [for]="'peso-' + tf.id">{{ 'oficina.ajustes.peso' | t }}</label><input [id]="'peso-' + tf.id" type="number" min="0.01" step="0.01" [(ngModel)]="tf.pesoMaxKg" [disabled]="!puedeEditar()" /></td>
                    <td><label class="solo-lectores" [for]="'precio-' + tf.id">{{ 'oficina.ajustes.precio' | t }}</label><input [id]="'precio-' + tf.id" type="number" min="0" step="0.01" [(ngModel)]="tf.precio" [disabled]="!puedeEditar()" /></td>
                    <td><label class="casilla"><input type="checkbox" [(ngModel)]="tf.activa" [disabled]="!puedeEditar()" /> {{ (tf.activa ? 'oficina.ajustes.si' : 'oficina.ajustes.no') | t }}</label></td>
                    <td>@if (puedeEditar()) { <button type="button" class="boton" [disabled]="ocupado()" (click)="guardarTarifa(tf)">{{ 'oficina.guardar' | t }}</button> }</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>

        <section class="panel" aria-labelledby="titulo-generales">
          <h2 id="titulo-generales">{{ 'oficina.ajustes.generales' | t }}</h2>
          <ul class="ajustes">
            @for (a of generales; track a.clave) {
              <li>
                <form class="barra" (ngSubmit)="guardar(a)">
                  <div class="ajuste">
                    <label [for]="'ajuste-' + a.clave">{{ a.descripcion ?? a.clave }}</label>
                    <input [id]="'ajuste-' + a.clave" [name]="a.clave" [(ngModel)]="a.valor" maxlength="255" [disabled]="!puedeEditar()" [attr.aria-describedby]="'ajuste-info-' + a.clave" />
                    <span class="pequeno secundario" [id]="'ajuste-info-' + a.clave">{{ a.clave }}@if (a.modificadoPor) {. {{ 'oficina.ajustes.modificado' | t: { quien: a.modificadoPor, fecha: (a.fecha | date: 'dd/MM/yyyy HH:mm') ?? '' } }} }</span>
                  </div>
                  @if (puedeEditar()) { <button type="submit" class="boton" [disabled]="ocupado()">{{ 'oficina.guardar' | t }}</button> }
                </form>
              </li>
            }
          </ul>
        </section>
      }
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA + `
    .ajustes { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.25rem; }
    .ajustes .barra { margin: 0; padding: 0.5rem 0; border-bottom: 1px solid var(--borde); }
    .ajuste { flex: 1 1 20rem; }
    td input[type='number'] { width: 7rem; }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-weight: 400; }
  `,
})
export class AjustesOficina extends PantallaOficina<Ajustes> {
  private readonly sesion = inject(SesionServicio);
  protected generales: Ajustes['generales'] = [];
  protected tarifas: Ajustes['tarifas'] = [];

  constructor() {
    super();
    this.cargar();
  }

  protected url(): string {
    return '/api/ajustes';
  }
  override async cargar(): Promise<void> {
    await super.cargar();
    // Copias para editar sin tocar lo cargado
    this.generales = (this.datos()?.generales ?? []).map((a) => ({ ...a }));
    this.tarifas = (this.datos()?.tarifas ?? []).map((x) => ({ ...x }));
  }
  protected puedeEditar(): boolean {
    return this.sesion.tienePermiso('ajustes', 'editar');
  }

  protected guardar(a: Ajustes['generales'][number]): Promise<boolean> {
    return this.accion(() => firstValueFrom(this.http.put(`/api/ajustes/${encodeURIComponent(a.clave)}`, { valor: a.valor })), t('oficina.ajustes.guardado_ok', { ajuste: a.descripcion ?? a.clave }));
  }

  protected guardarTarifa(tf: Ajustes['tarifas'][number]): Promise<boolean> {
    return this.accion(
      () => firstValueFrom(this.http.put(`/api/ajustes/tarifas/${tf.id}`, { pesoMaxKg: tf.pesoMaxKg, precio: tf.precio, activa: tf.activa })),
      t('oficina.ajustes.tarifa_ok', { tarifa: `${t('oficina.ajustes.envio.' + tf.tipoEnvio)} ${tf.tamano}` }),
    );
  }
}
