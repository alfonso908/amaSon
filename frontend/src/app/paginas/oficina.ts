import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { descargar, seVe, verFichero } from '../core/ficheros';
import { SesionServicio } from '../core/sesion';
import { T, t } from '../core/textos';
import { Regla, correo, cuentaAmason, dia, dni, maximo, numero, obligatorio, password, periodo, revisar, telefono } from '../core/validar';
import { CampoError, Errores } from '../ui/error-campo';
import { Aviso } from '../ui/aviso';
import { Confirmacion } from '../ui/confirmacion';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Creado, ESTILOS_OFICINA, PantallaOficina, Paginador } from './admin/comun';
import { DestinoArchivos, errorCarpeta } from './admin/destino-archivos';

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
  carpeta: string;
  extension: string;
  /** Hasta dónde llega él con este documento; en los compartidos, lo que le dejaron. */
  nivel: 'leer' | 'editar' | 'total';
}
interface DocumentosDe {
  documentos: DocumentoVista[];
  departamentos: { id: number; nombre: string }[];
  veTodos: boolean;
  departamento: number;
  carpeta: string;
  carpetas: string[];
  hayMas: boolean;
}
interface VersionVista {
  version: number;
  subidoPor: string;
  fecha: string;
  comentario: string | null;
  extension: string;
}
interface Compartido {
  permisos: { id: number; con: string; nivel: string; fecha: string }[];
  departamentos: { id: number; nombre: string }[];
  personas: { id: number; nombre: string }[];
}
interface DestinoClase {
  clase: string;
  departamento: number | null;
  carpeta: string;
}
interface Historial {
  versiones: VersionVista[];
  accesos: { fecha: string; usuario: string | null; accion: string; resultado: string }[];
}

const TIPOS_DOCUMENTO = ['otro', 'factura', 'albaran', 'reclamacion'];
/** Las mismas que acepta la API; aquí solo para avisar antes de subir. */
const EXTENSIONES = ['pdf', 'doc', 'docx', 'xls', 'xlsx', 'ppt', 'pptx', 'odt', 'ods', 'odp', 'txt', 'csv', 'png', 'jpg', 'jpeg', 'gif', 'webp', 'zip'];
const TAMANO_MAXIMO = 10 * 1024 * 1024;

/** Qué falla en el fichero elegido, o null. La API lo vuelve a comprobar. */
export function errorFichero(f: File | undefined): string | null {
  if (!f) return t('oficina.documentos.falta_fichero');
  if (f.size === 0) return t('oficina.documentos.fichero_vacio');
  if (f.size > TAMANO_MAXIMO) return t('oficina.documentos.fichero_grande');
  if (!EXTENSIONES.includes(f.name.split('.').pop()?.toLowerCase() ?? '')) return t('oficina.documentos.fichero_tipo');
  return null;
}

/** Un archivo elegido para subir, con el nombre y el tipo que tendrá el documento. */
interface Pendiente {
  id: number;
  fichero: File;
  nombre: string;
  tipo: string;
  /** Si ya hay uno con ese nombre: guardar los dos en vez de una versión nueva. */
  aparte: boolean;
  error: string | null;
  estado: 'pendiente' | 'subiendo' | 'error';
}

/**
 * El documento que se llama igual y es del mismo tipo de fichero. «tarifas (1).xlsx», el nombre que pone el navegador
 * al descargarlo otra vez, también es «tarifas».
 */
export function mismoDocumento<D extends Pick<DocumentoVista, 'nombre' | 'extension' | 'eliminado' | 'nivel'>>(
  documentos: D[], nombre: string, fichero: string): D | undefined {
  const buscado = nombre.toLowerCase();
  const extension = fichero.split('.').pop()?.toLowerCase();
  const posibles = documentos.filter((d) => !d.eliminado && d.nivel !== 'leer' && d.extension === extension);
  return posibles.find((d) => d.nombre.toLowerCase() === buscado)
    ?? posibles.find((d) => d.nombre.toLowerCase() === buscado.replace(/ ?\(\d+\)$/, ''));
}

/** Para no añadir dos veces el mismo archivo. */
function clave(f: File): string {
  return `${f.name}|${f.size}|${f.lastModified}`;
}

/**
 * Archivos del departamento organizados en carpetas, como un drive. Arriba se elige el departamento (si puede ver
 * otros), se busca en todas las carpetas o se filtra por tipo; la ruta de la carpeta abierta se puede pulsar para subir.
 */
