import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { T, t } from '../../core/textos';

interface Destinos {
  departamentos: { id: number; nombre: string }[];
  veTodos: boolean;
  departamento: number;
  carpetas: string[];
}

/** Dónde se guarda un archivo: departamento y carpeta, como lo espera la API. */
export interface Destino {
  departamento: number | null;
  carpeta: string;
}

const NOMBRE_CARPETA = /^[\p{L}\p{N} _\-().,]{1,60}$/u;

/** Qué falla en el nombre de una carpeta, o null. */
export function errorCarpeta(nombre: string): string | null {
  const n = nombre.trim();
  if (!n) return t('oficina.documentos.carpeta.falta');
  return !NOMBRE_CARPETA.test(n) || /^\.+$/.test(n) ? t('oficina.documentos.carpeta.no_valida') : null;
}

/** Elegir dónde se guarda en Archivos: departamento (si puede ver otros) y carpeta, que se puede crear aquí mismo. */
@Component({
  selector: 'app-destino-archivos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, T],
  template: `
    @if (destinos(); as d) {
      <div class="destino">
        @if (d.veTodos) {
          <div>
            <label [for]="id() + '-dep'">{{ 'oficina.documentos.departamento' | t }}</label>
            <select [id]="id() + '-dep'" [ngModel]="departamento()" (ngModelChange)="cargar($event)">
              @for (o of d.departamentos; track o.id) {<option [ngValue]="o.id">{{ o.nombre }}</option>}
            </select>
          </div>
        }
        <div>
          <label [for]="id() + '-carpeta'">{{ 'archivos.destino.carpeta' | t }}</label>
          <select [id]="id() + '-carpeta'" [ngModel]="carpeta()" (ngModelChange)="carpeta.set($event)">
            <option value="">{{ 'archivos.destino.principal' | t }}</option>
            @for (c of carpetas(); track c) {<option [value]="c">{{ c }}</option>}
          </select>
        </div>
        @if (creando()) {
          <div>
            <label [for]="id() + '-nueva'">{{ 'archivos.destino.nueva_en' | t: { carpeta: carpeta() || ('archivos.destino.principal' | t) } }}</label>
            <!-- Puede ir dentro de otro formulario: Intro crea la carpeta, no envía el de fuera -->
            <input [id]="id() + '-nueva'" maxlength="60" [(ngModel)]="nombre" (keydown.enter)="$event.preventDefault(); crear()"
                   [attr.aria-invalid]="error() ? true : null" [attr.aria-describedby]="error() ? id() + '-error' : null" />
          </div>
          <button type="button" class="boton" [disabled]="ocupado()" (click)="crear()">{{ 'oficina.documentos.carpeta.crear' | t }}</button>
          <button type="button" class="boton boton--texto" (click)="alternar()">{{ 'oficina.documentos.cancelar' | t }}</button>
        } @else {
          <button type="button" class="boton" (click)="alternar()">{{ 'oficina.documentos.carpeta.nueva' | t }}</button>
        }
      </div>
    }
    @if (error()) {<p class="error-campo" [id]="id() + '-error'" role="alert">{{ error() }}</p>}
  `,
  styles: `
    .destino { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; }
    .destino div { display: grid; gap: 0.375rem; flex: 1 1 12rem; }
    label { font-weight: 500; }
    .error-campo { margin: 0.5rem 0 0; color: var(--error); font-weight: 500; }
  `,
})
export class DestinoArchivos implements OnInit {
  private readonly http = inject(HttpClient);
  readonly id = input('destino');
  /** Lo que sale elegido al abrir; si no puede entrar en ese departamento, sale el suyo. */
  readonly inicial = input<Destino | null>(null);
  protected readonly destinos = signal<Destinos | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly creando = signal(false);
  protected readonly ocupado = signal(false);
  protected nombre = '';
  readonly departamento = signal<number | null>(null);
  readonly carpeta = signal('');
  /** La elegida puede no existir todavía: se crea al guardar. */
  protected readonly carpetas = computed(() => {
    const lista = this.destinos()?.carpetas ?? [];
    return !this.carpeta() || lista.includes(this.carpeta()) ? lista : [...lista, this.carpeta()].sort((a, b) => a.localeCompare(b));
  });

  async ngOnInit(): Promise<void> {
    const i = this.inicial();
    if (i && (await this.cargar(i.departamento, i.carpeta))) return;
    await this.cargar(null);
  }

  /** Lo que se manda a la API, que vuelve a comprobar que puede guardar ahí. Null si no se ha podido cargar. */
  valor(): Destino | null {
    return this.destinos() ? { departamento: this.departamento(), carpeta: this.carpeta() } : null;
  }

  protected async cargar(departamento: number | null, carpeta = ''): Promise<boolean> {
    try {
      const params: Record<string, number> = departamento ? { departamento } : {};
      const d = await firstValueFrom(this.http.get<Destinos>('/api/documentos', { params }));
      this.destinos.set(d);
      this.departamento.set(d.departamento);
      this.carpeta.set(carpeta);
      this.error.set(null);
      return true;
    } catch {
      this.error.set(t('archivos.destino.error'));
      return false;
    }
  }

  protected alternar(): void {
    this.creando.update((c) => !c);
    this.nombre = '';
    this.error.set(null);
  }

  protected async crear(): Promise<void> {
    const error = errorCarpeta(this.nombre);
    this.error.set(error);
    if (error || this.ocupado()) return;
    const nombre = this.nombre.trim();
    this.ocupado.set(true);
    try {
      await firstValueFrom(this.http.post('/api/documentos/carpetas', { ...this.valor(), nombre }));
      await this.cargar(this.departamento(), this.carpeta() ? `${this.carpeta()}/${nombre}` : nombre);
      this.alternar();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
