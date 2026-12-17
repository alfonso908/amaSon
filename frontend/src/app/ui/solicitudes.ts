import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { Solicitud } from '../core/modelos';
import { T, t } from '../core/textos';
import { obligatorio, revisar } from '../core/validar';
import { Aviso } from './aviso';
import { CampoError, Errores } from './error-campo';
import { EtiquetaEstado } from './etiqueta-estado';

/**
 * Escribir a la oficina y ver las respuestas. Lo usan el repartidor, el punto y la empresa.
 * La API solo devuelve las solicitudes de quien tiene la sesión.
 */
@Component({
  selector: 'app-solicitudes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DatePipe, Aviso, CampoError, EtiquetaEstado, T],
  template: `
    <section aria-labelledby="titulo-solicitudes">
      <h2 id="titulo-solicitudes">{{ 'reparto.solicitudes' | t }}</h2>
      <p class="pequeno secundario">{{ 'reparto.solicitudes.texto' | t }}</p>
      @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
      @if (error()) { <app-aviso tipo="error">{{ error() }}</app-aviso> }
      <form class="formulario" (ngSubmit)="enviar()">
        <div class="campo">
          <label for="sol-etiqueta">{{ 'reparto.solicitud.tipo' | t }}</label>
          <select id="sol-etiqueta" name="etiqueta" [(ngModel)]="nueva.etiqueta">
            @for (e of etiquetas(); track e) { <option [value]="e">{{ 'reparto.solicitud.' + e | t }}</option> }
          </select>
        </div>
        <div class="campo">
          <label for="sol-asunto">{{ 'reparto.solicitud.asunto' | t }}</label>
          <input id="sol-asunto" name="asunto" [(ngModel)]="nueva.asunto" maxlength="200" required campoError="asunto" [errores]="errores" />
        </div>
        <div class="campo">
          <label for="sol-mensaje">{{ 'reparto.solicitud.mensaje' | t }}</label>
          <textarea id="sol-mensaje" name="mensaje" [(ngModel)]="nueva.mensaje" maxlength="5000" required campoError="mensaje" [errores]="errores"></textarea>
        </div>
        <div><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'reparto.solicitud.enviar' | t }}</button></div>
      </form>
      @if (cargando()) {
        <p class="pequeno" role="status">{{ 'comun.cargando' | t }}</p>
      } @else if (lista().length === 0) {
        <p class="pequeno secundario">{{ 'reparto.solicitudes.vacio' | t }}</p>
      }
      <ul class="lista">
        @for (s of lista(); track s.id) {
          <li>
            <div class="cabecera"><strong>{{ s.asunto }}</strong> <app-etiqueta-estado [estado]="s.estado" /></div>
            <span class="pequeno secundario">{{ 'reparto.solicitud.' + s.etiqueta | t }}, {{ s.fecha | date: 'dd/MM/yyyy HH:mm' }}</span>
            <p class="mensaje">{{ s.mensaje }}</p>
            @if (s.respuesta) { <p class="respuesta">{{ s.respuesta }}</p> }
          </li>
        }
      </ul>
    </section>
  `,
  styles: `
    section { display: grid; gap: 0.75rem; }
    h2 { font-size: var(--t-l); margin: 0; }
    p { margin: 0; }
    .campo { display: grid; gap: 0.25rem; }
    .campo label { font-weight: 500; }
    .lista { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .lista li { display: grid; gap: 0.25rem; padding: 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); background: var(--blanco); }
    .cabecera { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; }
    .mensaje, .respuesta { white-space: pre-line; }
    .respuesta { padding: 0.5rem; background: var(--verde-claro); border-radius: var(--radio-control); }
  `,
})
export class Solicitudes implements OnInit {
  private readonly http = inject(HttpClient);
  /** De qué puede tratar (etiquetas de la tabla solicitud). */
  readonly etiquetas = input(['incidencia', 'cambio_datos', 'otro']);

  protected readonly lista = signal<Solicitud[]>([]);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly hecho = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly errores = new Errores();
  protected nueva = { etiqueta: '', asunto: '', mensaje: '' };

  constructor() {
    this.cargar();
  }

  ngOnInit(): void {
    this.nueva.etiqueta = this.etiquetas()[0];
  }

  private cargar(): void {
    this.http.get<Solicitud[]>('/api/solicitudes/mias').subscribe({
      next: (s) => {
        this.lista.set(s);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected async enviar(): Promise<void> {
    this.hecho.set(null);
    this.error.set(null);
    if (!this.errores.comprobar({ asunto: revisar(this.nueva.asunto, obligatorio), mensaje: revisar(this.nueva.mensaje, obligatorio) })) return;
    this.ocupado.set(true);
    try {
      await firstValueFrom(this.http.post('/api/solicitudes', this.nueva));
      this.nueva = { etiqueta: this.etiquetas()[0], asunto: '', mensaje: '' };
      this.hecho.set(t('reparto.solicitud.enviada'));
      this.cargar();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
