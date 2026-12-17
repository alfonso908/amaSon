import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { T, t } from '../core/textos';
import { Aviso } from './aviso';

/** Lector de códigos del navegador (Chrome en Android lo trae; si no, se escribe el número a mano). */
interface LectorCodigos {
  detect(fuente: HTMLVideoElement): Promise<{ rawValue: string }[]>;
}
declare const BarcodeDetector: { new (opciones: { formats: string[] }): LectorCodigos } | undefined;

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
  protected readonly hayLector = typeof BarcodeDetector !== 'undefined' && !!navigator.mediaDevices?.getUserMedia;
  protected readonly camara = signal(false);
  protected readonly error = signal<string | null>(null);
  protected codigo = '';
  private readonly video = viewChild<ElementRef<HTMLVideoElement>>('video');
  private flujo: MediaStream | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.parar());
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
    if (!video || !this.flujo || typeof BarcodeDetector === 'undefined') return;
    video.srcObject = this.flujo;
    await video.play().catch(() => undefined);
    const lector = new BarcodeDetector({ formats: ['qr_code'] });
    while (this.camara()) {
      try {
        const [codigo] = await lector.detect(video);
        if (codigo?.rawValue) {
          this.parar();
          this.leido.emit(codigo.rawValue);
          return;
        }
      } catch {
        // el vídeo aún no tiene imagen
      }
      await new Promise((r) => setTimeout(r, 300));
    }
  }
}
