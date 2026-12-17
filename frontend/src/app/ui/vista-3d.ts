import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, viewChild } from '@angular/core';
import { T } from '../core/textos';

/**
 * El producto como una pieza en 3D que se gira como se quiera: arrastrando con el ratón o el dedo (en cualquier
 * dirección, con inercia al soltar) o con las flechas del teclado. Delante va la foto elegida y detrás la siguiente.
 * Al aparecer da una vuelta de presentación, salvo con «reducir movimiento» o en pantallas táctiles.
 * Solo se anima transform, así que va fluido; la información del producto no depende de esto.
 */
@Component({
  selector: 'app-vista-3d',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <div #escena class="escena" tabindex="0" role="img"
         [attr.aria-label]="'producto.vista3d' | t: { nombre: nombre() }"
         (pointerdown)="empezar($event)" (pointermove)="mover($event)" (pointerup)="soltar($event)" (pointercancel)="soltar($event)"
         (keydown)="tecla($event)">
      <div #pieza class="pieza">
        <img class="cara cara--frente" [src]="frente()" alt="" draggable="false" />
        <img class="cara cara--detras" [src]="detras()" alt="" draggable="false" />
        <span class="cara cara--izq"></span><span class="cara cara--der"></span>
        <span class="cara cara--arriba"></span><span class="cara cara--abajo"></span>
      </div>
      <span class="sombra" #sombra></span>
    </div>
    <div class="pie">
      <p class="pequeno secundario">{{ 'producto.vista3d.ayuda' | t }}</p>
      <button type="button" class="boton boton--texto" (click)="alFrente()">{{ 'producto.vista3d.frente' | t }}</button>
    </div>
  `,
  styles: `
    :host { display: grid; gap: 0.5rem; --fondo: 24px; }
    .escena { position: relative; aspect-ratio: 1; perspective: 1100px; display: grid; place-items: center; cursor: grab;
              touch-action: none; user-select: none; border-radius: var(--radio-panel); background: var(--verde-claro); outline-offset: 4px; }
    .escena:active { cursor: grabbing; }
    .pieza { position: relative; width: 72%; aspect-ratio: 1; transform-style: preserve-3d; will-change: transform; }
    .cara { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; border-radius: 6px; backface-visibility: hidden; }
    .cara--frente { transform: translateZ(calc(var(--fondo) / 2)); box-shadow: 0 0 0 1px rgba(15, 61, 46, 0.08); }
    .cara--detras { transform: rotateY(180deg) translateZ(calc(var(--fondo) / 2)); }
    .cara--izq, .cara--der, .cara--arriba, .cara--abajo { background: var(--verde-oscuro); border-radius: 0; }
    .cara--izq, .cara--der { width: var(--fondo); left: calc(50% - var(--fondo) / 2); }
    .cara--izq { transform: rotateY(-90deg) translateZ(calc(36cqw)); }
    .cara--der { transform: rotateY(90deg) translateZ(calc(36cqw)); }
    .cara--arriba, .cara--abajo { height: var(--fondo); top: calc(50% - var(--fondo) / 2); }
    .cara--arriba { transform: rotateX(90deg) translateZ(calc(36cqw)); }
    .cara--abajo { transform: rotateX(-90deg) translateZ(calc(36cqw)); }
    .escena { container-type: inline-size; }
    .sombra { position: absolute; bottom: 7%; left: 50%; width: 56%; height: 5%; margin-left: -28%; border-radius: 50%;
              background: rgba(22, 36, 29, 0.18); filter: blur(8px); pointer-events: none; will-change: transform, opacity; }
    .pie { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.5rem; }
    .pie p { margin: 0; }
  `,
})
export class Vista3d {
  readonly fotos = input.required<string[]>();
  readonly elegida = input(0);
  readonly nombre = input('');

  protected readonly frente = computed(() => this.fotos()[this.elegida()] ?? this.fotos()[0]);
  protected readonly detras = computed(() => {
    const f = this.fotos();
    return f.length > 1 ? f[(this.elegida() + 1) % f.length] : f[0];
  });

  private readonly pieza = viewChild.required<ElementRef<HTMLElement>>('pieza');
  private readonly sombra = viewChild.required<ElementRef<HTMLElement>>('sombra');
  // Giro actual y velocidad (grados y grados por fotograma)
  private x = -12;
  private y = 0;
  private vx = 0;
  private vy = 0;
  private arrastrando = false;
  private ultimo = { x: 0, y: 0 };
  private fotograma = 0;
  private readonly quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;

  constructor() {
    afterNextRender(() => {
      this.pintar();
      // Vuelta de presentación: una vuelta entera que frena al final (solo con ratón y sin reducir movimiento)
      if (!this.quieto && matchMedia('(pointer: fine)').matches) this.animarHasta(this.x, 360, 1600, () => (this.y = 0));
    });
    inject(DestroyRef).onDestroy(() => cancelAnimationFrame(this.fotograma));
  }

  protected empezar(e: PointerEvent): void {
    cancelAnimationFrame(this.fotograma);
    this.arrastrando = true;
    this.ultimo = { x: e.clientX, y: e.clientY };
    this.vx = this.vy = 0;
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  }

  protected mover(e: PointerEvent): void {
    if (!this.arrastrando) return;
    const dx = e.clientX - this.ultimo.x;
    const dy = e.clientY - this.ultimo.y;
    this.ultimo = { x: e.clientX, y: e.clientY };
    this.vy = dx * 0.5;
    this.vx = -dy * 0.5;
    this.y += this.vy;
    this.x += this.vx;
    this.pintar();
  }

  protected soltar(e: PointerEvent): void {
    if (!this.arrastrando) return;
    this.arrastrando = false;
    (e.currentTarget as HTMLElement).releasePointerCapture?.(e.pointerId);
    if (this.quieto) return;
    // Inercia: sigue girando y frena poco a poco
    const paso = () => {
      this.vx *= 0.94;
      this.vy *= 0.94;
      if (Math.abs(this.vx) + Math.abs(this.vy) < 0.05) return;
      this.x += this.vx;
      this.y += this.vy;
      this.pintar();
      this.fotograma = requestAnimationFrame(paso);
    };
    this.fotograma = requestAnimationFrame(paso);
  }

  protected tecla(e: KeyboardEvent): void {
    const giros: Record<string, [number, number]> = { ArrowLeft: [0, -15], ArrowRight: [0, 15], ArrowUp: [15, 0], ArrowDown: [-15, 0] };
    const g = giros[e.key];
    if (!g) return;
    e.preventDefault();
    this.animarHasta(this.x + g[0], this.y + g[1], this.quieto ? 0 : 220);
  }

  protected alFrente(): void {
    // Vuelve por el camino corto a la foto de delante
    const y = this.y - Math.round(this.y / 360) * 360;
    this.y = y;
    this.animarHasta(-12, 0, this.quieto ? 0 : 500);
  }

  /** Lleva el giro a (x, y) en ms, con una curva que frena al final. */
  private animarHasta(x: number, y: number, ms: number, alAcabar?: () => void): void {
    cancelAnimationFrame(this.fotograma);
    const desde = { x: this.x, y: this.y };
    const inicio = performance.now();
    const paso = (ahora: number) => {
      const t = ms <= 0 ? 1 : Math.min(1, (ahora - inicio) / ms);
      const k = 1 - Math.pow(1 - t, 4);   // easeOutQuart
      this.x = desde.x + (x - desde.x) * k;
      this.y = desde.y + (y - desde.y) * k;
      this.pintar();
      if (t < 1) this.fotograma = requestAnimationFrame(paso);
      else alAcabar?.();
    };
    this.fotograma = requestAnimationFrame(paso);
  }

  private pintar(): void {
    this.pieza().nativeElement.style.transform = `rotateX(${this.x}deg) rotateY(${this.y}deg)`;
    // La sombra se estrecha al girar de lado, como si la pieza flotara
    const lado = Math.abs(Math.cos((this.y * Math.PI) / 180));
    this.sombra().nativeElement.style.transform = `scaleX(${0.55 + 0.45 * lado})`;
    this.sombra().nativeElement.style.opacity = String(0.6 + 0.4 * lado);
  }
}
