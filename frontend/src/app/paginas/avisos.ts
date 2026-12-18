import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AvisosServicio } from '../core/avisos';
import { mensajeDeError } from '../core/errores';
import { AlertaVista, textoAlerta } from '../core/panel';
import { T } from '../core/textos';
import { Aviso } from '../ui/aviso';
import { EstadoVista } from '../ui/estado-vista';
import { PaginaDe, Paginador } from './admin/comun';

/** Los avisos de un cliente o una empresa: sus envíos, sus productos y su solicitud para vender. */
@Component({
  selector: 'app-avisos',
  host: { class: 'contenedor' },
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, RouterLink, Aviso, EstadoVista, Paginador, T],
  template: `
    <a routerLink="/cuenta" class="volver">{{ 'empresa.volver' | t }}</a>
    <h1>{{ 'avisos.titulo' | t }}</h1>
    <p class="secundario">{{ 'avisos.entrada' | t }}</p>
    @if (errorAccion(); as e) { <app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso> }

    <div class="barra">
      <label class="check"><input type="checkbox" [ngModel]="sinLeer()" (ngModelChange)="sinLeer.set($event); pagina.set(1); cargar()" /> {{ 'avisos.solo_sin_leer' | t }}</label>
      @if (servicio.sinLeer() > 0) {
        <button type="button" class="boton" [disabled]="ocupado()" (click)="todasLeidas()">{{ 'avisos.marcar_todas' | t }}</button>
      }
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.elementos?.length"
                      [textoVacio]="(sinLeer() ? 'avisos.vacio_sin_leer' : 'avisos.vacio') | t" (reintentar)="cargar()">
      <ul class="avisos">
        @for (a of datos()?.elementos; track a.id) {
          <li [class.leida]="a.leida">
            <div>
              <p><strong>{{ texto(a) }}</strong></p>
              <p class="pequeno secundario">
                {{ a.fecha | date: ('formato.dia_hora' | t) }}
                @if (a.paquete) { · <a [routerLink]="['/seguimiento', a.paquete]">{{ a.paquete }}</a> }
              </p>
            </div>
            <button type="button" class="boton" [disabled]="ocupado()" (click)="marcar(a)">
              {{ (a.leida ? 'admin.alertas.marcar_no_leida' : 'admin.alertas.marcar_leida') | t }}
            </button>
          </li>
        }
      </ul>
      <app-paginador [pagina]="datos()?.pagina ?? 1" [paginas]="datos()?.paginas ?? 1" (cambiar)="pagina.set($event); cargar()" />
    </app-estado-vista>
  `,
  styles: `
    :host { padding-block: 2rem 3rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; }
    h1, p { margin: 0; }
    .volver { justify-self: start; }
    .barra { display: flex; flex-wrap: wrap; gap: 0.75rem 1rem; align-items: center; justify-content: space-between; }
    .check { display: flex; align-items: center; gap: 0.5rem; min-height: 44px; font-weight: 400; }
    .avisos { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; }
    .avisos li { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.75rem;
                 background: var(--blanco); border: 1px solid var(--borde); border-left: 6px solid var(--melocoton);
                 border-radius: var(--radio-panel); padding: 0.75rem 1rem; }
    .avisos li.leida { border-left-color: var(--borde); }
    .avisos li > div { display: grid; gap: 0.25rem; flex: 1 1 18rem; }
  `,
})
export class Avisos {
  private readonly http = inject(HttpClient);
  protected readonly servicio = inject(AvisosServicio);
  protected readonly texto = textoAlerta;
  protected readonly datos = signal<PaginaDe<AlertaVista> | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected readonly sinLeer = signal(false);
  protected readonly pagina = signal(1);

  constructor() {
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      this.datos.set(await firstValueFrom(this.http.get<PaginaDe<AlertaVista>>('/api/avisos',
        { params: { sinLeer: this.sinLeer(), pagina: this.pagina() } })));
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected marcar(a: AlertaVista): Promise<void> {
    return this.hacer(() => firstValueFrom(this.http.put(`/api/avisos/${a.id}/leida`, { leida: !a.leida })));
  }

  protected todasLeidas(): Promise<void> {
    return this.hacer(() => firstValueFrom(this.http.put('/api/avisos/leidas', {})));
  }

  private async hacer(accion: () => Promise<unknown>): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    try {
      await accion();
      await Promise.all([this.cargar(), this.servicio.refrescar()]);
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
