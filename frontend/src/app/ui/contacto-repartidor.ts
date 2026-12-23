import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { SesionServicio } from '../core/sesion';
import { T } from '../core/textos';

/** Cómo hablar con un repartidor: su teléfono, para llamarle, y un aviso que le sale en su pantalla del reparto. */
@Component({
  selector: 'app-contacto-repartidor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, T],
  template: `
    <div class="fila">
      @if (telefono(); as n) {
        <a class="boton" [href]="'tel:' + n.replaceAll(' ', '')">{{ 'contacto_reparto.llamar' | t: { telefono: n } }}</a>
      } @else {
        <span class="pequeno secundario">{{ 'contacto_reparto.sin_telefono' | t }}</span>
      }
      @if (puede() && !abierto()) {
        <button type="button" class="boton" (click)="abrir()">{{ 'contacto_reparto.aviso' | t }}</button>
      }
    </div>
    @if (abierto()) {
      <form (ngSubmit)="enviar()">
        <label [for]="id">{{ 'contacto_reparto.para' | t: { nombre: nombre() } }}</label>
        <textarea [id]="id" name="mensaje" rows="2" maxlength="200" [(ngModel)]="mensaje"></textarea>
        <div class="fila">
          <button type="submit" class="boton boton--oscuro" [disabled]="enviando() || !mensaje.trim()">{{ (enviando() ? 'comun.enviando' : 'contacto_reparto.enviar') | t }}</button>
          <button type="button" class="boton boton--texto" (click)="abierto.set(false)">{{ 'comun.menu.cerrar' | t }}</button>
        </div>
      </form>
    }
    <p class="pequeno" role="status" [class.error-campo]="error()">{{ error() || (hecho() ? ('contacto_reparto.enviado' | t) : '') }}</p>
  `,
  styles: `
    :host { display: grid; gap: 0.5rem; }
    .fila { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
    form { display: grid; gap: 0.5rem; }
    label { font-weight: 500; }
    p { margin: 0; }
    p:empty { display: none; }
  `,
})
export class ContactoRepartidor {
  readonly idRepartidor = input.required<number>();
  readonly nombre = input('');
  readonly telefono = input<string | null | undefined>(null);

  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  protected readonly puede = computed(() => this.sesion.tienePermiso('repartidores', 'editar'));
  protected readonly id = `aviso-reparto-${++siguiente}`;
  protected readonly abierto = signal(false);
  protected readonly enviando = signal(false);
  protected readonly hecho = signal(false);
  protected readonly error = signal<string | null>(null);
  protected mensaje = '';

  protected abrir(): void {
    this.hecho.set(false);
    this.error.set(null);
    this.abierto.set(true);
  }

  protected async enviar(): Promise<void> {
    this.enviando.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.http.post<void>(`/api/logistica/repartidores/${this.idRepartidor()}/avisos`, { mensaje: this.mensaje }));
      this.mensaje = '';
      this.abierto.set(false);
      this.hecho.set(true);
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.enviando.set(false);
    }
  }
}

let siguiente = 0;
