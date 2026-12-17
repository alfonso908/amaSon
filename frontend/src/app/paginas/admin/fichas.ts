import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { Regla, cif, codigoPostal, correo, dni, imagen, maximo, numero, obligatorio, revisar, telefono } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Creado, ESTILOS_OFICINA, PaginaDe, Paginador, PantallaOficina } from './comun';

export interface ClienteFicha {
  id: number;
  tipo: 'particular' | 'empresa';
  nombre: string;
  nifCif: string;
  email: string;
  telefono: string | null;
  direccion: string | null;
  ciudad: string | null;
  codigoPostal: string | null;
  modalidadPago: 'inmediato' | 'acumulado';
  diaCobro: number | null;
  especial: boolean;
  activo: boolean;
  fechaAlta: string;
  tieneCuenta: boolean;
  formasPago: string[];
  pedidos: number;
}

type Fila = Record<string, unknown> & { id: number };
type Modelo = Record<string, unknown>;

interface Opcion {
  valor: string | number | null;
  texto: string;
}

interface Campo {
  clave: string;
  etiqueta: string;
  tipo: 'texto' | 'email' | 'numero' | 'decimal' | 'select' | 'check' | 'area' | 'formas';
  /** Nombre de la lista de opciones (de opciones()). */
  opciones?: string;
  opcional?: boolean;
  visible?: (m: Modelo) => boolean;
  /** Cómo se comprueba; que esté relleno ya sale de "opcional". */
  regla?: (m: Modelo) => Regla;
  /** Letras como mucho (las que caben en la base de datos). */
  maximo?: number;
}

interface Columna {
  etiqueta: string;
  valor: (f: Fila) => string;
  /** Si es un estado, se enseña con su etiqueta. */
  estado?: boolean;
  /** Enlace a la ficha de detalle. */
  enlace?: (f: Fila) => string;
  numero?: boolean;
}

interface ConfigFicha {
  titulo: string;
  entrada: string;
  api: string;
  permiso: string;
  paginada: boolean;
  /** Valores del filtro de estado (claves admin.filtro.*); sin filtro si no hay. */
  filtros?: string[];
  columnas: Columna[];
  campos: Campo[];
  nuevo: () => Modelo;
  /** El modelo del formulario a partir de la fila (o pidiendo la ficha completa). */
  aModelo: (f: Fila, http: HttpClient) => Promise<Modelo>;
  nombre: (f: Fila) => string;
  /** Cómo se da de baja: desactivando o borrando (categorías sin productos). */
  baja: 'activo' | 'borrar' | null;
  puedeBaja?: (f: Fila) => boolean;
  opciones?: (http: HttpClient) => Promise<Record<string, Opcion[]>>;
  despuesDeGuardar?: (http: HttpClient, id: number, m: Modelo) => Promise<unknown>;
}

const siNo = (v: unknown) => t(v ? 'admin.si' : 'admin.no');
const activo = (f: Fila) => (f['activo'] === false || f['activa'] === false ? 'baja' : 'activo');
const opcionesDe = (claves: string[], prefijo: string): Opcion[] => claves.map((c) => ({ valor: c, texto: t(prefijo + c) }));
const copia = async (f: Fila) => ({ ...f });
const medida = numero({ min: 0.01, max: 9999.99, decimales: 2 });

/** Lo que falla en cada campo que se ve de la ficha (null si está bien). */
export function erroresFicha(campos: Campo[], m: Modelo): Record<string, string | null> {
  return Object.fromEntries(campos.filter((c) => c.tipo !== 'check' && c.tipo !== 'formas').map((c) => {
    const reglas = [...(c.opcional ? [] : [obligatorio]), ...(c.maximo ? [maximo(c.maximo)] : []), ...(c.tipo === 'email' ? [correo] : []), ...(c.regla ? [c.regla(m)] : [])];
    return [c.clave, revisar(m[c.clave], ...reglas)];
  }));
}

