import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { T, t } from '../core/textos';
import { Aviso } from './aviso';

/** Lector de códigos del navegador (lo trae Chrome en Android). */
interface LectorCodigos {
  detect(fuente: HTMLVideoElement): Promise<{ rawValue: string }[]>;
}
declare const BarcodeDetector: { new (opciones: { formats: string[] }): LectorCodigos } | undefined;

/** El del navegador o, si no lo trae (Windows, iPhone, Firefox), jsQR, que solo se descarga al abrir la cámara. */
export async function crearLector(): Promise<(video: HTMLVideoElement) => Promise<string | null>> {
  if (typeof BarcodeDetector !== 'undefined') {
    const lector = new BarcodeDetector({ formats: ['qr_code'] });
    return async (video) => (await lector.detect(video))[0]?.rawValue || null;
  }
  const { default: jsQR } = await import('jsqr');
  const lienzo = document.createElement('canvas');
  const pincel = lienzo.getContext('2d', { willReadFrequently: true })!;
  return async (video) => {
    if (!video.videoWidth) return null;
    // Con 800 px de ancho sobra para leer la etiqueta y va fluido en cualquier móvil
    const escala = Math.min(1, 800 / video.videoWidth);
    lienzo.width = Math.round(video.videoWidth * escala);
    lienzo.height = Math.round(video.videoHeight * escala);
    pincel.drawImage(video, 0, 0, lienzo.width, lienzo.height);
    const imagen = pincel.getImageData(0, 0, lienzo.width, lienzo.height);
    return jsQR(imagen.data, imagen.width, imagen.height, { inversionAttempts: 'dontInvert' })?.data || null;
  };
}

let siguienteId = 0;

/**
 * Lee el QR de un paquete con la cámara o deja escribir su número de seguimiento. Emite lo leído.
 *
 *   <app-escaner [ocupado]="ocupado()" (leido)="escanear($event)" />
 *
 * Con [soloCamara]="true" no sale el campo del número (para pantallas que ya tienen el suyo).
 */
@Component({
  selector: 'app-escaner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, T],
  template: `
    @if (camara()) {
      <video #video class="video" playsinline muted [attr.aria-label]="'reparto.camara' | t"></video>
      <button type="button" class="boton boton--ancho" (click)="parar()">{{ 'reparto.camara.cerrar' | t }}</button>
    } @else if (hayLector) {
      <button type="button" class="boton boton--principal boton--ancho grande" [disabled]="ocupado()" (click)="abrir()">{{ 'reparto.camara.abrir' | t }}</button>
    }
    @if (error()) { <app-aviso tipo="error">{{ error() }}</app-aviso> }
    @if (!soloCamara()) {
    <form class="en-linea" (ngSubmit)="enviar()">
      <div class="campo">
        <label [for]="id">{{ etiqueta() || ('reparto.codigo_manual' | t) }}</label>
        <input [id]="id" name="codigo" [(ngModel)]="codigo" autocomplete="off" autocapitalize="characters" placeholder="AMS000000001" />
      </div>
      <button type="submit" class="boton" [disabled]="ocupado() || !codigo.trim()">{{ boton() || ('reparto.registrar' | t) }}</button>
    </form>
    }
  `,
  styles: `
    :host { display: grid; gap: 0.75rem; }
    .video { width: 100%; max-height: 20rem; border-radius: var(--radio-control); background: var(--verde-oscuro); object-fit: cover; }
    .grande { min-height: 3.5rem; font-size: 1.125rem; }
    .en-linea { display: flex; gap: 0.5rem; align-items: end; }
    .campo { display: grid; gap: 0.25rem; flex: 1; }
    .campo label { font-weight: 500; }
  `,
})
export class Escaner {
  readonly ocupado = input(false);
  readonly etiqueta = input('');
  readonly boton = input('');
  readonly soloCamara = input(false);
  readonly leido = output<string>();

  protected readonly id = `escaner-${++siguienteId}`;
  protected readonly hayLector = !!navigator.mediaDevices?.getUserMedia;
  protected readonly camara = signal(false);
  protected readonly error = signal<string | null>(null);
  protected codigo = '';
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  private flujo: MediaStream | null = null;
  private cerrado = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.cerrado = true;
      this.parar();
    });
  }

  protected enviar(): void {
    if (!this.codigo.trim()) return;
    this.leido.emit(this.codigo.trim());
    this.codigo = '';
  }

  protected async abrir(): Promise<void> {
    this.error.set(null);
    try {
      this.flujo = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
    } catch {
      this.error.set(t('reparto.camara.sin_permiso'));
      return;
    }
    if (this.cerrado) return this.parar(); // Se ha ido de la página mientras daba el permiso
    this.camara.set(true);
    // El vídeo aparece en la siguiente vuelta del render
    setTimeout(() => this.leer(), 0);
  }

  protected parar(): void {
    this.flujo?.getTracks().forEach((pista) => pista.stop());
    this.flujo = null;
    this.camara.set(false);
  }

  private async leer(): Promise<void> {
    const video = this.video()?.nativeElement;
    if (!video || !this.flujo) return;
    video.srcObject = this.flujo;
    await video.play().catch(() => undefined);
    let leer: Awaited<ReturnType<typeof crearLector>>;
    try {
      leer = await crearLector();
    } catch {
      this.parar();
      this.error.set(t('reparto.camara.sin_permiso'));
      return;
    }
    while (this.camara()) {
      try {
        const codigo = await leer(video);
        if (codigo && this.camara()) {
          this.parar();
          this.leido.emit(codigo);
          return;
        }
      } catch {
        // el vídeo aún no tiene imagen
      }
      await new Promise((r) => setTimeout(r, 300));
    }
  }
}
