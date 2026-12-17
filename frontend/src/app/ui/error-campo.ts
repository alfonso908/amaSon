import { DestroyRef, Directive, ElementRef, effect, inject, input, signal } from '@angular/core';

/** Lleva el foco al primer campo con error (cuando ya se ha pintado) para no tener que buscarlo. */
export function irAlPrimerError(): void {
  setTimeout(() => {
    const campo = document.querySelector<HTMLElement>('[aria-invalid="true"]');
    campo?.focus();
    campo?.scrollIntoView({ block: 'center' });
  }, 0);
}

/** Los errores de un formulario, por campo. */
export class Errores {
  private readonly lista = signal<Record<string, string>>({});

  de(campo: string): string | null {
    return this.lista()[campo] ?? null;
  }

  /** Guarda lo que ha fallado (lo que venga a null está bien). Devuelve true si se puede enviar. */
  comprobar(revisados: Record<string, string | null>): boolean {
    const fallos = Object.entries(revisados).filter((x): x is [string, string] => !!x[1]);
    this.lista.set(Object.fromEntries(fallos));
    if (fallos.length) irAlPrimerError();
    return fallos.length === 0;
  }

  quitar(campo: string): void {
    if (!this.lista()[campo]) return;
    this.lista.update((l) => Object.fromEntries(Object.entries(l).filter(([c]) => c !== campo)));
  }

  limpiar(): void {
    this.lista.set({});
  }
}

let siguienteId = 0;

/**
 * Enseña el error de un campo justo debajo de él y lo enlaza para los lectores de pantalla. Al cambiar el campo, el
 * error se quita. Para formularios con ngModel (los reactivos usan app-campo).
 *
 *   <input name="email" [(ngModel)]="email" campoError="email" [errores]="errores" />
 */
@Directive({
  selector: '[campoError]',
  host: { '(input)': 'errores().quitar(campoError())', '(change)': 'errores().quitar(campoError())' },
})
export class CampoError {
  readonly campoError = input.required<string>();
  readonly errores = input.required<Errores>();
  private readonly campo = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly id = `error-campo-${++siguienteId}`;
  private aviso: HTMLElement | null = null;

  constructor() {
    effect(() => this.pintar(this.errores().de(this.campoError())));
    inject(DestroyRef).onDestroy(() => this.aviso?.remove());
  }

  private pintar(error: string | null): void {
    const descritoPor = (this.campo.getAttribute('aria-describedby') ?? '').split(' ').filter((x) => x && x !== this.id);
    if (error) {
      if (!this.aviso) {
        this.aviso = document.createElement('span');
        this.aviso.id = this.id;
        this.aviso.className = 'error-campo';
      }
      this.aviso.textContent = error;
      if (!this.aviso.isConnected) this.campo.after(this.aviso);
      this.campo.setAttribute('aria-invalid', 'true');
      descritoPor.push(this.id);
    } else {
      this.aviso?.remove();
      this.campo.removeAttribute('aria-invalid');
    }
    if (descritoPor.length) this.campo.setAttribute('aria-describedby', descritoPor.join(' '));
    else this.campo.removeAttribute('aria-describedby');
  }
}