@Component({
  selector: 'app-documentos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, DestinoArchivos, EstadoVista, EtiquetaEstado, T],
  // Se pueden soltar archivos en cualquier parte de la pantalla: abre el panel de subir con ellos
  host: { '(dragover)': 'encima($event)', '(dragleave)': 'fuera($event)', '(drop)': 'soltar($event)' },
  template: `
    <h1>{{ 'oficina.documentos.titulo' | t }}</h1>
    <p class="intro">{{ (datos()?.veTodos ? 'oficina.documentos.intro_todos' : 'oficina.documentos.intro') | t }}</p>
    <details class="ayuda">
      <summary>{{ 'archivos.ayuda.titulo' | t }}</summary>
      <ul>
        @for (a of ayuda; track a) { <li>{{ 'archivos.ayuda.' + a | t }}</li> }
      </ul>
    </details>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <form class="barra filtros" role="search" (ngSubmit)="cargar()">
      @if ((datos()?.departamentos?.length ?? 0) > 1) {
        <div>
          <label for="filtro-dep">{{ 'oficina.documentos.departamento' | t }}</label>
          <select id="filtro-dep" name="dep" [(ngModel)]="filtro.departamento" (ngModelChange)="abrir('')">
            @for (d of datos()?.departamentos ?? []; track d.id) { <option [ngValue]="d.id">{{ d.nombre }}</option> }
          </select>
        </div>
      }
      <div class="crece">
        <label for="filtro-buscar">{{ 'oficina.documentos.buscar' | t }}</label>
        <input id="filtro-buscar" name="buscar" type="search" [(ngModel)]="filtro.buscar" />
      </div>
      <div>
        <label for="filtro-tipo">{{ 'oficina.documentos.tipo' | t }}</label>
        <select id="filtro-tipo" name="tipo" [(ngModel)]="filtro.tipo" (ngModelChange)="cargar()">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (tp of tipos; track tp) { <option [value]="tp">{{ 'oficina.documentos.tipo.' + tp | t }}</option> }
        </select>
      </div>
      <div>
        <label for="filtro-orden">{{ 'oficina.documentos.orden' | t }}</label>
        <select id="filtro-orden" name="orden" [(ngModel)]="filtro.orden" (ngModelChange)="cargar()">
          <option value="fecha">{{ 'oficina.documentos.orden.modificado' | t }}</option>
          <option value="nombre">{{ 'oficina.documentos.orden.nombre' | t }}</option>
          <option value="tipo">{{ 'oficina.documentos.orden.tipo' | t }}</option>
        </select>
      </div>
      <label class="casilla"><input type="checkbox" name="eliminados" [(ngModel)]="filtro.eliminados" (ngModelChange)="cargar()" /> {{ 'oficina.documentos.ver_eliminados' | t }}</label>
      @if (datos()?.veTodos === false) {
        <label class="casilla"><input type="checkbox" name="compartidos" [(ngModel)]="filtro.compartidos" (ngModelChange)="cargar()" /> {{ 'oficina.documentos.compartidos' | t }}</label>
      }
      <button type="submit" class="boton">{{ 'oficina.buscar' | t }}</button>
    </form>

    @if (buscando()) {
      <p class="ruta">
        {{ (ultimaBusqueda() ? 'oficina.documentos.resultados' : 'oficina.documentos.compartidos_texto') | t: { texto: ultimaBusqueda() } }}
        <button type="button" class="boton boton--texto" (click)="abrir(filtro.carpeta)">{{ 'oficina.documentos.quitar_busqueda' | t }}</button>
      </p>
    } @else {
      <nav class="ruta" [attr.aria-label]="'oficina.documentos.ruta' | t">
        <ol>
          <li><button type="button" class="boton boton--texto" (click)="abrir('')" [attr.aria-current]="carpeta() === '' ? 'page' : null">{{ nombreDepartamento() }}</button></li>
          @for (paso of pasos(); track paso.ruta) {
            <li><button type="button" class="boton boton--texto" (click)="abrir(paso.ruta)" [attr.aria-current]="paso.ruta === carpeta() ? 'page' : null">{{ paso.nombre }}</button></li>
          }
        </ol>
      </nav>
    }

    @if (puede('editar') && !buscando()) {
      <div class="acciones crear">
        <button type="button" class="boton boton--oscuro" [attr.aria-expanded]="panel() === 'subir'" (click)="alternar('subir')">{{ 'oficina.documentos.subir' | t }}</button>
        <button type="button" class="boton" [attr.aria-expanded]="panel() === 'carpeta'" (click)="alternar('carpeta')">{{ 'oficina.documentos.carpeta.nueva' | t }}</button>
        @if (puede('total')) {
          <button type="button" class="boton" [attr.aria-expanded]="panel() === 'destinos'" (click)="verDestinos()">{{ 'archivos.auto.titulo' | t }}</button>
        }
        @if (panel()) {
          <button type="button" class="cerrar-panel" [disabled]="ocupado()" (click)="cerrarPanel()"
                  [attr.aria-label]="'oficina.documentos.cerrar_panel' | t" [attr.title]="'oficina.documentos.cerrar_panel' | t"><span aria-hidden="true">&times;</span></button>
        }
      </div>

      @if (panel() === 'subir') {
        <form class="panel" (ngSubmit)="subir()" novalidate>
          <h2>{{ 'oficina.documentos.subir_en' | t: { carpeta: carpeta() || nombreDepartamento() } }}</h2>
          <div class="soltar" [class.soltar--encima]="arrastrando()">
            <p>{{ 'oficina.documentos.soltar' | t }}</p>
            <label class="boton boton--fichero">
              {{ 'oficina.documentos.elegir' | t }}
              <input #ficheroNuevo id="doc-fichero" type="file" multiple class="solo-lectores" [attr.accept]="aceptar"
                     (change)="elegidos(ficheroNuevo)" aria-describedby="ayuda-fichero" />
            </label>
            <p id="ayuda-fichero" class="pequeno secundario">{{ 'oficina.documentos.fichero.ayuda_varios' | t }}</p>
          </div>

          @if (pendientes().length > 0) {
            <ul class="pendientes" [attr.aria-label]="'oficina.documentos.elegidos' | t: { n: pendientes().length }">
              @for (p of pendientes(); track p.id) {
                <li [class.pendiente--error]="p.error">
                  <p class="pendiente-fichero">
                    <strong>{{ p.fichero.name }}</strong> <span class="pequeno secundario">{{ tamano(p.fichero.size) }}</span>
                    @if (p.estado === 'subiendo') { <span class="pequeno" role="status">{{ 'comun.enviando' | t }}</span> }
                  </p>
                  <div class="barra">
                    <div class="crece">
                      <label [for]="'doc-nombre-' + p.id">{{ 'oficina.documentos.nombre' | t }}</label>
                      <input [id]="'doc-nombre-' + p.id" [name]="'nombre-' + p.id" [(ngModel)]="p.nombre" maxlength="150" [disabled]="ocupado()"
                             [attr.placeholder]="sinExtension(p.fichero.name)" [attr.aria-describedby]="p.error ? 'err-doc-' + p.id : null" />
                    </div>
                    <div>
                      <label [for]="'doc-tipo-' + p.id">{{ 'oficina.documentos.tipo' | t }}</label>
                      <select [id]="'doc-tipo-' + p.id" [name]="'tipo-' + p.id" [(ngModel)]="p.tipo" [disabled]="ocupado()">
                        @for (tp of tipos; track tp) { <option [value]="tp">{{ 'oficina.documentos.tipo.' + tp | t }}</option> }
                      </select>
                    </div>
                    <button type="button" class="boton" [disabled]="ocupado()" (click)="quitar(p)"
                            [attr.aria-label]="'oficina.documentos.quitar_de' | t: { nombre: p.fichero.name }">{{ 'oficina.documentos.quitar' | t }}</button>
                  </div>
                  @if (repetido(p); as ya) {
                    <div class="repetido">
                      <label [for]="'doc-repe-' + p.id">{{ 'archivos.repetido' | t: { nombre: ya.nombre } }}</label>
                      <select [id]="'doc-repe-' + p.id" [name]="'repe-' + p.id" [(ngModel)]="p.aparte" [disabled]="ocupado()">
                        <option [ngValue]="false">{{ 'archivos.repetido.version' | t }}</option>
                        <option [ngValue]="true">{{ 'archivos.repetido.aparte' | t }}</option>
                      </select>
                    </div>
                  }
                  @if (p.error) { <p [id]="'err-doc-' + p.id" class="error-campo">{{ p.error }}</p> }
                </li>
              }
            </ul>
          }

          <div class="acciones">
            <button type="submit" class="boton boton--oscuro" [disabled]="ocupado() || pendientes().length === 0">
              {{ (ocupado() ? 'comun.enviando' : pendientes().length > 1 ? 'oficina.documentos.subir_n' : 'oficina.documentos.subir') | t: { n: pendientes().length } }}
            </button>
            @if (pendientes().length > 1) {
              <button type="button" class="boton" [disabled]="ocupado()" (click)="pendientes.set([])">{{ 'oficina.documentos.quitar_todos' | t }}</button>
            }
          </div>
        </form>
      }

      @if (panel() === 'destinos') {
        <section class="panel">
          <h2>{{ 'archivos.auto.titulo' | t }}</h2>
          <p class="intro">{{ 'archivos.auto.texto' | t }}</p>
          <ul class="destinos">
            @for (x of destinos(); track x.clase) {
              <li>
                <p><strong>{{ 'archivos.auto.' + x.clase | t }}</strong><br />{{ dondeVa(x) }}</p>
                @if (cambiando() === x.clase) {
                  @if (x.clase === 'reclamacion') {
                    <div>
                      <label for="destino-rec">{{ 'oficina.documentos.carpeta.nombre' | t }}</label>
                      <input id="destino-rec" name="destino-rec" maxlength="60" [(ngModel)]="nombreCarpeta"
                             [attr.aria-invalid]="errores.carpeta ? true : null" [attr.aria-describedby]="errores.carpeta ? 'err-destino-rec' : null" />
                      @if (errores.carpeta) { <p id="err-destino-rec" class="error-campo">{{ errores.carpeta }}</p> }
                    </div>
                  } @else {
                    <app-destino-archivos #nuevoDestino id="destino-auto" [inicial]="x" />
                  }
                  <div class="acciones">
                    <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="guardarDestino(x)">{{ (ocupado() ? 'comun.guardando' : 'oficina.guardar') | t }}</button>
                    <button type="button" class="boton" (click)="cambiando.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
                  </div>
                } @else {
                  <button type="button" class="boton" (click)="cambiarDestino(x)" [attr.aria-label]="'archivos.auto.cambiar_de' | t: { clase: ('archivos.auto.' + x.clase | t) }">{{ 'archivos.auto.cambiar' | t }}</button>
                }
              </li>
            } @empty { <li role="status">{{ 'comun.cargando' | t }}</li> }
          </ul>
        </section>
      }

      @if (panel() === 'carpeta') {
        <form class="panel" (ngSubmit)="crearCarpeta()" novalidate>
          <h2>{{ 'oficina.documentos.carpeta.nueva_en' | t: { carpeta: carpeta() || nombreDepartamento() } }}</h2>
          <div class="barra">
            <div class="crece">
              <label for="carpeta-nombre">{{ 'oficina.documentos.carpeta.nombre' | t }}</label>
              <input id="carpeta-nombre" name="carpeta" [(ngModel)]="nombreCarpeta" maxlength="60"
                     [attr.aria-invalid]="errores.carpeta ? true : null" [attr.aria-describedby]="errores.carpeta ? 'err-carpeta' : null" />
              @if (errores.carpeta) { <p id="err-carpeta" class="error-campo">{{ errores.carpeta }}</p> }
            </div>
            <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'oficina.documentos.carpeta.crear') | t }}</button>
          </div>
        </form>
      }
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="subcarpetas().length === 0 && (datos()?.documentos?.length ?? 0) === 0"
                      [textoVacio]="(buscando() ? 'oficina.documentos.vacio' : 'oficina.documentos.carpeta_vacia') | t" (reintentar)="cargar()">
      @if (datos()?.hayMas) { <p class="secundario">{{ 'archivos.hay_mas' | t }}</p> }
      <div class="tabla-contenedor">
        <table class="tabla tabla--tarjetas">
          <caption class="solo-lectores">{{ carpeta() || nombreDepartamento() }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'oficina.documentos.nombre' | t }}</th><th scope="col">{{ 'oficina.documentos.tipo' | t }}</th>
              <th scope="col">{{ (buscando() ? 'oficina.documentos.donde' : 'oficina.documentos.version') | t }}</th>
              <th scope="col">{{ 'oficina.documentos.modificado' | t }}</th><th scope="col">{{ 'oficina.acciones' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (c of subcarpetas(); track c) {
              <tr>
                <td>
                  @if (renombrando() === c) {
                    <form class="en-linea" (ngSubmit)="renombrar(c)" novalidate>
                      <label [for]="'ren-' + $index" class="solo-lectores">{{ 'oficina.documentos.carpeta.nombre' | t }}</label>
                      <input [id]="'ren-' + $index" name="nombre" [(ngModel)]="nombreCarpeta" maxlength="60"
                             [attr.aria-invalid]="errores.carpeta ? true : null" [attr.aria-describedby]="errores.carpeta ? 'err-ren' : null" />
                      <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'oficina.documentos.carpeta.guardar') | t }}</button>
                      <button type="button" class="boton" (click)="renombrando.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
                      @if (errores.carpeta) { <p id="err-ren" class="error-campo">{{ errores.carpeta }}</p> }
                    </form>
                  } @else {
                    <button type="button" class="boton boton--texto nombre-carpeta" (click)="abrir(c)">{{ ultimo(c) }}</button>
                  }
                </td>
                <td>{{ 'oficina.documentos.carpeta' | t }}</td>
                <td></td><td></td>
                <td>
                  @if (puede('editar') && renombrando() !== c) {
                    <div class="acciones">
                      <button type="button" class="boton" (click)="empezarRenombrar(c)">{{ 'oficina.documentos.carpeta.renombrar' | t }}</button>
                      <button type="button" class="boton boton--peligro" (click)="borrarCarpeta(c)">{{ 'oficina.documentos.carpeta.borrar' | t }}</button>
                    </div>
                  }
                </td>
              </tr>
            }
            @for (d of datos()?.documentos ?? []; track d.id) {
              <tr>
                <td>
                  @if (nombrando() === d.id) {
                    <form class="en-linea" (ngSubmit)="renombrarDocumento(d)" novalidate>
                      <label [for]="'nom-' + d.id" class="solo-lectores">{{ 'oficina.documentos.nombre' | t }}</label>
                      <input [id]="'nom-' + d.id" name="nombre" [(ngModel)]="nombreDocumento" maxlength="150" />
                      <button type="submit" class="boton boton--oscuro" [disabled]="ocupado() || !nombreDocumento.trim()">{{ (ocupado() ? 'comun.guardando' : 'oficina.documentos.carpeta.guardar') | t }}</button>
                      <button type="button" class="boton" (click)="nombrando.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
                    </form>
                  } @else {
                    {{ d.nombre }} <span class="pequeno secundario">{{ d.extension.toUpperCase() }}</span>
                  }
                  @if (d.eliminado) { <app-etiqueta-estado estado="eliminado" /> }
                </td>
                <td [attr.data-etiqueta]="'oficina.documentos.tipo' | t">{{ 'oficina.documentos.tipo.' + d.tipo | t }}</td>
                @if (buscando()) {
                  <td>
                    @if (esMio(d)) { <button type="button" class="boton boton--texto" (click)="irA(d)">{{ d.departamento }}{{ d.carpeta ? ' / ' + d.carpeta : '' }}</button> }
                    @else { {{ 'oficina.documentos.compartido_por' | t: { departamento: d.departamento } }} }
                  </td>
                } @else {
                  <td class="num" [attr.data-etiqueta]="'oficina.documentos.version' | t">{{ d.version }}</td>
                }
                <td [attr.data-etiqueta]="'oficina.documentos.modificado' | t">{{ d.fecha | date: 'dd/MM/yyyy HH:mm' }}<br /><span class="pequeno secundario">{{ d.subidoPor }}</span></td>
                <td>
                  <div class="acciones">
                    @if (seVe('.' + d.extension)) {
                      <button type="button" class="boton" (click)="ver(d)" [attr.aria-label]="'archivos.ver_de' | t: { nombre: d.nombre }">{{ 'oficina.ver' | t }}</button>
                    }
                    <button type="button" class="boton" (click)="bajar(d)">{{ 'oficina.descargar' | t }}</button>
                    @if (puede('editar') && d.nivel !== 'leer' && !d.eliminado) {
                      <label class="boton boton--fichero">
                        {{ 'oficina.documentos.nueva_version' | t }}
                        <input type="file" class="solo-lectores" [attr.accept]="aceptar" (change)="nuevaVersion(d, $event)" />
                      </label>
                    }
                    <button type="button" class="boton" [attr.aria-expanded]="masDe() === d.id" [attr.aria-label]="'archivos.mas_de' | t: { nombre: d.nombre }"
                            (click)="masDe.set(masDe() === d.id ? null : d.id)">{{ (masDe() === d.id ? 'archivos.menos' : 'archivos.mas') | t }}</button>
                  </div>
                  @if (masDe() === d.id) {
                  <div class="acciones mas">
                    <button type="button" class="boton" [attr.aria-expanded]="abierto() === d.id" (click)="verHistorial(d)">{{ 'oficina.documentos.historial' | t }}</button>
                    @if (puede('editar') && d.nivel === 'total' && !d.eliminado) {
                      <button type="button" class="boton" (click)="empezarNombre(d)">{{ 'oficina.documentos.carpeta.renombrar' | t }}</button>
                      <button type="button" class="boton" [attr.aria-expanded]="moviendo() === d.id" (click)="empezarMover(d)">{{ 'oficina.documentos.mover' | t }}</button>
                    }
                    @if (puede('editar') && esMio(d) && !d.eliminado) {
                      <button type="button" class="boton" [attr.aria-expanded]="compartiendo() === d.id" (click)="verCompartido(d)">{{ 'oficina.documentos.compartir' | t }}</button>
                    }
                    @if (puede('editar') && d.nivel === 'total') {
                      <button type="button" class="boton" [class.boton--peligro]="!d.eliminado" (click)="eliminar(d)">
                        {{ (d.eliminado ? 'oficina.documentos.recuperar' : 'oficina.documentos.eliminar') | t }}
                      </button>
                    }
                  </div>
                  }
                  @if (moviendo() === d.id) {
                    <form class="en-linea mover" (ngSubmit)="mover(d)">
                      <label [for]="'mover-' + d.id">{{ 'oficina.documentos.mover_a' | t }}</label>
                      <select [id]="'mover-' + d.id" name="destino" [(ngModel)]="destino">
                        <option value="">{{ d.departamento }}</option>
                        @for (c of datos()?.carpetas ?? []; track c) { <option [value]="c">{{ c }}</option> }
                      </select>
                      <button type="submit" class="boton boton--oscuro" [disabled]="ocupado() || destino === d.carpeta">{{ (ocupado() ? 'comun.guardando' : 'oficina.documentos.mover') | t }}</button>
                      <button type="button" class="boton" (click)="moviendo.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
                    </form>
                  }
                </td>
              </tr>
              @if (compartiendo() === d.id) {
                <tr>
                  <td colspan="5">
                    @if (compartido(); as c) {
                      <h3 class="compartir-titulo">{{ 'oficina.documentos.compartir.titulo' | t: { nombre: d.nombre } }}</h3>
                      <ul class="compartido">
                        @for (p of c.permisos; track p.id) {
                          <li>
                            <span><strong>{{ p.con }}</strong>: {{ 'oficina.documentos.nivel.' + p.nivel | t }}</span>
                            <button type="button" class="boton" [disabled]="ocupado()" (click)="dejarDeCompartir(d, p.id)"
                                    [attr.aria-label]="'oficina.documentos.compartir.quitar_de' | t: { con: p.con }">{{ 'oficina.documentos.compartir.quitar' | t }}</button>
                          </li>
                        } @empty { <li>{{ 'oficina.documentos.compartir.nadie' | t }}</li> }
                      </ul>
                      <form class="barra" (ngSubmit)="compartir(d)">
                        <div>
                          <label [for]="'comp-dep-' + d.id">{{ 'oficina.documentos.compartir.con' | t }}</label>
                          <select [id]="'comp-dep-' + d.id" name="con" [(ngModel)]="compartirCon.con">
                            <optgroup [label]="'oficina.documentos.departamento' | t">@for (o of c.departamentos; track o.id) { <option [value]="'d' + o.id">{{ o.nombre }}</option> }</optgroup>
                            <optgroup [label]="'oficina.documentos.compartir.persona' | t">@for (o of c.personas; track o.id) { <option [value]="'p' + o.id">{{ o.nombre }}</option> }</optgroup>
                          </select>
                        </div>
                        <div>
                          <label [for]="'comp-niv-' + d.id">{{ 'oficina.documentos.nivel' | t }}</label>
                          <select [id]="'comp-niv-' + d.id" name="nivel" [(ngModel)]="compartirCon.nivel">
                            <option value="leer">{{ 'oficina.documentos.nivel.leer' | t }}</option>
                            <option value="editar">{{ 'oficina.documentos.nivel.editar' | t }}</option>
                          </select>
                        </div>
                        <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'oficina.documentos.compartir') | t }}</button>
                      </form>
                    } @else {
                      <p role="status">{{ 'comun.cargando' | t }}</p>
                    }
                  </td>
                </tr>
              }
              @if (abierto() === d.id) {
                <tr>
                  <td colspan="5">
                    @if (historial(); as h) {
                      <div class="historial">
                        <section>
                          <h3>{{ 'oficina.documentos.versiones' | t }}</h3>
                          <ul>
                            @for (v of h.versiones; track v.version) {
                              <li>
                                <button type="button" class="boton boton--texto" (click)="bajar(d, v)">{{ 'oficina.documentos.version_bajar' | t: { n: v.version, extension: v.extension.toUpperCase() } }}</button>
                                {{ v.subidoPor }}, {{ v.fecha | date: 'dd/MM/yyyy HH:mm' }}@if (v.comentario) {<span>. {{ v.comentario }}</span>}
                                @if (v.version === d.version) { <span class="secundario">&ngsp;({{ 'archivos.version_actual' | t }})</span> }
                                @else if (puede('editar') && d.nivel !== 'leer' && !d.eliminado) {
                                  <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="recuperarVersion(d, v)"
                                          [attr.aria-label]="'archivos.recuperar_version_n' | t: { n: v.version }">{{ 'archivos.recuperar_version' | t }}</button>
                                }
                              </li>
                            }
                          </ul>
                        </section>
                        <section>
                          <h3>{{ 'oficina.documentos.accesos' | t }}</h3>
                          @if (h.accesos.length === 0) { <p>{{ 'oficina.documentos.sin_accesos' | t }}</p> }
                          <ul>
                            @for (a of h.accesos; track $index) {
                              <li>{{ a.fecha | date: 'dd/MM/yyyy HH:mm' }}: {{ a.usuario ?? ('oficina.sistema' | t) }}, {{ a.accion.replaceAll('_', ' ') }} <app-etiqueta-estado [estado]="a.resultado" /></li>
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
    .barra .crece { flex: 1 1 14rem; }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-weight: 400; }
    .ruta { margin: 0 0 1rem; display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
    .ruta ol { list-style: none; display: flex; flex-wrap: wrap; align-items: center; margin: 0; padding: 0; }
    .ruta li + li::before { content: '/'; margin: 0 0.375rem; color: var(--texto-secundario); }
    .ruta [aria-current] { font-weight: 700; text-decoration: none; color: var(--texto); }
    .crear { margin-bottom: 1rem; }
    /* El recuadro se ve pequeño, pero se puede pulsar en 44 px */
    .cerrar-panel { margin-left: auto; width: var(--alto-control); height: var(--alto-control); padding: 0; display: grid; place-items: center;
                    background: none; border: 0; color: var(--verde-oscuro); cursor: pointer; }
    .cerrar-panel span { width: 1.75rem; height: 1.75rem; display: grid; place-items: center; border-radius: 6px;
                         background: rgba(255, 154, 118, 0.35); border: 1px solid rgba(255, 154, 118, 0.6);
                         font-size: 1.25rem; font-weight: 700; line-height: 1; }
    .cerrar-panel:hover span { background: rgba(255, 154, 118, 0.6); }
    .cerrar-panel:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; border-radius: var(--radio-control); }
    .cerrar-panel:disabled { opacity: 0.6; cursor: default; }
    .nombre-carpeta { font-weight: 700; }
    .en-linea { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; }
    .en-linea input, .en-linea select { width: auto; flex: 1 1 10rem; }
    .mover, .mas { margin-top: 0.5rem; }
    .ayuda { margin-bottom: 1rem; }
    .ayuda summary { width: fit-content; padding: 0.625rem 0; font-weight: 700; color: var(--verde-oscuro); cursor: pointer; }
    .ayuda ul { margin: 0; padding-left: 1.25rem; display: grid; gap: 0.25rem; max-width: 70ch; }
    .repetido { display: grid; gap: 0.25rem; }
    .error-campo { margin: 0; color: var(--error); font-weight: 500; flex: 1 1 100%; }
    .boton--fichero { cursor: pointer; }
    .boton--fichero:focus-within { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .historial { display: grid; grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr)); gap: 1rem; }
    .historial h3 { font-size: var(--t-m); margin: 0 0 0.5rem; }
    .historial ul { margin: 0; padding-left: 1.25rem; display: grid; gap: 0.25rem; }
    .destinos, .compartido { list-style: none; margin: 0; padding: 0; }
    .destinos li { display: grid; gap: 0.5rem; justify-items: start; padding: 0.75rem 0; border-top: 1px solid var(--borde); }
    .destinos p { margin: 0; }
    .destinos app-destino-archivos { width: 100%; }
    .compartir-titulo { font-size: var(--t-m); margin: 0; }
    .compartido { margin: 0.5rem 0 0.75rem; display: grid; gap: 0.5rem; }
    .compartido li { display: flex; flex-wrap: wrap; gap: 0.5rem 1rem; align-items: center; }
    .soltar { display: grid; justify-items: center; gap: 0.5rem; padding: 1.5rem 1rem; margin-bottom: 1rem; text-align: center;
              border: 2px dashed var(--borde); border-radius: var(--radio-panel); }
    .soltar p { margin: 0; }
    .soltar--encima { border-color: var(--verde-oscuro); background: var(--verde-claro); }
    .pendientes { list-style: none; margin: 0 0 1rem; padding: 0; display: grid; gap: 0.75rem; }
    .pendientes li { padding: 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); display: grid; gap: 0.5rem; }
    .pendientes .barra { margin: 0; align-items: end; }
    .pendiente--error { border-color: var(--error) !important; }
    .pendiente-fichero { margin: 0; display: flex; flex-wrap: wrap; gap: 0.25rem 0.75rem; align-items: baseline; overflow-wrap: anywhere; }
  `,
})
export class Documentos extends PantallaOficina<DocumentosDe> {
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly seVe = seVe;
  protected readonly tipos = TIPOS_DOCUMENTO;
  protected readonly aceptar = EXTENSIONES.map((e) => '.' + e).join(',');
  protected readonly abierto = signal<number | null>(null);
  protected readonly historial = signal<Historial | null>(null);
  protected readonly panel = signal<'subir' | 'carpeta' | 'destinos' | null>(null);
  protected readonly destinos = signal<DestinoClase[]>([]);
  /** El tipo de archivo al que se le está cambiando la carpeta. */
  protected readonly cambiando = signal<string | null>(null);
  private readonly nuevoDestino = viewChild<DestinoArchivos>('nuevoDestino');
  protected readonly compartiendo = signal<number | null>(null);
  protected readonly compartido = signal<Compartido | null>(null);
  /** «con»: d3 es el departamento 3 y p5, la persona 5. */
  protected compartirCon = { con: '', nivel: 'leer' };
  protected readonly renombrando = signal<string | null>(null);
  protected readonly moviendo = signal<number | null>(null);
  /** El documento con las acciones menos habituales a la vista, y el que está cambiando de nombre. */
  protected readonly masDe = signal<number | null>(null);
  protected readonly nombrando = signal<number | null>(null);
  protected nombreDocumento = '';
  protected readonly ayuda = ['editar', 'version', 'anterior', 'buscar', 'automatico'];
  protected readonly ultimaBusqueda = signal('');
  protected filtro = { departamento: null as number | null, carpeta: '', buscar: '', tipo: '', orden: 'fecha', eliminados: false, compartidos: false };
  private readonly viendoCompartidos = signal(false);
  /** Los archivos elegidos o soltados, cada uno con su nombre y su tipo, hasta que se suben. */
  protected readonly pendientes = signal<Pendiente[]>([]);
  protected readonly arrastrando = signal(false);
  private siguientePendiente = 1;
  protected nombreCarpeta = '';
  protected destino = '';
  protected errores: { fichero?: string | null; carpeta?: string | null } = {};

