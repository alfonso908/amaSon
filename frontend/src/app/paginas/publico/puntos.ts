import { HttpClient, HttpParams } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../../core/errores';
import { PuntoRecogida } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';
import { Mapa, Marcador } from '../../ui/mapa';

/** Buscador de puntos de recogida, con mapa y lista. La lista es la vista accesible; el mapa la acompaña. */
@Component({
  selector: 'app-puntos',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, DecimalPipe, EstadoVista, Mapa],
  template: `
    <div class="contenedor pagina">
      <h1>Puntos de recogida</h1>
      <p class="secundario">Tiendas donde puedes recoger tus paquetes con tu código y tu DNI, en su horario.</p>

      <form class="buscador" (ngSubmit)="cargar()" role="search">
        <div class="buscador__campo">
          <label for="buscar-punto">Ciudad o código postal</label>
          <input id="buscar-punto" name="buscar" [(ngModel)]="buscar" autocomplete="postal-code" placeholder="Madrid o 28013" />
        </div>
        <button type="submit" class="boton boton--principal">Buscar</button>
        <button type="button" class="boton" (click)="cercaDeMi()" [disabled]="localizando()">
          {{ localizando() ? 'Localizando…' : 'Cerca de mí' }}
        </button>
      </form>
      @if (avisoUbicacion()) {
        <p class="secundario" role="status">{{ avisoUbicacion() }}</p>
      }

      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="puntos().length === 0"
                        textoVacio="No hay puntos de recogida en esa zona. Prueba con otra ciudad o con un código postal cercano." (reintentar)="cargar()">
        <div class="resultado">
          <app-mapa class="resultado__mapa" [marcadores]="marcadores()" [seleccionado]="elegido()" (elegir)="elegido.set(+$event)"
                    etiqueta="Mapa de puntos de recogida" />
          <ul class="lista">
            @for (p of puntos(); track p.id) {
              <li class="punto" [class.elegido]="p.id === elegido()">
                <button type="button" class="punto__nombre" (click)="elegido.set(p.id)" [attr.aria-pressed]="p.id === elegido()">{{ p.nombre }}</button>
                <span>{{ p.direccion }}, {{ p.codigoPostal }} {{ p.ciudad }}</span>
                @if (p.horario) {
                  <span class="pequeno secundario">{{ p.horario }}</span>
                }
                @if (p.distanciaKm !== null) {
                  <span class="pequeno distancia">A {{ p.distanciaKm | number: '1.1-1' }} km</span>
                }
              </li>
            }
          </ul>
        </div>
      </app-estado-vista>

      <p class="secundario">¿Tienes una tienda? <a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">Hazte punto de recogida</a>.</p>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1, .pagina > p { margin: 0; }
    .buscador { display: flex; flex-wrap: wrap; align-items: end; gap: 0.5rem; }
    .buscador__campo { display: grid; gap: 0.375rem; flex: 1 1 16rem; max-width: 24rem; }
    .buscador__campo label { font-weight: 500; }
    .resultado { display: grid; grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr); gap: 1.5rem; align-items: start; }
    .resultado__mapa { --alto-mapa: 30rem; position: sticky; top: 6rem; }
    .lista { list-style: none; margin: 0; padding: 0; max-height: 30rem; overflow-y: auto; }
    .punto { display: grid; gap: 0.125rem; padding: 0.75rem 0.75rem 0.75rem 1rem; border-left: 4px solid transparent; border-bottom: 1px solid var(--borde); }
    .punto.elegido { border-left-color: var(--lima); background: var(--verde-claro); }
    .punto__nombre {
      all: unset; cursor: pointer; font-weight: 700; color: var(--verde-oscuro); min-height: 44px; display: flex; align-items: center;
    }
    .punto__nombre:hover { text-decoration: underline; }
    .punto__nombre:focus-visible { outline: 3px solid var(--verde-oscuro); outline-offset: 2px; }
    .distancia { font-weight: 700; }
    @media (max-width: 48rem) {
      .resultado { grid-template-columns: 1fr; }
      .resultado__mapa { --alto-mapa: 18rem; position: static; }
      .lista { max-height: none; }
    }
  `,
})
export class Puntos {
  private readonly http = inject(HttpClient);
  private readonly mapa = viewChild(Mapa);
  protected buscar = '';
  private posicion: GeolocationCoordinates | null = null;
  protected readonly puntos = signal<PuntoRecogida[]>([]);
  protected readonly elegido = signal<number | null>(null);
  protected readonly cargando = signal(true);
  protected readonly localizando = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly avisoUbicacion = signal<string | null>(null);

  protected readonly marcadores = computed<Marcador[]>(() =>
    this.puntos()
      .filter((p) => p.latitud !== null && p.longitud !== null)
      .map((p) => ({ id: p.id, lat: p.latitud!, lng: p.longitud!, titulo: p.nombre })),
  );

  constructor() {
    this.cargar();
  }

  protected cercaDeMi(): void {
    if (!navigator.geolocation) {
      this.avisoUbicacion.set('Tu navegador no permite saber tu ubicación. Busca por ciudad o código postal.');
      return;
    }
    this.localizando.set(true);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        this.posicion = p.coords;
        this.buscar = '';
        this.localizando.set(false);
        this.avisoUbicacion.set(null);
        this.cargar();
      },
      () => {
        this.localizando.set(false);
        this.avisoUbicacion.set('No hemos podido saber tu ubicación. Busca por ciudad o código postal.');
      },
      { timeout: 10000 },
    );
  }

  protected cargar(): void {
    let params = new HttpParams();
    if (this.buscar.trim()) params = params.set('buscar', this.buscar.trim());
    if (this.posicion) params = params.set('lat', this.posicion.latitude).set('lng', this.posicion.longitude);
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<PuntoRecogida[]>('/api/publico/puntos', { params }).subscribe({
      next: (p) => {
        this.mapa()?.encuadrar();
        this.puntos.set(p);
        this.elegido.set(this.posicion ? (p[0]?.id ?? null) : null);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }
}
