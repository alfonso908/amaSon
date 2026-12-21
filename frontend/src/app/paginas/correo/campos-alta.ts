import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { T, t } from '../../core/textos';
import { Regla, cif, codigoPostal, correo, cuentaAmason, dni, obligatorio, password, revisar, telefono } from '../../core/validar';

export interface RolEmpleado { id: number; nombre: string; departamento: string }

/** Lo que se escribe para dar de alta a un contacto: alta es '' (sin elegir), 'cliente' o 'rol-<id>'. */
export function fichaVacia(email = '') {
  return {
    email, nombre: '', alta: '', tipo: 'particular', apellidos: '', nifCif: '', direccion: '', ciudad: '', codigoPostal: '',
    cuenta: '', puesto: '', telefono: '', password: '', cuentaTocada: false,
  };
}

export type FichaAlta = ReturnType<typeof fichaVacia>;

/** Los mismos controles que hace la API, para avisar en cada campo antes de enviar. Sin rol no se da de alta. */
export function erroresAlta(n: FichaAlta): Record<string, string> {
  const e: Record<string, string> = {};
  const mirar = (campo: string, valor: string, ...reglas: Regla[]) => {
    const fallo = revisar(valor, ...reglas);
    if (fallo) e[campo] = fallo;
  };
  if (revisar(n.email, obligatorio, correo)) e['email'] = t('lista_confianza.alta.e.email');
  else if (n.email.trim().toLowerCase().endsWith('@amason.com')) e['email'] = t('lista_confianza.alta.e.interno');
  if (!n.alta) {
    e['alta'] = t('lista_confianza.alta.e.rol');
    return e;
  }
  const empresa = n.alta === 'cliente' && n.tipo === 'empresa';
  mirar('nombre', n.nombre, obligatorio);
  if (!empresa) mirar('apellidos', n.apellidos, obligatorio);
  mirar('telefono', n.telefono, telefono);
  mirar('password', n.password, obligatorio, password);
  if (n.alta === 'cliente') {
    mirar('nifCif', n.nifCif, obligatorio, empresa ? cif : dni);
    mirar('direccion', n.direccion, obligatorio);
    mirar('ciudad', n.ciudad, obligatorio);
    mirar('codigoPostal', n.codigoPostal, obligatorio, codigoPostal);
  } else mirar('cuenta', n.cuenta, obligatorio, cuentaAmason);
  return e;
}

/** El rol y los datos del alta, como los espera la API (alta, cliente o empleado). */
export function cuerpoAlta(n: FichaAlta): Record<string, unknown> {
  const email = n.email.trim();
  if (n.alta === 'cliente')
    return {
      alta: 'cliente',
      cliente: {
        tipo: n.tipo, nombre: n.nombre.trim(), apellidos: n.tipo === 'particular' ? n.apellidos.trim() : null, nifCif: n.nifCif.trim().toUpperCase(),
        email, password: n.password, telefono: n.telefono.trim() || null, direccion: n.direccion.trim(), ciudad: n.ciudad.trim(),
        codigoPostal: n.codigoPostal.trim(), provincia: null,
      },
    };
  return {
    alta: 'empleado',
    empleado: {
      nombre: n.nombre.trim(), apellidos: n.apellidos.trim(), dni: null, telefono: n.telefono.trim() || null, cuenta: n.cuenta.trim().toLowerCase(),
      nombreUsuario: null, password: n.password, idRol: Number(n.alta.slice(4)), puesto: n.puesto.trim() || null,
    },
  };
}

/** Texto de "hecho" tras dar de alta y aprobar. */
export function textoAltaHecha(n: FichaAlta): string {
  const email = n.email.trim();
  return n.alta === 'cliente'
    ? t('lista_confianza.alta.hecho_cliente', { email })
    : t('lista_confianza.alta.hecho_empleado', { email, cuenta: n.cuenta.trim().toLowerCase() + '@amason.com' });
}

/**
 * El rol (cliente o uno de empleado) y los datos para dar de alta a un contacto. Va dentro de un formulario con ngModel:
 * los campos se escriben directamente en la ficha. Se usa en "Añadir" y en la ventana de aprobar; el prefijo evita que
 * se repitan los id cuando las dos están en la página.
 */