  protected readonly carpeta = computed(() => this.datos()?.carpeta ?? '');
  protected readonly buscando = computed(() => this.datos() !== null && (this.ultimaBusqueda() !== '' || this.viendoCompartidos()));
  protected readonly pasos = computed(() => {
    const partes = this.carpeta() ? this.carpeta().split('/') : [];
    return partes.map((nombre, i) => ({ nombre, ruta: partes.slice(0, i + 1).join('/') }));
  });
  /** Las carpetas que cuelgan directamente de la abierta. */
  protected readonly subcarpetas = computed(() => {
    if (this.buscando()) return [];
    const base = this.carpeta() ? this.carpeta() + '/' : '';
    return (this.datos()?.carpetas ?? []).filter((c) => c.startsWith(base) && c !== this.carpeta() && !c.slice(base.length).includes('/'));
  });
  protected readonly nombreDepartamento = computed(() => {
    const d = this.datos();
    return d?.departamentos.find((x) => x.id === d.departamento)?.nombre ?? t('oficina.documentos.titulo');
  });

  constructor() {
    super();
    // Desde una factura se llega ya a su carpeta
    const { departamento, carpeta } = inject(ActivatedRoute).snapshot.queryParams;
    if (departamento) Object.assign(this.filtro, { departamento: Number(departamento), carpeta: carpeta ?? '' });
    void this.cargar();
  }