const CONFIGS: Record<string, ConfigFicha> = {
  clientes: {
    titulo: 'admin.clientes.titulo', entrada: 'admin.clientes.entrada', api: '/api/admin/clientes', permiso: 'clientes', paginada: true,
    filtros: ['activos', 'especiales', 'baja'],
    columnas: [
      { etiqueta: 'perfil.nombre', valor: (f) => String(f['nombre']) },
      { etiqueta: 'admin.col.nif', valor: (f) => String(f['nifCif']) },
      { etiqueta: 'perfil.correo', valor: (f) => String(f['email']) },
      { etiqueta: 'admin.campo.telefono', valor: (f) => String(f['telefono'] ?? '—') },
      { etiqueta: 'admin.campo.modalidad', valor: (f) => t('admin.modalidad.' + f['modalidadPago']) },
      { etiqueta: 'admin.campo.especial', valor: (f) => siNo(f['especial']) + ((f['formasPago'] as string[]).length ? ` (${(f['formasPago'] as string[]).map((x) => t('admin.forma.' + x)).join(', ')})` : '') },
      { etiqueta: 'admin.pedido.cuenta', valor: (f) => siNo(f['tieneCuenta']) },
      { etiqueta: 'admin.estado', valor: activo, estado: true },
    ],
    campos: [
      { clave: 'tipo', etiqueta: 'admin.campo.tipo_cliente', tipo: 'select', opciones: 'tipos' },
      { clave: 'nombre', etiqueta: 'perfil.nombre', tipo: 'texto', maximo: 150 },
      { clave: 'nifCif', etiqueta: 'admin.col.nif', tipo: 'texto', maximo: 9, regla: (m) => (m['tipo'] === 'empresa' ? cif : dni) },
      { clave: 'email', etiqueta: 'perfil.correo', tipo: 'email', maximo: 150 },
      { clave: 'telefono', etiqueta: 'admin.campo.telefono', tipo: 'texto', opcional: true, maximo: 20, regla: () => telefono },
      { clave: 'direccion', etiqueta: 'admin.campo.direccion', tipo: 'texto', opcional: true, maximo: 255 },
      { clave: 'ciudad', etiqueta: 'admin.campo.ciudad', tipo: 'texto', opcional: true, maximo: 100 },
      { clave: 'codigoPostal', etiqueta: 'admin.campo.cp', tipo: 'texto', opcional: true, maximo: 5, regla: () => codigoPostal },
      { clave: 'modalidadPago', etiqueta: 'admin.campo.modalidad', tipo: 'select', opciones: 'modalidades' },
      { clave: 'diaCobro', etiqueta: 'admin.campo.dia_cobro', tipo: 'numero', visible: (m) => m['modalidadPago'] === 'acumulado', regla: () => numero({ min: 1, max: 31 }) },
      { clave: 'especial', etiqueta: 'admin.campo.especial', tipo: 'check' },
      { clave: 'formasPago', etiqueta: 'admin.campo.formas', tipo: 'formas', opciones: 'formas', visible: (m) => !!m['especial'] },
    ],
    nuevo: () => ({ tipo: 'particular', modalidadPago: 'inmediato', especial: false, formasPago: [] }),
    aModelo: copia,
    nombre: (f) => String(f['nombre']),
    baja: 'activo',
    opciones: async () => ({
      tipos: opcionesDe(['particular', 'empresa'], 'admin.tipo_cliente.'),
      modalidades: opcionesDe(['inmediato', 'acumulado'], 'admin.modalidad.'),
      formas: opcionesDe(['plazos', 'fecha_indicada', 'fraccionado'], 'admin.forma.'),
    }),
    despuesDeGuardar: (http, id, m) => firstValueFrom(http.put(`/api/admin/clientes/${id}/formas-pago`, { formas: m['especial'] ? m['formasPago'] : [] })),
  },
  empresas: {
    titulo: 'admin.empresas.titulo', entrada: 'admin.empresas.entrada', api: '/api/admin/empresas', permiso: 'empresas', paginada: false,
    columnas: [
      { etiqueta: 'perfil.nombre', valor: (f) => String(f['nombre']) },
      { etiqueta: 'admin.col.cif', valor: (f) => String(f['cif']) },
      { etiqueta: 'admin.campo.tipo', valor: (f) => t('admin.tipo_empresa.' + f['tipo']) },
      { etiqueta: 'perfil.correo', valor: (f) => String(f['emailContacto'] ?? '—') },
      { etiqueta: 'admin.campo.telefono', valor: (f) => String(f['telefono'] ?? '—') },
      { etiqueta: 'admin.col.paquetes', valor: (f) => String(f['paquetes']), numero: true },
      { etiqueta: 'admin.estado', valor: activo, estado: true },
    ],
    campos: [
      { clave: 'nombre', etiqueta: 'perfil.nombre', tipo: 'texto', maximo: 150 },
      { clave: 'cif', etiqueta: 'admin.col.cif', tipo: 'texto', maximo: 9, regla: () => cif },
      { clave: 'emailContacto', etiqueta: 'perfil.correo', tipo: 'email', opcional: true, maximo: 150 },
      { clave: 'telefono', etiqueta: 'admin.campo.telefono', tipo: 'texto', opcional: true, maximo: 20, regla: () => telefono },
    ],
    nuevo: () => ({}),
    aModelo: copia,
    nombre: (f) => String(f['nombre']),
    baja: 'activo',
    puedeBaja: (f) => f['tipo'] !== 'propia',
  },
  categorias: {
    titulo: 'admin.categorias.titulo', entrada: 'admin.categorias.entrada', api: '/api/admin/categorias', permiso: 'productos', paginada: false,
    columnas: [
      { etiqueta: 'perfil.nombre', valor: (f) => String(f['nombre']) },
      { etiqueta: 'admin.col.productos', valor: (f) => String(f['productos']), numero: true },
    ],
    campos: [{ clave: 'nombre', etiqueta: 'perfil.nombre', tipo: 'texto', maximo: 50 }],
    nuevo: () => ({}),
    aModelo: copia,
    nombre: (f) => String(f['nombre']),
    baja: 'borrar',
    puedeBaja: (f) => f['productos'] === 0,
  },
  proveedores: {
    titulo: 'admin.proveedores.titulo', entrada: 'admin.proveedores.entrada', api: '/api/admin/proveedores', permiso: 'proveedores', paginada: false,
    columnas: [
      { etiqueta: 'perfil.nombre', valor: (f) => String(f['nombre']) },
      { etiqueta: 'admin.col.cif', valor: (f) => String(f['cif']) },
      { etiqueta: 'perfil.correo', valor: (f) => String(f['email'] ?? '—') },
      { etiqueta: 'admin.campo.telefono', valor: (f) => String(f['telefono'] ?? '—') },
      { etiqueta: 'admin.col.productos', valor: (f) => String(f['productos']), numero: true },
      { etiqueta: 'admin.estado', valor: activo, estado: true },
    ],
    campos: [
      { clave: 'nombre', etiqueta: 'perfil.nombre', tipo: 'texto', maximo: 150 },
      { clave: 'cif', etiqueta: 'admin.col.cif', tipo: 'texto', maximo: 9, regla: () => cif },
      { clave: 'email', etiqueta: 'perfil.correo', tipo: 'email', opcional: true, maximo: 150 },
      { clave: 'telefono', etiqueta: 'admin.campo.telefono', tipo: 'texto', opcional: true, maximo: 20, regla: () => telefono },
      { clave: 'direccion', etiqueta: 'admin.campo.direccion', tipo: 'texto', opcional: true, maximo: 255 },
    ],
    nuevo: () => ({}),
    aModelo: copia,
    nombre: (f) => String(f['nombre']),
    baja: 'activo',
  },
  productos: {
    titulo: 'admin.productos.titulo', entrada: 'admin.productos.entrada', api: '/api/admin/productos', permiso: 'productos', paginada: true,
    filtros: ['activos', 'stock_bajo', 'baja'],
    columnas: [
      { etiqueta: 'admin.col.referencia', valor: (f) => String(f['sku']) },
      { etiqueta: 'perfil.nombre', valor: (f) => String(f['nombre']), enlace: (f) => `/admin/productos/${f.id}` },
      { etiqueta: 'admin.campo.categoria', valor: (f) => String(f['categoria'] ?? '—') },
      { etiqueta: 'admin.campo.precio', valor: (f) => euros(Number(f['precio'])), numero: true },
      { etiqueta: 'admin.col.stock', valor: (f) => `${f['stock']}${f['stockMinimo'] !== null ? ' / ' + f['stockMinimo'] : ''}`, numero: true },
      { etiqueta: 'admin.col.aviso_stock', valor: (f) => (f['stockMinimo'] !== null && Number(f['stock']) < Number(f['stockMinimo']) ? 'pocas' : 'disponible'), estado: true },
      { etiqueta: 'admin.estado', valor: activo, estado: true },
    ],
    campos: [
      { clave: 'sku', etiqueta: 'admin.col.referencia', tipo: 'texto', maximo: 50 },
      { clave: 'nombre', etiqueta: 'perfil.nombre', tipo: 'texto', maximo: 150 },
      { clave: 'idCategoria', etiqueta: 'admin.campo.categoria', tipo: 'select', opciones: 'categorias', opcional: true },
      { clave: 'idProveedor', etiqueta: 'admin.campo.proveedor', tipo: 'select', opciones: 'proveedores' },
      { clave: 'precio', etiqueta: 'admin.campo.precio', tipo: 'decimal', regla: () => numero({ min: 0, max: 100_000, decimales: 2 }) },
      { clave: 'ivaPorcentaje', etiqueta: 'admin.campo.iva', tipo: 'decimal', regla: () => numero({ min: 0, max: 100, decimales: 2 }) },
      { clave: 'stockMinimo', etiqueta: 'admin.campo.stock_minimo', tipo: 'numero', opcional: true, regla: () => numero({ min: 0, max: 1_000_000 }) },
      { clave: 'pesoKg', etiqueta: 'admin.campo.peso', tipo: 'decimal', regla: () => medida },
      { clave: 'altoCm', etiqueta: 'admin.campo.alto', tipo: 'decimal', opcional: true, regla: () => medida },
      { clave: 'anchoCm', etiqueta: 'admin.campo.ancho', tipo: 'decimal', opcional: true, regla: () => medida },
      { clave: 'largoCm', etiqueta: 'admin.campo.largo', tipo: 'decimal', opcional: true, regla: () => medida },
      { clave: 'imagenUrl', etiqueta: 'admin.campo.imagen', tipo: 'texto', opcional: true, maximo: 255, regla: () => imagen },
      { clave: 'fragil', etiqueta: 'admin.campo.fragil', tipo: 'check' },
      { clave: 'descripcion', etiqueta: 'admin.campo.descripcion', tipo: 'area', opcional: true, maximo: 5000 },
    ],
    nuevo: () => ({ ivaPorcentaje: 21, fragil: false, idCategoria: null, idProveedor: null }),
    aModelo: async (f, http) => {
      const d = await firstValueFrom(http.get<Record<string, unknown> & { resumen: Modelo }>(`/api/admin/productos/${f.id}`));
      const { resumen, movimientos, ...resto } = d;
      void movimientos;
      return { ...resumen, ...resto };
    },
    nombre: (f) => String(f['nombre']),
    baja: 'activo',
    opciones: async (http) => {
      const [categorias, proveedores] = await Promise.all([
        firstValueFrom(http.get<{ id: number; nombre: string }[]>('/api/tienda/categorias')).catch(() => []),
        firstValueFrom(http.get<{ id: number; nombre: string; activo: boolean }[]>('/api/admin/proveedores')).catch(() => []),
      ]);
      return {
        categorias: [{ valor: null, texto: t('admin.sin_categoria') }, ...categorias.map((c) => ({ valor: c.id, texto: c.nombre }))],
        proveedores: [{ valor: null, texto: t('admin.elige') }, ...proveedores.filter((p) => p.activo).map((p) => ({ valor: p.id, texto: p.nombre }))],
      };
    },
  },
};

