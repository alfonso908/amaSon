import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { T, t } from '../core/textos';
import { codigoPostal, numero, obligatorio, revisar } from '../core/validar';
import { Aviso } from '../ui/aviso';
import { Confirmacion } from '../ui/confirmacion';
import { CampoError, Errores } from '../ui/error-campo';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { DatosEtiqueta, EtiquetaQr } from '../ui/etiqueta-qr';
import { ImagenProducto } from './tienda/tienda';

interface SolicitudVenta {
  estado: 'pendiente' | 'aprobada' | 'rechazada' | null;
  descripcion: string | null;
  direccion: string | null;
  ciudad: string | null;
  codigoPostal: string | null;
  fecha: string | null;
  motivoRechazo: string | null;
  activa: boolean;
}

interface Foto {
  id: number;
  url: string;
  /** Lado del producto (de ellas sale el modelo 3D) o null si es una foto más. */
  vista: Vista | null;
}

/** Las cuatro fotos que hacen falta para generar el modelo 3D del producto. */
const VISTAS = ['delante', 'detras', 'arriba', 'abajo'] as const;
type Vista = (typeof VISTAS)[number];

type Origen = 'amason' | 'vendedor';

interface ProductoVendedor {
  id: number;
  sku: string;
  nombre: string;
  descripcion: string | null;
  idCategoria: number | null;
  precio: number;
  ivaPorcentaje: number;
  stock: number;
  pesoKg: number;
  origenEnvio: Origen;
  activo: boolean;
  fotos: Foto[];
  altoCm: number | null;
  anchoCm: number | null;
  largoCm: number | null;
}

interface LineaVendida {
  idPedido: number;
  fecha: string;
  idProducto: number;
  producto: string;
  cantidad: number;
  importe: number;
  estadoEnvio: string;
  numeroSeguimiento: string | null;
  origenEnvio: Origen;
  fechaEstimada: string | null;
  fechaEntrega: string | null;
  codigoQr: string | null;
}

const MAX_FOTOS = 6;
const MAX_FOTO = 5 * 1024 * 1024;

/** Qué falla en las fotos elegidas, o null. "ya" es cuántas tiene el producto. */
export function errorFotos(ficheros: Pick<File, 'name' | 'size'>[], ya = 0): string | null {
  if (ficheros.length + ya > MAX_FOTOS) return t('vender.fotos.muchas', { n: MAX_FOTOS });
  const mal = ficheros.find((f) => !/\.(jpe?g|png|webp)$/i.test(f.name) || f.size === 0 || f.size > MAX_FOTO);
  return mal ? t('vender.fotos.no_vale', { nombre: mal.name }) : null;
}

const fichaVacia = () => ({
  sku: '', nombre: '', descripcion: '', idCategoria: null as number | null, precio: null as number | null, ivaPorcentaje: 21, stock: null as number | null,
  pesoKg: null as number | null, origenEnvio: '' as Origen | '',
  altoCm: null as number | null, anchoCm: null as number | null, largoCm: null as number | null,
});

/**
 * Vender en amaSón: la empresa lo pide y, cuando la oficina la aprueba, gestiona aquí sus productos y ve sus ventas.
 * Lo que se enseña sale del estado de su solicitud; quien decide si puede es la API.
 */
