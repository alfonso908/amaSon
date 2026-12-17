import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { T } from '../../core/textos';

interface Destinos {
  departamentos: { id: number; nombre: string }[];
  veTodos: boolean;
  departamento: number;
  carpetas: string[];
}

/** Dónde se guarda en Archivos un fichero que genera la aplicación: departamento (si puede ver otros) y carpeta. */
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
            <select [id]="id() + '-dep'" [ngModel]="departamento()" (ngModelChange)="cargar(+$event)">
              @for (o of d.departamentos; track o.id) {<option [value]="o.id">{{ o.nombre }}</option>}
            </select>
          </div>
        }
        <div>
          <label [for]="id() + '-carpeta'">{{ 'archivos.destino.carpeta' | t }}</label>
          <select [id]="id() + '-carpeta'" [ngModel]="carpeta()" (ngModelChange)="carpeta.set($event)">
            <option value="">{{ 'archivos.destino.principal' | t }}</option>
            @for (c of d.carpetas; track c) {<option [value]="c">{{ c }}</option>}
          </select>
        </div>
      </div>
    } @else if (error()) {
      <p class="secundario">{{ 'archivos.destino.error' | t }}</p>
    }
  `,
  styles: `
    .destino { display: flex; flex-wrap: wrap; gap: 0.75rem; }
    .destino div { display: grid; gap: 0.375rem; flex: 1 1 12rem; }
    label { font-weight: 500; }
  `,
})
export class DestinoArchivos {
  private readonly http = inject(HttpClient);
  readonly id = input('destino');
  protected readonly destinos = signal<Destinos | null>(null);
  protected readonly error = signal(false);
  readonly departamento = signal<number | null>(null);
  readonly carpeta = signal('');

  constructor() {
    void this.cargar(null);
  }

  /** Lo que se manda a la API; ella vuelve a comprobar que puede guardar ahí. */
  valor(): { departamento: number | null; carpeta: string } {
    return { departamento: this.departamento(), carpeta: this.carpeta() };
  }

  protected async cargar(departamento: number | null): Promise<void> {
    this.carpeta.set('');
    try {
      const params: Record<string, number> = departamento ? { departamento } : {};
      const d = await firstValueFrom(this.http.get<Destinos>('/api/documentos', { params }));
      this.destinos.set(d);
      this.departamento.set(d.departamento);
    } catch {
      this.error.set(true);
    }
  }
}
