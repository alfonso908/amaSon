import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { INICIO, SesionServicio } from '../../core/sesion';
import { mensajeDeError } from '../../core/errores';
import { Campo } from '../../ui/campo';
import { irAlPrimerError } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { T } from '../../core/textos';

/**
 * Inicio de sesión único con correo o nombre de usuario. Tras entrar, cada cuenta va a su área
 * según el rol que devuelve la API, que es quien decide qué puede hacer cada uno.
 */
@Component({
  selector: 'app-acceso',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, Campo, Aviso, T],
  template: `
    <section class="contenedor caja">
      <h1>{{ (logistica ? 'logistica_app.acceso' : 'acceso.titulo') | t }}</h1>
      <p class="secundario">{{ (logistica ? 'logistica_app.acceso.entrada' : 'acceso.entrada') | t }}</p>

      @if (error()) {
        <app-aviso tipo="error">{{ error() }}</app-aviso>
      }

      <form class="formulario" [formGroup]="form" (ngSubmit)="entrar()" novalidate>
        <app-campo [etiqueta]="'acceso.usuario' | t"
                   [control]="form.controls.usuario" [enviado]="enviado()">
          <input formControlName="usuario" autocomplete="username" autocapitalize="none" spellcheck="false" />
        </app-campo>
        <app-campo [etiqueta]="'acceso.password' | t" [control]="form.controls.password" [enviado]="enviado()">
          <input type="password" formControlName="password" autocomplete="current-password" />
        </app-campo>
        <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando()">
          {{ (enviando() ? 'acceso.entrando' : 'acceso.entrar') | t }}
        </button>
      </form>

      @if (!logistica) {
      <div class="enlaces">
        <a routerLink="/recuperar">{{ 'acceso.olvidada' | t }}</a>
        <p>{{ 'acceso.sin_cuenta' | t }} <a routerLink="/registro">{{ 'acceso.crear_cuenta' | t }}</a></p>
      </div>
      }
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
  /** Desde ?volver=, a dónde ir tras entrar. */
  readonly volver = input<string>();

  /** En la aplicación de logística: ahí no se registran clientes ni se recupera la contraseña, la cambia administración. */
  protected readonly logistica = !!inject(INICIO, { optional: true });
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
    if (this.form.invalid) return irAlPrimerError();
    this.enviando.set(true);
    this.error.set(null);
    try {
      const { usuario, password } = this.form.getRawValue();
      const perfil = await this.sesion.iniciar(usuario.trim(), password);
      if ('cambioPassword' in perfil) {
        await this.router.navigate(['/restablecer'], { queryParams: { token: perfil.cambioPassword, provisional: 1 } });
        return;
      }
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
