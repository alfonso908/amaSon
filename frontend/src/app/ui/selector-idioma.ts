import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SesionServicio } from '../core/sesion';
import { firstValueFrom } from 'rxjs';
import { CLAVE_IDIOMA, CodigoIdioma, IDIOMAS, T, TextosServicio } from '../core/textos';

/** Español o inglés. Con sesión, el idioma se guarda también en la cuenta (avisos y errores de la base de datos). */
@Component({
  selector: 'app-selector-idioma',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <div class="idiomas" role="group" [attr.aria-label]="'comun.idioma' | t">
      @for (i of idiomas; track i) {
        <button type="button" [attr.aria-pressed]="textos.idioma() === i" [attr.lang]="i"
                [attr.aria-label]="'comun.idioma.' + i | t" (click)="elegir(i)">{{ i.toUpperCase() }}</button>
      }
    </div>
  `,
  styles: `
    .idiomas { display: inline-flex; gap: 0.25rem; }
    button {
      min-width: 44px; min-height: 44px; border: 1px solid transparent; border-radius: var(--radio-control);
      background: transparent; color: inherit; font: inherit; font-weight: 600; cursor: pointer;
    }
    button:hover { border-color: currentColor; }
    button[aria-pressed='true'] { background: var(--lima); color: var(--verde-oscuro); }
  `,
})
export class SelectorIdioma {
  protected readonly textos = inject(TextosServicio);
  private readonly sesion = inject(SesionServicio);
  private readonly http = inject(HttpClient);
  protected readonly idiomas = IDIOMAS;

  protected async elegir(idioma: CodigoIdioma): Promise<void> {
    if (idioma === this.textos.idioma()) return;
    if (this.sesion.conSesion()) {
      try {
        await firstValueFrom(this.http.put('/api/textos/mi-idioma', { codigo: idioma }));
      } catch {
        // Se queda solo en este navegador; la próxima vez se vuelve a intentar
      }
    }
    // Se recarga la web: así también cambian el formato de fechas e importes y los textos de cada pantalla
    localStorage.setItem(CLAVE_IDIOMA, idioma);
    location.reload();
  }
}