  override async cargar(): Promise<void> {
    this.ultimaBusqueda.set(this.filtro.buscar.trim());
    this.viendoCompartidos.set(this.filtro.compartidos);
    await super.cargar();
    const d = this.datos();
    if (d) {
      this.filtro.departamento = d.departamento;
      this.filtro.carpeta = d.carpeta;
    }
  }

  protected url(): string {
    return '/api/documentos';
  }
  protected override parametros() {
    const f = this.filtro;
    return { departamento: f.departamento ?? '', carpeta: f.carpeta, buscar: f.buscar.trim(), tipo: f.tipo, orden: f.orden, eliminados: f.eliminados, compartidos: f.compartidos };
  }

  protected puede(nivel: 'editar' | 'total'): boolean {
    return this.sesion.tienePermiso('documentos', nivel);
  }

  /** De un departamento suyo: lo mueve y lo comparte él. Lo que le han compartido, no. */
  protected esMio(d: DocumentoVista): boolean {
    return this.datos()?.departamentos.some((x) => x.id === d.idDepartamento) ?? false;
  }

  protected dondeVa(x: DestinoClase): string {
    const carpeta = x.carpeta || t('archivos.destino.principal');
    return x.departamento === null
      ? t('archivos.auto.su_departamento', { carpeta })
      : `${this.datos()?.departamentos.find((d) => d.id === x.departamento)?.nombre ?? ''} / ${carpeta}`;
  }

  protected async verDestinos(): Promise<void> {
    this.cambiando.set(null);
    this.alternar('destinos');
    if (this.panel() === 'destinos') await this.leerDestinos();
  }

  private async leerDestinos(): Promise<void> {
    try {
      this.destinos.set(await firstValueFrom(this.http.get<DestinoClase[]>('/api/documentos/destinos')));
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      this.panel.set(null);
    }
  }

  protected cambiarDestino(x: DestinoClase): void {
    this.errores = {};
    this.nombreCarpeta = x.carpeta;
    this.cambiando.set(x.clase);
  }

  protected async guardarDestino(x: DestinoClase): Promise<void> {
    if (x.clase === 'reclamacion') {
      this.errores = { carpeta: errorCarpeta(this.nombreCarpeta) };
      if (this.errores.carpeta) return;
    }
    const valor = x.clase === 'reclamacion' ? { departamento: null, carpeta: this.nombreCarpeta.trim() } : this.nuevoDestino()?.valor();
    if (!valor) return;
    if (await this.accion(() => firstValueFrom(this.http.put(`/api/documentos/destinos/${x.clase}`, valor)), t('archivos.auto.guardado'))) {
      this.cambiando.set(null);
      this.nombreCarpeta = '';
      await this.leerDestinos();
    }
  }

  protected async verCompartido(d: DocumentoVista): Promise<void> {
    if (this.compartiendo() === d.id) return this.compartiendo.set(null);
    this.compartiendo.set(d.id);
    this.compartido.set(null);
    await this.leerCompartido(d.id);
  }

