import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { Mensaje } from '../../core/modelos';
import { Campo } from '../../ui/campo';
import { Aviso } from '../../ui/aviso';

/** Contraseña con al menos 8 caracteres, letras y números (la API aplica la misma regla). */
export const passwordSegura = Validators.compose([
  Validators.required,
  Validators.minLength(8),
  (c: AbstractControl): ValidationErrors | null =>
    /[a-zA-ZñÑ]/.test(c.value) && /\d/.test(c.value) ? null : { mensaje: 'Usa letras y números.' },
])!;

@Component({
  selector: 'app-recuperar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso],
  template: `
    <section class="contenedor caja">
      <h1>Recuperar la contraseña</h1>
      @if (hecho()) {
        <app-aviso tipo="exito" titulo="Revisa tu correo">
          <p>Si hay una cuenta con ese correo, te hemos enviado un enlace para crear una contraseña nueva. Caduca en una hora.</p>
        </app-aviso>
        <a routerLink="/acceso">Volver a iniciar sesión</a>
      } @else {
        <p class="secundario">Escribe el correo con el que te registraste y te enviaremos un enlace.</p>
        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }
        <form class="formulario" [formGroup]="form" (ngSubmit)="enviar()" novalidate>
          <app-campo etiqueta="Correo" [control]="form.controls.email" [enviado]="enviado()">
            <input type="email" formControlName="email" autocomplete="email" />
          </app-campo>
          <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
            {{ enviando() ? 'Enviando…' : 'Enviar enlace' }}
          </button>
        </form>
        <p class="pequeno secundario">Si eres empleado de amaSón, pide una contraseña nueva a administración.</p>
      }
    </section>
  `,
  styles: `.caja { max-width: 28rem; padding-block: 3rem; display: grid; gap: 1.25rem; } h1, p { margin: 0; }`,
})
export class Recuperar {
  private readonly http = inject(HttpClient);
  protected readonly form = inject(NonNullableFormBuilder).group({ email: ['', [Validators.required, Validators.email]] });
  protected readonly enviado = signal(false);
  protected readonly enviando = signal(false);
  protected readonly hecho = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async enviar(): Promise<void> {
    this.enviado.set(true);
    if (this.form.invalid) return;
    this.enviando.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.http.post<Mensaje>('/api/auth/recuperar', this.form.getRawValue()));
      this.hecho.set(true);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.enviando.set(false);
    }
  }
}

@Component({
  selector: 'app-restablecer',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso],
  template: `
    <section class="contenedor caja">
      <h1>Crear una contraseña nueva</h1>
      @if (hecho()) {
        <app-aviso tipo="exito" titulo="Contraseña cambiada">
          <p>Ya puedes entrar con tu contraseña nueva.</p>
        </app-aviso>
        <a routerLink="/acceso" class="boton boton--principal">Iniciar sesión</a>
      } @else if (!token()) {
        <app-aviso tipo="error">El enlace no es válido. Pide uno nuevo desde <a routerLink="/recuperar">recuperar la contraseña</a>.</app-aviso>
      } @else {
        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }
        <form class="formulario" [formGroup]="form" (ngSubmit)="guardar()" novalidate>
          <app-campo etiqueta="Contraseña nueva" ayuda="Al menos 8 caracteres, con letras y números."
                     [control]="form.controls.password" [enviado]="enviado()">
            <input type="password" formControlName="password" autocomplete="new-password" />
          </app-campo>
          <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
            {{ enviando() ? 'Guardando…' : 'Guardar contraseña' }}
          </button>
        </form>
      }
    </section>
  `,
  styles: `.caja { max-width: 28rem; padding-block: 3rem; display: grid; gap: 1.25rem; } h1 { margin: 0; }`,
})
export class Restablecer {
  /** Desde ?token= del enlace del correo. */
  readonly token = input<string>();
  private readonly http = inject(HttpClient);
  protected readonly form = inject(NonNullableFormBuilder).group({ password: ['', passwordSegura] });
  protected readonly enviado = signal(false);
  protected readonly enviando = signal(false);
  protected readonly hecho = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async guardar(): Promise<void> {
    this.enviado.set(true);
    if (this.form.invalid) return;
    this.enviando.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.http.post<Mensaje>('/api/auth/restablecer', { token: this.token(), ...this.form.getRawValue() }));
      this.hecho.set(true);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.enviando.set(false);
    }
  }
}
