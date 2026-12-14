import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SesionServicio } from '../core/sesion';
import { mensajeDeError } from '../core/errores';
import { PaqueteResumen } from '../core/modelos';
import { Aviso } from '../ui/aviso';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado, textoEstado } from '../ui/etiqueta-estado';
import { Confirmacion } from '../ui/confirmacion';
import { PerfilCuenta } from '../ui/perfil';

/** Inicio de clientes, empresas colaboradoras y puntos de recogida. */
@Component({
  selector: 'app-cuenta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, FormsModule, DatePipe, Aviso, EstadoVista, EtiquetaEstado, PerfilCuenta],
  template: `
    @if (sesion.perfil(); as p) {
      <div class="contenedor pagina">
        <div class="cabecera">
          <h1>Hola, {{ p.nombre }}</h1>
          <button type="button" class="boton" (click)="salir()">Cerrar sesión</button>
        </div>

        @if (p.rol === 'punto_colaborador') {
          @switch (p.estadoPunto) {
            @case ('pendiente') {
              <app-aviso tipo="info" titulo="Tu solicitud está pendiente">
                <p>Logística está revisando tu solicitud para ser punto de recogida. Te avisaremos por correo cuando haya respuesta.</p>
              </app-aviso>
            }
            @case ('rechazada') {
              <app-aviso tipo="alerta" titulo="Tu solicitud no se ha aprobado">
                <p>Si quieres saber el motivo o volver a intentarlo, <a routerLink="/contacto">ponte en contacto con nosotros</a>.</p>
              </app-aviso>
            }
            @default {
              <app-aviso tipo="exito" titulo="Tu punto de recogida está activo">
                <p>La gestión de paquetes del punto estará disponible pronto en esta pantalla.</p>
              </app-aviso>
            }
          }
        } @else {
          <section aria-labelledby="titulo-envios">
            <h2 id="titulo-envios">{{ p.esEmpresa ? 'Envíos de la empresa' : 'Mis envíos' }}</h2>
            <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="paquetes().length === 0"
                              [textoVacio]="p.esEmpresa ? textoVacioEmpresa : 'Todavía no tienes envíos.'" (reintentar)="cargar()">
              <a vacio routerLink="/productos" class="boton boton--principal">Ver la tienda</a>
              @if (p.esEmpresa) {
                <div class="filtros">
                  <div class="filtros__campo">
                    <label for="buscar-envio">Número o destinatario</label>
                    <input id="buscar-envio" type="search" [ngModel]="buscar()" (ngModelChange)="buscar.set($event); visibles.set(tanda)" autocomplete="off" />
                  </div>
                  <div class="filtros__campo">
                    <label for="estado-envio">Estado</label>
                    <select id="estado-envio" [ngModel]="estado()" (ngModelChange)="estado.set($event); visibles.set(tanda)">
                      <option value="">Todos ({{ paquetes().length }})</option>
                      @for (e of estados(); track e.estado) {
                        <option [value]="e.estado">{{ e.texto }} ({{ e.cantidad }})</option>
                      }
                    </select>
                  </div>
                </div>
                <p class="secundario" role="status">
                  {{ filtrados().length === 0 ? 'Ningún envío coincide con la búsqueda.' : filtrados().length === 1 ? '1 envío' : filtrados().length + ' envíos' }}
                </p>
              }
              <div class="tabla-contenedor">
                <table class="tabla">
                  <caption class="solo-lectores">Envíos de tu cuenta</caption>
                  <thead>
                    <tr><th scope="col">Número</th><th scope="col">Destinatario</th><th scope="col">Estado</th><th scope="col">Entrega</th></tr>
                  </thead>
                  <tbody>
                    @for (x of filtrados().slice(0, visibles()); track x.numeroSeguimiento) {
                      <tr>
                        <td><a [routerLink]="['/seguimiento', x.numeroSeguimiento]">{{ x.numeroSeguimiento }}</a></td>
                        <td>{{ x.nombreDestinatario }}</td>
                        <td><app-etiqueta-estado [estado]="x.estado" /></td>
                        <td>
                          @if (x.fechaEntrega) {
                            {{ x.fechaEntrega | date: 'dd/MM/yyyy' }}
                          } @else if (x.fechaEstimada) {
                            Prevista el {{ x.fechaEstimada | date: 'dd/MM/yyyy' }}
                          } @else {
                            Sin fecha
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              @if (filtrados().length > visibles()) {
                <button type="button" class="boton mas" (click)="visibles.set(visibles() + tanda)">Mostrar más envíos</button>
              }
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
    .filtros { display: flex; flex-wrap: wrap; gap: 1rem; margin-bottom: 0.75rem; }
    .filtros__campo { display: grid; gap: 0.375rem; flex: 1 1 14rem; max-width: 24rem; }
    .filtros__campo label { font-weight: 500; }
    .mas { margin-top: 1rem; }
  `,
})
export class Cuenta {
  protected readonly sesion = inject(SesionServicio);
  private readonly http = inject(HttpClient);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly paquetes = signal<PaqueteResumen[]>([]);
  protected readonly textoVacioEmpresa =
    'Aquí verás los paquetes que repartimos por tu empresa. Si ya trabajas con nosotros y no aparecen, escríbenos desde Contacto.';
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
    if (this.sesion.perfil()?.rol !== 'punto_colaborador') this.cargar();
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
    if (await this.confirmacion.preguntar({ titulo: 'Cerrar sesión', mensaje: '¿Quieres cerrar tu sesión en este dispositivo?', confirmar: 'Cerrar sesión' }))
      this.sesion.cerrar();
  }
}

