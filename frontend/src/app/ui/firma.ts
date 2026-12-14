import { ChangeDetectionStrategy, Component, ElementRef, input, viewChild } from '@angular/core';
import { T } from '../core/textos';

let siguienteId = 0;

/**
 * Firma en pantalla con el dedo, un lápiz o el ratón. La página pide la imagen con png() y comprueba antes con vacia().
 *
 *   <app-firma #firma [etiqueta]="'reparto.entrega.firma' | t" />
 */
@Component({
  selector: 'app-firma',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <span class="etiqueta" [id]="id">{{ etiqueta() }}</span>
    <canvas #lienzo width="600" height="240" role="img" [attr.aria-labelledby]="id"
            (pointerdown)="empezar($event)" (pointermove)="trazar($event)" (pointerup)="acabar()" (pointerleave)="acabar()"></canvas>
    <button type="button" class="boton boton--texto" (click)="borrar()">{{ 'reparto.entrega.borrar_firma' | t }}</button>
  `,
  styles: `
    :host { display: grid; gap: 0.25rem; justify-items: start; }
    .etiqueta { font-weight: 500; }
    canvas { width: 100%; aspect-ratio: 5 / 2; height: auto; touch-action: none; border: 2px dashed var(--verde-oscuro); border-radius: var(--radio-control); background: var(--blanco); }
  `,
})
export class Firma {
  readonly etiqueta = input('');
  protected readonly id = `firma-${++siguienteId}`;
  private readonly lienzo = viewChild.required<ElementRef<HTMLCanvasElement>>('lienzo');
  private firmado = false;
  private dibujando = false;

  vacia(): boolean {
    return !this.firmado;
  }

  png(): string {
    return this.lienzo().nativeElement.toDataURL('image/png');
  }

  borrar(): void {
    const l = this.lienzo().nativeElement;
    l.getContext('2d')?.clearRect(0, 0, l.width, l.height);
    this.firmado = false;
  }

  protected empezar(e: PointerEvent): void {
    const ctx = this.contexto();
    if (!ctx) return;
    (e.target as HTMLElement).setPointerCapture?.(e.pointerId);
    this.dibujando = true;
    ctx.beginPath();
    ctx.moveTo(...this.punto(e));
  }

  protected trazar(e: PointerEvent): void {
    const ctx = this.contexto();
    if (!this.dibujando || !ctx) return;
    ctx.lineTo(...this.punto(e));
    ctx.stroke();
    this.firmado = true;
  }

  protected acabar(): void {
    this.dibujando = false;
  }

  private contexto(): CanvasRenderingContext2D | null {
    const ctx = this.lienzo().nativeElement.getContext('2d');
    if (ctx) {
      ctx.lineWidth = 4;
      ctx.lineCap = 'round';
      ctx.lineJoin = 'round';
      ctx.strokeStyle = '#16241D';
    }
    return ctx;
  }

  /** El lienzo se ve más pequeño que su tamaño real: se pasa la posición a sus coordenadas. */
  private punto(e: PointerEvent): [number, number] {
    const l = this.lienzo().nativeElement;
    const caja = l.getBoundingClientRect();
    return [((e.clientX - caja.left) / caja.width) * l.width, ((e.clientY - caja.top) / caja.height) * l.height];
  }
}