  private async leerCompartido(id: number): Promise<void> {
    try {
      const c = await firstValueFrom(this.http.get<Compartido>(`/api/documentos/${id}/permisos`));
      const posibles = [...c.departamentos.map((x) => 'd' + x.id), ...c.personas.map((x) => 'p' + x.id)];
      if (!posibles.includes(this.compartirCon.con)) this.compartirCon.con = posibles[0] ?? '';
      this.compartido.set(c);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      this.compartiendo.set(null);
    }
  }

  protected async compartir(d: DocumentoVista): Promise<void> {
    const { con, nivel } = this.compartirCon;
    const cuerpo = { nivel, [con[0] === 'p' ? 'usuario' : 'departamento']: Number(con.slice(1)) };
    if (await this.accion(() => firstValueFrom(this.http.put(`/api/documentos/${d.id}/permisos`, cuerpo)),
      t('oficina.documentos.compartir.hecho', { nombre: d.nombre }), false)) await this.leerCompartido(d.id);
  }

  protected async dejarDeCompartir(d: DocumentoVista, idPermiso: number): Promise<void> {
    if (await this.accion(() => firstValueFrom(this.http.delete(`/api/documentos/${d.id}/permisos/${idPermiso}`)),
      t('oficina.documentos.compartir.quitado', { nombre: d.nombre }), false)) await this.leerCompartido(d.id);
  }

  protected ultimo(ruta: string): string {
    return ruta.slice(ruta.lastIndexOf('/') + 1);
  }

  protected abrir(carpeta: string): void {
    this.filtro.carpeta = carpeta;
    this.hecho.set(null);
    this.filtro.buscar = '';
    this.filtro.compartidos = false;
    this.compartiendo.set(null);
    this.abierto.set(null);
    this.moviendo.set(null);
    this.renombrando.set(null);
    this.masDe.set(null);
    this.nombrando.set(null);
    void this.cargar();
  }

  /** Desde un resultado de búsqueda, abre la carpeta donde está. */
  protected irA(d: DocumentoVista): void {
    this.filtro.departamento = d.idDepartamento;
    this.abrir(d.carpeta);
  }

  protected alternar(p: 'subir' | 'carpeta' | 'destinos'): void {
    this.errores = {};
    this.nombreCarpeta = '';
    this.panel.set(this.panel() === p ? null : p);
  }

  /** Se suelta en la carpeta abierta: solo quien puede subir y no en una búsqueda. */
  private puedeSoltar(e: DragEvent): boolean {
    return this.puede('editar') && !this.buscando() && !!e.dataTransfer?.types.includes('Files');
  }

  protected encima(e: DragEvent): void {
    if (!this.puedeSoltar(e)) return;
    e.preventDefault();
    e.dataTransfer!.dropEffect = 'copy';
    this.arrastrando.set(true);
  }

  protected fuera(e: DragEvent): void {
    // Solo cuando sale de la pantalla, no al pasar de un elemento a otro dentro de ella
    if (!(e.currentTarget as HTMLElement).contains(e.relatedTarget as Node | null)) this.arrastrando.set(false);
  }

  protected soltar(e: DragEvent): void {
    this.arrastrando.set(false);
    if (!this.puedeSoltar(e)) return;
    e.preventDefault();
    this.anadir(Array.from(e.dataTransfer!.files));
  }

  /** Cierra el panel abierto (subir o carpeta nueva) y olvida los archivos que no se llegaron a subir. */
  protected cerrarPanel(): void {
    this.errores = {};
    this.nombreCarpeta = '';
    this.pendientes.set([]);
    this.panel.set(null);
  }

  protected elegidos(campo: HTMLInputElement): void {
    this.anadir(Array.from(campo.files ?? []));
    campo.value = '';   // así se puede volver a elegir el mismo
  }

  /** Añade a la lista los que no estaban ya. Cada uno empieza con el nombre de su fichero, que se puede cambiar. */
  private anadir(ficheros: File[]): void {
    const ya = new Set(this.pendientes().map((p) => clave(p.fichero)));
    const nuevos = ficheros.filter((f) => !ya.has(clave(f))).map((f): Pendiente => ({
      id: this.siguientePendiente++, fichero: f, nombre: this.sinExtension(f.name), tipo: 'otro', aparte: false, error: errorFichero(f), estado: 'pendiente',
    }));
    if (nuevos.length === 0) return;
    this.hecho.set(null);
    this.errorAccion.set(null);
    this.panel.set('subir');
    this.pendientes.update((l) => [...l, ...nuevos]);
  }

  /** El documento que ya hay en esta carpeta con ese nombre. Al buscar salen los de otras carpetas: esos no cuentan. */
  protected repetido(p: Pendiente): DocumentoVista | undefined {
    const aqui = (this.datos()?.documentos ?? []).filter((d) => d.idDepartamento === this.datos()?.departamento && d.carpeta === this.carpeta());
    return mismoDocumento(aqui, p.nombre.trim() || this.sinExtension(p.fichero.name), p.fichero.name);
  }

  protected quitar(p: Pendiente): void {
    this.pendientes.update((l) => l.filter((x) => x !== p));
  }

  protected sinExtension(nombre: string): string {
    const punto = nombre.lastIndexOf('.');
    return (punto > 0 ? nombre.slice(0, punto) : nombre).slice(0, 150);
  }

