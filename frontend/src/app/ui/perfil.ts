import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Perfil } from '../core/modelos';
import { textoEstado } from './etiqueta-estado';

const ROLES: Record<string, string> = {
  direccion: 'Dirección',
  administrador: 'Administración',
  ventas: 'Ventas',
  compras: 'Compras',
  contable: 'Contabilidad',
  logistica: 'Logística',
  repartidor: 'Repartidor',
  cliente: 'Cliente',
  empresa: 'Empresa colaboradora',
  punto_colaborador: 'Punto de recogida',
};

/** Los roles los crea administración: si no está en la lista, se muestra su nombre. */
export function textoRol(rol: string): string {
  return ROLES[rol] ?? rol.charAt(0).toUpperCase() + rol.slice(1).replaceAll('_', ' ');
}

/** Datos de la cuenta con sesión: quién es, qué rol tiene y, si es trabajador, su departamento. */
@Component({
  selector: 'app-perfil',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section aria-labelledby="titulo-perfil">
      <h2 id="titulo-perfil">Tu perfil</h2>
      <dl class="datos">
        <div><dt>Nombre</dt><dd>{{ nombreCompleto() }}</dd></div>
        <div><dt>Tipo de cuenta</dt><dd>{{ p().esEmpleado ? 'Trabajador de amaSón' : p().esEmpresa ? 'Empresa' : rol() }}</dd></div>
        @if (p().esEmpleado) {
          <div><dt>Rol</dt><dd>{{ rol() }}</dd></div>
        }
        @if (p().departamento) {
          <div><dt>Departamento</dt><dd>{{ p().departamento }}</dd></div>
        }
        @if (p().nombreUsuario) {
          <div><dt>Usuario</dt><dd>{{ p().nombreUsuario }}</dd></div>
        }
        @if (p().email) {
          <div><dt>Correo</dt><dd>{{ p().email }}</dd></div>
        }
        @if (p().estadoPunto) {
          <div><dt>Solicitud de punto</dt><dd>{{ estadoPunto() }}</dd></div>
        }
      </dl>
    </section>
  `,
  styles: `
    h2 { font-size: var(--t-l); }
    .datos { display: grid; gap: 1rem 1.5rem; grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr)); margin: 0; }
    .datos div { border-left: 4px solid var(--lima); padding-left: 0.75rem; min-width: 0; }
    .datos dt { font-size: var(--t-s); color: var(--texto-secundario); }
    .datos dd { margin: 0; font-weight: 500; overflow-wrap: anywhere; }
  `,
})
export class PerfilCuenta {
  readonly p = input.required<Perfil>({ alias: 'perfil' });
  protected readonly rol = computed(() => textoRol(this.p().rol));
  protected readonly nombreCompleto = computed(() => [this.p().nombre, this.p().apellidos].filter(Boolean).join(' '));
  protected readonly estadoPunto = computed(() => textoEstado(this.p().estadoPunto));
}
