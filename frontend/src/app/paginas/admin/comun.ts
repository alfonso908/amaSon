import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { T, t } from '../../core/textos';

/** Respuesta paginada de la API de la oficina. */
export interface PaginaDe<T> {
  elementos: T[];
  total: number;
  pagina: number;
  paginas: number;
}

export interface Creado {
  id: number;
}

/**
 * Base de las pantallas de la oficina: carga con sus estados (cargando, error) y acciones con su aviso de
 * hecho o de error. Las acciones solo se enseñan con el permiso, pero quien decide es la API.
 */
export abstract class PantallaOficina<D> {
  protected readonly http = inject(HttpClient);
  protected readonly datos = signal<D | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  protected readonly ocupado = signal(false);

  protected abstract url(): string;
  protected parametros(): Record<string, string | number | boolean> {
    return {};
  }

  async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const params = Object.fromEntries(Object.entries(this.parametros()).filter(([, v]) => v !== '' && v !== null && v !== undefined));
      this.datos.set(await firstValueFrom(this.http.get<D>(this.url(), { params })));
    } catch (e) {
      this.error.set(mensajeDeError(e, t('admin.error.cargar')));
    } finally {
      this.cargando.set(false);
    }
  }

  /** Hace la acción, enseña el aviso y vuelve a cargar. Devuelve false si ha fallado. */
  protected async accion(hacer: () => Promise<unknown>, textoHecho: string, recargar = true): Promise<boolean> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      await hacer();
      this.hecho.set(textoHecho);
      if (recargar) await this.cargar();
      return true;
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      return false;
    } finally {
      this.ocupado.set(false);
    }
  }
}

/** Anterior / siguiente de una lista paginada. */
@Component({
  selector: 'app-paginador',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    @if (paginas() > 1) {
      <nav class="paginador" [attr.aria-label]="'admin.paginas' | t">
        <button type="button" class="boton" [disabled]="pagina() <= 1" (click)="cambiar.emit(pagina() - 1)">{{ 'admin.anterior' | t }}</button>
        <span>{{ 'admin.pagina_de' | t: { n: pagina(), total: paginas() } }}</span>
        <button type="button" class="boton" [disabled]="pagina() >= paginas()" (click)="cambiar.emit(pagina() + 1)">{{ 'admin.siguiente' | t }}</button>
      </nav>
    }
  `,
  styles: `.paginador { display: flex; align-items: center; gap: 1rem; justify-content: center; margin-top: 1.25rem; flex-wrap: wrap; }`,
})
export class Paginador {
  readonly pagina = input(1);
  readonly paginas = input(1);
  readonly cambiar = output<number>();
}

/** Estilos que comparten las pantallas de la oficina. */
export const ESTILOS_OFICINA = `
  h1 { margin: 0 0 0.5rem; }
  .intro { max-width: 65ch; margin: 0 0 1.25rem; }
  app-aviso { display: block; margin-bottom: 1rem; }
  .barra { display: flex; flex-wrap: wrap; gap: 0.75rem 1rem; align-items: end; margin-bottom: 1.25rem; }
  .barra > div { display: grid; gap: 0.375rem; }
  .barra .empuja { margin-left: auto; }
  label { font-weight: 500; }
  .panel { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; margin-bottom: 1.25rem; }
  .panel h2 { font-size: var(--t-l); margin: 0 0 0.75rem; }
  .datos { display: grid; grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr)); gap: 0.75rem 1.5rem; margin: 0; }
  .datos dt { font-size: var(--t-s); color: var(--texto-secundario); }
  .datos dd { margin: 0; font-weight: 500; overflow-wrap: anywhere; }
  .acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; align-items: center; }
  .cabecera-ficha { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 1rem; align-items: start; margin-bottom: 1rem; }
  .cabecera-ficha h1 { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; }
  .num { text-align: right; white-space: nowrap; }
  .totales { display: grid; justify-content: end; gap: 0.25rem; margin: 1rem 0 0; }
  .totales div { display: flex; justify-content: space-between; gap: 2rem; }
  .totales dd { margin: 0; }
  .totales .total { font-weight: 700; font-size: var(--t-l); }
  .volver { display: inline-flex; min-height: 44px; align-items: center; }
  td a { font-weight: 500; }
`;
