import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Perfil } from '../core/modelos';
import { textoEstado } from './etiqueta-estado';
import { T, t } from '../core/textos';

/** Los roles los crea administración: si no tiene texto (claves rol.*), se muestra su nombre. */
export function textoRol(rol: string): string {
  const clave = `rol.${rol}`;
  const texto = t(clave);
  return texto === clave ? rol.charAt(0).toUpperCase() + rol.slice(1).replaceAll('_', ' ') : texto;
}

/** Datos de la cuenta con sesión: quién es, qué rol tiene y, si es trabajador, su departamento. */
@Component({
  selector: 'app-perfil',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <section aria-labelledby="titulo-perfil">
      <h2 id="titulo-perfil">{{ 'perfil.titulo' | t }}</h2>
      <dl class="datos">
        <div><dt>{{ 'perfil.nombre' | t }}</dt><dd>{{ nombreCompleto() }}</dd></div>
        <div><dt>{{ 'perfil.tipo' | t }}</dt><dd>{{ p().esEmpleado ? ('perfil.trabajador' | t) : p().esEmpresa ? ('registro.tipo.empresa' | t) : rol() }}</dd></div>
        @if (p().esEmpleado) {
          <div><dt>{{ 'perfil.rol' | t }}</dt><dd>{{ rol() }}</dd></div>
        }
        @if (p().departamento) {
          <div><dt>{{ 'perfil.departamento' | t }}</dt><dd>{{ p().departamento }}</dd></div>
        }
        @if (p().nombreUsuario) {
          <div><dt>{{ 'perfil.usuario' | t }}</dt><dd>{{ p().nombreUsuario }}</dd></div>
        }
        @if (p().email) {
          <div><dt>{{ 'perfil.correo' | t }}</dt><dd>{{ p().email }}</dd></div>
        }
        @if (p().estadoPunto) {
          <div><dt>{{ 'perfil.solicitud_punto' | t }}</dt><dd>{{ estadoPunto() }}</dd></div>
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
