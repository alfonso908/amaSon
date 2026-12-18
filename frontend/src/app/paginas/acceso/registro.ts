import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { Mensaje } from '../../core/modelos';
import { Campo } from '../../ui/campo';
import { Aviso } from '../../ui/aviso';
import { passwordSegura } from './recuperar';
import { T } from '../../core/textos';
import { cif, codigoPostal, correo, dni, maximo, obligatorio, telefono, validador } from '../../core/validar';
import { irAlPrimerError } from '../../ui/error-campo';

type TipoRegistro = 'particular' | 'empresa' | 'proveedor' | 'punto';

/** Los textos de cada opción son registro.tipo.<valor> y registro.tipo.<valor>.texto. */
const OPCIONES: TipoRegistro[] = ['particular', 'empresa', 'proveedor', 'punto'];

/** Alta de particulares, empresas, proveedores (empresas que piden vender en la tienda) y solicitudes de punto de recogida. La API valida DNI, CIF y duplicados. */
@Component({
  selector: 'app-registro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso, T],
  template: `
    <section class="contenedor caja">
      <h1>{{ 'registro.titulo' | t }}</h1>

      @if (hecho(); as mensaje) {
        <app-aviso tipo="exito" [titulo]="'registro.listo' | t">
          <p>{{ mensaje }}</p>
        </app-aviso>
        <a routerLink="/acceso" class="boton boton--principal">{{ 'acceso.titulo' | t }}</a>
      } @else {
        <fieldset>
          <legend>{{ 'registro.que_tipo' | t }}</legend>
          <div class="tipos" role="radiogroup">
            @for (o of opciones; track o) {
              <label class="tipo" [class.elegido]="tipo() === o">
                <input type="radio" name="tipo" [value]="o" [checked]="tipo() === o" (change)="elegir(o)" />
                <span class="tipo__titulo">{{ 'registro.tipo.' + o | t }}</span>
                <span class="tipo__texto">{{ 'registro.tipo.' + o + '.texto' | t }}</span>
              </label>
            }
          </div>
        </fieldset>

        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }

        @if (tipo() === 'punto') {
          <app-aviso tipo="info">
            <p>{{ 'registro.punto.aviso' | t }}</p>
          </app-aviso>
          <form class="formulario" [formGroup]="punto" (ngSubmit)="enviarPunto()" novalidate>
            <div class="formulario__fila">
              <app-campo [etiqueta]="'registro.nombre_comercio' | t" [control]="punto.controls.nombreComercial" [enviado]="enviado()">
                <input formControlName="nombreComercial" autocomplete="organization" />
              </app-campo>
              <app-campo [etiqueta]="'campo.cif' | t" [control]="punto.controls.cif" [enviado]="enviado()">
                <input formControlName="cif" autocapitalize="characters" />
              </app-campo>
            </div>
            <div class="formulario__fila">
              <app-campo [etiqueta]="'perfil.correo' | t" [control]="punto.controls.email" [enviado]="enviado()">
                <input type="email" formControlName="email" autocomplete="email" />
              </app-campo>
              <app-campo [etiqueta]="'contacto.telefono' | t" [control]="punto.controls.telefono" [enviado]="enviado()">
                <input type="tel" formControlName="telefono" autocomplete="tel" />
              </app-campo>
            </div>
            <app-campo [etiqueta]="'registro.direccion_comercio' | t" [control]="punto.controls.direccion" [enviado]="enviado()">
              <input formControlName="direccion" autocomplete="street-address" />
            </app-campo>
            <div class="formulario__fila">
              <app-campo [etiqueta]="'campo.ciudad' | t" [control]="punto.controls.ciudad" [enviado]="enviado()">
                <input formControlName="ciudad" autocomplete="address-level2" />
              </app-campo>
              <app-campo [etiqueta]="'campo.codigo_postal' | t" [control]="punto.controls.codigoPostal" [enviado]="enviado()">
                <input formControlName="codigoPostal" inputmode="numeric" autocomplete="postal-code" />
              </app-campo>
            </div>
            <app-campo [etiqueta]="'registro.horario' | t" [ayuda]="'registro.horario.ayuda' | t" [control]="punto.controls.horario" [enviado]="enviado()">
              <input formControlName="horario" />
            </app-campo>
            <app-campo [etiqueta]="'acceso.password' | t" [ayuda]="'registro.password.ayuda' | t" [control]="punto.controls.password" [enviado]="enviado()">
              <input type="password" formControlName="password" autocomplete="new-password" />
            </app-campo>
            <label class="acepto">
              <input type="checkbox" formControlName="aceptaPrivacidad" [attr.aria-invalid]="enviado() && punto.controls.aceptaPrivacidad.invalid" />
              <span>{{ 'registro.acepto' | t }} (<a routerLink="/privacidad" target="_blank">{{ 'comun.pie.privacidad' | t }}<span class="solo-lectores"> {{ 'comun.otra_pestana' | t }}</span></a>).</span>
            </label>
            @if (enviado() && punto.controls.aceptaPrivacidad.invalid) {
              <p class="error" role="alert">{{ 'registro.acepto.falta' | t }}</p>
            }
            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="enviando()">
                {{ (enviando() ? 'comun.enviando' : 'registro.enviar_solicitud') | t }}
              </button>
            </div>
          </form>
        } @else {
          @if (esEmpresa()) {
            <app-aviso tipo="info">
              <p>{{ 'registro.' + tipo() + '.aviso' | t }}</p>
            </app-aviso>
          }
          <form class="formulario" [formGroup]="cliente" (ngSubmit)="enviarCliente()" novalidate>
            <div class="formulario__fila">
              <app-campo [etiqueta]="(esEmpresa() ? 'registro.razon_social' : 'perfil.nombre') | t" [control]="cliente.controls.nombre" [enviado]="enviado()">
                <input formControlName="nombre" [attr.autocomplete]="esEmpresa() ? 'organization' : 'given-name'" />
              </app-campo>
              @if (tipo() === 'particular') {
                <app-campo [etiqueta]="'registro.apellidos' | t" [control]="cliente.controls.apellidos" [enviado]="enviado()">
                  <input formControlName="apellidos" autocomplete="family-name" />
                </app-campo>
              }
            </div>
            @if (tipo() === 'proveedor') {
              <app-campo [etiqueta]="'vender.que' | t" [ayuda]="'vender.que.ayuda' | t" [control]="cliente.controls.descripcion" [enviado]="enviado()">
                <textarea formControlName="descripcion" rows="4"></textarea>
              </app-campo>
            }
            <div class="formulario__fila">
              <app-campo [etiqueta]="(esEmpresa() ? 'campo.cif' : 'registro.dni') | t" [control]="cliente.controls.nifCif" [enviado]="enviado()">
                <input formControlName="nifCif" autocapitalize="characters" />
              </app-campo>
              <app-campo [etiqueta]="'contacto.telefono' | t" [obligatorio]="false" [control]="cliente.controls.telefono" [enviado]="enviado()">
                <input type="tel" formControlName="telefono" autocomplete="tel" />
              </app-campo>
            </div>
            <app-campo [etiqueta]="'perfil.correo' | t" [control]="cliente.controls.email" [enviado]="enviado()">
              <input type="email" formControlName="email" autocomplete="email" />
            </app-campo>
            <app-campo [etiqueta]="(tipo() === 'proveedor' ? 'vender.almacen' : 'seguimiento.direccion') | t" [ayuda]="(tipo() === 'proveedor' ? 'vender.almacen.ayuda' : 'registro.direccion.ayuda') | t" [control]="cliente.controls.direccion" [enviado]="enviado()">
              <input formControlName="direccion" autocomplete="street-address" />
            </app-campo>
            <div class="formulario__fila">
              <app-campo [etiqueta]="'campo.ciudad' | t" [control]="cliente.controls.ciudad" [enviado]="enviado()">
                <input formControlName="ciudad" autocomplete="address-level2" />
              </app-campo>
              <app-campo [etiqueta]="'campo.codigo_postal' | t" [control]="cliente.controls.codigoPostal" [enviado]="enviado()">
                <input formControlName="codigoPostal" inputmode="numeric" autocomplete="postal-code" />
              </app-campo>
              <app-campo [etiqueta]="'campo.provincia' | t" [obligatorio]="false" [control]="cliente.controls.provincia" [enviado]="enviado()">
                <input formControlName="provincia" autocomplete="address-level1" />
              </app-campo>
            </div>
            <app-campo [etiqueta]="'acceso.password' | t" [ayuda]="'registro.password.ayuda' | t" [control]="cliente.controls.password" [enviado]="enviado()">
              <input type="password" formControlName="password" autocomplete="new-password" />
            </app-campo>
            <label class="acepto">
              <input type="checkbox" formControlName="aceptaPrivacidad" [attr.aria-invalid]="enviado() && cliente.controls.aceptaPrivacidad.invalid" />
              <span>{{ 'registro.acepto' | t }} (<a routerLink="/privacidad" target="_blank">{{ 'comun.pie.privacidad' | t }}<span class="solo-lectores"> {{ 'comun.otra_pestana' | t }}</span></a>).</span>
            </label>
            @if (enviado() && cliente.controls.aceptaPrivacidad.invalid) {
              <p class="error" role="alert">{{ 'registro.acepto.falta' | t }}</p>
            }
            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="enviando()">
                {{ (enviando() ? 'registro.creando' : 'registro.crear') | t }}
              </button>
              <span class="secundario">{{ 'registro.ya_tienes' | t }} <a routerLink="/acceso">{{ 'registro.inicia' | t }}</a></span>
            </div>
          </form>
        }
      }
    </section>
  `,
  styles: `
    .caja { max-width: 44rem; padding-block: 3rem; display: grid; gap: 1.5rem; }
    h1 { margin: 0; }
    .acepto { display: flex; gap: 0.75rem; align-items: flex-start; min-height: 2.75rem; cursor: pointer; }
    .acepto input { margin-top: 0.2rem; flex: none; }
    .error { margin: 0; font-size: var(--t-s); color: var(--error); font-weight: 500; }
    .tipos { display: grid; gap: 0.75rem; grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr)); }
    .tipo {
      position: relative; display: grid; align-content: start; gap: 0.25rem; padding: 1rem 1rem 1rem 3rem; cursor: pointer;
      border: 1px solid #b8c4b5; border-radius: var(--radio-control);
    }
    .tipo input { position: absolute; left: 1rem; top: 1.125rem; }
    .tipo:has(input:focus-visible) { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .tipo.elegido { border: 2px solid var(--verde-oscuro); background: var(--verde-claro); padding: calc(1rem - 1px) calc(1rem - 1px) calc(1rem - 1px) calc(3rem - 1px); }
    .tipo__titulo { font-weight: 700; }
    .tipo__texto { font-size: var(--t-s); color: var(--texto-secundario); }
  `,
})
export class Registro {
  /** Desde ?tipo= (por ejemplo, el enlace "Quiero ser punto de recogida"). */
  readonly tipoInicial = input<string>(undefined, { alias: 'tipo' });