/** Importe en euros en el idioma de la página. */
export function euros(n: number): string {
  return new Intl.NumberFormat(document.documentElement.lang || 'es', { style: 'currency', currency: 'EUR' }).format(n);
}

/**
 * Pantalla de fichas (clientes, empresas, categorías, proveedores y productos): lista, alta, cambios y baja.
 * Cada una se describe en CONFIGS; la validación de verdad la hace la API.
 */
@Component({
  selector: 'app-fichas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, T, Aviso, CampoError, EstadoVista, EtiquetaEstado, Paginador],
  template: `
    @let c = config();
    <div class="cabecera-ficha">
      <h1>{{ c.titulo | t }}</h1>
      @if (puedeEditar() && !modelo()) {<button type="button" class="boton boton--principal" (click)="abrir(null)">{{ 'admin.nuevo' | t }}</button>}
    </div>
    <p class="intro secundario">{{ c.entrada | t }}</p>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    @if (modelo(); as m) {
      <form class="panel formulario" (submit)="$event.preventDefault(); guardar()" aria-labelledby="t-form">
        <h2 id="t-form">{{ (editando() ? 'admin.editar_nombre' : 'admin.nuevo') | t: { nombre: editando() ? c.nombre(editando()!) : '' } }}</h2>
        <div class="formulario__fila">
          @for (campo of camposVisibles(); track campo.clave) {
            @switch (campo.tipo) {
              @case ('check') {
                <label class="check"><input type="checkbox" [name]="campo.clave" [(ngModel)]="m[campo.clave]" (ngModelChange)="tocar()" /> {{ campo.etiqueta | t }}</label>
              }
              @case ('formas') {
                <fieldset class="formas">
                  <legend>{{ campo.etiqueta | t }}</legend>
                  @for (o of opciones()[campo.opciones!] ?? []; track o.valor) {
                    <label class="check"><input type="checkbox" [checked]="tieneForma(m, o.valor)" (change)="cambiarForma(m, o.valor)" /> {{ o.texto }}</label>
                  }
                </fieldset>
              }
              @default {
                <div [class.ancho]="campo.tipo === 'area'">
                  <label [for]="'c-' + campo.clave">{{ campo.etiqueta | t }} @if (campo.opcional) {<span class="secundario">{{ 'comun.campo.opcional' | t }}</span>}</label>
                  @switch (campo.tipo) {
                    @case ('select') {
                      <select [id]="'c-' + campo.clave" [name]="campo.clave" [campoError]="campo.clave" [errores]="errores" [(ngModel)]="m[campo.clave]" (ngModelChange)="tocar()">
                        @for (o of opciones()[campo.opciones!] ?? []; track o.valor) {<option [ngValue]="o.valor">{{ o.texto }}</option>}
                      </select>
                    }
                    @case ('area') {<textarea [id]="'c-' + campo.clave" [name]="campo.clave" rows="4" [campoError]="campo.clave" [errores]="errores" [attr.maxlength]="campo.maximo" [(ngModel)]="m[campo.clave]"></textarea>}
                    @case ('numero') {<input [id]="'c-' + campo.clave" [name]="campo.clave" type="number" step="1" [campoError]="campo.clave" [errores]="errores" [(ngModel)]="m[campo.clave]" />}
                    @case ('decimal') {<input [id]="'c-' + campo.clave" [name]="campo.clave" type="number" step="0.01" [campoError]="campo.clave" [errores]="errores" [(ngModel)]="m[campo.clave]" />}
                    @default {<input [id]="'c-' + campo.clave" [name]="campo.clave" [type]="campo.tipo === 'email' ? 'email' : 'text'" autocomplete="off" [campoError]="campo.clave" [errores]="errores" [attr.maxlength]="campo.maximo" [(ngModel)]="m[campo.clave]" />}
                  }
                </div>
              }
            }
          }
        </div>
        <div class="formulario__acciones">
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.guardar' | t }}</button>
          <button type="button" class="boton" (click)="cerrar()">{{ 'admin.cancelar_edicion' | t }}</button>
        </div>
      </form>
    }

    @if (c.paginada) {
      <form class="barra" (submit)="$event.preventDefault(); pagina.set(1); cargar()">
        <div><label for="f-q">{{ 'admin.buscar' | t }}</label><input id="f-q" name="q" type="search" [(ngModel)]="fQ" /></div>
        @if (c.filtros) {
          <div><label for="f-estado">{{ 'admin.mostrar' | t }}</label>
            <select id="f-estado" name="estado" [(ngModel)]="fEstado" (ngModelChange)="pagina.set(1); cargar()">
              <option value="">{{ 'admin.todos' | t }}</option>
              @for (f of c.filtros; track f) {<option [value]="f">{{ 'admin.filtro.' + f | t }}</option>}
            </select></div>
        }
        <button type="submit" class="boton">{{ 'admin.filtrar' | t }}</button>
      </form>
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!filas().length" [textoVacio]="'admin.fichas.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla">
          <caption class="solo-lectores">{{ c.titulo | t }}</caption>
          <thead><tr>
            @for (col of c.columnas; track col.etiqueta) {<th scope="col" [class.num]="col.numero">{{ col.etiqueta | t }}</th>}
            @if (puedeEditar()) {<th scope="col"><span class="solo-lectores">{{ 'admin.col.acciones' | t }}</span></th>}
          </tr></thead>
          <tbody>
            @for (f of filas(); track f.id) {
              <tr>
                @for (col of c.columnas; track col.etiqueta) {
                  <td [class.num]="col.numero">
                    @if (col.estado) {<app-etiqueta-estado [estado]="col.valor(f)" />}
                    @else if (col.enlace) {<a [routerLink]="col.enlace(f)">{{ col.valor(f) }}</a>}
                    @else {{{ col.valor(f) }}}
                  </td>
                }
                @if (puedeEditar()) {
                  <td class="acciones">
                    <button type="button" class="boton boton--texto" (click)="abrir(f)">{{ 'admin.editar' | t }}</button>
                    @if (c.baja && (!c.puedeBaja || c.puedeBaja(f))) {
                      <button type="button" class="boton boton--texto" (click)="baja(f)">
                        {{ (c.baja === 'borrar' ? 'admin.borrar' : activo(f) === 'baja' ? 'admin.dar_alta' : 'admin.dar_baja') | t }}</button>
                    }
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if (c.paginada) {<app-paginador [pagina]="pagDatos()?.pagina ?? 1" [paginas]="pagDatos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />}
    </app-estado-vista>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .formulario__fila > div { display: grid; gap: 0.375rem; align-content: start; }
    .ancho { grid-column: 1 / -1; }
    textarea { width: 100%; }
    .check { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }
    .formas { grid-column: 1 / -1; border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 0.5rem 1rem; display: flex; flex-wrap: wrap; gap: 0 1.5rem; }
    .formas legend { font-weight: 500; padding: 0 0.25rem; }
    td.acciones { white-space: nowrap; }
  `,
})
export class Fichas extends PantallaOficina<Fila[] | PaginaDe<Fila>> {
  /** Viene de la ruta (data: { ficha: 'clientes' }). */
  readonly ficha = input.required<string>();
  readonly q = input<string>();
  readonly estado = input<string>();
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly config = computed(() => CONFIGS[this.ficha()]);
  protected readonly puedeEditar = computed(() => this.sesion.tienePermiso(this.config().permiso, 'editar'));
  protected readonly pagDatos = computed(() => (Array.isArray(this.datos()) ? null : (this.datos() as PaginaDe<Fila> | null)));
  protected readonly filas = computed(() => { const d = this.datos(); return !d ? [] : Array.isArray(d) ? d : d.elementos; });
  protected readonly modelo = signal<Modelo | null>(null);
  protected readonly editando = signal<Fila | null>(null);
  protected readonly errores = new Errores();
  protected readonly opciones = signal<Record<string, Opcion[]>>({});
  /** Cambia al tocar un select o un check, para que se vuelva a mirar qué campos se ven. */
  private readonly version = signal(0);
  protected readonly camposVisibles = computed(() => {
    this.version();
    const m = this.modelo();
    return m ? this.config().campos.filter((c) => !c.visible || c.visible(m)) : [];
  });
  protected readonly activo = activo;
  protected readonly pagina = signal(1);
  protected fQ = '';
  protected fEstado = '';

