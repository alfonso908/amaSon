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

type TipoRegistro = 'particular' | 'empresa' | 'punto';

const OPCIONES: { valor: TipoRegistro; titulo: string; texto: string }[] = [
  { valor: 'particular', titulo: 'Particular', texto: 'Compra en la tienda y envía paquetes.' },
  { valor: 'empresa', titulo: 'Empresa', texto: 'Consulta el estado de los paquetes que repartimos por tu empresa.' },
  { valor: 'punto', titulo: 'Punto de recogida', texto: 'Tu tienda guarda paquetes y cobra comisión.' },
];

/** Alta de particulares, empresas y solicitudes de punto de recogida. La API valida DNI, CIF y duplicados. */
@Component({
  selector: 'app-registro',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso],
  template: `
    <section class="contenedor caja">
      <h1>Crear una cuenta</h1>

      @if (hecho(); as mensaje) {
        <app-aviso tipo="exito" titulo="Listo">
          <p>{{ mensaje }}</p>
        </app-aviso>
        <a routerLink="/acceso" class="boton boton--principal">Iniciar sesión</a>
      } @else {
        <fieldset>
          <legend>¿Qué tipo de cuenta necesitas?</legend>
          <div class="tipos" role="radiogroup">
            @for (o of opciones; track o.valor) {
              <label class="tipo" [class.elegido]="tipo() === o.valor">
                <input type="radio" name="tipo" [value]="o.valor" [checked]="tipo() === o.valor" (change)="elegir(o.valor)" />
                <span class="tipo__titulo">{{ o.titulo }}</span>
                <span class="tipo__texto">{{ o.texto }}</span>
              </label>
            }
          </div>
        </fieldset>

        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }

        @if (tipo() === 'punto') {
          <app-aviso tipo="info">
            <p>Logística revisará tu solicitud. Mientras tanto podrás entrar y ver en qué estado está.</p>
          </app-aviso>
          <form class="formulario" [formGroup]="punto" (ngSubmit)="enviarPunto()" novalidate>
            <div class="formulario__fila">
              <app-campo etiqueta="Nombre del comercio" [control]="punto.controls.nombreComercial" [enviado]="enviado()">
                <input formControlName="nombreComercial" autocomplete="organization" />
              </app-campo>
              <app-campo etiqueta="CIF" [control]="punto.controls.cif" [enviado]="enviado()">
                <input formControlName="cif" autocapitalize="characters" />
              </app-campo>
            </div>
            <div class="formulario__fila">
              <app-campo etiqueta="Correo" [control]="punto.controls.email" [enviado]="enviado()">
                <input type="email" formControlName="email" autocomplete="email" />
              </app-campo>
              <app-campo etiqueta="Teléfono" [control]="punto.controls.telefono" [enviado]="enviado()">
                <input type="tel" formControlName="telefono" autocomplete="tel" />
              </app-campo>
            </div>
            <app-campo etiqueta="Dirección del comercio" [control]="punto.controls.direccion" [enviado]="enviado()">
              <input formControlName="direccion" autocomplete="street-address" />
            </app-campo>
            <div class="formulario__fila">
              <app-campo etiqueta="Ciudad" [control]="punto.controls.ciudad" [enviado]="enviado()">
                <input formControlName="ciudad" autocomplete="address-level2" />
              </app-campo>
              <app-campo etiqueta="Código postal" [control]="punto.controls.codigoPostal" [enviado]="enviado()">
                <input formControlName="codigoPostal" inputmode="numeric" autocomplete="postal-code" />
              </app-campo>
            </div>
            <app-campo etiqueta="Horario" ayuda="Por ejemplo: L-V 9:00-14:00 y 17:00-20:00" [control]="punto.controls.horario" [enviado]="enviado()">
              <input formControlName="horario" />
            </app-campo>
            <app-campo etiqueta="Contraseña" ayuda="Al menos 8 caracteres, con letras y números." [control]="punto.controls.password" [enviado]="enviado()">
              <input type="password" formControlName="password" autocomplete="new-password" />
            </app-campo>
            <label class="acepto">
              <input type="checkbox" formControlName="aceptaPrivacidad" [attr.aria-invalid]="enviado() && punto.controls.aceptaPrivacidad.invalid" />
              <span>Acepto que amaSón guarde y use estos datos para gestionar la cuenta y los envíos (<a routerLink="/privacidad" target="_blank">política de privacidad<span class="solo-lectores"> (se abre en otra pestaña)</span></a>).</span>
            </label>
            @if (enviado() && punto.controls.aceptaPrivacidad.invalid) {
              <p class="error" role="alert">Para registrarte tienes que aceptar la política de privacidad.</p>
            }
            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="enviando()">
                {{ enviando() ? 'Enviando…' : 'Enviar solicitud' }}
              </button>
            </div>
          </form>
        } @else {
          @if (tipo() === 'empresa') {
            <app-aviso tipo="info">
              <p>Si amaSón ya reparte los paquetes de tu empresa, la oficina comprobará tus datos y los verás en tu cuenta. Mientras tanto puedes entrar y comprar.</p>
            </app-aviso>
          }
          <form class="formulario" [formGroup]="cliente" (ngSubmit)="enviarCliente()" novalidate>
            <div class="formulario__fila">
              <app-campo [etiqueta]="tipo() === 'empresa' ? 'Razón social' : 'Nombre'" [control]="cliente.controls.nombre" [enviado]="enviado()">
                <input formControlName="nombre" [attr.autocomplete]="tipo() === 'empresa' ? 'organization' : 'given-name'" />
              </app-campo>
              @if (tipo() === 'particular') {
                <app-campo etiqueta="Apellidos" [control]="cliente.controls.apellidos" [enviado]="enviado()">
                  <input formControlName="apellidos" autocomplete="family-name" />
                </app-campo>
              }
            </div>
            <div class="formulario__fila">
              <app-campo [etiqueta]="tipo() === 'empresa' ? 'CIF' : 'DNI o NIE'" [control]="cliente.controls.nifCif" [enviado]="enviado()">
                <input formControlName="nifCif" autocapitalize="characters" />
              </app-campo>
              <app-campo etiqueta="Teléfono" [obligatorio]="false" [control]="cliente.controls.telefono">
                <input type="tel" formControlName="telefono" autocomplete="tel" />
              </app-campo>
            </div>
            <app-campo etiqueta="Correo" [control]="cliente.controls.email" [enviado]="enviado()">
              <input type="email" formControlName="email" autocomplete="email" />
            </app-campo>
            <app-campo etiqueta="Dirección" ayuda="Será tu dirección de envío principal." [control]="cliente.controls.direccion" [enviado]="enviado()">
              <input formControlName="direccion" autocomplete="street-address" />
            </app-campo>
            <div class="formulario__fila">
              <app-campo etiqueta="Ciudad" [control]="cliente.controls.ciudad" [enviado]="enviado()">
                <input formControlName="ciudad" autocomplete="address-level2" />
              </app-campo>
              <app-campo etiqueta="Código postal" [control]="cliente.controls.codigoPostal" [enviado]="enviado()">
                <input formControlName="codigoPostal" inputmode="numeric" autocomplete="postal-code" />
              </app-campo>
              <app-campo etiqueta="Provincia" [obligatorio]="false" [control]="cliente.controls.provincia">
                <input formControlName="provincia" autocomplete="address-level1" />
              </app-campo>
            </div>
            <app-campo etiqueta="Contraseña" ayuda="Al menos 8 caracteres, con letras y números." [control]="cliente.controls.password" [enviado]="enviado()">
              <input type="password" formControlName="password" autocomplete="new-password" />
            </app-campo>
            <label class="acepto">
              <input type="checkbox" formControlName="aceptaPrivacidad" [attr.aria-invalid]="enviado() && cliente.controls.aceptaPrivacidad.invalid" />
              <span>Acepto que amaSón guarde y use estos datos para gestionar la cuenta y los envíos (<a routerLink="/privacidad" target="_blank">política de privacidad<span class="solo-lectores"> (se abre en otra pestaña)</span></a>).</span>
            </label>
            @if (enviado() && cliente.controls.aceptaPrivacidad.invalid) {
              <p class="error" role="alert">Para registrarte tienes que aceptar la política de privacidad.</p>
            }
            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="enviando()">
                {{ enviando() ? 'Creando…' : 'Crear cuenta' }}
              </button>
              <span class="secundario">¿Ya tienes cuenta? <a routerLink="/acceso">Inicia sesión</a></span>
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
      position: relative; display: grid; gap: 0.25rem; padding: 1rem 1rem 1rem 3rem; cursor: pointer;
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

  protected readonly cliente = this.fb.group({
    nombre: ['', [Validators.required, Validators.maxLength(100)]],
    apellidos: ['', [Validators.required, Validators.maxLength(150)]],
    nifCif: ['', Validators.required],
    telefono: [''],
    email: ['', [Validators.required, Validators.email]],
    direccion: ['', Validators.required],
    ciudad: ['', Validators.required],
    codigoPostal: ['', [Validators.required, Validators.pattern(/^\d{5}$/)]],
    provincia: [''],
    password: ['', passwordSegura],
    aceptaPrivacidad: [false, Validators.requiredTrue],
  });

  protected readonly punto = this.fb.group({
    nombreComercial: ['', Validators.required],
    cif: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    telefono: ['', Validators.required],
    direccion: ['', Validators.required],
    ciudad: ['', Validators.required],
    codigoPostal: ['', [Validators.required, Validators.pattern(/^\d{5}$/)]],
    horario: ['', Validators.required],
    password: ['', passwordSegura],
    aceptaPrivacidad: [false, Validators.requiredTrue],
  });

  private readonly esEmpresa = computed(() => this.tipo() === 'empresa');

  constructor() {
    effect(() => {
      const t = this.tipoInicial();
      if (t === 'particular' || t === 'empresa' || t === 'punto') this.tipo.set(t);
    });
    // Las empresas no tienen apellidos
    effect(() => {
      const apellidos = this.cliente.controls.apellidos;
      if (this.esEmpresa()) apellidos.disable();
      else apellidos.enable();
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
      };
    });
  }

  protected enviarPunto(): Promise<void> {
    return this.enviar(this.punto.invalid, '/api/registro/punto', () => this.punto.getRawValue());
  }

  private async enviar(invalido: boolean, url: string, cuerpo: () => object): Promise<void> {
    this.enviado.set(true);
    if (invalido) return;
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