@Component({
  selector: 'app-vender',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, RouterLink, Aviso, CampoError, EstadoVista, EtiquetaEstado, EtiquetaQr, ImagenProducto, T],
  template: `
    <div class="contenedor pagina">
      <a routerLink="/cuenta" class="volver">{{ 'vender.volver' | t }}</a>
      <h1>{{ 'vender.titulo' | t }}</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (solicitud(); as s) {
          @if (hecho(); as h) {<app-aviso tipo="exito" [titulo]="h" />}
          @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

          @if (s.estado === 'aprobada' && !s.activa) {
            <app-aviso tipo="alerta" [titulo]="'vender.de_baja' | t">{{ 'vender.de_baja.texto' | t }} <a routerLink="/contacto">{{ 'vender.contacto' | t }}</a>.</app-aviso>
          } @else if (s.estado === 'aprobada') {
            <div class="pestanas" role="group" [attr.aria-label]="'vender.ver' | t">
              <button type="button" class="pestana" [class.pestana--activa]="pestana() === 'productos'" [attr.aria-pressed]="pestana() === 'productos'" (click)="pestana.set('productos')">
                {{ 'vender.productos' | t: { n: productos().length } }}</button>
              <button type="button" class="pestana" [class.pestana--activa]="pestana() === 'pedidos'" [attr.aria-pressed]="pestana() === 'pedidos'" (click)="pestana.set('pedidos')">
                {{ 'vender.pedidos' | t: { n: pedidos().length } }}</button>
            </div>

            @if (pestana() === 'productos') {
              @if (!abierto()) {
                <div><button type="button" class="boton boton--principal" (click)="abrir(null)">{{ 'vender.nuevo' | t }}</button></div>
                @if (productos().length === 0) {<p class="vacio">{{ 'vender.productos.vacio' | t }}</p>}
                <ul class="productos">
                  @for (p of productos(); track p.id) {
                    <li class="producto">
                      <app-imagen-producto class="producto__foto" [url]="p.fotos[0]?.url ?? null" [nombre]="p.nombre" />
                      <div class="producto__datos">
                        <h2>{{ p.nombre }}</h2>
                        <p><app-etiqueta-estado [estado]="!p.activo ? 'baja' : p.stock === 0 ? 'agotado' : 'activo'" /></p>
                        <p>{{ 'vender.resumen' | t: { precio: (p.precio | currency) ?? '', stock: p.stock } }}</p>
                        <p class="pequeno secundario">{{ 'vender.origen.' + p.origenEnvio | t }}. {{ 'admin.col.referencia' | t }}: {{ p.sku }}</p>
                      </div>
                      <div class="producto__acciones">
                        <button type="button" class="boton" (click)="abrir(p)">{{ 'vender.editar' | t }}<span class="solo-lectores"> {{ p.nombre }}</span></button>
                        <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="retirar(p)">{{ (p.activo ? 'vender.retirar' : 'vender.publicar') | t }}<span class="solo-lectores"> {{ p.nombre }}</span></button>
                      </div>
                    </li>
                  }
                </ul>
              } @else {
                <form class="panel formulario" (ngSubmit)="guardar(fotos)" aria-labelledby="t-producto">
                  <h2 id="t-producto">{{ (editando() ? 'vender.editar_nombre' : 'vender.nuevo') | t: { nombre: editando()?.nombre ?? '' } }}</h2>
                  <div class="campo"><label for="v-nombre">{{ 'perfil.nombre' | t }}</label>
                    <input id="v-nombre" name="nombre" maxlength="150" autocomplete="off" [(ngModel)]="ficha.nombre" campoError="nombre" [errores]="errores" /></div>
                  <div class="campo"><label for="v-desc">{{ 'admin.campo.descripcion' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                    <textarea id="v-desc" name="descripcion" rows="3" maxlength="5000" [(ngModel)]="ficha.descripcion"></textarea></div>
                  <div class="formulario__fila">
                    <div class="campo"><label for="v-precio">{{ 'admin.campo.precio' | t }} (€)</label>
                      <input id="v-precio" name="precio" type="number" min="0.01" step="0.01" aria-describedby="v-precio-ayuda" [(ngModel)]="ficha.precio" campoError="precio" [errores]="errores" />
                      <span id="v-precio-ayuda" class="pequeno secundario">{{ 'vender.con_iva' | t: { precio: (conIva() | currency) ?? '' } }}</span></div>
                    <div class="campo"><label for="v-iva">{{ 'admin.campo.iva' | t }}</label>
                      <select id="v-iva" name="iva" [(ngModel)]="ficha.ivaPorcentaje">@for (i of [21, 10, 4, 0]; track i) {<option [ngValue]="i">{{ i }} %</option>}</select></div>
                    <div class="campo"><label for="v-stock">{{ 'vender.stock' | t }}</label>
                      <input id="v-stock" name="stock" type="number" min="0" step="1" [(ngModel)]="ficha.stock" campoError="stock" [errores]="errores" /></div>
                    <div class="campo"><label for="v-peso">{{ 'admin.campo.peso' | t }}</label>
                      <input id="v-peso" name="peso" type="number" min="0.01" step="0.01" [(ngModel)]="ficha.pesoKg" campoError="pesoKg" [errores]="errores" /></div>
                  </div>
                  <div class="formulario__fila">
                    @for (m of medidas; track m) {
                      <div class="campo"><label [for]="'v-' + m">{{ 'vender.medida.' + m.slice(0, -2) | t }}</label>
                        <input [id]="'v-' + m" [name]="m" type="number" min="0.1" step="0.01" [(ngModel)]="ficha[m]" [campoError]="m" [errores]="errores" /></div>
                    }
                  </div>
                  <div class="formulario__fila">
                    <div class="campo"><label for="v-cat">{{ 'admin.campo.categoria' | t }}</label>
                      <select id="v-cat" name="categoria" [(ngModel)]="ficha.idCategoria">
                        <option [ngValue]="null">{{ 'admin.sin_categoria' | t }}</option>
                        @for (c of categorias(); track c.id) {<option [ngValue]="c.id">{{ c.nombre }}</option>}
                      </select></div>
                    <div class="campo"><label for="v-sku">{{ 'admin.col.referencia' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                      <input id="v-sku" name="sku" maxlength="50" autocomplete="off" [(ngModel)]="ficha.sku" /></div>
                  </div>
                  <fieldset>
                    <legend>{{ 'vender.origen' | t }}</legend>
                    @for (o of origenes; track o) {
                      <label class="opcion"><input type="radio" name="origen" [value]="o" [(ngModel)]="ficha.origenEnvio" (ngModelChange)="errores.quitar('origen')" />
                        <span>{{ 'vender.origen.' + o | t }}<br /><span class="pequeno secundario">{{ o === 'amason' ? ('vender.origen.amason.texto' | t) : ('vender.origen.vendedor.texto' | t: { direccion: almacen() }) }}</span></span></label>
                    }
                    @if (errores.de('origen'); as e) {<p class="error-campo" role="alert">{{ e }}</p>}
                  </fieldset>
                  <fieldset>
                    <legend>{{ 'vender.vistas' | t }}</legend>
                    <p class="pequeno secundario" id="v-vistas-ayuda">{{ 'vender.vistas.ayuda' | t }}</p>
                    <div class="vistas">
                      @for (v of vistas; track v) {
                        <div class="campo vista">
                          <label [for]="'v-vista-' + v">{{ 'vender.vista.' + v | t }}</label>
                          @if (fotoDe(v); as f) {<app-imagen-producto [url]="f.url" [nombre]="ficha.nombre" />}
                          <input [id]="'v-vista-' + v" type="file" accept=".jpg,.jpeg,.png,.webp" aria-describedby="v-vistas-ayuda"
                                 (change)="elegirVista(v, $event)" [campoError]="'vista_' + v" [errores]="errores" />
                        </div>
                      }
                    </div>
                  </fieldset>
                  <div class="campo">
                    <label for="v-fotos">{{ 'vender.fotos' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
                    @if (otrasFotos().length) {
                      <ul class="fotos">
                        @for (f of otrasFotos(); track f.id; let n = $index) {
                          <li><app-imagen-producto [url]="f.url" [nombre]="ficha.nombre" />
                            <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="borrarFoto(f)">{{ 'vender.fotos.borrar' | t }}<span class="solo-lectores"> {{ n + 1 }}</span></button></li>
                        }
                      </ul>
                    }
                    <input #fotos id="v-fotos" type="file" multiple accept=".jpg,.jpeg,.png,.webp" aria-describedby="v-fotos-ayuda" campoError="fotos" [errores]="errores" />
                    <span id="v-fotos-ayuda" class="pequeno secundario">{{ 'vender.fotos.ayuda' | t }}</span>
                  </div>
                  <div class="formulario__acciones">
                    <button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ (ocupado() ? 'comun.enviando' : editando() ? 'vender.guardar' : 'vender.publicar') | t }}</button>
                    <button type="button" class="boton" (click)="cerrar()">{{ 'vender.cerrar' | t }}</button>
                  </div>
                </form>
              }
            } @else {
              @if (etiqueta(); as e) {<app-etiqueta-qr [datos]="e" (cerrar)="etiqueta.set(null)" />}
              @if (pedidos().length === 0) {
                <p class="vacio">{{ 'vender.pedidos.vacio' | t }}</p>
              } @else {
                <div class="campo filtro"><label for="v-estado">{{ 'vender.pedidos.estado' | t }}</label>
                  <select id="v-estado" [ngModel]="estado()" (ngModelChange)="estado.set($event)">
                    <option value="">{{ 'oficina.todos' | t }}</option>
                    @for (e of estados(); track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
                  </select></div>
                <div class="tabla-contenedor">
                  <table class="tabla">
                    <caption class="solo-lectores">{{ 'vender.pedidos.tabla' | t }}</caption>
                    <thead><tr>
                      <th scope="col">{{ 'vender.col.pedido' | t }}</th><th scope="col">{{ 'vender.col.producto' | t }}</th><th scope="col">{{ 'vender.col.importe' | t }}</th>
                      <th scope="col">{{ 'vender.pedidos.estado' | t }}</th><th scope="col">{{ 'vender.col.sale' | t }}</th>
                    </tr></thead>
                    <tbody>
                      @for (l of filtrados(); track l.idPedido + '-' + l.idProducto) {
                        <tr>
                          <td>{{ l.idPedido }}<br /><span class="pequeno secundario">{{ l.fecha | date: 'dd/MM/yyyy' }}</span></td>
                          <td>{{ l.cantidad }} × {{ l.producto }}</td>
                          <td>{{ l.importe | currency }}</td>
                          <td>
                            <app-etiqueta-estado [estado]="l.estadoEnvio" />
                            @if (l.numeroSeguimiento) {<br /><a class="pequeno" [routerLink]="['/seguimiento', l.numeroSeguimiento]">{{ l.numeroSeguimiento }}</a>}
                            @if (l.fechaEntrega) {<br /><span class="pequeno secundario">{{ l.fechaEntrega | date: 'dd/MM/yyyy' }}</span>}
                            @else if (l.fechaEstimada && l.estadoEnvio !== 'cancelado') {<br /><span class="pequeno secundario">{{ 'cuenta.prevista' | t: { fecha: (l.fechaEstimada | date: 'dd/MM/yyyy') } }}</span>}
                          </td>
                          <td>{{ 'vender.origen.' + l.origenEnvio | t }}
                            @if (l.codigoQr) {<br /><button type="button" class="boton" (click)="verEtiqueta(l)">{{ 'punto.etiqueta' | t }}<span class="solo-lectores"> {{ l.numeroSeguimiento }}</span></button>}</td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              }
            }
          } @else if (s.estado === 'pendiente') {
            <app-aviso tipo="info" [titulo]="'vender.pendiente' | t">{{ 'vender.pendiente.texto' | t: { fecha: (s.fecha | date: 'dd/MM/yyyy') ?? '' } }}</app-aviso>
          } @else {
            <p class="entrada">{{ 'vender.entrada' | t }}</p>
            @if (s.estado === 'rechazada') {
              <app-aviso tipo="alerta" [titulo]="'vender.rechazada' | t">{{ s.motivoRechazo }} {{ 'vender.rechazada.texto' | t }}</app-aviso>
            }
            <form class="panel formulario" (ngSubmit)="solicitar()" aria-labelledby="t-solicitud">
              <h2 id="t-solicitud">{{ 'vender.solicitud' | t }}</h2>
              <div class="campo"><label for="v-que">{{ 'vender.que' | t }}</label>
                <textarea id="v-que" name="que" rows="4" maxlength="1000" aria-describedby="v-que-ayuda" [(ngModel)]="peticion.descripcion" campoError="descripcion" [errores]="errores"></textarea>
                <span id="v-que-ayuda" class="pequeno secundario">{{ 'vender.que.ayuda' | t }}</span></div>
              <div class="campo"><label for="v-dir">{{ 'vender.almacen' | t }}</label>
                <input id="v-dir" name="direccion" maxlength="255" autocomplete="street-address" aria-describedby="v-dir-ayuda" [(ngModel)]="peticion.direccion" campoError="direccion" [errores]="errores" />
                <span id="v-dir-ayuda" class="pequeno secundario">{{ 'vender.almacen.ayuda' | t }}</span></div>
              <div class="formulario__fila">
                <div class="campo"><label for="v-ciudad">{{ 'campo.ciudad' | t }}</label>
                  <input id="v-ciudad" name="ciudad" maxlength="100" autocomplete="address-level2" [(ngModel)]="peticion.ciudad" campoError="ciudad" [errores]="errores" /></div>
                <div class="campo"><label for="v-cp">{{ 'campo.codigo_postal' | t }}</label>
                  <input id="v-cp" name="cp" maxlength="5" inputmode="numeric" autocomplete="postal-code" [(ngModel)]="peticion.codigoPostal" campoError="codigoPostal" [errores]="errores" /></div>
              </div>
              <div class="formulario__acciones"><button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ (ocupado() ? 'comun.enviando' : 'vender.enviar') | t }}</button></div>
            </form>
          }
        }
      </app-estado-vista>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2rem 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    app-estado-vista { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1, h2, p { margin: 0; }
    h2 { font-size: var(--t-l); }
    .volver { display: inline-flex; min-height: 44px; align-items: center; justify-self: start; }
    .entrada { max-width: 65ch; }
    .panel { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; max-width: 52rem; }
    .campo { display: grid; gap: 0.375rem; align-content: start; }
    .campo label { font-weight: 500; }
    .filtro { max-width: 16rem; }
    .pestanas { display: flex; flex-wrap: wrap; gap: 0.5rem; border-bottom: 1px solid var(--borde); }
    .pestana { min-height: 44px; padding: 0 1rem; border: 0; border-bottom: 3px solid transparent; background: none; font: inherit; font-weight: 500; color: var(--texto-secundario); cursor: pointer; }
    .pestana--activa { border-bottom-color: var(--verde-oscuro); color: var(--verde-oscuro); font-weight: 700; }
    .pestana:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .vacio { padding: 1.25rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .productos, .fotos { list-style: none; margin: 0; padding: 0; }
    .productos { display: grid; gap: 0.75rem; }
    .producto { display: grid; grid-template-columns: 6rem minmax(0, 1fr) auto; gap: 1rem; align-items: center; padding: 0.75rem; background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); }
    .producto__datos { display: grid; gap: 0.25rem; overflow-wrap: anywhere; }
    .producto__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .opcion { display: flex; gap: 0.625rem; align-items: flex-start; min-height: 44px; padding-block: 0.375rem; cursor: pointer; }
    .opcion input { flex: none; margin-top: 0.2rem; }
    .vistas { display: grid; grid-template-columns: repeat(auto-fill, minmax(10rem, 1fr)); gap: 1rem; }
    .vista app-imagen-producto { max-width: 8rem; }
    .fotos { display: grid; grid-template-columns: repeat(auto-fill, minmax(7rem, 1fr)); gap: 0.75rem; }
    @media (max-width: 40rem) {
      .producto { grid-template-columns: 4.5rem minmax(0, 1fr); }
      .producto__acciones { grid-column: 1 / -1; }
    }
  `,
})
export class Vender {
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);

  protected readonly origenes: Origen[] = ['amason', 'vendedor'];
  protected readonly vistas = VISTAS;
  protected readonly medidas = ['altoCm', 'anchoCm', 'largoCm'] as const;
  /** Las fotos de cada lado elegidas en el formulario, que se suben al guardar. */
  private vistasElegidas: Partial<Record<Vista, File>> = {};
  protected readonly solicitud = signal<SolicitudVenta | null>(null);
  protected readonly productos = signal<ProductoVendedor[]>([]);
  protected readonly pedidos = signal<LineaVendida[]>([]);
  protected readonly categorias = signal<{ id: number; nombre: string }[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly pestana = signal<'productos' | 'pedidos'>('productos');
  protected readonly abierto = signal(false);
  protected readonly editando = signal<ProductoVendedor | null>(null);
  protected readonly etiqueta = signal<DatosEtiqueta | null>(null);
  protected readonly estado = signal('');
  protected readonly estados = computed(() => [...new Set(this.pedidos().map((l) => l.estadoEnvio))]);
  protected readonly filtrados = computed(() => this.pedidos().filter((l) => !this.estado() || l.estadoEnvio === this.estado()));
  protected readonly almacen = computed(() => {
    const s = this.solicitud();
    return s ? `${s.direccion}, ${s.codigoPostal} ${s.ciudad}` : '';
  });
  protected readonly errores = new Errores();
  protected peticion = { descripcion: '', direccion: '', ciudad: '', codigoPostal: '' };
  protected ficha = fichaVacia();

  constructor() {
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const s = await firstValueFrom(this.http.get<SolicitudVenta>('/api/vendedor/solicitud'));
      this.peticion = { descripcion: s.descripcion ?? '', direccion: s.direccion ?? '', ciudad: s.ciudad ?? '', codigoPostal: s.codigoPostal ?? '' };
      if (s.estado === 'aprobada' && s.activa) await this.leer();
      this.solicitud.set(s);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  private async leer(): Promise<void> {
    const [productos, pedidos] = await Promise.all([
      firstValueFrom(this.http.get<ProductoVendedor[]>('/api/vendedor/productos')),
      firstValueFrom(this.http.get<LineaVendida[]>('/api/vendedor/pedidos')),
    ]);
    this.productos.set(productos);
    this.pedidos.set(pedidos);
  }

  protected async solicitar(): Promise<void> {
    const p = this.peticion;
    const bien = this.errores.comprobar({
      descripcion: revisar(p.descripcion, obligatorio), direccion: revisar(p.direccion, obligatorio),
      ciudad: revisar(p.ciudad, obligatorio), codigoPostal: revisar(p.codigoPostal, obligatorio, codigoPostal),
    });
    if (!bien) return;
    if (await this.accion(() => firstValueFrom(this.http.post('/api/vendedor/solicitud', p)), t('vender.enviada'))) await this.cargar();
  }

  protected conIva(): number {
    return (Number(this.ficha.precio) || 0) * (1 + this.ficha.ivaPorcentaje / 100);
  }

  protected abrir(p: ProductoVendedor | null): void {
    this.errores.limpiar();
    this.errorAccion.set(null);
    this.hecho.set(null);
    this.ficha = p
      ? { sku: p.sku, nombre: p.nombre, descripcion: p.descripcion ?? '', idCategoria: p.idCategoria, precio: p.precio, ivaPorcentaje: p.ivaPorcentaje, stock: p.stock, pesoKg: p.pesoKg, origenEnvio: p.origenEnvio,
          altoCm: p.altoCm, anchoCm: p.anchoCm, largoCm: p.largoCm }
      : fichaVacia();
    this.editando.set(p);
    this.vistasElegidas = {};
    this.abierto.set(true);
    if (!this.categorias().length)
      this.http.get<{ id: number; nombre: string }[]>('/api/tienda/categorias').subscribe({ next: (c) => this.categorias.set(c), error: () => undefined });
  }

  /** La foto de ese lado que ya tiene el producto. */
  protected fotoDe(v: Vista): Foto | undefined {
    return this.editando()?.fotos.find((f) => f.vista === v);
  }

  protected otrasFotos(): Foto[] {
    return this.editando()?.fotos.filter((f) => !f.vista) ?? [];
  }

  protected elegirVista(v: Vista, e: Event): void {
    const fichero = (e.target as HTMLInputElement).files?.[0];
    if (fichero) this.vistasElegidas[v] = fichero;
    else delete this.vistasElegidas[v];
  }

  protected cerrar(): void {
    this.abierto.set(false);
    this.editando.set(null);
  }

  protected async guardar(campo: HTMLInputElement): Promise<void> {
    const f = this.ficha;
    const fotos = Array.from(campo.files ?? []);
    const antes = this.editando();
    const bien = this.errores.comprobar({
      nombre: revisar(f.nombre, obligatorio), precio: revisar(f.precio, obligatorio, numero({ min: 0.01, max: 100_000, decimales: 2 })),
      stock: revisar(f.stock, obligatorio, numero({ min: 0, max: 100_000 })), pesoKg: revisar(f.pesoKg, obligatorio, numero({ min: 0.01, max: 9999.99, decimales: 2 })),
      fotos: errorFotos(fotos, VISTAS.length + this.otrasFotos().length), origen: f.origenEnvio ? null : t('vender.origen.falta'),
      ...Object.fromEntries(this.medidas.map((m) => [m, revisar(f[m], obligatorio, numero({ min: 0.1, max: 9999.99, decimales: 2 }))])),
      // Las cuatro fotos son obligatorias: sin ellas no se puede generar el modelo 3D
      ...Object.fromEntries(VISTAS.map((v) => {
        const elegida = this.vistasElegidas[v];
        const error = elegida ? errorFotos([elegida]) : this.fotoDe(v) ? null : t('vender.vista.falta');
        return ['vista_' + v, error];
      })),
    });
    if (!bien) return;
    // Al editar va también el stock que se veía: la API solo aplica la diferencia y no pisa lo vendido entretanto
    const cuerpo = { ...f, sku: f.sku.trim() || null, descripcion: f.descripcion.trim() || null, stockVisto: antes?.stock ?? null };
    let id = antes?.id ?? 0;
    await this.accion(async () => {
      if (antes) await firstValueFrom(this.http.put(`/api/vendedor/productos/${id}`, cuerpo));
      else id = (await firstValueFrom(this.http.post<{ id: number }>('/api/vendedor/productos', cuerpo))).id;
      try {
        for (const [vista, foto] of Object.entries(this.vistasElegidas)) {
          const datos = new FormData();
          datos.append('fichero', foto, foto.name);
          await firstValueFrom(this.http.post(`/api/vendedor/productos/${id}/fotos`, datos, { params: { vista } }));
        }
        for (const foto of fotos) {
          const datos = new FormData();
          datos.append('fichero', foto, foto.name);
          await firstValueFrom(this.http.post(`/api/vendedor/productos/${id}/fotos`, datos));
        }
      } finally {
        // El producto ya está guardado aunque falle una foto: se vuelve a la lista para no crearlo dos veces
        await this.leer();
        this.cerrar();
      }
    }, t('vender.guardado', { nombre: f.nombre.trim() }));
  }

  protected async borrarFoto(f: Foto): Promise<void> {
    const p = this.editando()!;
    const si = await this.confirmacion.preguntar({ titulo: t('vender.fotos.borrar.titulo'), mensaje: t('vender.fotos.borrar.mensaje'), confirmar: t('vender.fotos.borrar'), peligro: true });
    if (!si) return;
    await this.accion(async () => {
      await firstValueFrom(this.http.delete(`/api/vendedor/productos/${p.id}/fotos/${f.id}`));
      await this.leer();
      this.editando.update((x) => (x ? { ...x, fotos: x.fotos.filter((y) => y.id !== f.id) } : x));
    }, t('vender.fotos.borrada'));
  }

  protected async retirar(p: ProductoVendedor): Promise<void> {
    if (p.activo) {
      const si = await this.confirmacion.preguntar({ titulo: t('vender.retirar.titulo', { nombre: p.nombre }), mensaje: t('vender.retirar.mensaje'), confirmar: t('vender.retirar'), peligro: true });
      if (!si) return;
    }
    await this.accion(async () => {
      await firstValueFrom(this.http.put(`/api/vendedor/productos/${p.id}/activo`, { activo: !p.activo }));
      await this.leer();
    }, t(p.activo ? 'vender.retirado' : 'vender.publicado', { nombre: p.nombre }));
  }

  protected verEtiqueta(l: LineaVendida): void {
    const lineas = this.pedidos().filter((x) => x.numeroSeguimiento === l.numeroSeguimiento).map((x) => `${x.cantidad} × ${x.producto}`);
    this.etiqueta.set({ codigoQr: l.codigoQr!, numero: l.numeroSeguimiento!, lineas });
    window.scrollTo({ top: 0 });
  }

  private async accion(hacer: () => Promise<unknown>, texto: string): Promise<boolean> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      this.hecho.set(texto);
      return true;
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      return false;
    } finally {
      this.ocupado.set(false);
    }
  }
}