  constructor() {
    super();
    effect(() => {
      this.ficha();
      this.fQ = this.q() ?? '';
      this.fEstado = this.estado() ?? '';
      this.modelo.set(null);
      void this.cargar();
    });
  }

  protected url(): string {
    return this.config().api;
  }

  protected override parametros(): Record<string, string | number> {
    return this.config().paginada ? { q: this.fQ.trim(), estado: this.fEstado, pagina: this.pagina() } : {};
  }

  protected tocar(): void {
    this.version.update((v) => v + 1);
  }

  protected async abrir(f: Fila | null): Promise<void> {
    const c = this.config();
    this.errorAccion.set(null);
    this.hecho.set(null);
    this.errores.limpiar();
    try {
      if (c.opciones && !Object.keys(this.opciones()).length) this.opciones.set(await c.opciones(this.http));
      this.modelo.set(f ? await c.aModelo(f, this.http) : c.nuevo());
      this.editando.set(f);
      window.scrollTo({ top: 0, behavior: 'smooth' });
    } catch {
      this.errorAccion.set(t('admin.error.cargar'));
    }
  }

  protected cerrar(): void {
    this.modelo.set(null);
    this.editando.set(null);
  }

  protected tieneForma(m: Modelo, valor: unknown): boolean {
    return ((m['formasPago'] as unknown[]) ?? []).includes(valor);
  }