@Component({
  selector: 'app-campos-alta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, T],
  template: `
    @let n = ficha();
    @let p = prefijo();
    <div class="campos">
      <div>
        <label [for]="p + 'alta'">{{ 'lista_confianza.alta.como' | t }}</label>
        <select [id]="p + 'alta'" name="alta" [(ngModel)]="n.alta" [ngModelOptions]="{ standalone: true }" (ngModelChange)="proponerCuenta(); cambiaRol.emit()"
                [attr.aria-invalid]="err('alta') ? true : null" [attr.aria-describedby]="err('alta') ? p + 'e-alta' : null">
          <option value="" disabled>{{ 'lista_confianza.alta.elige_rol' | t }}</option>
          @if (puedeCliente()) {<option value="cliente">{{ 'lista_confianza.alta.cliente' | t }}</option>}
          @if (puedeEmpleado() && roles().length) {
            <optgroup [label]="'lista_confianza.alta.empleado' | t">
              @for (r of roles(); track r.id) {<option [value]="'rol-' + r.id">{{ r.nombre }} ({{ r.departamento }})</option>}
            </optgroup>
          }
        </select>
        @if (err('alta'); as e) {<p [id]="p + 'e-alta'" class="error-campo">{{ e }}</p>}
      </div>
    </div>

    @if (n.alta) {
      <fieldset class="campos">
        <legend>{{ (n.alta === 'cliente' ? 'lista_confianza.alta.datos_cliente' : 'lista_confianza.alta.datos_empleado') | t }}</legend>
        @if (n.alta === 'cliente') {
          <div>
            <label [for]="p + 'c-tipo'">{{ 'lista_confianza.alta.tipo' | t }}</label>
            <select [id]="p + 'c-tipo'" name="ctipo" [(ngModel)]="n.tipo" [ngModelOptions]="{ standalone: true }" (ngModelChange)="juntarRazonSocial()">
              <option value="particular">{{ 'lista_confianza.alta.particular' | t }}</option>
              <option value="empresa">{{ 'lista_confianza.alta.empresa' | t }}</option>
            </select>
          </div>
        }
        <div>
          <label [for]="p + 'a-nombre'">{{ (n.alta === 'cliente' && n.tipo === 'empresa' ? 'lista_confianza.alta.razon_social' : 'perfil.nombre') | t }}</label>
          <input [id]="p + 'a-nombre'" name="anombre" maxlength="100" [(ngModel)]="n.nombre" [ngModelOptions]="{ standalone: true }" (ngModelChange)="proponerCuenta()"
                 [attr.aria-invalid]="err('nombre') ? true : null" [attr.aria-describedby]="err('nombre') ? p + 'e-nombre' : null" />
          @if (err('nombre'); as e) {<p [id]="p + 'e-nombre'" class="error-campo">{{ e }}</p>}
        </div>
        @if (n.alta !== 'cliente' || n.tipo === 'particular') {
          <div>
            <label [for]="p + 'a-apellidos'">{{ 'lista_confianza.alta.apellidos' | t }}</label>
            <input [id]="p + 'a-apellidos'" name="aapellidos" maxlength="150" [(ngModel)]="n.apellidos" [ngModelOptions]="{ standalone: true }" (ngModelChange)="proponerCuenta()"
                   [attr.aria-invalid]="err('apellidos') ? true : null" [attr.aria-describedby]="err('apellidos') ? p + 'e-apellidos' : null" />
            @if (err('apellidos'); as e) {<p [id]="p + 'e-apellidos'" class="error-campo">{{ e }}</p>}
          </div>
        }
        @if (n.alta === 'cliente') {
          <div>
            <label [for]="p + 'c-nif'">{{ (n.tipo === 'empresa' ? 'lista_confianza.alta.cif' : 'lista_confianza.alta.dni') | t }}</label>
            <input [id]="p + 'c-nif'" name="cnif" maxlength="9" autocapitalize="characters" [(ngModel)]="n.nifCif" [ngModelOptions]="{ standalone: true }"
                   [attr.aria-invalid]="err('nifCif') ? true : null" [attr.aria-describedby]="err('nifCif') ? p + 'e-nif' : null" />
            @if (err('nifCif'); as e) {<p [id]="p + 'e-nif'" class="error-campo">{{ e }}</p>}
          </div>
          <div class="ancho">
            <label [for]="p + 'c-dir'">{{ 'lista_confianza.alta.direccion' | t }}</label>
            <input [id]="p + 'c-dir'" name="cdir" maxlength="255" autocomplete="off" [(ngModel)]="n.direccion" [ngModelOptions]="{ standalone: true }"
                   [attr.aria-invalid]="err('direccion') ? true : null" [attr.aria-describedby]="err('direccion') ? p + 'e-dir' : null" />
            @if (err('direccion'); as e) {<p [id]="p + 'e-dir'" class="error-campo">{{ e }}</p>}
          </div>
          <div>
            <label [for]="p + 'c-ciudad'">{{ 'lista_confianza.alta.ciudad' | t }}</label>
            <input [id]="p + 'c-ciudad'" name="cciudad" maxlength="100" [(ngModel)]="n.ciudad" [ngModelOptions]="{ standalone: true }"
                   [attr.aria-invalid]="err('ciudad') ? true : null" [attr.aria-describedby]="err('ciudad') ? p + 'e-ciudad' : null" />
            @if (err('ciudad'); as e) {<p [id]="p + 'e-ciudad'" class="error-campo">{{ e }}</p>}
          </div>
          <div>
            <label [for]="p + 'c-cp'">{{ 'lista_confianza.alta.cp' | t }}</label>
            <input [id]="p + 'c-cp'" name="ccp" maxlength="5" inputmode="numeric" [(ngModel)]="n.codigoPostal" [ngModelOptions]="{ standalone: true }"
                   [attr.aria-invalid]="err('codigoPostal') ? true : null" [attr.aria-describedby]="err('codigoPostal') ? p + 'e-cp' : null" />
            @if (err('codigoPostal'); as e) {<p [id]="p + 'e-cp'" class="error-campo">{{ e }}</p>}
          </div>
        } @else {
          <div>
            <label [for]="p + 'e-cuenta'">{{ 'lista_confianza.alta.cuenta' | t }}</label>
            <div class="con-sufijo">
              <input [id]="p + 'e-cuenta'" name="ecuenta" maxlength="64" autocomplete="off" [(ngModel)]="n.cuenta" [ngModelOptions]="{ standalone: true }" (ngModelChange)="n.cuentaTocada = true"
                     [attr.aria-invalid]="err('cuenta') ? true : null" [attr.aria-describedby]="err('cuenta') ? p + 'e-e-cuenta' : p + 'ayuda-cuenta'" />
              <span aria-hidden="true">&#64;amason.com</span>
            </div>
            @if (err('cuenta'); as e) {<p [id]="p + 'e-e-cuenta'" class="error-campo">{{ e }}</p>}
            @else {<p [id]="p + 'ayuda-cuenta'" class="pequeno secundario">{{ 'lista_confianza.alta.cuenta.ayuda' | t: { cuenta: (n.cuenta || '…') + '@amason.com' } }}</p>}
          </div>
          <div>
            <label [for]="p + 'e-puesto'">{{ 'lista_confianza.alta.puesto' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
            <input [id]="p + 'e-puesto'" name="epuesto" maxlength="100" [(ngModel)]="n.puesto" [ngModelOptions]="{ standalone: true }" />
          </div>
        }
        <div>
          <label [for]="p + 'a-tel'">{{ 'lista_confianza.alta.telefono' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
          <input [id]="p + 'a-tel'" name="atel" type="tel" maxlength="20" [(ngModel)]="n.telefono" [ngModelOptions]="{ standalone: true }"
                 [attr.aria-invalid]="err('telefono') ? true : null" [attr.aria-describedby]="err('telefono') ? p + 'e-tel' : null" />
          @if (err('telefono'); as e) {<p [id]="p + 'e-tel'" class="error-campo">{{ e }}</p>}
        </div>
        <div>
          <label [for]="p + 'a-pass'">{{ 'lista_confianza.alta.password' | t }}</label>
          <input [id]="p + 'a-pass'" name="apass" type="text" autocomplete="off" maxlength="100" [(ngModel)]="n.password" [ngModelOptions]="{ standalone: true }"
                 [attr.aria-invalid]="err('password') ? true : null" [attr.aria-describedby]="err('password') ? p + 'e-pass' : p + 'ayuda-pass'" />
          @if (err('password'); as e) {<p [id]="p + 'e-pass'" class="error-campo">{{ e }}</p>}
          @else {<p [id]="p + 'ayuda-pass'" class="pequeno secundario">{{ 'lista_confianza.alta.password.ayuda' | t }}</p>}
        </div>
      </fieldset>
    }
  `,
  styles: `
    :host { display: grid; gap: 1rem; }
    label { font-weight: 500; }
    .campos { display: grid; grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr)); gap: 0.75rem 1rem; border: 0; margin: 0; padding: 0; }
    .campos > div { display: grid; gap: 0.375rem; align-content: start; }
    .campos .ancho { grid-column: 1 / -1; }
    legend { font-weight: 700; margin-bottom: 0.5rem; padding: 0; }
    .con-sufijo { display: flex; align-items: center; gap: 0.375rem; }
    .con-sufijo input { flex: 1; min-width: 0; }
    .error-campo { margin: 0; color: var(--error); font-weight: 500; }
  `,
})
export class CamposAlta {
  readonly ficha = input.required<FichaAlta>();
  readonly errores = input<Record<string, string>>({});
  readonly roles = input<RolEmpleado[]>([]);
  readonly puedeCliente = input(false);
  readonly puedeEmpleado = input(false);
  readonly prefijo = input('');
  /** Al elegir otro rol cambian los campos: quien lo usa borra los errores que ya no valen. */
  readonly cambiaRol = output<void>();

  protected err(campo: string): string | null {
    return this.errores()[campo] ?? null;
  }

  /** Una empresa no tiene apellidos: si ya había (por ejemplo, del nombre del contacto), pasan a la razón social. */
  protected juntarRazonSocial(): void {
    const n = this.ficha();
    if (n.tipo !== 'empresa' || !n.apellidos.trim()) return;
    n.nombre = `${n.nombre} ${n.apellidos}`.trim();
    n.apellidos = '';
  }

  /** La cuenta amaSón sale del nombre y el primer apellido (sin acentos) mientras no se escriba otra. */
  protected proponerCuenta(): void {
    const n = this.ficha();
    if (n.cuentaTocada || !n.alta.startsWith('rol-')) return;
    const limpio = (x: string) => x.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '');
    n.cuenta = [limpio(n.nombre.split(' ')[0] ?? ''), limpio(n.apellidos.split(' ')[0] ?? '')].filter(Boolean).join('.');
  }
}
