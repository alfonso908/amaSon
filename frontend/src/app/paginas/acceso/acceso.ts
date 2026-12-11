import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { SesionServicio } from '../../core/sesion';
import { mensajeDeError } from '../../core/errores';
import { Campo } from '../../ui/campo';
import { Aviso } from '../../ui/aviso';

/**
 * Inicio de sesión con correo o nombre de usuario. La misma pantalla sirve para clientes
 * y para el área de empleado (data.empleado en la ruta); la API decide qué puede hacer cada uno.
 */
@Component({
  selector: 'app-acceso',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso],
  template: `
    <section class="contenedor caja">
      @if (empleado()) {
        <h1>Área de empleado</h1>
        <p class="secundario">Entra con tu nombre de usuario o tu correo de empresa.</p>
      } @else {
        <h1>Iniciar sesión</h1>
        <p class="secundario">Para clientes, empresas y puntos de recogida.</p>
      }

      @if (error()) {
        <app-aviso tipo="error">{{ error() }}</app-aviso>
      }

      <form class="formulario" [formGroup]="form" (ngSubmit)="entrar()" novalidate>
        <app-campo [etiqueta]="empleado() ? 'Usuario o correo' : 'Correo o nombre de usuario'"
                   [control]="form.controls.usuario" [enviado]="enviado()">
          <input formControlName="usuario" autocomplete="username" autocapitalize="none" spellcheck="false" />
        </app-campo>
        <app-campo etiqueta="Contraseña" [control]="form.controls.password" [enviado]="enviado()">
          <input type="password" formControlName="password" autocomplete="current-password" />
        </app-campo>
        <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
          {{ enviando() ? 'Entrando…' : 'Entrar' }}
        </button>
      </form>

      <div class="enlaces">
        @if (empleado()) {
          <p class="pequeno secundario">Si has olvidado tu contraseña, pídele una nueva a administración.</p>
        } @else {
          <a routerLink="/recuperar">He olvidado mi contraseña</a>
          <p>¿No tienes cuenta? <a routerLink="/registro">Crea una</a></p>
        }
      </div>
    </section>
  `,
  styles: `
    .caja { max-width: 28rem; padding-block: 3rem; display: grid; gap: 1.25rem; }
    h1 { margin: 0; }
    .caja > p { margin: -0.75rem 0 0; }
    .enlaces { display: grid; gap: 0.5rem; }
    .enlaces p { margin: 0; }
  `,
})
export class Acceso {
  /** Desde data de la ruta. */
  readonly empleado = input(false);
  /** Desde ?volver=, a dónde ir tras entrar. */
  readonly volver = input<string>();

  private readonly sesion = inject(SesionServicio);
  private readonly router = inject(Router);
  protected readonly form = inject(NonNullableFormBuilder).group({
    usuario: ['', Validators.required],
    password: ['', Validators.required],
  });
  protected readonly enviado = signal(false);
  protected readonly enviando = signal(false);
  protected readonly error = signal<string | null>(null);

  protected async entrar(): Promise<void> {
    this.enviado.set(true);
    if (this.form.invalid) return;
    this.enviando.set(true);
    this.error.set(null);
    try {
      const { usuario, password } = this.form.getRawValue();
      const perfil = await this.sesion.iniciar(usuario.trim(), password);
      const volver = this.volver();
      // Solo rutas internas: evita redirecciones a otras webs
      const destino = volver?.startsWith('/') && !volver.startsWith('//') ? volver : this.sesion.inicioDe(perfil);
      await this.router.navigateByUrl(destino);
    } catch (e) {
      this.error.set(mensajeDeError(e));
      this.form.controls.password.reset();
    } finally {
      this.enviando.set(false);
    }
  }
}