  protected cambiarForma(m: Modelo, valor: unknown): void {
    const actuales = (m['formasPago'] as unknown[]) ?? [];
    m['formasPago'] = actuales.includes(valor) ? actuales.filter((x) => x !== valor) : [...actuales, valor];
  }

  protected async guardar(): Promise<void> {
    const c = this.config();
    const m = this.modelo()!;
    const f = this.editando();
    if (!this.errores.comprobar(erroresFicha(this.camposVisibles(), m))) return;
    // Los campos vacíos van como null, no como texto vacío
    const cuerpo = Object.fromEntries(Object.entries(m).map(([k, v]) => [k, v === '' ? null : v]));
    const ok = await this.accion(async () => {
      const id = f ? (await firstValueFrom(this.http.put(`${c.api}/${f.id}`, cuerpo)), f.id) : (await firstValueFrom(this.http.post<Creado>(c.api, cuerpo))).id;
      await c.despuesDeGuardar?.(this.http, id, m);
    }, t('admin.guardado', { nombre: String(m['nombre'] ?? '') }));
    if (ok) this.cerrar();
  }

  protected async baja(f: Fila): Promise<void> {
    const c = this.config();
    const nombre = c.nombre(f);
    if (c.baja === 'borrar') {
      const ok = await this.confirmacion.preguntar({ titulo: t('admin.borrar.titulo', { nombre }), mensaje: t('admin.borrar.mensaje'), confirmar: t('admin.borrar'), peligro: true });
      if (ok) await this.accion(() => firstValueFrom(this.http.delete(`${c.api}/${f.id}`)), t('admin.borrado', { nombre }));
      return;
    }
    const darAlta = activo(f) === 'baja';
    const ok = await this.confirmacion.preguntar({
      titulo: t(darAlta ? 'admin.dar_alta.titulo' : 'admin.dar_baja.titulo', { nombre }),
      mensaje: t(darAlta ? 'admin.dar_alta.mensaje' : 'admin.dar_baja.mensaje'),
      confirmar: t(darAlta ? 'admin.dar_alta' : 'admin.dar_baja'),
      peligro: !darAlta,
    });
    if (ok) await this.accion(() => firstValueFrom(this.http.put(`${c.api}/${f.id}/activo`, { activo: darAlta })), t(darAlta ? 'admin.dado_alta' : 'admin.dado_baja', { nombre }));
  }
}

