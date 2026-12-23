import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../app/core/errores';
import { MapaLogistica } from '../app/core/modelos';
import { cadaSegundos } from '../app/core/refresco';
import { T, t } from '../app/core/textos';
import { ContactoRepartidor } from '../app/ui/contacto-repartidor';
import { EstadoVista } from '../app/ui/estado-vista';
import { EnviosPagina, Planificacion, hoy } from './modelos';

/** Lo que hay que hacer hoy, en el orden en que se hace, con un botón que lleva a hacerlo. Y quién está en la calle ahora. */
@Component({
  selector: 'app-hoy',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, ContactoRepartidor, EstadoVista, T],
  template: `
    <div class="cabecera">
      <h1>{{ 'logistica_app.hoy.titulo' | t }}</h1>
      <form role="search" (ngSubmit)="buscar()">
        <label for="hoy-numero">{{ 'logistica_app.buscar_numero' | t }}</label>
        <div class="busqueda">
          <input id="hoy-numero" name="numero" autocomplete="off" spellcheck="false" placeholder="AMS000000001" [(ngModel)]="numero" />
          <button type="submit" class="boton">{{ 'comun.buscar' | t }}</button>
        </div>
      </form>
    </div>
    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      <ol class="tareas">
        @for (x of tareas(); track x.id) {
          <li [class.pendiente]="x.n">
            <span class="cuantos">{{ x.n }}</span>
            <div><h2>{{ x.titulo | t }}</h2><p>{{ (x.n ? x.texto : 'logistica_app.hecho') | t }}</p></div>
            @if (x.n) { <a class="boton" [class.boton--principal]="x.id === primera()" [routerLink]="x.ruta" [queryParams]="x.filtro">{{ x.boton | t }}</a> }
          </li>
        }
      </ol>

      <section aria-labelledby="t-calle">
        <div class="cabecera"><h2 id="t-calle">{{ 'logistica_app.en_la_calle' | t }}</h2>
          @if (enCalle().length) { <a routerLink="/mapa">{{ 'logistica_app.ver_mapa' | t }}</a> }</div>
        <ul class="calle">
          @for (r of enCalle(); track r.id) {
            <li>
              <div><strong>{{ r.repartidor }}</strong>, {{ r.matricula }}
                <p>{{ 'mapa_logistica.progreso' | t: { hechos: hechos(r), total: r.paradas.length } }}
                  @if (r.desviada) { <span class="desviada">{{ 'mapa_logistica.fuera' | t }}</span> }</p></div>
              <app-contacto-repartidor [idRepartidor]="r.idRepartidor" [nombre]="r.repartidor" [telefono]="r.telefono" />
            </li>
          } @empty { <li>{{ 'logistica_app.nadie_en_calle' | t }}</li> }
        </ul>
      </section>
    </app-estado-vista>
  `,
  styles: `
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 0.75rem 2rem; margin-bottom: 1.25rem; }
    .cabecera h1, .cabecera h2 { margin: 0; }
    .cabecera form { display: grid; gap: 0.25rem; }
    .cabecera label { font-weight: 500; }
    .busqueda { display: flex; gap: 0.5rem; }
    ol, ul { list-style: none; margin: 0 0 2rem; padding: 0; background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); }
    li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1.25rem; padding: 1rem 1.25rem; }
    li + li { border-top: 1px solid var(--borde); }
    li > div { flex: 1 1 16rem; }
    li h2 { font-size: var(--t-l); margin: 0; }
    li p { margin: 0; color: var(--texto-secundario); }
    .cuantos { min-width: 3rem; text-align: center; font-size: var(--t-2xl); font-weight: 700; color: var(--texto-secundario); }
    .pendiente .cuantos { color: var(--verde-oscuro); }
    app-contacto-repartidor { flex: 0 1 auto; }
    .desviada { color: var(--error); font-weight: 700; margin-left: 0.5rem; }
    section h2 { font-size: var(--t-xl); }
  `,
})
export class Hoy {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);
  private readonly datos = signal<{ envios: EnviosPagina; plan: Planificacion; mapa: MapaLogistica } | null>(null);
  protected numero = '';

  protected readonly enCalle = computed(() => (this.datos()?.mapa.rutas ?? []).filter((r) => r.estado === 'en_curso'));
  protected readonly tareas = computed(() => {
    const d = this.datos();
    const c = d?.envios.conteo ?? {};
    return [
      { id: 'confirmar', n: c.por_confirmar ?? 0, titulo: 'logistica_app.tarea.confirmar', texto: 'logistica_app.tarea.confirmar.texto', boton: 'logistica_app.tarea.confirmar.boton', ruta: '/envios', filtro: { situacion: 'por_confirmar' } },
      { id: 'repartir', n: d?.plan.sinRuta.length ?? 0, titulo: 'logistica_app.tarea.repartir', texto: 'logistica_app.tarea.repartir.texto', boton: 'logistica_app.tarea.repartir.boton', ruta: '/rutas', filtro: {} },
      { id: 'salir', n: d?.plan.rutas.filter((r) => r.estado === 'planificada').length ?? 0, titulo: 'logistica_app.tarea.salir', texto: 'logistica_app.tarea.salir.texto', boton: 'logistica_app.tarea.salir.boton', ruta: '/rutas', filtro: {} },
      { id: 'entregar', n: c.en_calle ?? 0, titulo: 'logistica_app.tarea.entregar', texto: 'logistica_app.tarea.entregar.texto', boton: 'logistica_app.tarea.entregar.boton', ruta: '/envios', filtro: { situacion: 'en_calle' } },
    ];
  });
  /** La primera cosa pendiente: es la única que lleva el botón destacado. */
  protected readonly primera = computed(() => this.tareas().find((x) => x.n)?.id);

  constructor() {
    void this.cargar();
    cadaSegundos(20, () => void this.cargar());
  }

  protected async cargar(): Promise<void> {
    try {
      const [envios, plan, mapa] = await Promise.all([
        firstValueFrom(this.http.get<EnviosPagina>('/api/logistica/envios')),
        firstValueFrom(this.http.get<Planificacion>('/api/logistica/planificacion', { params: { fecha: hoy(), atrasadas: true } })),
        firstValueFrom(this.http.get<MapaLogistica>('/api/logistica/mapa', { params: { fecha: hoy() } })),
      ]);
      this.datos.set({ envios, plan, mapa });
      this.error.set(null);
    } catch (e) {
      if (!this.datos()) this.error.set(mensajeDeError(e, t('admin.error.cargar')));
    } finally {
      this.cargando.set(false);
    }
  }

  protected hechos(r: MapaLogistica['rutas'][number]): number {
    return r.paradas.filter((p) => p.estado === 'entregado' || p.estado === 'en_punto_recogida').length;
  }

  protected buscar(): void {
    const n = this.numero.trim();
    if (n) void this.router.navigate(['/envios', n]);
  }
}
