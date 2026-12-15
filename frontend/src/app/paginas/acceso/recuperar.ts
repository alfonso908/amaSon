import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { Mensaje } from '../../core/modelos';
import { Campo } from '../../ui/campo';
import { Aviso } from '../../ui/aviso';
import { T, t } from '../../core/textos';

/** Contraseña con al menos 8 caracteres, letras y números (la API aplica la misma regla). */
export const passwordSegura = Validators.compose([
  Validators.required,
  Validators.minLength(8),
  (c: AbstractControl): ValidationErrors | null =>
    /[a-zA-ZñÑ]/.test(c.value) && /\d/.test(c.value) ? null : { mensaje: t('acceso.password.letras_numeros') },
])!;

@Component({
  selector: 'app-recuperar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso, T],
  template: `
    <section class="contenedor caja">
      <h1>{{ 'recuperar.titulo' | t }}</h1>
      @if (hecho()) {
        <app-aviso tipo="exito" [titulo]="'recuperar.revisa' | t">
          <p>{{ 'recuperar.enviado' | t }}</p>
        </app-aviso>
        <a routerLink="/acceso">{{ 'recuperar.volver' | t }}</a>
      } @else {
        <p class="secundario">{{ 'recuperar.entrada' | t }}</p>
        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }
        <form class="formulario" [formGroup]="form" (ngSubmit)="enviar()" novalidate>
          <app-campo [etiqueta]="'perfil.correo' | t" [control]="form.controls.email" [enviado]="enviado()">
            <input type="email" formControlName="email" autocomplete="email" />
          </app-campo>
          <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
            {{ (enviando() ? 'comun.enviando' : 'recuperar.enviar') | t }}
          </button>
        </form>
        <p class="pequeno secundario">{{ 'recuperar.empleados' | t }}</p>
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
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso, T],
  template: `
    <section class="contenedor caja">
      <h1>{{ 'restablecer.titulo' | t }}</h1>
      @if (hecho()) {
        <app-aviso tipo="exito" [titulo]="'restablecer.hecho' | t">
          <p>{{ 'restablecer.hecho.texto' | t }}</p>
        </app-aviso>
        <a routerLink="/acceso" class="boton boton--principal">{{ 'acceso.titulo' | t }}</a>
      } @else if (!token()) {
        <app-aviso tipo="error">{{ 'restablecer.no_valido' | t }} <a routerLink="/recuperar">{{ 'restablecer.no_valido.enlace' | t }}</a>.</app-aviso>
      } @else {
        @if (error()) {
          <app-aviso tipo="error">{{ error() }}</app-aviso>
        }
        @if (provisional()) {
          <app-aviso tipo="info">{{ 'restablecer.provisional' | t }}</app-aviso>
        }
        <form class="formulario" [formGroup]="form" (ngSubmit)="guardar()" novalidate>
          <app-campo [etiqueta]="'restablecer.password' | t" [ayuda]="'registro.password.ayuda' | t"
                     [control]="form.controls.password" [enviado]="enviado()">
            <input type="password" formControlName="password" autocomplete="new-password" />
          </app-campo>
          <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
            {{ (enviando() ? 'comun.guardando' : 'restablecer.guardar') | t }}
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
  /** Viene de entrar con una contraseña provisional. */
  readonly provisional = input<string>();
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