interface ProductoDetalle {
  resumen: { id: number; sku: string; nombre: string; categoria: string | null; precio: number; ivaPorcentaje: number; stock: number; stockMinimo: number | null; activo: boolean; proveedor: string };
  descripcion: string | null;
  movimientos: { fecha: string; tipo: string; cantidad: number; motivo: string | null; usuario: string | null }[];
}

/** Stock de un producto: entradas, ajustes tras un recuento y los últimos movimientos. */
@Component({
  selector: 'app-producto-admin',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, T, Aviso, CampoError, EstadoVista, EtiquetaEstado],
  template: `
    <a routerLink="/admin/productos" class="volver">{{ 'admin.productos.volver' | t }}</a>
    @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as p) {
        <h1>{{ p.resumen.nombre }} @if (!p.resumen.activo) {<app-etiqueta-estado estado="baja" />}</h1>
        <section class="panel">
          <dl class="datos">
            <div><dt>{{ 'admin.col.referencia' | t }}</dt><dd>{{ p.resumen.sku }}</dd></div>
            <div><dt>{{ 'admin.campo.categoria' | t }}</dt><dd>{{ p.resumen.categoria ?? '—' }}</dd></div>
            <div><dt>{{ 'admin.campo.proveedor' | t }}</dt><dd>{{ p.resumen.proveedor }}</dd></div>
            <div><dt>{{ 'admin.campo.precio' | t }}</dt><dd>{{ p.resumen.precio | currency }} ({{ 'admin.campo.iva' | t }}: {{ p.resumen.ivaPorcentaje }} %)</dd></div>
            <div><dt>{{ 'admin.col.stock' | t }}</dt><dd>{{ p.resumen.stock }}
              @if (p.resumen.stockMinimo !== null && p.resumen.stock < p.resumen.stockMinimo) { <app-etiqueta-estado estado="pocas" />}</dd></div>
            <div><dt>{{ 'admin.campo.stock_minimo' | t }}</dt><dd>{{ p.resumen.stockMinimo ?? '—' }}</dd></div>
          </dl>
        </section>

        @if (puedeEditar) {
          <form class="panel formulario" (submit)="$event.preventDefault(); mover(p)" aria-labelledby="t-stock">
            <h2 id="t-stock">{{ 'admin.stock.titulo' | t }}</h2>
            <fieldset class="tipos">
              <legend class="solo-lectores">{{ 'admin.stock.tipo' | t }}</legend>
              <label class="check"><input type="radio" name="tipo" value="entrada" [(ngModel)]="tipo" /> {{ 'admin.stock.entrada' | t }}</label>
              <label class="check"><input type="radio" name="tipo" value="ajuste" [(ngModel)]="tipo" /> {{ 'admin.stock.ajuste' | t }}</label>
            </fieldset>
            <div class="formulario__fila">
              <div><label for="cantidad">{{ (tipo === 'entrada' ? 'admin.stock.unidades' : 'admin.stock.real') | t }}</label>
                <input id="cantidad" name="cantidad" type="number" min="0" step="1" [(ngModel)]="cantidad" campoError="cantidad" [errores]="errores" /></div>
              <div><label for="motivo">{{ 'admin.stock.motivo' | t }} @if (tipo === 'entrada') {<span class="secundario">{{ 'comun.campo.opcional' | t }}</span>}</label>
                <input id="motivo" name="motivo" maxlength="255" [(ngModel)]="motivo" autocomplete="off" campoError="motivo" [errores]="errores" /></div>
            </div>
            <div class="formulario__acciones"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.stock.guardar' | t }}</button></div>
          </form>
        }

        <section class="panel" aria-labelledby="t-mov">
          <h2 id="t-mov">{{ 'admin.stock.movimientos' | t }}</h2>
          @if (p.movimientos.length) {
            <div class="tabla-contenedor">
              <table class="tabla">
                <thead><tr><th scope="col">{{ 'admin.col.fecha' | t }}</th><th scope="col">{{ 'admin.stock.tipo' | t }}</th><th scope="col" class="num">{{ 'admin.col.cantidad' | t }}</th>
                  <th scope="col">{{ 'admin.stock.motivo' | t }}</th><th scope="col">{{ 'admin.col.usuario' | t }}</th></tr></thead>
                <tbody>
                  @for (m of p.movimientos; track $index) {
                    <tr><td>{{ m.fecha | date: ('formato.dia_hora' | t) }}</td><td>{{ 'admin.stock.tipo.' + m.tipo | t }}</td><td class="num">{{ m.cantidad > 0 ? '+' : '' }}{{ m.cantidad }}</td>
                      <td>{{ m.motivo ?? '—' }}</td><td>{{ m.usuario ?? '—' }}</td></tr>
                  }
                </tbody>
              </table>
            </div>
          } @else {<p class="secundario">{{ 'admin.stock.sin_movimientos' | t }}</p>}
        </section>
      }
    </app-estado-vista>
  `,
  styles: `
    ${ESTILOS_OFICINA}
    .tipos { border: 0; padding: 0; margin: 0; display: flex; flex-wrap: wrap; gap: 1.5rem; }
    .check { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }
    .formulario__fila > div { display: grid; gap: 0.375rem; }
  `,
})
export class ProductoAdminFicha extends PantallaOficina<ProductoDetalle> {
  readonly id = input.required<string>();
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('productos', 'editar');
  protected readonly errores = new Errores();
  protected tipo: 'entrada' | 'ajuste' = 'entrada';
  protected cantidad: number | null = null;
  protected motivo = '';

  constructor() {
    super();
    effect(() => void (this.id() && this.cargar()));
  }

  protected url(): string {
    return `/api/admin/productos/${this.id()}`;
  }

  protected async mover(p: ProductoDetalle): Promise<void> {
    const cantidad = Number(this.cantidad);
    const bien = this.errores.comprobar({
      cantidad: revisar(this.cantidad, obligatorio, this.tipo === 'entrada' ? numero({ min: 1, max: 100_000 }) : numero({ min: 0, max: 1_000_000 })),
      motivo: this.tipo === 'ajuste' ? revisar(this.motivo, obligatorio) : null,
    });
    if (!bien) return;
    const ok = await this.accion(
      () => firstValueFrom(this.http.post(`/api/admin/productos/${p.resumen.id}/stock`, { tipo: this.tipo, cantidad, motivo: this.motivo.trim() || null })),
      t('admin.stock.hecho'),
    );
    if (ok) {
      this.cantidad = null;
      this.motivo = '';
    }
  }
}