  protected tamano(bytes: number): string {
    return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1).replace('.', ',')} MB`;
  }

  /**
   * Sube los archivos de uno en uno, cada uno con su nombre y su tipo. Los que fallan se quedan en la lista con su
   * error, para corregirlos o quitarlos; los que suben, salen de ella.
   */
  protected async subir(): Promise<void> {
    const lista = this.pendientes();
    if (lista.length === 0) return;
    for (const p of lista) p.error = errorFichero(p.fichero);
    if (lista.some((p) => p.error)) {
      this.pendientes.set([...lista]);
      this.errorAccion.set(t('oficina.documentos.revisa_archivos'));
      return;
    }
    this.ocupado.set(true);
    this.hecho.set(null);
    this.errorAccion.set(null);
    const subidos: string[] = [];
    for (const p of lista) {
      p.estado = 'subiendo';
      this.pendientes.set([...this.pendientes()]);
      // Sin nombre, la API usa el del fichero
      const nombre = p.nombre.trim();
      const datos = new FormData();
      const ya = p.aparte ? undefined : this.repetido(p);
      if (!ya) {
        if (nombre) datos.set('nombre', nombre);
        datos.set('tipo', p.tipo);
        datos.set('departamento', String(this.datos()?.departamento ?? ''));
        datos.set('carpeta', this.carpeta());
      }
      datos.set('fichero', p.fichero);
      try {
        await firstValueFrom(this.http.post(ya ? `/api/documentos/${ya.id}/version` : '/api/documentos', datos));
        subidos.push(ya?.nombre ?? (nombre || p.fichero.name));
        this.pendientes.update((l) => l.filter((x) => x !== p));
      } catch (e) {
        p.estado = 'error';
        p.error = mensajeDeError(e);
        this.pendientes.set([...this.pendientes()]);
      }
    }
    this.ocupado.set(false);
    const fallidos = this.pendientes().length;
    if (subidos.length > 0) {
      this.hecho.set(subidos.length === 1
        ? t('oficina.documentos.subido_ok', { nombre: subidos[0] })
        : t('oficina.documentos.subidos_ok', { n: subidos.length }));
      await this.cargar();
    }
    if (fallidos > 0) this.errorAccion.set(t('oficina.documentos.no_subidos', { n: fallidos }));
    else this.panel.set(null);
  }

  protected async crearCarpeta(): Promise<void> {
    this.errores = { carpeta: errorCarpeta(this.nombreCarpeta) };
    if (this.errores.carpeta) return;
    const nombre = this.nombreCarpeta.trim();
    const cuerpo = { departamento: this.datos()?.departamento, carpeta: this.carpeta(), nombre };
    if (await this.accion(() => firstValueFrom(this.http.post('/api/documentos/carpetas', cuerpo)), t('oficina.documentos.carpeta.creada', { nombre }))) {
      this.panel.set(null);
      this.nombreCarpeta = '';
    }
  }

  protected empezarRenombrar(c: string): void {
    this.errores = {};
    this.nombreCarpeta = this.ultimo(c);
    this.renombrando.set(c);
  }

  protected async renombrar(c: string): Promise<void> {
    this.errores = { carpeta: errorCarpeta(this.nombreCarpeta) };
    if (this.errores.carpeta) return;
    const nombre = this.nombreCarpeta.trim();
    const cuerpo = { departamento: this.datos()?.departamento, carpeta: c, nombre };
    if (await this.accion(() => firstValueFrom(this.http.put('/api/documentos/carpetas', cuerpo)), t('oficina.documentos.carpeta.renombrada', { nombre }))) {
      this.renombrando.set(null);
    }
  }

  protected async borrarCarpeta(c: string): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('oficina.documentos.carpeta.borrar.titulo', { nombre: this.ultimo(c) }),
      mensaje: t('oficina.documentos.carpeta.borrar.mensaje'),
      confirmar: t('oficina.documentos.carpeta.borrar'),
      peligro: true,
    });
    if (!si) return;
    const params = { departamento: String(this.datos()?.departamento ?? ''), carpeta: c };
    await this.accion(() => firstValueFrom(this.http.delete('/api/documentos/carpetas', { params })), t('oficina.documentos.carpeta.borrada', { nombre: this.ultimo(c) }));
  }

  protected empezarNombre(d: DocumentoVista): void {
    this.nombreDocumento = d.nombre;
    this.nombrando.set(d.id);
  }

  protected async renombrarDocumento(d: DocumentoVista): Promise<void> {
    const nombre = this.nombreDocumento.trim();
    if (await this.accion(() => firstValueFrom(this.http.put(`/api/documentos/${d.id}/nombre`, { nombre })), t('archivos.nombre_ok', { nombre }))) {
      this.nombrando.set(null);
    }
  }

  protected async recuperarVersion(d: DocumentoVista, v: VersionVista): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('archivos.recuperar_version.titulo', { n: v.version, nombre: d.nombre }),
      mensaje: t('archivos.recuperar_version.mensaje'),
      confirmar: t('archivos.recuperar_version'),
    });
    if (!si) return;
    if (await this.accion(() => firstValueFrom(this.http.post(`/api/documentos/${d.id}/versiones/${v.version}/recuperar`, {})),
      t('archivos.recuperar_version.hecho', { n: v.version, nombre: d.nombre }))) await this.leerHistorial(d.id);
  }

  protected empezarMover(d: DocumentoVista): void {
    this.destino = d.carpeta;
    this.moviendo.set(this.moviendo() === d.id ? null : d.id);
  }

  protected async mover(d: DocumentoVista): Promise<void> {
    const donde = this.destino || d.departamento;
    const hecho = t('oficina.documentos.movido_ok', { nombre: d.nombre, carpeta: donde });
    if (await this.accion(() => firstValueFrom(this.http.put(`/api/documentos/${d.id}/carpeta`, { carpeta: this.destino })), hecho)) {
      this.moviendo.set(null);
    }
  }

  protected async nuevaVersion(d: DocumentoVista, evento: Event): Promise<void> {
    const campo = evento.target as HTMLInputElement;
    const fichero = campo.files?.[0];
    const error = errorFichero(fichero);
    if (error || !fichero) {
      this.errorAccion.set(error);
      campo.value = '';
      return;
    }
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

  /** Una versión anterior se baja con su número y con la extensión que tenía entonces. */
  protected async ver(d: DocumentoVista): Promise<void> {
    this.errorAccion.set(null);
    try {
      await verFichero(this.http, `/api/documentos/${d.id}/fichero`, `${d.nombre}.${d.extension}`);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async bajar(d: DocumentoVista, v?: VersionVista): Promise<void> {
    this.errorAccion.set(null);
    try {
      await descargar(this.http, `/api/documentos/${d.id}/fichero${v ? '?version=' + v.version : ''}`,
        v ? `${d.nombre} v${v.version}.${v.extension}` : `${d.nombre}.${d.extension}`);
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
  imports: [FormsModule, DatePipe, CurrencyPipe, Aviso, CampoError, EstadoVista, EtiquetaEstado, T],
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
          <div><label for="inf-desde">{{ 'oficina.desde' | t }}</label><input id="inf-desde" name="desde" type="date" [max]="hoy" [(ngModel)]="nuevo.desde" required campoError="desde" [errores]="errores" /></div>
          <div><label for="inf-hasta">{{ 'oficina.hasta' | t }}</label><input id="inf-hasta" name="hasta" type="date" [max]="hoy" [(ngModel)]="nuevo.hasta" required campoError="hasta" [errores]="errores" /></div>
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
  protected readonly errores = new Errores();
  protected readonly hoy = dia();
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
    this.errorAccion.set(null);
    if (!this.errores.comprobar(periodo(this.nuevo.desde, this.nuevo.hasta, true))) return;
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
    this.hecho.set(null);
    try {
      const guardado = await descargar(this.http, `/api/informes/${i.id}/csv`, `${i.tipo}_${i.desde}_${i.hasta}.csv`);
      if (guardado) this.hecho.set(t('archivos.descargado_y_guardado'));
      else this.errorAccion.set(t('archivos.descargado_sin_guardar'));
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
  imports: [FormsModule, DatePipe, Aviso, CampoError, EstadoVista, EtiquetaEstado, T],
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
                <textarea [id]="'resp-' + s.id" [name]="'resp-' + s.id" [(ngModel)]="respuestas[s.id]" maxlength="5000" [campoError]="'resp-' + s.id" [errores]="errores"></textarea>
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
  protected readonly errores = new Errores();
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
    if (!this.errores.comprobar({ ['resp-' + s.id]: respuesta ? null : t('oficina.solicitudes.falta') })) return;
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
  imports: [FormsModule, DatePipe, Aviso, CampoError, EstadoVista, EtiquetaEstado, Paginador, T],
  template: `
    <h1>{{ 'oficina.caja.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.caja.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    <form class="barra" (ngSubmit)="buscar()">
      <div><label for="cn-desde">{{ 'oficina.desde' | t }}</label><input id="cn-desde" name="desde" type="date" [(ngModel)]="filtro.desde" campoError="desde" [errores]="errores" /></div>
      <div><label for="cn-hasta">{{ 'oficina.hasta' | t }}</label><input id="cn-hasta" name="hasta" type="date" [(ngModel)]="filtro.hasta" campoError="hasta" [errores]="errores" /></div>
      <div>
        <label for="cn-resultado">{{ 'oficina.caja.resultado' | t }}</label>
        <select id="cn-resultado" name="resultado" [(ngModel)]="filtro.resultado">
          <option value="">{{ 'oficina.todos' | t }}</option>
          <option value="correcto">{{ 'estado.correcto' | t }}</option>
          <option value="error">{{ 'estado.error' | t }}</option>
        </select>
      </div>
      <div>
        <label for="cn-usuario">{{ 'oficina.caja.usuario' | t }}</label>
        <select id="cn-usuario" name="usuario" [(ngModel)]="filtro.idUsuario">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (u of opciones()?.usuarios ?? []; track u.id) { <option [value]="u.id">{{ u.nombre }}</option> }
        </select>
      </div>
      <div>
        <label for="cn-accion">{{ 'oficina.caja.accion' | t }}</label>
        <select id="cn-accion" name="accion" [(ngModel)]="filtro.accion">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (a of opciones()?.acciones ?? []; track a) { <option [value]="a">{{ a.replaceAll('_', ' ') }}</option> }
        </select>
      </div>
      <div>
        <label for="cn-tabla">{{ 'oficina.caja.tabla' | t }}</label>
        <select id="cn-tabla" name="tabla" [(ngModel)]="filtro.tabla">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (x of opciones()?.tablas ?? []; track x) { <option [value]="x">{{ x.replaceAll('_', ' ') }}</option> }
        </select>
      </div>
      <button type="submit" class="boton boton--oscuro">{{ 'oficina.buscar' | t }}</button>
      <button type="button" class="boton" [disabled]="ocupado()" (click)="exportar()">{{ 'oficina.caja.exportar' | t }}</button>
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
                <td>{{ r.accion.replaceAll('_', ' ') }}</td>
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
  protected readonly errores = new Errores();
  protected filtro = { desde: '', hasta: '', resultado: '', tabla: '', accion: '', idUsuario: '' };
  protected readonly opciones = signal<{ acciones: string[]; tablas: string[]; usuarios: { id: number; nombre: string }[] } | null>(null);
  protected pagina = 1;
  private readonly tamano = 50;

  constructor() {
    super();
    this.cargar();
    this.http.get<NonNullable<ReturnType<typeof this.opciones>>>('/api/caja-negra/opciones').subscribe({ next: (o) => this.opciones.set(o), error: () => undefined });
  }

  protected url(): string {
    return '/api/caja-negra';
  }
  protected override parametros() {
    return { ...this.filtro, pagina: this.pagina, tamano: this.tamano };
  }
  /** Todo lo que cumple el filtro, no solo la página que se ve. */
  protected async exportar(): Promise<void> {
    if (!this.errores.comprobar(periodo(this.filtro.desde, this.filtro.hasta))) return;
    const params = new URLSearchParams(Object.entries(this.filtro).filter(([, v]) => v));
    await this.accion(() => descargar(this.http, `/api/caja-negra/csv?${params}`, `caja_negra_${dia()}.csv`), t('oficina.caja.exportada'), false);
  }
  protected paginas(): number {
    return Math.max(1, Math.ceil((this.datos()?.total ?? 0) / this.tamano));
  }
  protected buscar(): void {
    if (!this.errores.comprobar(periodo(this.filtro.desde, this.filtro.hasta))) return;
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

interface RolVista {
  id: number;
  nombre: string;
  departamento: string;
  /** Creado por la oficina: se puede borrar. */
  propio: boolean;
  personas: number;
  permisos: number;
}

@Component({
  selector: 'app-empleados',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, RouterLink, Aviso, CampoError, EstadoVista, EstadoCuenta, T],
  template: `
    <h1>{{ 'oficina.empleados.titulo' | t }}</h1>
    <p class="intro">{{ 'oficina.empleados.intro' | t }}</p>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    @if (puedeEditar()) {
      <details class="panel" [open]="abierto()" (toggle)="abierto.set($any($event.target).open)">
        <summary><h2>{{ 'oficina.empleados.alta' | t }}</h2></summary>
        <form class="alta" (ngSubmit)="crear()">
          <div><label for="emp-nombre">{{ 'oficina.empleados.nombre' | t }}</label><input id="emp-nombre" name="nombre" [(ngModel)]="nuevo.nombre" maxlength="100" required autocomplete="off" campoError="nombre" [errores]="errores" /></div>
          <div><label for="emp-apellidos">{{ 'oficina.empleados.apellidos' | t }}</label><input id="emp-apellidos" name="apellidos" [(ngModel)]="nuevo.apellidos" maxlength="150" autocomplete="off" /></div>
          <div><label for="emp-dni">{{ 'oficina.empleados.dni' | t }}</label><input id="emp-dni" name="dni" [(ngModel)]="nuevo.dni" maxlength="9" autocapitalize="characters" autocomplete="off" campoError="dni" [errores]="errores" /></div>
          <div><label for="emp-telefono">{{ 'oficina.empleados.telefono' | t }}</label><input id="emp-telefono" name="telefono" type="tel" [(ngModel)]="nuevo.telefono" maxlength="20" autocomplete="off" campoError="telefono" [errores]="errores" /></div>
          <div>
            <label for="emp-cuenta">{{ 'oficina.empleados.cuenta' | t }}</label>
            <span class="cuenta"><input id="emp-cuenta" name="cuenta" [(ngModel)]="nuevo.cuenta" maxlength="75" required autocomplete="off" aria-describedby="emp-cuenta-ayuda" campoError="cuenta" [errores]="errores" /><span>&#64;amason.com</span></span>
            <span id="emp-cuenta-ayuda" class="pequeno secundario">{{ 'oficina.empleados.cuenta.ayuda' | t }}</span>
          </div>
          <div><label for="emp-usuario">{{ 'oficina.empleados.usuario' | t }}</label><input id="emp-usuario" name="usuario" [(ngModel)]="nuevo.nombreUsuario" maxlength="50" autocomplete="off" /></div>
          <div>
            <label for="emp-rol">{{ 'oficina.empleados.rol' | t }}</label>
            <select id="emp-rol" name="rol" [(ngModel)]="nuevo.idRol" required campoError="rol" [errores]="errores">
              @for (r of roles(); track r.id) { <option [ngValue]="r.id">{{ r.nombre }} ({{ r.departamento }})</option> }
            </select>
          </div>
          <div><label for="emp-puesto">{{ 'oficina.empleados.puesto' | t }}</label><input id="emp-puesto" name="puesto" [(ngModel)]="nuevo.puesto" maxlength="100" autocomplete="off" /></div>
          <div>
            <label for="emp-password">{{ 'oficina.empleados.password' | t }}</label>
            <input id="emp-password" name="password" type="password" [(ngModel)]="nuevo.password" required autocomplete="new-password" aria-describedby="emp-password-ayuda" campoError="password" [errores]="errores" />
            <span id="emp-password-ayuda" class="pequeno secundario">{{ 'oficina.empleados.password.ayuda' | t }}</span>
          </div>
          <label class="casilla"><input type="checkbox" name="copiar" [(ngModel)]="nuevo.copiarPermisos" /> {{ 'oficina.empleados.copiar' | t }}</label>
          <div class="acciones"><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'oficina.empleados.crear' | t }}</button></div>
        </form>
      </details>
    }

    <details class="panel">
      <summary><h2>{{ 'oficina.roles.titulo' | t }}</h2></summary>
      <p class="intro">{{ 'oficina.roles.intro' | t }}</p>
      <ul class="roles">
        @for (r of roles(); track r.id) {
          <li>
            <span><strong>{{ r.nombre }}</strong> ({{ r.departamento }}): {{ 'oficina.roles.resumen' | t: { permisos: r.permisos, personas: r.personas } }}</span>
            @if (r.propio && sesion.tienePermiso('empleados', 'total')) {
              <button type="button" class="boton boton--peligro" [disabled]="ocupado()" [attr.aria-label]="('oficina.documentos.eliminar' | t) + ' ' + r.nombre" (click)="borrarRol(r)">{{ 'oficina.documentos.eliminar' | t }}</button>
            }
          </li>
        }
      </ul>
      @if (sesion.tienePermiso('empleados', 'total')) {
        @if (rol; as x) {
          <form class="alta" (ngSubmit)="crearRol()" [attr.aria-label]="'oficina.roles.nuevo' | t">
            <div><label for="rol-nombre">{{ 'oficina.empleados.nombre' | t }}</label><input id="rol-nombre" name="nombre" maxlength="50" [(ngModel)]="x.nombre" campoError="rol-nombre" [errores]="errores" /></div>
            <div><label for="rol-dep">{{ 'oficina.documentos.departamento' | t }}</label>
              <select id="rol-dep" name="departamento" [(ngModel)]="x.idDepartamento" campoError="rol-dep" [errores]="errores">
                @for (d of departamentos(); track d.id) { <option [ngValue]="d.id">{{ d.nombre }}</option> }
              </select></div>
            <fieldset class="permisos-rol">
              <legend>{{ 'oficina.roles.permisos' | t }}</legend>
              @for (p of catalogo(); track p.codigo) {
                <div><label [for]="'rol-' + p.codigo">{{ p.descripcion ?? p.codigo }}</label>
                  <select [id]="'rol-' + p.codigo" [name]="'rol-' + p.codigo" [(ngModel)]="x.niveles[p.codigo]">
                    <option [ngValue]="undefined">{{ 'oficina.empleados.sin_permiso' | t }}</option>
                    @for (n of ['leer', 'editar', 'total']; track n) { <option [ngValue]="n">{{ 'oficina.empleados.nivel.' + n | t }}</option> }
                  </select></div>
              }
            </fieldset>
            <div class="acciones">
              <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (ocupado() ? 'comun.guardando' : 'oficina.roles.crear') | t }}</button>
              <button type="button" class="boton" (click)="rol = null">{{ 'oficina.documentos.cancelar' | t }}</button>
            </div>
          </form>
        } @else {
          <button type="button" class="boton" (click)="abrirRol()">{{ 'oficina.roles.nuevo' | t }}</button>
        }
      }
    </details>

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
    .alta > .acciones { display: flex; }
    .roles { list-style: none; margin: 0 0 1rem; padding: 0; }
    .roles li { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.5rem; padding: 0.5rem 0; border-bottom: 1px solid var(--borde); }
    .permisos-rol { grid-column: 1 / -1; display: grid; grid-template-columns: repeat(auto-fit, minmax(15rem, 1fr)); gap: 0.75rem 1rem; margin: 0; padding: 0; border: 0; }
    .permisos-rol legend { font-weight: 700; margin-bottom: 0.5rem; }
    .permisos-rol > div { display: grid; gap: 0.25rem; align-content: end; }
    .cuenta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem; }
    .cuenta input { flex: 1; min-width: 0; }
    .casilla { display: flex; gap: 0.5rem; align-items: center; min-height: 44px; font-weight: 400; }
  `,
})
export class Empleados extends PantallaOficina<EmpleadoVista[]> {
  protected readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly roles = signal<RolVista[]>([]);
  protected readonly catalogo = signal<PermisoEmpleado[]>([]);
  protected readonly departamentos = signal<{ id: number; nombre: string }[]>([]);
  protected rol: { nombre: string; idDepartamento: number | null; niveles: Record<string, string | undefined> } | null = null;
  protected readonly abierto = signal(false);
  protected readonly errores = new Errores();
  protected buscar = '';
  protected nuevo = this.vacio();

  constructor() {
    super();
    this.cargar();
    this.cargarRoles();
  }

  private cargarRoles(): void {
    this.http.get<RolVista[]>('/api/empleados/roles').subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
  }

  protected async abrirRol(): Promise<void> {
    this.errores.limpiar();
    this.errorAccion.set(null);
    try {
      const [permisos, departamentos] = await Promise.all([
        firstValueFrom(this.http.get<PermisoEmpleado[]>('/api/empleados/permisos')), firstValueFrom(this.http.get<{ id: number; nombre: string }[]>('/api/empleados/departamentos')),
      ]);
      this.departamentos.set(departamentos);
      this.rol = { nombre: '', idDepartamento: departamentos[0]?.id ?? null, niveles: {} };
      this.catalogo.set(permisos);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    }
  }

  protected async crearRol(): Promise<void> {
    const r = this.rol!;
    if (!this.errores.comprobar({ 'rol-nombre': revisar(r.nombre, obligatorio, maximo(50)), 'rol-dep': revisar(r.idDepartamento, obligatorio) })) return;
    const permisos = Object.entries(r.niveles).filter(([, nivel]) => nivel).map(([codigo, nivel]) => ({ codigo, nivel }));
    if (await this.accion(() => firstValueFrom(this.http.post('/api/empleados/roles', { nombre: r.nombre, idDepartamento: r.idDepartamento, permisos })), t('admin.guardado', { nombre: r.nombre }), false)) {
      this.rol = null;
      this.cargarRoles();
    }
  }

  protected async borrarRol(r: RolVista): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('flota.borrar.titulo', { nombre: r.nombre }), mensaje: t('flota.borrar.mensaje'), confirmar: t('oficina.documentos.eliminar'), peligro: true,
    });
    if (si && await this.accion(() => firstValueFrom(this.http.delete(`/api/empleados/roles/${r.id}`)), t('flota.borrado', { nombre: r.nombre }), false)) this.cargarRoles();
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
    const n = this.nuevo;
    this.errorAccion.set(null);
    const bien = this.errores.comprobar({
      nombre: revisar(n.nombre, obligatorio), dni: revisar(n.dni, dni), telefono: revisar(n.telefono, telefono),
      cuenta: revisar(n.cuenta, obligatorio, cuentaAmason), rol: revisar(n.idRol, obligatorio), password: revisar(n.password, obligatorio, password),
    });
    if (!bien) return;
    const nombre = this.nuevo.nombre;
    if (await this.accion(() => firstValueFrom(this.http.post<Creado>('/api/empleados', this.nuevo)), t('oficina.empleados.creado_ok', { nombre }))) {
      this.nuevo = this.vacio();
      this.abierto.set(false);
    }
  }
}

