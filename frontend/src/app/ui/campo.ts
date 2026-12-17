import {
  AfterContentInit, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, effect, inject, input, signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { T, t } from '../core/textos';

let siguienteId = 0;

/** Traduce los errores de validación de un campo a un mensaje en el idioma elegido. */
export function mensajeError(control: AbstractControl | null, etiqueta = t('comun.campo.este')): string | null {
  const e = control?.errors;
  if (!e) return null;
  if (e['required']) return t('comun.campo.obligatorio');
  if (e['email']) return t('comun.campo.email');
  if (e['minlength']) return t('comun.campo.minimo', { n: e['minlength'].requiredLength });
  if (e['maxlength']) return t('comun.campo.maximo', { n: e['maxlength'].requiredLength });
  if (e['pattern']) return t('comun.campo.formato', { campo: etiqueta.toLowerCase() });
  if (e['mensaje']) return e['mensaje'];
  return t('comun.campo.revisar');
}

/**
 * Envuelve un campo de formulario con su etiqueta, su ayuda y su error.
 * Enlaza la etiqueta y los mensajes con el control proyectado (for, aria-describedby, aria-invalid).
 *
 *   <app-campo etiqueta="Correo" [control]="form.controls.email" ayuda="El que usas a diario">
 *     <input type="email" formControlName="email" autocomplete="email">
 *   </app-campo>
 */
@Component({
  selector: 'app-campo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <label [attr.for]="id">{{ etiqueta() }}@if (!obligatorio()) {<span class="opcional"> {{ 'comun.campo.opcional' | t }}</span>}</label>
    @if (ayuda()) {
      <p class="ayuda" [id]="id + '-ayuda'">{{ ayuda() }}</p>
    }
    <ng-content />
    @if (error()) {
      <p class="error" [id]="id + '-error'" role="alert">{{ error() }}</p>
    }
  `,
  styles: `
    :host { display: grid; gap: 0.375rem; align-content: start; }
    label { font-weight: 500; }
    .opcional { font-weight: 400; color: var(--texto-secundario); }
    .ayuda { margin: 0; font-size: var(--t-s); color: var(--texto-secundario); }
    .error { margin: 0; font-size: var(--t-s); color: var(--error); font-weight: 500; }
  `,
})
export class Campo implements AfterContentInit {
  readonly etiqueta = input.required<string>();
  readonly control = input<AbstractControl | null>(null);
  readonly ayuda = input<string>('');
  readonly obligatorio = input(true);
  /** El formulario lo pone a true al intentar enviarlo, para mostrar todos los errores. */
  readonly enviado = input(false);

  protected id = `campo-${++siguienteId}`;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly version = signal(0);
  private elemento?: HTMLElement | null;

  protected readonly error = computed(() => {
    this.version();
    const c = this.control();
    return c && c.invalid && (c.touched || this.enviado()) ? mensajeError(c, this.etiqueta()) : null;
  });

  private readonly destruir = inject(DestroyRef);

  constructor() {
    effect(() => {
      this.error();
      this.actualizarAria();
    });
  }

  ngAfterContentInit(): void {
    this.elemento = this.host.nativeElement.querySelector('input, select, textarea');
    if (!this.elemento) return;
    this.elemento.id ||= this.id;
    this.id = this.elemento.id;
    this.control()?.events.pipe(takeUntilDestroyed(this.destruir)).subscribe(() => this.version.update((v) => v + 1));
    this.actualizarAria();
  }

  private actualizarAria(): void {
    if (!this.elemento) return;
    const descritos = [this.ayuda() ? `${this.id}-ayuda` : '', this.error() ? `${this.id}-error` : ''].filter(Boolean);
    if (descritos.length) this.elemento.setAttribute('aria-describedby', descritos.join(' '));
    else this.elemento.removeAttribute('aria-describedby');
    this.elemento.setAttribute('aria-invalid', String(!!this.error()));
  }
}
