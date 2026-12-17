import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { toDataURL } from 'qrcode';
import { T } from '../core/textos';

export interface DatosEtiqueta {
  /** Lo que lleva el QR: el código del paquete, el mismo que escanea el repartidor. */
  codigoQr: string;
  numero: string;
  /** Líneas de texto de la etiqueta (para quién es, de dónde sale...). */
  lineas: string[];
}

/**
 * Etiqueta de un paquete con su QR, lista para imprimir. Al imprimir solo sale la etiqueta
 * (estilos de impresión en styles.scss con la clase "imprimiendo-etiqueta" del body).
 */
@Component({
  selector: 'app-etiqueta-qr',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <section class="panel" aria-labelledby="titulo-etiqueta">
      <h2 id="titulo-etiqueta">{{ 'punto.etiqueta.titulo' | t: { numero: datos().numero } }}</h2>
      <div class="etiqueta etiqueta-para-imprimir">
        @if (qr()) {
          <img [src]="qr()" [alt]="'punto.etiqueta.qr' | t: { numero: datos().numero }" width="180" height="180" />
        }
        <div class="etiqueta__texto">
          <p class="etiqueta__marca">amaSón</p>
          <p class="etiqueta__numero">{{ datos().numero }}</p>
          @for (l of datos().lineas; track $index) { <p>{{ l }}</p> }
        </div>
      </div>
      <div class="acciones">
        <button type="button" class="boton boton--oscuro" [disabled]="!qr()" (click)="imprimir()">{{ 'punto.etiqueta.imprimir' | t }}</button>
        <button type="button" class="boton boton--texto" (click)="cerrar.emit()">{{ 'reparto.cerrar' | t }}</button>
      </div>
    </section>
  `,
  styles: `
    .panel { display: grid; gap: 0.75rem; padding: 1rem; border: 2px solid var(--verde-oscuro); border-radius: var(--radio-panel); background: var(--blanco); }
    h2 { margin: 0; font-size: var(--t-l); }
    .etiqueta { display: flex; gap: 1rem; align-items: center; padding: 0.75rem; border: 1px dashed var(--texto); max-width: 30rem; background: #fff; color: #000; }
    .etiqueta img { flex: none; }
    .etiqueta__texto p { margin: 0; }
    .etiqueta__marca { font-weight: 800; font-size: 1.25rem; }
    .etiqueta__numero { font-weight: 700; font-size: 1.125rem; letter-spacing: 0.04em; }
    .acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; }
  `,
})
export class EtiquetaQr {
  readonly datos = input.required<DatosEtiqueta>();
  readonly cerrar = output<void>();
  protected readonly qr = signal<string | null>(null);

  constructor() {
    effect(() => {
      const codigo = this.datos().codigoQr;
      this.qr.set(null);
      toDataURL(codigo, { width: 360, margin: 1, errorCorrectionLevel: 'M' }).then((url) => this.qr.set(url), () => this.qr.set(null));
    });
    inject(DestroyRef).onDestroy(() => document.body.classList.remove('imprimiendo-etiqueta'));
  }

  protected imprimir(): void {
    document.body.classList.add('imprimiendo-etiqueta');
    window.addEventListener('afterprint', () => document.body.classList.remove('imprimiendo-etiqueta'), { once: true });
    window.print();
  }
}
