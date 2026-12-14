import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, Injectable, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { EstadoCorreo } from '../../core/modelos';

export const CARPETAS = [
  { ruta: 'entrada', texto: 'Entrada' },
  { ruta: 'pendientes', texto: 'Pendientes' },
  { ruta: 'borradores', texto: 'Borradores' },
  { ruta: 'enviados', texto: 'Enviados' },
  { ruta: 'archivados', texto: 'Archivados' },
  { ruta: 'papelera', texto: 'Papelera' },
] as const;

export const ETIQUETA_DESTINATARIO = { pertenece: 'Pertenece', en_lista: 'En la lista', no_pertenece: 'No pertenece' } as const;

/** "48 KB", "1,2 MB". */
export function tamano(bytes: number): string {
  if (bytes < 1024 * 1024) return `${Math.max(1, Math.round(bytes / 1024))} KB`;
  return `${(bytes / 1024 / 1024).toLocaleString('es-ES', { maximumFractionDigits: 1 })} MB`;
}

/** Estado de la cuenta y contadores, compartido entre la bandeja y la pantalla de escribir. */
@Injectable({ providedIn: 'root' })
export class CorreoServicio {
  private readonly http = inject(HttpClient);
  readonly estado = signal<EstadoCorreo | null>(null);
  /** Mensaje de lo último que ha salido bien ("Correo enviado."), para mostrarlo tras cambiar de pantalla. */
  readonly aviso = signal<string | null>(null);

  refrescar(): void {
    this.http.get<EstadoCorreo>('/api/correo/estado').subscribe({ next: (e) => this.estado.set(e), error: () => undefined });
  }

  /** Descarga con la sesión puesta: un enlace normal no llevaría el token. */
  descargar(id: number, nombre: string): Promise<void> {
    return new Promise((resolve, reject) =>
      this.http.get(`/api/correo/adjuntos/${id}`, { responseType: 'blob' }).subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const a = document.createElement('a');
          a.href = url;
          a.download = nombre;
          a.click();
          setTimeout(() => URL.revokeObjectURL(url), 1000);
          resolve();
        },
        error: reject,
      }),
    );
  }
}

/** Lista de carpetas con lo que hay sin leer. */
@Component({
  selector: 'app-carpetas-correo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav aria-label="Carpetas del correo">
      @if (correo.estado()?.puedeEscribir) {
        <a routerLink="/correo/escribir" class="boton boton--principal boton--ancho">Escribir correo</a>
      }
      <ul>
        @for (c of carpetas; track c.ruta) {
          <li>
            <a [routerLink]="['/correo', c.ruta]" routerLinkActive="activa" ariaCurrentWhenActive="page">
              <span>{{ c.texto }}</span>
              @if (contador(c.ruta); as n) {
                <span class="contador">{{ n }}<span class="solo-lectores"> {{ c.ruta === 'entrada' ? 'sin leer' : '' }}</span></span>
              }
            </a>
          </li>
        }
      </ul>
    </nav>
  `,
  styles: `
    nav { display: grid; gap: 0.75rem; }
    ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.125rem; }
    a:not(.boton) {
      display: flex; justify-content: space-between; align-items: center; gap: 0.5rem; min-height: 44px; padding: 0 0.75rem;
      border-radius: var(--radio-control); color: var(--texto); text-decoration: none; font-weight: 500;
    }
    a:not(.boton):hover { background: var(--verde-claro); }
    a.activa { background: var(--verde-oscuro); color: var(--blanco); }
    a.activa:hover { background: var(--verde-oscuro); }
    .contador { font-size: var(--t-s); font-weight: 700; }
    @media (max-width: 48rem) {
      ul { display: flex; overflow-x: auto; gap: 0.25rem; padding-bottom: 0.25rem; }
      a:not(.boton) { white-space: nowrap; border: 1px solid var(--borde); }
    }
  `,
})
export class CarpetasCorreo {
  protected readonly correo = inject(CorreoServicio);
  protected readonly carpetas = CARPETAS;

  protected contador(carpeta: string): number {
    const e = this.correo.estado();
    if (!e) return 0;
    return carpeta === 'entrada' ? e.sinLeer : carpeta === 'pendientes' ? e.pendientes : carpeta === 'borradores' ? e.borradores : 0;
  }
}
