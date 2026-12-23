import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { cadaSegundos } from '../app/core/refresco';
import { T } from '../app/core/textos';
import { Paginador, PantallaOficina } from '../app/paginas/admin/comun';
import { EstadoVista } from '../app/ui/estado-vista';
import { EnviosPagina, Situacion } from './modelos';

const PESTANAS: Situacion[] = ['por_confirmar', 'sin_ruta', 'preparado', 'en_calle', 'en_punto', 'entregado', 'devuelto', 'cancelado', 'sin_pagar'];

/** Todos los pedidos y envíos, por la fase en la que están. Al tocar uno se abre con lo que toca hacer. */
@Component({
  selector: 'app-envios',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, RouterLink, EstadoVista, Paginador, T],
  template: `
    <div class="cabecera">
      <h1>{{ 'logistica_app.envios' | t }}</h1>
      <form role="search" (ngSubmit)="ir({ q: texto.trim() || null, pagina: null })">
        <label for="envios-q">{{ 'logistica_app.envios.buscar' | t }}</label>
        <div class="busqueda"><input id="envios-q" name="q" type="search" autocomplete="off" [(ngModel)]="texto" /><button type="submit" class="boton">{{ 'comun.buscar' | t }}</button></div>
      </form>
    </div>
    <nav class="fases" [attr.aria-label]="'logistica_app.envios.fases' | t">
      <a [routerLink]="[]" [queryParams]="{ situacion: null, pagina: null }" queryParamsHandling="merge" [class.activa]="!situacion()" [attr.aria-current]="!situacion() ? 'true' : null">{{ 'logistica_app.envios.todos' | t }}</a>
      @for (s of pestanas; track s) {
        <a [routerLink]="[]" [queryParams]="{ situacion: s, pagina: null }" queryParamsHandling="merge" [class.activa]="situacion() === s" [attr.aria-current]="situacion() === s ? 'true' : null">
          {{ 'situacion.' + s | t }} <strong>{{ conteo()[s] ?? 0 }}</strong></a>
      }
    </nav>
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="datos()?.lista?.total === 0" [textoVacio]="'logistica_app.envios.vacio' | t" (reintentar)="cargar()">
      @if (datos(); as d) {
        <ul class="lista">
          @for (e of d.lista.elementos; track e.id) {
            <li><a [routerLink]="['/envios', e.numero]">
              <span class="numero">{{ e.numero }}<small>{{ 'logistica_app.tipo.' + e.tipo | t }}</small></span>
              <span class="quien">{{ e.destinatario }}<small>{{ e.punto ? e.punto + ', ' : '' }}{{ e.direccion }}</small></span>
              <span class="fase">{{ 'situacion.' + e.situacion | t }}
                <small>@if (e.ruta && e.ruta.estado !== 'finalizada') { {{ e.ruta.repartidor }}, {{ e.ruta.matricula }} }
                  @else if (e.fechaRecogida && e.situacion === 'sin_ruta') { {{ 'logistica_app.recoger_el' | t: { fecha: (e.fechaRecogida | date: 'dd/MM') } }} }
                  @if (e.incidencias) { <b>{{ 'logistica_app.con_incidencia' | t }}</b> }</small></span>
            </a></li>
          }
        </ul>
        <app-paginador [pagina]="d.lista.pagina" [paginas]="d.lista.paginas" (cambiar)="ir({ pagina: $event })" />
      }
    </app-estado-vista>
  `,
  styles: `
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 0.75rem 2rem; margin-bottom: 1rem; }
    h1 { margin: 0; }
    form { display: grid; gap: 0.25rem; flex: 0 1 26rem; }
    label { font-weight: 500; }
    .busqueda { display: flex; gap: 0.5rem; }
    .fases { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-bottom: 1.25rem; }
    .fases a { display: inline-flex; align-items: center; gap: 0.5rem; min-height: 44px; padding: 0 0.875rem; background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-control); color: var(--texto); text-decoration: none; }
    .fases a:hover { border-color: var(--verde-oscuro); }
    .fases a.activa { background: var(--verde-oscuro); border-color: var(--verde-oscuro); color: var(--blanco); }
    .lista { list-style: none; margin: 0; padding: 0; background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); overflow: hidden; }
    .lista li + li { border-top: 1px solid var(--borde); }
    .lista a { display: grid; grid-template-columns: 11rem 1fr 16rem; gap: 0.25rem 1.25rem; padding: 0.875rem 1.25rem; color: var(--texto); text-decoration: none; }
    .lista a:hover { background: var(--verde-claro); }
    .lista span { display: grid; align-content: start; overflow-wrap: anywhere; }
    .numero { font-weight: 700; color: var(--enlace); }
    .fase { font-weight: 500; }
    small { font-size: var(--t-s); font-weight: 400; color: var(--texto-secundario); }
    small b { color: var(--error); }
    @media (max-width: 48rem) { .lista a { grid-template-columns: 1fr; } }
  `,
})
export class Envios extends PantallaOficina<EnviosPagina> {
  readonly situacion = input<Situacion>();
  readonly q = input<string>();
  readonly pagina = input<string>();
  private readonly router = inject(Router);
  protected readonly pestanas = PESTANAS;
  protected readonly conteo = computed(() => this.datos()?.conteo ?? {});
  protected texto = '';

  constructor() {
    super();
    effect(() => {
      this.situacion();
      this.pagina();
      this.texto = this.q() ?? '';
      untracked(() => void this.cargar());
    });
    cadaSegundos(20, () => void this.cargar());
  }

  protected url(): string {
    return '/api/logistica/envios';
  }

  protected override parametros(): Record<string, string | number> {
    return { situacion: this.situacion() ?? '', q: this.q() ?? '', pagina: this.pagina() ?? 1 };
  }

  protected ir(queryParams: Record<string, string | number | null>): void {
    void this.router.navigate([], { queryParams, queryParamsHandling: 'merge' });
  }
}
