import { HttpClient } from '@angular/common/http';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import {
  CriterioReparto, EmpresaCliente, PaqueteEmpresaCliente, PendientePlan, Planificacion, PruebaEntrega, RepartidorPlan, ResultadoOrden,
  ResultadoPropuesta, RutaPlan, TipoParada, VehiculoPlan,
} from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Linea, Mapa, Marcador } from '../../ui/mapa';
import { coloresDeRutas } from '../../ui/mapa-iconos';
import { RutasTerminadasLista } from '../historicos';

const hoy = () => new Date().toLocaleDateString('sv-SE');   // AAAA-MM-DD en hora local

/**
 * Rutas del día: la aplicación propone las rutas con los repartidores y vehículos libres, y logística las revisa,
 * cambia quién las hace, quita o añade paradas y lleva los vehículos al taller. La API vuelve a comprobarlo todo.
 */
@Component({
  selector: 'app-rutas-dia',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, DecimalPipe, Aviso, EstadoVista, EtiquetaEstado, Mapa, RutasTerminadasLista, T],
  template: `
    <div class="cabecera">
      <div>
        <h1>{{ 'rutas.titulo' | t }}</h1>
        <p class="secundario entrada">{{ 'rutas.entrada' | t }}</p>
      </div>
      <div class="cabecera__acciones">
        <div class="fecha">
          <label for="fecha-rutas">{{ 'mapa_logistica.dia' | t }}</label>
          <input id="fecha-rutas" type="date" [min]="hoy" [ngModel]="fecha()" (ngModelChange)="cambiarFecha($event)" />
        </div>
        @if (puede('rutas')) {
          <div class="campo">
            <label for="criterio-rutas">{{ 'rutas.criterio' | t }}</label>
            <select id="criterio-rutas" [ngModel]="criterio()" (ngModelChange)="criterio.set($event)">
              @for (c of criterios; track c) { <option [value]="c">{{ 'rutas.criterio.' + c | t }}</option> }
            </select>
          </div>
          <button type="button" class="boton boton--principal" [disabled]="ocupado() || !datos()?.sinRuta?.length" (click)="proponer()">
            {{ 'rutas.proponer' | t }}
          </button>
        }
      </div>
    </div>

    @if (propuesta(); as p) {
      <app-aviso [tipo]="p.sinSitio.length || p.sinCoordenadas.length ? 'alerta' : 'exito'" [titulo]="'rutas.propuestas' | t: { rutas: p.rutas, paradas: p.paradas }">
        {{ 'rutas.propuestas.texto' | t }}
        {{ 'rutas.propuestas.km' | t: { km: (p.distanciaKm | number: '1.0-1'), libres: p.repartidoresLibres } }}
        @if (p.noAsignadas?.length) {
          <span class="no-asignadas">{{ 'rutas.no_asignadas' | t }}</span>
          <ul class="no-asignadas__lista">
            @for (n of p.noAsignadas; track n.tipo + n.id) {
              <li><strong>{{ n.numero }}</strong> ({{ n.pesoKg | number: '1.0-2' }} kg): {{ 'rutas.motivo.' + n.motivo | t: { horas: jornadaHoras() } }}</li>
            }
          </ul>
        } @else {
          @if (p.sinCoordenadas.length) {
            <br />{{ 'rutas.sin_mapa' | t: { lista: p.sinCoordenadas.join(', ') } }}
          }
          @if (p.sinSitio.length) {
            <br />{{ 'rutas.sin_sitio' | t: { lista: p.sinSitio.join(', ') } }}
          }
        }
      </app-aviso>
    }
    @if (hecho()) {
      <app-aviso tipo="exito">{{ hecho() }}</app-aviso>
    }
    @if (errorAccion()) {
      <app-aviso tipo="error">{{ errorAccion() }}</app-aviso>
    }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <p class="resumen" role="status">{{ 'rutas.resumen' | t: { rutas: d.rutas.length, revisar: porRevisar(), sin: d.sinRuta.length } }}</p>
        <div class="pestanas" role="group" [attr.aria-label]="'rutas.ver' | t">
          @for (p of pestanas; track p) {
            <button type="button" class="pestana" [class.pestana--activa]="pestana() === p" [attr.aria-pressed]="pestana() === p" (click)="elegirPestana(p)">
              {{ 'rutas.pestana.' + p | t: { n: p === 'sin_ruta' ? d.sinRuta.length : p === 'empresas' ? (empresas()?.length ?? '…') : d.rutas.length } }}
            </button>
          }
        </div>

        @if (pestana() === 'rutas') {
        <div class="panel">
          <app-mapa class="panel__mapa" suave [marcadores]="marcadores()" [lineas]="lineas()" [foco]="elegida()"
                    (elegirGrupo)="elegida.set(+$event)" [etiqueta]="'rutas.mapa' | t" />

          <div class="rutas">
            @if (d.rutas.length === 0) {
              <p class="vacio">{{ 'rutas.vacio' | t }}</p>
            }
            @for (r of d.rutas; track r.id) {
              <article class="ruta" [class.ruta--elegida]="r.id === elegida()" [class.ruta--revisar]="r.estado === 'planificada' && !r.revisadaPor"
                       [attr.aria-labelledby]="'ruta-' + r.id">
                <header class="ruta__cabecera">
                  <h2 [id]="'ruta-' + r.id">
                    <button type="button" class="ruta__nombre" (click)="elegida.set(r.id === elegida() ? null : r.id)"
                            [attr.aria-pressed]="r.id === elegida()"><span class="ruta__color" aria-hidden="true" [style.background]="colores().get(r.id)"></span>{{ 'mapa_logistica.ruta' | t: { id: r.id } }}</button>
                  </h2>
                  <app-etiqueta-estado [estado]="r.estado" />
                </header>
                <p class="pequeno">
                  {{ r.repartidor }}, {{ r.matricula }}.
                  {{ 'rutas.carga' | t: { carga: (r.cargaKg | number: '1.0-1'), capacidad: (r.capacidadKg | number: '1.0-0') } }}
                  {{ 'rutas.carga.libre' | t: { kg: (libreKg(r) | number: '1.0-1') } }}
                  @if (r.distanciaKm) { {{ 'mapa_logistica.recorrido' | t: { km: (r.distanciaKm | number: '1.1-1') } }} }
                </p>
                <div class="carga" role="meter" [attr.aria-label]="'rutas.carga.barra' | t" aria-valuemin="0" [attr.aria-valuemax]="r.capacidadKg"
                     [attr.aria-valuenow]="r.cargaKg" [attr.aria-valuetext]="(r.cargaKg | number: '1.0-1') + ' kg / ' + (r.capacidadKg | number: '1.0-0') + ' kg'">
                  <span class="carga__lleno" [class.carga__lleno--casi]="ocupacion(r) >= 90" [style.width.%]="ocupacion(r)"></span>
                </div>
                @if (r.horaVuelta && r.minutos !== null) {
                  <p class="pequeno" [class.pendiente]="r.minutos > d.jornadaMinutos">
                    {{ 'rutas.vuelta' | t: { hora: r.horaVuelta.slice(0, 5), duracion: duracion(r.minutos) } }}
                    @if (r.minutos > d.jornadaMinutos) { {{ 'rutas.jornada_superada' | t: { horas: jornadaHoras() } }} }
                  </p>
                }
                <p class="pequeno" [class.pendiente]="!r.revisadaPor">
                  {{ r.revisadaPor ? ('rutas.revisada_por' | t: { nombre: r.revisadaPor }) : ('rutas.sin_revisar' | t) }}
                </p>

                <details class="plegable">
                <summary>{{ 'rutas.ver_paradas' | t: { n: r.paradas.length } }}</summary>
                <ol class="paradas">
                  @for (p of r.paradas; track p.tipo + p.id) {
                    <li>
                      <div class="paradas__texto">
                        <span class="paradas__numero">{{ p.numero }}</span>
                        <app-etiqueta-estado [estado]="p.estado" />
                        <span>{{ p.destinatario }}, {{ p.direccion }}</span>
                        <span class="pequeno secundario">
                          {{ quePasa(p.tipo) | t }}.
                          @if (p.empresa) { {{ 'rutas.de_empresa' | t: { empresa: p.empresa } }}. }
                          @if (p.franja) { {{ 'enviar.franja.' + p.franja | t }}. }
                          @if (p.horaEstimada) { {{ 'mapa_logistica.llegada' | t: { hora: p.horaEstimada.slice(0, 5) } }}. }
                          {{ p.pesoKg | number: '1.0-2' }} kg
                        </span>
                      </div>
                      @if (editable(r) && p.tipo !== 'recogida') {
                        <div class="paradas__acciones">
                          @if (otrasPlanificadas(r).length) {
                            <div class="en-linea en-linea--corta">
                              <label class="solo-lectores" [for]="'mover-' + r.id + p.tipo + p.id">{{ 'rutas.mover_a' | t: { numero: p.numero } }}</label>
                              <select [id]="'mover-' + r.id + p.tipo + p.id" #mover>
                                @for (o of otrasPlanificadas(r); track o.id) {
                                  <option [value]="o.id" [disabled]="p.pesoKg > libreKg(o)">
                                    {{ 'mapa_logistica.ruta' | t: { id: o.id } }} · {{ p.pesoKg > libreKg(o) ? ('rutas.no_cabe' | t) : ('rutas.libre_kg' | t: { kg: (libreKg(o) | number: '1.0-0') }) }}
                                  </option>
                                }
                              </select>
                              <button type="button" class="boton boton--texto" [disabled]="ocupado() || !cabeEnAlguna(p.pesoKg, otrasPlanificadas(r))"
                                      (click)="moverParada(r, p.tipo, p.id, p.numero, +mover.value)">
                                {{ 'rutas.mover' | t }}<span class="solo-lectores"> {{ p.numero }}</span>
                              </button>
                            </div>
                          }
                          <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="quitar(r, p.tipo, p.id)">
                            {{ 'rutas.quitar' | t }}<span class="solo-lectores"> {{ p.numero }}</span>
                          </button>
                        </div>
                      }
                    </li>
                  }
                </ol>
                </details>

                @if (editable(r)) {
                  <details class="plegable" [open]="!!cambios()[r.id]">
                  <summary>{{ 'rutas.cambiar_quien' | t }}</summary>
                  <fieldset class="cambiar">
                    <legend class="solo-lectores">{{ 'rutas.cambiar' | t: { id: r.id } }}</legend>
                    <div class="formulario__fila">
                      <div class="campo">
                        <label [for]="'rep-' + r.id">{{ 'rutas.repartidor' | t }}</label>
                        <select [id]="'rep-' + r.id" [ngModel]="r.idRepartidor" (ngModelChange)="cambio(r.id, 'rep', $event)">
                          @for (e of repartidoresPara(r); track e.id) {
                            <option [ngValue]="e.id">{{ e.nombre }}</option>
                          }
                        </select>
                      </div>
                      <div class="campo">
                        <label [for]="'veh-' + r.id">{{ 'rutas.vehiculo' | t }}</label>
                        <select [id]="'veh-' + r.id" [ngModel]="r.idVehiculo" (ngModelChange)="cambio(r.id, 'veh', $event)">
                          @for (v of vehiculosPara(r); track v.id) {
                            <option [ngValue]="v.id">{{ v.matricula }} ({{ v.capacidadKg | number: '1.0-0' }} kg)</option>
                          }
                        </select>
                      </div>
                    </div>
                  </fieldset>
                  </details>
                  <div class="ruta__acciones">
                    @if (cambios()[r.id]) {
                      <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="guardarCambio(r)">{{ 'rutas.guardar' | t }}</button>
                    } @else if (!r.revisadaPor) {
                      <button type="button" class="boton boton--oscuro" [disabled]="ocupado() || !r.paradas.length" (click)="revisar(r)">{{ 'rutas.revisar' | t }}</button>
                    }
                    <button type="button" class="boton" [disabled]="ocupado() || r.paradas.length < 2" (click)="optimizar(r)">{{ 'rutas.optimizar' | t }}</button>
                    <button type="button" class="boton boton--peligro" [disabled]="ocupado()" (click)="borrar(r)">{{ 'rutas.borrar' | t }}</button>
                  </div>
                }
              </article>
            }
          </div>
        </div>
        }

        @if (pestana() === 'sin_ruta') {
        <section aria-labelledby="titulo-sin-ruta">
          <h2 id="titulo-sin-ruta">{{ 'rutas.sin_ruta' | t }}</h2>
          @if (d.sinRuta.length === 0) {
            <p class="vacio">{{ 'rutas.sin_ruta.vacio' | t }}</p>
          } @else {
            @if (empresasSinRuta().length > 1) {
              <div class="campo filtro">
                <label for="filtro-empresa">{{ 'rutas.filtro.empresa' | t }}</label>
                <select id="filtro-empresa" [ngModel]="filtroEmpresa()" (ngModelChange)="filtroEmpresa.set($event)">
                  <option [ngValue]="null">{{ 'rutas.filtro.todas' | t: { n: d.sinRuta.length } }}</option>
                  @for (e of empresasSinRuta(); track e.nombre) {
                    <option [ngValue]="e.nombre">{{ e.nombre }} ({{ e.n }})</option>
                  }
                </select>
              </div>
            }
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'rutas.sin_ruta' | t }}</caption>
                <thead>
                  <tr>
                    <th scope="col">{{ 'rutas.col.numero' | t }}</th><th scope="col">{{ 'rutas.col.empresa' | t }}</th>
                    <th scope="col">{{ 'rutas.col.que' | t }}</th><th scope="col">{{ 'rutas.col.destino' | t }}</th><th scope="col">{{ 'rutas.col.peso' | t }}</th>
                    @if (planificadas().length && puede('rutas')) { <th scope="col">{{ 'rutas.col.anadir' | t }}</th> }
                  </tr>
                </thead>
                <tbody>
                  @for (p of sinRutaFiltrada(); track p.tipo + p.id) {
                    <tr>
                      <td>{{ p.numero }}</td>
                      <td>{{ p.empresa ?? '—' }}</td>
                      <td>{{ quePasa(p.tipo) | t }}@if (p.origen) {<br /><span class="pequeno">{{ 'rutas.sale_de' | t: { origen: p.origen } }}</span>}
                        @if (p.fechaRecogida) {<br /><span class="pequeno">{{ p.fechaRecogida | date: 'dd/MM/yyyy' }}@if (p.franja) {, {{ 'enviar.franja.' + p.franja | t }}}</span>}
                        @if (p.loTrae) {<br /><span class="pequeno">{{ 'rutas.lo_trae' | t }}</span>}
                        @if (p.aviso) {<br /><span class="pequeno pendiente">{{ 'rutas.aviso.' + p.aviso | t }}</span>}</td>
                      <td>{{ p.destinatario }}, {{ p.direccion }}</td>
                      <td>{{ p.pesoKg | number: '1.0-2' }} kg</td>
                      @if (planificadas().length && puede('rutas')) {
                        <td>
                          <div class="en-linea">
                            <label class="solo-lectores" [for]="'anadir-' + p.tipo + p.id">{{ 'rutas.anadir_a' | t: { numero: p.numero } }}</label>
                            <select [id]="'anadir-' + p.tipo + p.id" #destino>
                              @for (r of planificadas(); track r.id) {
                                <option [value]="r.id" [disabled]="p.pesoKg > libreKg(r)">
                                  {{ 'mapa_logistica.ruta' | t: { id: r.id } }} ({{ r.repartidor }}) · {{ p.pesoKg > libreKg(r) ? ('rutas.no_cabe' | t) : ('rutas.libre_kg' | t: { kg: (libreKg(r) | number: '1.0-0') }) }}
                                </option>
                              }
                            </select>
                            <button type="button" class="boton" [disabled]="ocupado() || !cabeEnAlguna(p.pesoKg, planificadas())" (click)="anadir(+destino.value, p)">{{ 'rutas.anadir' | t }}</button>
                          </div>
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
        }

        @if (pestana() === 'empresas') {
        <section aria-labelledby="titulo-empresas">
          <h2 id="titulo-empresas">{{ 'rutas.empresas' | t }}</h2>
          <p class="secundario entrada">{{ 'rutas.empresas.texto' | t }}</p>
          <app-estado-vista [cargando]="empresas() === null && !errorEmpresas()" [error]="errorEmpresas()" (reintentar)="cargarEmpresas()">
            @if (empresas()?.length === 0) {
              <p class="vacio">{{ 'rutas.empresas.vacio' | t }}</p>
            } @else {
              <div class="tabla-contenedor">
                <table class="tabla">
                  <caption class="solo-lectores">{{ 'rutas.empresas' | t }}</caption>
                  <thead>
                    <tr>
                      <th scope="col">{{ 'rutas.col.empresa' | t }}</th>
                      <th scope="col" class="num">{{ 'rutas.empresas.por_preparar' | t }}</th>
                      <th scope="col" class="num">{{ 'rutas.empresas.en_camino' | t }}</th>
                      <th scope="col" class="num">{{ 'rutas.empresas.en_punto' | t }}</th>
                      <th scope="col" class="num">{{ 'rutas.empresas.entregados' | t }}</th>
                      <th scope="col" class="num">{{ 'rutas.empresas.incidencias' | t }}</th>
                      <th scope="col"><span class="solo-lectores">{{ 'rutas.empresas.acciones' | t }}</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (e of empresas(); track e.id) {
                      <tr>
                        <th scope="row" class="empresa">
                          {{ e.nombre }}
                          @if (e.tipo === 'propia') { <span class="pequeno secundario">{{ 'rutas.empresas.propia' | t }}</span> }
                          @if (!e.activa) { <span class="pequeno pendiente">{{ 'rutas.empresas.de_baja' | t }}</span> }
                        </th>
                        <td class="num">{{ e.porPreparar }}</td>
                        <td class="num">{{ e.enCamino }}</td>
                        <td class="num">{{ e.enPunto }}</td>
                        <td class="num">{{ e.entregados }}</td>
                        <td class="num" [class.pendiente]="e.incidencias > 0">{{ e.incidencias }}</td>
                        <td>
                          <div class="en-linea">
                            <button type="button" class="boton boton--texto" [attr.aria-expanded]="abierta() === e.id" [attr.aria-controls]="'paquetes-' + e.id"
                                    [disabled]="e.porPreparar + e.enCamino + e.enPunto === 0" (click)="verPaquetes(e)">
                              {{ (abierta() === e.id ? 'rutas.empresas.ocultar' : 'rutas.empresas.ver') | t }}<span class="solo-lectores"> {{ e.nombre }}</span>
                            </button>
                            @if (sinRutaDe(e.nombre) > 0) {
                              <button type="button" class="boton boton--texto" (click)="verSinRuta(e.nombre)">
                                {{ 'rutas.empresas.ver_sin_ruta' | t: { n: sinRutaDe(e.nombre) } }}<span class="solo-lectores"> {{ e.nombre }}</span>
                              </button>
                            }
                          </div>
                        </td>
                      </tr>
                      @if (abierta() === e.id) {
                        <tr [id]="'paquetes-' + e.id" class="detalle">
                          <td colspan="7">
                            <app-estado-vista [cargando]="paquetes() === null && !errorPaquetes()" [error]="errorPaquetes()" (reintentar)="verPaquetes(e, true)">
                              <ul class="paquetes">
                                @for (p of paquetes(); track p.id) {
                                  <li>
                                    <span class="paradas__numero">{{ p.numero }}</span>
                                    <app-etiqueta-estado [estado]="p.estado" />
                                    <span>{{ p.destinatario }}, {{ p.destino }}</span>
                                    <span class="pequeno secundario">
                                      {{ p.ruta ? ('mapa_logistica.ruta' | t: { id: p.ruta }) : ('rutas.sin_ruta' | t) }}.
                                      @if (p.recoger) { {{ 'rutas.recoger_paquete' | t }}. }
                                      @if (p.fechaEstimada) { {{ 'rutas.empresas.estimada' | t: { fecha: (p.fechaEstimada | date: 'dd/MM/yyyy') } }}. }
                                      {{ p.pesoKg | number: '1.0-2' }} kg
                                    </span>
                                  </li>
                                }
                              </ul>
                            </app-estado-vista>
                          </td>
                        </tr>
                      }
                    }
                  </tbody>
                </table>
              </div>
            }
          </app-estado-vista>
        </section>
        }

        @if (pestana() === 'flota') {
        <div class="flota">
          <section aria-labelledby="titulo-repartidores">
            <h2 id="titulo-repartidores">{{ 'rutas.repartidores' | t }}</h2>
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'rutas.repartidores' | t }}</caption>
                <thead><tr><th scope="col">{{ 'rutas.col.nombre' | t }}</th><th scope="col">{{ 'rutas.col.disponibilidad' | t }}</th><th scope="col">{{ 'rutas.col.ruta' | t }}</th></tr></thead>
                <tbody>
                  @for (e of d.repartidores; track e.id) {
                    <tr>
                      <td>{{ e.nombre }}</td>
                      <td>
                        @if (puede('repartidores')) {
                          <label class="solo-lectores" [for]="'disp-' + e.id">{{ 'rutas.disponibilidad_de' | t: { nombre: e.nombre } }}</label>
                          <select [id]="'disp-' + e.id" [ngModel]="e.disponibilidad" (ngModelChange)="disponibilidad(e, $event)" [disabled]="ocupado()">
                            @for (o of disponibilidades; track o) { <option [value]="o">{{ 'estado.' + o | t }}</option> }
                          </select>
                        } @else {
                          <app-etiqueta-estado [estado]="e.disponibilidad ?? 'disponible'" />
                        }
                        @if (e.ausente) { <span class="pequeno pendiente">{{ 'rutas.ausente' | t }}</span> }
                      </td>
                      <td>{{ e.idRuta ? ('mapa_logistica.ruta' | t: { id: e.idRuta }) : ('rutas.libre' | t) }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </section>

          <section aria-labelledby="titulo-vehiculos">
            <h2 id="titulo-vehiculos">{{ 'mapa_logistica.vehiculos' | t }}</h2>
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'mapa_logistica.vehiculos.tabla' | t }}</caption>
                <thead>
                  <tr>
                    <th scope="col">{{ 'mapa_logistica.col.matricula' | t }}</th><th scope="col">{{ 'mapa_logistica.col.capacidad' | t }}</th>
                    <th scope="col">{{ 'comun.estado' | t }}</th>
                    @if (puede('vehiculos')) { <th scope="col">{{ 'rutas.col.taller' | t }}</th> }
                  </tr>
                </thead>
                <tbody>
                  @for (v of d.vehiculos; track v.id) {
                    <tr>
                      <td>{{ v.matricula }}<br /><span class="pequeno secundario">{{ v.tipo }}, {{ v.kilometros | number: '1.0-0' }} km</span></td>
                      <td>{{ v.capacidadKg | number: '1.0-0' }} kg</td>
                      <td>
                        <app-etiqueta-estado [estado]="v.estado" />
                        @if (v.motivoTaller) { <br /><span class="pequeno">{{ v.motivoTaller }}</span> }
                        @if (v.idRuta) { <br /><span class="pequeno secundario">{{ 'mapa_logistica.ruta' | t: { id: v.idRuta } }}</span> }
                      </td>
                      @if (puede('vehiculos')) {
                        <td>
                          @if (v.estado === 'taller') {
                            <button type="button" class="boton" [disabled]="ocupado()" (click)="salirTaller(v)">{{ 'rutas.taller.salida' | t }}</button>
                          } @else if (v.estado === 'disponible' && !v.idRuta) {
                            <div class="en-linea">
                              <label class="solo-lectores" [for]="'motivo-' + v.id">{{ 'rutas.taller.motivo' | t: { matricula: v.matricula } }}</label>
                              <input [id]="'motivo-' + v.id" #motivo maxlength="255" [placeholder]="'rutas.taller.motivo.ayuda' | t" />
                              <button type="button" class="boton" [disabled]="ocupado()" (click)="entrarTaller(v, motivo.value)">{{ 'rutas.taller.entrada' | t }}</button>
                            </div>
                          }
                        </td>
                      }
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </section>
        </div>
        }
      }
    </app-estado-vista>
    <app-rutas-terminadas />
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1 { margin: 0; }
    h2 { font-size: var(--t-l); }
    .entrada { margin: 0.25rem 0 0; max-width: 65ch; }
    .cabecera { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 1rem; }
    .cabecera__acciones { display: flex; flex-wrap: wrap; align-items: end; gap: 0.75rem; }
    .fecha, .campo { display: grid; gap: 0.25rem; }
    .fecha label, .campo label { font-weight: 500; }

    .panel { display: grid; grid-template-columns: minmax(0, 1.3fr) minmax(0, 1fr); gap: 1.25rem; align-items: start; }
    .panel__mapa { --alto-mapa: 34rem; position: sticky; top: 1rem; }
    .rutas { display: grid; gap: 1rem; }
    .vacio { padding: 1.5rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; margin: 0; }

    .ruta { display: grid; gap: 0.625rem; padding: 1rem; border: 1px solid var(--borde); border-left: 5px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); }
    .ruta--revisar { border-left-color: var(--melocoton); }
    .ruta--elegida { border-left-color: var(--lima); background: var(--verde-claro); }
    .ruta p { margin: 0; }
    .ruta__cabecera { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
    .ruta__cabecera h2 { margin: 0; }
    .ruta__nombre { all: unset; cursor: pointer; min-height: 44px; display: inline-flex; align-items: center; color: var(--verde-oscuro); }
    .ruta__color { flex: none; width: 0.75rem; height: 0.75rem; margin-right: 0.5rem; border-radius: 50%; }
    .ruta__nombre:hover { text-decoration: underline; }
    .ruta__nombre:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .ruta__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .pendiente { font-weight: 700; color: #8a3a1c; }

    .paradas { margin: 0; padding-left: 1.5rem; display: grid; gap: 0.5rem; }
    .paradas li { display: flex; justify-content: space-between; align-items: start; gap: 0.5rem; }
    .paradas__texto { display: grid; gap: 0.125rem; justify-items: start; }
    .paradas__numero { font-weight: 700; letter-spacing: 0.03em; }
    .paradas li:has(.paradas__acciones) { flex-wrap: wrap; }
    .paradas__acciones { flex-basis: 100%; display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem 0.5rem; }
    .en-linea--corta { min-width: 0; flex-wrap: wrap; }
    .en-linea--corta select { width: auto; max-width: 100%; }
    .carga { height: 0.5rem; border-radius: 999px; background: var(--borde); overflow: hidden; }
    .carga__lleno { display: block; height: 100%; background: var(--enlace); }
    .carga__lleno--casi { background: var(--melocoton); }
    .no-asignadas { display: block; margin-top: 0.5rem; font-weight: 700; }
    .no-asignadas__lista { margin: 0.25rem 0 0; padding-left: 1.25rem; }

    .resumen { margin: 0; font-weight: 500; }
    .pestanas { display: flex; flex-wrap: wrap; gap: 0.5rem; border-bottom: 1px solid var(--borde); }
    .pestana { min-height: 44px; padding: 0 1rem; border: 0; border-bottom: 3px solid transparent; background: none; font: inherit; font-weight: 500; color: var(--texto-secundario); cursor: pointer; }
    .pestana--activa { border-bottom-color: var(--verde-oscuro); color: var(--verde-oscuro); font-weight: 700; }
    .pestana:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .plegable summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; font-weight: 500; color: var(--verde-medio); }
    .plegable[open] summary { margin-bottom: 0.5rem; }
    .en-linea { display: flex; gap: 0.5rem; align-items: center; min-width: 16rem; }
    .filtro { max-width: 22rem; margin-bottom: 0.75rem; }
    .num { text-align: right; font-variant-numeric: tabular-nums; }
    .empresa { display: grid; gap: 0.125rem; justify-items: start; text-align: left; }
    .detalle td { background: var(--verde-claro); }
    .paquetes { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .paquetes li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem 0.75rem; }
    .flota { display: grid; grid-template-columns: repeat(auto-fit, minmax(22rem, 1fr)); gap: 1.25rem; align-items: start; }

    @media (max-width: 60rem) {
      .panel { grid-template-columns: 1fr; }
      .panel__mapa { --alto-mapa: 20rem; position: static; }
    }
  `,
})
export class RutasDia {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);

  protected readonly hoy = hoy();
  protected readonly disponibilidades = ['disponible', 'baja', 'vacaciones'];
  protected readonly fecha = signal(hoy());
  protected readonly datos = signal<Planificacion | null>(null);
  protected readonly elegida = signal<number | null>(null);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly propuesta = signal<ResultadoPropuesta | null>(null);
  protected readonly criterios: CriterioReparto[] = ['optimizar', 'equilibrar'];
  protected readonly criterio = signal<CriterioReparto>('optimizar');
  /** Repartidor y vehículo elegidos en cada ruta y aún sin guardar. */
  protected readonly cambios = signal<Record<number, { rep?: number; veh?: number }>>({});

  protected quePasa(tipo: TipoParada): string {
    return { paquete: 'rutas.entregar', devolucion: 'rutas.recoger', recogida: 'rutas.recoger_paquete' }[tipo];
  }

  protected readonly pestanas = ['rutas', 'sin_ruta', 'empresas', 'flota'] as const;
  protected readonly pestana = signal<(typeof this.pestanas)[number]>('rutas');

  // Empresas cliente (PB-73): amaSón y las colaboradoras, con lo que logística tiene de cada una
  protected readonly empresas = signal<EmpresaCliente[] | null>(null);
  protected readonly errorEmpresas = signal<string | null>(null);
  /** La empresa cuyos paquetes se están viendo. */
  protected readonly abierta = signal<number | null>(null);
  protected readonly paquetes = signal<PaqueteEmpresaCliente[] | null>(null);
  protected readonly errorPaquetes = signal<string | null>(null);
  /** En Sin ruta, solo lo de esta empresa. */
  protected readonly filtroEmpresa = signal<string | null>(null);

  /** Las empresas que tienen algo sin ruta, con cuántos. */
  protected readonly empresasSinRuta = computed(() => {
    const cuenta = new Map<string, number>();
    for (const p of this.datos()?.sinRuta ?? []) if (p.empresa) cuenta.set(p.empresa, (cuenta.get(p.empresa) ?? 0) + 1);
    return [...cuenta].map(([nombre, n]) => ({ nombre, n })).sort((a, b) => a.nombre.localeCompare(b.nombre));
  });

  protected readonly sinRutaFiltrada = computed(() => {
    const filtro = this.filtroEmpresa();
    const lista = this.datos()?.sinRuta ?? [];
    return filtro ? lista.filter((p) => p.empresa === filtro) : lista;
  });

  protected sinRutaDe(empresa: string): number {
    return this.empresasSinRuta().find((e) => e.nombre === empresa)?.n ?? 0;
  }

  protected elegirPestana(p: (typeof this.pestanas)[number]): void {
    this.pestana.set(p);
    if (p === 'empresas') this.cargarEmpresas();
  }

  protected cargarEmpresas(): void {
    this.errorEmpresas.set(null);
    this.http.get<EmpresaCliente[]>('/api/logistica/empresas').subscribe({
      next: (e) => this.empresas.set(e),
      error: (e) => this.errorEmpresas.set(mensajeDeError(e)),
    });
  }

  protected verPaquetes(e: EmpresaCliente, otraVez = false): void {
    if (this.abierta() === e.id && !otraVez) {
      this.abierta.set(null);
      return;
    }
    this.abierta.set(e.id);
    this.paquetes.set(null);
    this.errorPaquetes.set(null);
    this.http.get<PaqueteEmpresaCliente[]>(`/api/logistica/empresas/${e.id}/paquetes`).subscribe({
      next: (p) => this.abierta() === e.id && this.paquetes.set(p),
      error: (err) => this.abierta() === e.id && this.errorPaquetes.set(mensajeDeError(err)),
    });
  }

  protected verSinRuta(empresa: string): void {
    this.filtroEmpresa.set(empresa);
    this.pestana.set('sin_ruta');
  }
  protected readonly porRevisar = computed(() => this.planificadas().filter((r) => !r.revisadaPor).length);

  protected readonly planificadas = computed(() => (this.datos()?.rutas ?? []).filter((r) => r.estado === 'planificada'));

  /** Un color por ruta, como en el mapa de logística y en la app. */
  protected readonly colores = computed(() =>
    coloresDeRutas((this.datos()?.rutas ?? []).map((r) => ({ id: r.id, terminada: r.estado === 'finalizada' }))));

  protected readonly lineas = computed<Linea[]>(() =>
    (this.datos()?.rutas ?? []).map((r) => ({ puntos: r.recorrido, color: this.colores().get(r.id), discontinua: r.estado === 'finalizada', grupo: r.id })));

  protected readonly marcadores = computed<Marcador[]>(() => {
    const d = this.datos();
    if (!d) return [];
    const m: Marcador[] = d.almacen ? [{ id: 'almacen', lat: d.almacen[0], lng: d.almacen[1], titulo: t('rutas.almacen'), tipo: 'almacen' }] : [];
    for (const r of d.rutas)
      for (const p of r.paradas)
        if (p.latitud !== null && p.longitud !== null)
          m.push({ id: `${r.id}-${p.tipo}-${p.id}`, lat: p.latitud, lng: p.longitud, titulo: `${t('mapa_logistica.ruta', { id: r.id })}, ${p.orden}: ${p.numero}`,
            tipo: ['entregado', 'en_punto_recogida'].includes(p.estado) ? 'entrega' : 'parada', color: this.colores().get(r.id), grupo: r.id });
    return m;
  });

  constructor() {
    this.cargar();
    inject(DestroyRef).onDestroy(() => this.propuesta.set(null));
  }

  protected puede(permiso: string): boolean {
    return this.sesion.tienePermiso(permiso, 'editar');
  }

  protected readonly jornadaHoras = computed(() => Math.round((this.datos()?.jornadaMinutos ?? 480) / 6) / 10);

  /** Lo que aún cabe en el vehículo de la ruta. La API vuelve a comprobarlo. */
  protected libreKg(r: RutaPlan): number {
    return Math.max(0, r.capacidadKg - r.cargaKg);
  }

  protected ocupacion(r: RutaPlan): number {
    return r.capacidadKg > 0 ? Math.min(100, (r.cargaKg / r.capacidadKg) * 100) : 100;
  }

  protected cabeEnAlguna(pesoKg: number, rutas: RutaPlan[]): boolean {
    return rutas.some((r) => pesoKg <= this.libreKg(r));
  }

  protected duracion(minutos: number): string {
    return t('rutas.duracion', { h: Math.floor(minutos / 60), m: minutos % 60 });
  }

  /** Las otras rutas planificadas, a las que se puede pasar una parada. */
  protected otrasPlanificadas(r: RutaPlan): RutaPlan[] {
    return this.planificadas().filter((o) => o.id !== r.id);
  }

  protected editable(r: RutaPlan): boolean {
    return r.estado === 'planificada' && this.puede('rutas');
  }

  /** En la lista solo salen los que están libres ese día (y el que ya tiene la ruta). La API lo vuelve a comprobar. */
  protected repartidoresPara(r: RutaPlan): RepartidorPlan[] {
    return (this.datos()?.repartidores ?? []).filter((e) => e.id === r.idRepartidor || (e.disponibilidad === 'disponible' && !e.ausente && !e.idRuta));
  }

  protected vehiculosPara(r: RutaPlan): VehiculoPlan[] {
    const esHoy = this.fecha() === hoy();
    return (this.datos()?.vehiculos ?? []).filter(
      (v) => v.id === r.idVehiculo || (!v.idRuta && (v.estado === 'disponible' || (!esHoy && v.estado === 'en_ruta'))),
    );
  }

  protected cambiarFecha(fecha: string): void {
    if (!fecha) return;
    this.fecha.set(fecha);
    this.elegida.set(null);
    this.propuesta.set(null);
    this.cargar();
  }

  protected cambio(idRuta: number, que: 'rep' | 'veh', valor: number): void {
    this.cambios.update((c) => ({ ...c, [idRuta]: { ...c[idRuta], [que]: valor } }));
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<Planificacion>('/api/logistica/planificacion', { params: { fecha: this.fecha() } }).subscribe({
      next: (d) => {
        this.datos.set(d);
        if (!d.sinRuta.some((p) => p.empresa === this.filtroEmpresa())) this.filtroEmpresa.set(null);
        if (this.empresas() !== null) this.cargarEmpresas();
        this.cambios.set({});
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected async proponer(): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('rutas.proponer.titulo'),
      mensaje: `${t('rutas.proponer.mensaje', { n: this.datos()?.sinRuta.length ?? 0 })} ${t('rutas.proponer.' + this.criterio(), { horas: this.jornadaHoras() })}`,
      confirmar: t('rutas.proponer'),
    });
    if (!si) return;
    await this.accion(async () => {
      this.propuesta.set(await firstValueFrom(this.http.post<ResultadoPropuesta>('/api/logistica/rutas/proponer', null,
        { params: { fecha: this.fecha(), criterio: this.criterio() } })));
    });
  }

  protected async guardarCambio(r: RutaPlan): Promise<void> {
    const c = this.cambios()[r.id] ?? {};
    await this.accion(
      () => firstValueFrom(this.http.put<void>(`/api/logistica/rutas/${r.id}`, { idRepartidor: c.rep ?? r.idRepartidor, idVehiculo: c.veh ?? r.idVehiculo })),
      t('rutas.guardada', { id: r.id }),
    );
  }

  protected async revisar(r: RutaPlan): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/rutas/${r.id}/revisar`, null)), t('rutas.revisada', { id: r.id }));
  }

  protected async borrar(r: RutaPlan): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('rutas.borrar.titulo', { id: r.id }),
      mensaje: t('rutas.borrar.mensaje'),
      confirmar: t('rutas.borrar'),
      peligro: true,
    });
    if (si) await this.accion(() => firstValueFrom(this.http.delete<void>(`/api/logistica/rutas/${r.id}`)), t('rutas.borrada', { id: r.id }));
  }

  protected async optimizar(r: RutaPlan): Promise<void> {
    let mensaje: string | null = null;
    await this.accion(async () => {
      const o = await firstValueFrom(this.http.post<ResultadoOrden>(`/api/logistica/rutas/${r.id}/optimizar`, null));
      mensaje = o.kmDespues < o.kmAntes
        ? t('rutas.optimizada', { id: r.id, antes: o.kmAntes.toLocaleString(undefined, { maximumFractionDigits: 1 }), despues: o.kmDespues.toLocaleString(undefined, { maximumFractionDigits: 1 }) })
        : t('rutas.ya_optimizada', { id: r.id });
    });
    if (mensaje && !this.errorAccion()) this.hecho.set(mensaje);
  }

  protected async moverParada(r: RutaPlan, tipo: string, id: number, numero: string, destino: number): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/rutas/${r.id}/paradas/mover`, { tipo, id, idRutaDestino: destino })),
      t('rutas.movida', { numero, id: destino }));
  }

  protected async quitar(r: RutaPlan, tipo: string, id: number): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/rutas/${r.id}/paradas/quitar`, { tipo, id })));
  }

  protected async anadir(idRuta: number, p: PendientePlan): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/rutas/${idRuta}/paradas`, { tipo: p.tipo, id: p.id })),
      t('rutas.anadida', { numero: p.numero, id: idRuta }));
  }

  protected async disponibilidad(e: RepartidorPlan, valor: string): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.put<void>(`/api/logistica/repartidores/${e.id}/disponibilidad`, { disponibilidad: valor })));
  }

  protected async entrarTaller(v: VehiculoPlan, motivo: string): Promise<void> {
    if (!motivo.trim()) {
      this.errorAccion.set(t('rutas.taller.falta_motivo'));
      return;
    }
    const si = await this.confirmacion.preguntar({
      titulo: t('rutas.taller.titulo', { matricula: v.matricula }),
      mensaje: t('rutas.taller.mensaje'),
      confirmar: t('rutas.taller.entrada'),
    });
    if (si) await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/vehiculos/${v.id}/taller`, { motivo })));
  }

  protected async salirTaller(v: VehiculoPlan): Promise<void> {
    await this.accion(() => firstValueFrom(this.http.post<void>(`/api/logistica/vehiculos/${v.id}/taller/salida`, {})));
  }

  private async accion(hacer: () => Promise<unknown>, exito: string | null = null): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      this.hecho.set(exito);
      this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      this.cargar();   // un cambio rechazado no deja la lista a medias
    } finally {
      this.ocupado.set(false);
    }
  }
}

/** Prueba de entrega de un paquete: quién lo recogió, con qué DNI, cuándo y su firma. Cada consulta queda en la caja negra. */
@Component({
  selector: 'app-pruebas-entrega',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, EtiquetaEstado, T],
  template: `
    <h1>{{ 'pruebas.titulo' | t }}</h1>
    <p class="secundario">{{ 'pruebas.entrada' | t }}</p>
    <form class="buscar" (ngSubmit)="buscar()">
      <div class="campo">
        <label for="numero-prueba">{{ 'pruebas.numero' | t }}</label>
        <input id="numero-prueba" name="numero" [(ngModel)]="numero" required autocomplete="off" placeholder="AMS000000001" />
      </div>
      <button type="submit" class="boton boton--oscuro" [disabled]="cargando()">{{ 'pruebas.buscar' | t }}</button>
    </form>

    @if (cargando()) { <p role="status">{{ 'comun.cargando' | t }}</p> }
    @if (error()) { <app-aviso tipo="error">{{ error() }}</app-aviso> }
    @if (prueba(); as p) {
      <article class="prueba" aria-labelledby="prueba-titulo">
        <header class="prueba__cabecera">
          <h2 id="prueba-titulo">{{ p.numero }}</h2>
          <app-etiqueta-estado [estado]="p.estado" />
        </header>
        <dl class="datos">
          <dt>{{ 'pruebas.destinatario' | t }}</dt><dd>{{ p.destinatario }}</dd>
          <dt>{{ 'pruebas.entregado' | t }}</dt><dd>{{ p.fechaEntrega ? (p.fechaEntrega | date: 'dd/MM/yyyy HH:mm') : ('pruebas.sin_entregar' | t) }}</dd>
          <dt>{{ 'pruebas.donde' | t }}</dt><dd>{{ p.entregadoEn ?? '-' }}</dd>
          <dt>{{ 'pruebas.dni' | t }}</dt><dd>{{ p.dniReceptor ?? '-' }}</dd>
          <dt>{{ 'pruebas.repartidor' | t }}</dt><dd>{{ p.repartidor ?? '-' }}</dd>
        </dl>
        @if (firma()) {
          <figure class="firma">
            <img [src]="firma()" [alt]="'pruebas.firma.alt' | t: { numero: p.numero }" />
            <figcaption class="pequeno secundario">{{ 'pruebas.firma' | t }}</figcaption>
          </figure>
        } @else if (p.estado === 'entregado') {
          <p class="pequeno">{{ 'pruebas.sin_firma' | t }}</p>
        }
        @if (p.incidencias.length) {
          <h3>{{ 'pruebas.incidencias' | t }}</h3>
          <ul class="eventos">
            @for (i of p.incidencias; track i.id) {
              <li>
                {{ i.fecha | date: 'dd/MM/yyyy HH:mm' }}, {{ 'reparto.incidencia.' + i.tipo | t }}@if (i.descripcion) {. {{ i.descripcion }}}@if (i.quien) {. {{ i.quien }}}{{ ' ' }}
                @if (fotos()[i.id]; as f) {
                  <figure class="firma"><img [src]="f" [alt]="'pruebas.incidencia.foto' | t: { numero: p.numero }" /></figure>
                } @else if (i.tieneFoto) {
                  <button type="button" class="boton" (click)="verFoto(i.id)">{{ 'pruebas.incidencia.ver' | t }}</button>
                } @else { <span class="secundario">{{ 'pruebas.incidencia.sin_foto' | t }}</span> }
              </li>
            }
          </ul>
        }
        <h3>{{ 'pruebas.historial' | t }}</h3>
        <ol class="eventos">
          @for (e of p.eventos; track $index) {
            <li><app-etiqueta-estado [estado]="e.estado" /> {{ e.fecha | date: 'dd/MM/yyyy HH:mm' }}@if (e.quien) {, {{ e.quien }}}</li>
          }
        </ol>
      </article>
    }
  `,
  styles: `
    :host { display: grid; gap: 1rem; max-width: 48rem; }
    h1, p { margin: 0; }
    .buscar { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; }
    .campo { display: grid; gap: 0.25rem; min-width: 16rem; }
    .campo label { font-weight: 500; }
    .prueba { display: grid; gap: 1rem; padding: 1.25rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); }
    .prueba__cabecera { display: flex; gap: 0.75rem; align-items: center; justify-content: space-between; }
    .prueba__cabecera h2, h3 { margin: 0; }
    .datos { display: grid; grid-template-columns: max-content 1fr; gap: 0.375rem 1rem; margin: 0; }
    .datos dt { font-weight: 700; color: var(--texto-secundario); }
    .datos dd { margin: 0; }
    .firma { margin: 0; display: grid; gap: 0.25rem; justify-items: start; }
    .firma img { max-width: 100%; width: 22rem; border: 1px solid var(--borde); border-radius: var(--radio-control); background: var(--blanco); }
    .eventos { margin: 0; padding-left: 1.5rem; display: grid; gap: 0.375rem; }
  `,
})
export class PruebasEntrega {
  private readonly http = inject(HttpClient);
  protected numero = '';
  protected readonly prueba = signal<PruebaEntrega | null>(null);
  protected readonly firma = signal<string | null>(null);
  protected readonly fotos = signal<Record<number, string>>({});
  protected readonly cargando = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.soltarFirma());
    // Con el número en la dirección (el enlace del aviso por correo) se busca solo
    this.numero = inject(ActivatedRoute).snapshot.queryParamMap.get('numero') ?? '';
    if (this.numero) void this.buscar();
  }

  protected async buscar(): Promise<void> {
    if (!this.numero.trim()) {
      this.error.set(t('comun.campo.obligatorio'));
      return;
    }
    this.cargando.set(true);
    this.error.set(null);
    this.prueba.set(null);
    this.soltarFirma();
    try {
      const p = await firstValueFrom(this.http.get<PruebaEntrega>('/api/logistica/pruebas-entrega', { params: { numero: this.numero.trim() } }));
      this.prueba.set(p);
      // La firma se pide con la sesión (no es un archivo público), por eso va como blob
      if (p.tieneFirma) this.firma.set(URL.createObjectURL(await firstValueFrom(this.http.get(`/api/logistica/paquetes/${p.id}/firma`, { responseType: 'blob' }))));
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  /** Cada foto que se abre queda en la caja negra, por eso no se cargan todas solas. */
  protected async verFoto(id: number): Promise<void> {
    this.error.set(null);
    try {
      const url = URL.createObjectURL(await firstValueFrom(this.http.get(`/api/logistica/incidencias/${id}/foto`, { responseType: 'blob' })));
      this.fotos.update((f) => ({ ...f, [id]: url }));
    } catch (e) {
      this.error.set(mensajeDeError(e, t('pruebas.incidencia.error')));
    }
  }

  private soltarFirma(): void {
    for (const url of Object.values(this.fotos())) URL.revokeObjectURL(url);
    this.fotos.set({});
    const f = this.firma();
    if (f) URL.revokeObjectURL(f);
    this.firma.set(null);
  }
}