/** Datos personales de un trabajador que se pueden corregir desde su ficha. */
interface DatosEmpleado {
  nombre: string;
  apellidos: string | null;
  dni: string | null;
  telefono: string | null;
  puesto: string | null;
  nombreUsuario: string | null;
}

@Component({
  selector: 'app-empleado-ficha',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, RouterLink, Aviso, CampoError, EstadoVista, EstadoCuenta, T],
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
            <div><dt>{{ 'oficina.empleados.dni' | t }}</dt><dd>{{ d.datos.dni ?? '-' }}</dd></div>
            <div><dt>{{ 'oficina.empleados.telefono' | t }}</dt><dd>{{ d.datos.telefono ?? '-' }}</dd></div>
          </dl>
          @if (puede('editar')) {
            @if (editando()) {
              <form class="rejilla separado" (ngSubmit)="guardarDatos()" [attr.aria-label]="('admin.editar' | t) + ' ' + d.empleado.nombre">
                <div>
                  <label for="editar-nombre">{{ 'oficina.empleados.nombre' | t }}</label>
                  <input id="editar-nombre" name="nombre" [(ngModel)]="ficha.nombre" maxlength="100" autocomplete="off" campoError="editarNombre" [errores]="errores" />
                </div>
                <div>
                  <label for="editar-apellidos">{{ 'oficina.empleados.apellidos' | t }}</label>
                  <input id="editar-apellidos" name="apellidos" [(ngModel)]="ficha.apellidos" maxlength="150" autocomplete="off" campoError="editarApellidos" [errores]="errores" />
                </div>
                <div>
                  <label for="editar-dni">{{ 'oficina.empleados.dni' | t }}</label>
                  <input id="editar-dni" name="dni" [(ngModel)]="ficha.dni" maxlength="9" autocomplete="off" campoError="editarDni" [errores]="errores" />
                </div>
                <div>
                  <label for="editar-telefono">{{ 'oficina.empleados.telefono' | t }}</label>
                  <input id="editar-telefono" name="telefono" type="tel" [(ngModel)]="ficha.telefono" maxlength="20" autocomplete="off" campoError="editarTelefono" [errores]="errores" />
                </div>
                <div>
                  <label for="editar-puesto">{{ 'oficina.empleados.puesto' | t }}</label>
                  <input id="editar-puesto" name="puesto" [(ngModel)]="ficha.puesto" maxlength="100" autocomplete="off" campoError="editarPuesto" [errores]="errores" />
                </div>
                <div>
                  <label for="editar-usuario">{{ 'oficina.empleados.usuario' | t }}</label>
                  <input id="editar-usuario" name="nombreUsuario" [(ngModel)]="ficha.nombreUsuario" maxlength="50" autocomplete="off" campoError="editarUsuario" [errores]="errores" />
                </div>
                <div class="acciones ancho-completo">
                  <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'admin.guardar' | t }}</button>
                  <button type="button" class="boton" [disabled]="ocupado()" (click)="editando.set(false)">{{ 'oficina.documentos.cancelar' | t }}</button>
                </div>
              </form>
            } @else {
              <div class="acciones separado">
                <button type="button" class="boton" [disabled]="ocupado()" (click)="editar(d.datos)">{{ 'admin.editar' | t }}<span class="solo-lectores"> {{ d.empleado.nombre }}</span></button>
              </div>
            }
          }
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
                  <input id="ficha-password" name="password" type="password" [(ngModel)]="password" autocomplete="new-password" aria-describedby="ficha-password-ayuda" campoError="password" [errores]="errores" />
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
  styles: ESTILOS_OFICINA + ` .separado { margin-top: 1rem; } .cabecera-ficha h2 { margin: 0; } th[scope='row'] { font-weight: 500; text-align: left; }
    .rejilla { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0.75rem; align-items: start; }
    .rejilla > div:not(.acciones) { display: grid; gap: 0.25rem; }
    .rejilla input { width: 100%; }
    .ancho-completo { grid-column: 1 / -1; }`,
})
export class EmpleadoFicha extends PantallaOficina<{ empleado: EmpleadoVista; permisos: PermisoEmpleado[]; datos: DatosEmpleado }> {
  readonly id = input.required<string>();
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly nivelesPosibles = ['leer', 'editar', 'total'];
  protected niveles: Record<string, string | null> = {};
  protected readonly errores = new Errores();
  protected password = '';
  protected readonly editando = signal(false);
  protected ficha = { nombre: '', apellidos: '', dni: '', telefono: '', puesto: '', nombreUsuario: '' };

