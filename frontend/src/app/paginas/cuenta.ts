import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AvisosServicio } from '../core/avisos';
import { SesionServicio } from '../core/sesion';
import { mensajeDeError } from '../core/errores';
import { PaqueteResumen } from '../core/modelos';
import { Aviso } from '../ui/aviso';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado, textoEstado } from '../ui/etiqueta-estado';
import { Confirmacion } from '../ui/confirmacion';
import { MisDatosCliente } from '../ui/mis-datos';
import { PerfilCuenta } from '../ui/perfil';
import { T, t } from '../core/textos';

/** Inicio de clientes, empresas colaboradoras y puntos de recogida. */
@Component({
  selector: 'app-cuenta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, DatePipe, Aviso, EstadoVista, EtiquetaEstado, PerfilCuenta, MisDatosCliente, T],
  template: `
    @if (sesion.perfil(); as p) {
      <div class="contenedor pagina">
        <div class="cabecera">
          <h1>{{ 'cuenta.hola' | t: { nombre: p.nombre } }}</h1>
          <button type="button" class="boton" (click)="salir()">{{ 'comun.cerrar_sesion' | t }}</button>
        </div>

        @if (p.idCliente) {
          <nav class="accesos" [attr.aria-label]="'cuenta.accesos' | t">
            <a routerLink="/cuenta/pedidos" class="boton boton--oscuro">{{ 'mis_pedidos.titulo' | t }}</a>
            <a routerLink="/cuenta/avisos" class="boton">{{ 'avisos.titulo' | t }}@if (avisos.sinLeer(); as n) { <span class="contador">{{ n }}<span class="solo-lectores"> {{ 'avisos.sin_leer_menu' | t }}</span></span> }</a>
            <a routerLink="/productos" class="boton">{{ 'cuenta.ir_tienda' | t }}</a>
            <a routerLink="/enviar" class="boton">{{ 'enviar.titulo' | t }}</a>
            @if (p.esEmpresa) {
              <a routerLink="/cuenta/empresa" class="boton">{{ 'empresa.titulo' | t }}</a>
              <a routerLink="/cuenta/vender" class="boton">{{ 'vender.titulo' | t }}</a>
            }
          </nav>
        }

        @if (p.rol === 'puntorecogida') {
          @switch (p.estadoPunto) {
            @case ('pendiente') {
              <app-aviso tipo="info" [titulo]="'cuenta.punto.pendiente' | t">
                <p>{{ 'cuenta.punto.pendiente.texto' | t }}</p>
              </app-aviso>
            }
            @case ('rechazada') {
              <app-aviso tipo="alerta" [titulo]="'cuenta.punto.rechazada' | t">
                <p>{{ 'cuenta.punto.rechazada.texto' | t }} <a routerLink="/contacto">{{ 'cuenta.punto.rechazada.enlace' | t }}</a>.</p>
              </app-aviso>
            }
            @default {
              <app-aviso tipo="exito" [titulo]="'cuenta.punto.activo' | t">
                <p>{{ 'cuenta.punto.activo.texto' | t }}</p>
              </app-aviso>
              <a routerLink="/punto" class="boton boton--principal ir-punto">{{ 'punto.abrir' | t }}</a>
            }
          }
        } @else {
          <section aria-labelledby="titulo-envios">
            <h2 id="titulo-envios">{{ (p.esEmpresa ? 'cuenta.envios' : 'cuenta.mis_envios') | t }}</h2>
            <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="paquetes().length === 0"
                              [textoVacio]="(p.esEmpresa ? 'cuenta.sin_envios.empresa' : 'cuenta.sin_envios') | t" (reintentar)="cargar()">
              <a vacio routerLink="/productos" class="boton boton--principal">{{ 'cuenta.ir_tienda' | t }}</a>
              @if (p.esEmpresa) {
                <div class="filtros">
                  <div class="filtros__campo">
                    <label for="buscar-envio">{{ 'cuenta.filtro.buscar' | t }}</label>
                    <input id="buscar-envio" type="search" [ngModel]="buscar()" (ngModelChange)="buscar.set($event); visibles.set(tanda)" autocomplete="off" />
                  </div>
                  <div class="filtros__campo">
                    <label for="estado-envio">{{ 'comun.estado' | t }}</label>
                    <select id="estado-envio" [ngModel]="estado()" (ngModelChange)="estado.set($event); visibles.set(tanda)">
                      <option value="">{{ 'cuenta.filtro.todos' | t: { n: paquetes().length } }}</option>
                      @for (e of estados(); track e.estado) {
                        <option [value]="e.estado">{{ e.texto }} ({{ e.cantidad }})</option>
                      }
                    </select>
                  </div>
                </div>
                <p class="secundario" role="status">{{ 'cuenta.filtro.resultado' | t: { n: filtrados().length } }}</p>
              }
              <div class="tabla-contenedor">
                <table class="tabla">
                  <caption class="solo-lectores">{{ 'cuenta.envios.tabla' | t }}</caption>
                  <thead>
                    <tr><th scope="col">{{ 'cuenta.col.numero' | t }}</th><th scope="col">{{ 'seguimiento.destinatario' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th><th scope="col">{{ 'seguimiento.entrega' | t }}</th></tr>
                  </thead>
                  <tbody>
                    @for (x of filtrados().slice(0, visibles()); track x.numeroSeguimiento) {
                      <tr>
                        <td><a [routerLink]="['/seguimiento', x.numeroSeguimiento]">{{ x.numeroSeguimiento }}</a></td>
                        <td>{{ x.nombreDestinatario }}</td>
                        <td><app-etiqueta-estado [estado]="x.estado" /></td>
                        <td>
                          @if (x.fechaEntrega) {
                            {{ x.fechaEntrega | date: ('formato.fecha' | t) }}
                          } @else if (x.fechaEstimada) {
                            {{ 'cuenta.prevista' | t: { fecha: (x.fechaEstimada | date: ('formato.fecha' | t)) } }}
                          } @else {
                            {{ 'cuenta.sin_fecha' | t }}
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              @if (filtrados().length > visibles()) {
                <button type="button" class="boton mas" (click)="visibles.set(visibles() + tanda)">{{ 'cuenta.mas_envios' | t }}</button>
              }
            </app-estado-vista>
          </section>
        }

        <app-perfil [perfil]="p" />
        @if (p.idCliente) { <app-mis-datos /> }
      </div>
    }
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; }
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 1rem; }
    h1 { margin: 0; }
    .contador { margin-left: 0.375rem; min-width: 1.5rem; padding: 0 0.375rem; border-radius: 999px; background: var(--lima); color: var(--verde-oscuro); font-size: var(--t-s); font-weight: 700; text-align: center; }
    .accesos { display: flex; flex-wrap: wrap; gap: 0.75rem; }
    .filtros { display: flex; flex-wrap: wrap; gap: 1rem; margin-bottom: 0.75rem; }
    .filtros__campo { display: grid; gap: 0.375rem; flex: 1 1 14rem; max-width: 24rem; }
    .filtros__campo label { font-weight: 500; }
    .mas { margin-top: 1rem; }
  `,
})
export class Cuenta {
  protected readonly sesion = inject(SesionServicio);
  protected readonly avisos = inject(AvisosServicio);
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly paquetes = signal<PaqueteResumen[]>([]);