const sinTildes = (texto: string) => texto.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();

/** Inicio del área de empleado. Explica qué puede hacer cada uno según sus permisos. */
@Component({
  selector: 'app-empleado-inicio',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Aviso, PerfilCuenta],
  template: `
    @if (sesion.perfil(); as p) {
      <h1>Hola, {{ p.nombre }}</h1>
      <app-perfil [perfil]="p" />
      @if (secciones().length) {
        <nav class="secciones" aria-labelledby="titulo-secciones">
          <h2 id="titulo-secciones">Tus secciones</h2>
          <ul>
            @for (s of secciones(); track s.ruta) {
              <li><a [routerLink]="s.ruta" class="boton boton--oscuro">{{ s.texto }}</a></li>
            }
          </ul>
        </nav>
      }
      @if (sinPermiso()) {
        <app-aviso tipo="alerta" titulo="No tienes acceso a esa sección">
          <p>Necesitas el permiso «{{ sinPermiso() }}». Pídeselo a administración.</p>
        </app-aviso>
      }
      @if (p.permisos.length === 0) {
        <app-aviso tipo="alerta" titulo="Todavía no tienes permisos">
          <p>Administración tiene que asignarte los permisos de tu puesto. Hasta entonces no podrás usar ninguna sección.</p>
        </app-aviso>
      } @else {
        <section aria-labelledby="titulo-permisos">
          <h2 id="titulo-permisos">Tus permisos</h2>
          <p class="secundario">Las secciones de cada permiso se irán activando en esta pantalla.</p>
          <div class="tabla-contenedor">
            <table class="tabla">
              <caption class="solo-lectores">Permisos de tu usuario</caption>
              <thead><tr><th scope="col">Sección</th><th scope="col">Módulo</th><th scope="col">Nivel</th></tr></thead>
              <tbody>
                @for (x of permisos(); track x.codigo) {
                  <tr><td>{{ x.codigo }}</td><td>{{ x.modulo }}</td><td>{{ niveles[x.nivel] }}</td></tr>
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
  protected readonly niveles = { leer: 'Consultar', editar: 'Consultar y editar', total: 'Total' };
  /** Las secciones ya hechas a las que tiene acceso. Se irán añadiendo en cada fase. */
  protected readonly secciones = computed(() =>
    [
      { ruta: '/correo', texto: 'Correo', permiso: 'correo' },
      { ruta: '/lista-confianza', texto: 'Lista de confianza', permiso: 'lista_confianza' },
      { ruta: '/reclamaciones', texto: 'Reclamaciones', permiso: 'reclamaciones' },
      { ruta: '/logistica', texto: 'Mapa de logística', permiso: 'rutas' },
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