  constructor() {
    super();
    effect(() => void (this.id() && this.cargar()));
  }

  protected editar(d: DatosEmpleado): void {
    this.errores.limpiar();
    this.ficha = {
      nombre: d.nombre,
      apellidos: d.apellidos ?? '',
      dni: d.dni ?? '',
      telefono: d.telefono ?? '',
      puesto: d.puesto ?? '',
      nombreUsuario: d.nombreUsuario ?? '',
    };
    this.editando.set(true);
  }

  protected async guardarDatos(): Promise<void> {
    const f = this.ficha;
    const bien = this.errores.comprobar({
      editarNombre: revisar(f.nombre, obligatorio, maximo(100)),
      editarApellidos: revisar(f.apellidos, maximo(150)),
      editarDni: revisar(f.dni, dni),
      editarTelefono: revisar(f.telefono, telefono),
      editarPuesto: revisar(f.puesto, maximo(100)),
      editarUsuario: revisar(f.nombreUsuario, maximo(50)),
    });
    if (!bien) return;
    const nombre = `${f.nombre.trim()} ${f.apellidos.trim()}`.trim();
    if (await this.accion(() => firstValueFrom(this.http.put(`/api/empleados/${this.id()}`, f)), t('admin.guardado', { nombre })))
      this.editando.set(false);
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
    if (!this.errores.comprobar({ password: revisar(this.password, obligatorio, password) })) return;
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

/** Qué puede valer un ajuste: sale de su clave y del tipo del valor que ya tiene (igual que en la API). */
export function reglasAjuste(clave: string, anterior: string): Regla[] {
  if (/^-?\d+(\.\d+)?$/.test(anterior)) return [numero({ min: 0, max: clave.startsWith('iva_') ? 100 : undefined, decimales: anterior.includes('.') ? 6 : 0 })];
  if (anterior === 'true' || anterior === 'false') return [(v) => (v === 'true' || v === 'false' ? null : t('validar.si_no'))];
  if (/^\d{2}:\d{2}$/.test(anterior)) return [(v) => (/^([01]\d|2[0-3]):[0-5]\d$/.test(String(v).trim()) ? null : t('validar.hora'))];
  if (clave.startsWith('email_')) return [correo];
  return clave.startsWith('telefono_') ? [telefono] : [];
}

@Component({
  selector: 'app-ajustes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, CampoError, EstadoVista, T],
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
                    <td><label class="solo-lectores" [for]="'peso-' + tf.id">{{ 'oficina.ajustes.peso' | t }}</label><input [id]="'peso-' + tf.id" type="number" min="0.01" step="0.01" [(ngModel)]="tf.pesoMaxKg" [disabled]="!puedeEditar()" [campoError]="'peso-' + tf.id" [errores]="errores" /></td>
                    <td><label class="solo-lectores" [for]="'precio-' + tf.id">{{ 'oficina.ajustes.precio' | t }}</label><input [id]="'precio-' + tf.id" type="number" min="0" step="0.01" [(ngModel)]="tf.precio" [disabled]="!puedeEditar()" [campoError]="'precio-' + tf.id" [errores]="errores" /></td>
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
                    <input [id]="'ajuste-' + a.clave" [name]="a.clave" [(ngModel)]="a.valor" maxlength="255" [disabled]="!puedeEditar()" [attr.aria-describedby]="'ajuste-info-' + a.clave" [campoError]="a.clave" [errores]="errores" />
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
  protected readonly errores = new Errores();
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

  protected async guardar(a: Ajustes['generales'][number]): Promise<boolean> {
    const anterior = this.datos()?.generales.find((x) => x.clave === a.clave)?.valor ?? '';
    if (!this.errores.comprobar({ [a.clave]: revisar(a.valor, obligatorio, ...reglasAjuste(a.clave, anterior)) })) return false;
    return this.accion(() => firstValueFrom(this.http.put(`/api/ajustes/${encodeURIComponent(a.clave)}`, { valor: a.valor })), t('oficina.ajustes.guardado_ok', { ajuste: a.descripcion ?? a.clave }));
  }

  protected async guardarTarifa(tf: Ajustes['tarifas'][number]): Promise<boolean> {
    const bien = this.errores.comprobar({
      ['peso-' + tf.id]: revisar(tf.pesoMaxKg, obligatorio, numero({ min: 0.01, max: 1000, decimales: 2 })),
      ['precio-' + tf.id]: revisar(tf.precio, obligatorio, numero({ min: 0, max: 10_000, decimales: 2 })),
    });
    if (!bien) return false;
    return this.accion(
      () => firstValueFrom(this.http.put(`/api/ajustes/tarifas/${tf.id}`, { pesoMaxKg: tf.pesoMaxKg, precio: tf.precio, activa: tf.activa })),
      t('oficina.ajustes.tarifa_ok', { tarifa: `${t('oficina.ajustes.envio.' + tf.tipoEnvio)} ${tf.tamano}` }),
    );
  }
}