  protected readonly tanda = 50;
  protected readonly visibles = signal(this.tanda);
  protected readonly buscar = signal('');
  protected readonly estado = signal('');
  /** Solo los estados que hay, en el orden en que pasan. */
  protected readonly estados = computed(() =>
    ['en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida', 'entregado', 'devuelto', 'cancelado']
      .map((estado) => ({ estado, texto: textoEstado(estado), cantidad: this.paquetes().filter((p) => p.estado === estado).length }))
      .filter((e) => e.cantidad > 0),
  );
  protected readonly filtrados = computed(() => {
    const texto = sinTildes(this.buscar().trim());
    return this.paquetes().filter(
      (p) => (!this.estado() || p.estado === this.estado()) && sinTildes(`${p.numeroSeguimiento} ${p.nombreDestinatario}`).includes(texto),
    );
  });
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    if (this.sesion.perfil()?.rol !== 'puntorecogida') this.cargar();
    // El perfil (el estado del punto, si es empresa) puede haber cambiado desde que inició sesión
    void this.sesion.actualizarPerfil().catch(() => undefined);
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<PaqueteResumen[]>('/api/seguimiento/mios').subscribe({
      next: (p) => {
        this.paquetes.set(p);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected async salir(): Promise<void> {
    if (await this.confirmacion.preguntar({ titulo: t('comun.cerrar_sesion'), mensaje: t('comun.cerrar_sesion.pregunta'), confirmar: t('comun.cerrar_sesion') }))
      this.sesion.cerrar();
  }
}

const sinTildes = (texto: string) => texto.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

/** Mi cuenta en el área de empleado: sus datos y sus permisos. Aquí llegan también los guards cuando falta un permiso. */
@Component({
  selector: 'app-empleado-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Aviso, PerfilCuenta, T],
  template: `
    @if (sesion.perfil(); as p) {
      <h1>{{ 'cuenta.hola' | t: { nombre: p.nombre } }}</h1>
      <app-perfil [perfil]="p" />
      @if (sinPermiso()) {
        <app-aviso tipo="alerta" [titulo]="'empleado.sin_acceso' | t">
          <p>{{ 'empleado.sin_acceso.texto' | t: { permiso: sinPermiso() } }}</p>
        </app-aviso>
      }
      @if (p.permisos.length === 0) {
        <app-aviso tipo="alerta" [titulo]="'empleado.sin_permisos' | t">
          <p>{{ 'empleado.sin_permisos.texto' | t }}</p>
        </app-aviso>
      } @else {
        <section aria-labelledby="titulo-permisos">
          <h2 id="titulo-permisos">{{ 'empleado.permisos' | t }}</h2>
          <p class="secundario">{{ 'empleado.permisos.texto' | t }}</p>
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">{{ 'empleado.permisos.tabla' | t }}</caption>
              <thead><tr><th scope="col">{{ 'empleado.col.seccion' | t }}</th><th scope="col">{{ 'empleado.col.modulo' | t }}</th><th scope="col">{{ 'empleado.col.nivel' | t }}</th></tr></thead>
              <tbody>
                @for (x of permisos(); track x.codigo) {
                  <tr><td>{{ x.codigo }}</td><td>{{ x.modulo }}</td><td>{{ 'nivel.' + x.nivel | t }}</td></tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; }
    h1 { margin: 0; }
  `,
})
export class EmpleadoInicio {
  /** Desde ?sinPermiso=, cuando un guard no le ha dejado entrar en una sección. */
  readonly sinPermiso = input<string>();
  protected readonly sesion = inject(SesionServicio);

  protected readonly permisos = computed(() =>
    [...(this.sesion.perfil()?.permisos ?? [])].sort((a, b) => a.modulo.localeCompare(b.modulo) || a.codigo.localeCompare(b.codigo)),
  );

  constructor() {
    // Los permisos pueden haber cambiado desde que inició sesión
    void this.sesion.actualizarPerfil().catch(() => undefined);
  }
}