  private readonly http = inject(HttpClient);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly opciones = OPCIONES;
  protected readonly tipo = signal<TipoRegistro>('particular');
  protected readonly enviado = signal(false);
  protected readonly enviando = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);

  protected readonly esEmpresa = computed(() => this.tipo() === 'empresa' || this.tipo() === 'proveedor');

  protected readonly cliente = this.fb.group({
    nombre: ['', validador(obligatorio, maximo(100))],
    apellidos: ['', validador(obligatorio, maximo(150))],
    nifCif: ['', validador(obligatorio, (v) => (this.esEmpresa() ? cif(v) : dni(v)))],
    telefono: ['', validador(telefono)],
    email: ['', validador(obligatorio, correo)],
    direccion: ['', validador(obligatorio, maximo(255))],
    ciudad: ['', validador(obligatorio, maximo(100))],
    codigoPostal: ['', validador(obligatorio, codigoPostal)],
    provincia: ['', validador(maximo(100))],
    descripcion: ['', validador(obligatorio, maximo(1000))],
    password: ['', passwordSegura],
    aceptaPrivacidad: [false, Validators.requiredTrue],
  });

  protected readonly punto = this.fb.group({
    nombreComercial: ['', validador(obligatorio, maximo(150))],
    cif: ['', validador(obligatorio, (v) => (dni(v) ? cif(v) : null))],   // un autónomo tiene NIF
    email: ['', validador(obligatorio, correo)],
    telefono: ['', validador(obligatorio, telefono)],
    direccion: ['', validador(obligatorio, maximo(255))],
    ciudad: ['', validador(obligatorio, maximo(100))],
    codigoPostal: ['', validador(obligatorio, codigoPostal)],
    horario: ['', validador(obligatorio, maximo(100))],
    password: ['', passwordSegura],
    aceptaPrivacidad: [false, Validators.requiredTrue],
  });

  constructor() {
    effect(() => {
      const t = this.tipoInicial();
      const tipo = OPCIONES.find((o) => o === t);
      if (tipo) this.tipo.set(tipo);
    });
    // Las empresas no tienen apellidos y solo los proveedores dicen qué quieren vender
    effect(() => {
      const { apellidos, descripcion } = this.cliente.controls;
      if (this.tipo() === 'proveedor') descripcion.enable();
      else descripcion.disable();
      if (this.esEmpresa()) apellidos.disable();
      else apellidos.enable();
      this.cliente.controls.nifCif.updateValueAndValidity();   // de particular a empresa cambia de DNI a CIF
    });
  }

  protected elegir(tipo: TipoRegistro): void {
    this.tipo.set(tipo);
    this.enviado.set(false);
    this.error.set(null);
  }

  protected enviarCliente(): Promise<void> {
    return this.enviar(this.cliente.invalid, '/api/registro/cliente', () => {
      const v = this.cliente.getRawValue();
      return {
        ...v,
        tipo: this.tipo(),
        apellidos: this.esEmpresa() ? null : v.apellidos,
        telefono: v.telefono || null,
        provincia: v.provincia || null,
        descripcion: this.tipo() === 'proveedor' ? v.descripcion : null,
      };
    });
  }

  protected enviarPunto(): Promise<void> {
    return this.enviar(this.punto.invalid, '/api/registro/punto', () => this.punto.getRawValue());
  }

  private async enviar(invalido: boolean, url: string, cuerpo: () => object): Promise<void> {
    this.enviado.set(true);
    if (invalido) return irAlPrimerError();
    this.enviando.set(true);
    this.error.set(null);
    try {
      const r = await firstValueFrom(this.http.post<Mensaje>(url, cuerpo()));
      this.hecho.set(r.mensaje);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.enviando.set(false);
    }
  }
}

