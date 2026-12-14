import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SesionServicio } from '../core/sesion';
import { mensajeDeError } from '../core/errores';
import { PaqueteResumen } from '../core/modelos';
import { Aviso } from '../ui/aviso';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Confirmacion } from '../ui/confirmacion';
import { PerfilCuenta } from '../ui/perfil';
import { T, t } from '../core/textos';

/** Inicio de clientes, empresas colaboradoras y puntos de recogida. */
@Component({
  selector: 'app-cuenta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, DatePipe, Aviso, EstadoVista, EtiquetaEstado, PerfilCuenta, T],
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
            <a routerLink="/productos" class="boton">{{ 'cuenta.ir_tienda' | t }}</a>
          </nav>
        }

        @if (p.rol === 'punto_colaborador') {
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
            }
          }
        } @else {
          <section aria-labelledby="titulo-envios">
            <h2 id="titulo-envios">{{ (p.rol === 'empresa' ? 'cuenta.envios' : 'cuenta.mis_envios') | t }}</h2>
            <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="paquetes().length === 0"
                              [textoVacio]="'cuenta.sin_envios' | t" (reintentar)="cargar()">
              <a vacio routerLink="/productos" class="boton boton--principal">{{ 'cuenta.ir_tienda' | t }}</a>
              <div class="tabla-contenedor">
                <table class="tabla">
                  <caption class="solo-lectores">{{ 'cuenta.envios.tabla' | t }}</caption>
                  <thead>
                    <tr><th scope="col">{{ 'cuenta.col.numero' | t }}</th><th scope="col">{{ 'seguimiento.destinatario' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th><th scope="col">{{ 'seguimiento.entrega' | t }}</th></tr>
                  </thead>
                  <tbody>
                    @for (x of paquetes(); track x.numeroSeguimiento) {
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
            </app-estado-vista>
          </section>
        }

        <app-perfil [perfil]="p" />
      </div>
    }
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; }
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 1rem; }
    h1 { margin: 0; }
    .accesos { display: flex; flex-wrap: wrap; gap: 0.75rem; }
  `,
})
export class Cuenta {
  protected readonly sesion = inject(SesionServicio);
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly paquetes = signal<PaqueteResumen[]>([]);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    if (this.sesion.perfil()?.rol !== 'punto_colaborador') this.cargar();
    // El estado del punto puede haber cambiado desde que inició sesión
    else void this.sesion.actualizarPerfil().catch(() => undefined);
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

/** Inicio del área de empleado. Explica qué puede hacer cada uno según sus permisos. */
@Component({
  selector: 'app-empleado-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Aviso, PerfilCuenta, T],
  template: `
    @if (sesion.perfil(); as p) {
      <h1>{{ 'cuenta.hola' | t: { nombre: p.nombre } }}</h1>
      <app-perfil [perfil]="p" />
      @if (secciones().length) {
        <nav class="secciones" aria-labelledby="titulo-secciones">
          <h2 id="titulo-secciones">{{ 'empleado.secciones' | t }}</h2>
          <ul>
            @for (s of secciones(); track s.ruta) {
              <li><a [routerLink]="s.ruta" class="boton boton--oscuro">{{ s.texto | t }}</a></li>
            }
          </ul>
        </nav>
      }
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
    .secciones h2 { font-size: var(--t-l); }
    .secciones ul { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 0.75rem; }
  `,
})
export class EmpleadoInicio {
  /** Desde ?sinPermiso=, cuando un guard no le ha dejado entrar en una sección. */
  readonly sinPermiso = input<string>();
  protected readonly sesion = inject(SesionServicio);

  /** Las secciones ya hechas a las que tiene acceso. Se irán añadiendo en cada fase. */
  protected readonly secciones = computed(() =>
    [
      { ruta: '/correo', texto: 'correo.titulo', permiso: 'correo' },
      { ruta: '/lista-confianza', texto: 'lista_confianza.titulo', permiso: 'lista_confianza' },
      { ruta: '/logistica', texto: 'mapa_logistica.titulo', permiso: 'rutas' },
    ].filter((s) => this.sesion.tienePermiso(s.permiso)),
  );
  protected readonly permisos = computed(() =>
    [...(this.sesion.perfil()?.permisos ?? [])].sort((a, b) => a.modulo.localeCompare(b.modulo) || a.codigo.localeCompare(b.codigo)),
  );

  constructor() {
    // Los permisos pueden haber cambiado desde que inició sesión
    void this.sesion.actualizarPerfil().catch(() => undefined);
  }
}

