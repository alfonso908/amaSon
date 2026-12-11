import {
  ChangeDetectionStrategy, Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, viewChild,
} from '@angular/core';
import * as L from 'leaflet';

export interface Marcador {
  id: string | number;
  lat: number;
  lng: number;
  titulo: string;
  /** "destacado" usa el punto lima, igual que el logo; "vehiculo" es una furgoneta en movimiento. */
  tipo?: 'normal' | 'destacado' | 'vehiculo';
}

const ICONOS = {
  normal: L.divIcon({ className: 'mapa-marcador', iconSize: [20, 20], iconAnchor: [10, 10] }),
  destacado: L.divIcon({ className: 'mapa-marcador mapa-marcador--destacado', iconSize: [26, 26], iconAnchor: [13, 13] }),
  vehiculo: L.divIcon({ className: 'mapa-marcador mapa-marcador--vehiculo', iconSize: [24, 24], iconAnchor: [12, 12] }),
};

/** Mapa de OpenStreetMap con marcadores y, si se pasa, un recorrido. */
@Component({
  selector: 'app-mapa',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div #lienzo class="lienzo" role="region" [attr.aria-label]="etiqueta()"></div>`,
  styles: `
    :host { display: block; }
    .lienzo { height: var(--alto-mapa, 22rem); border-radius: var(--radio-panel); border: 1px solid var(--borde); z-index: 0; }
    :host ::ng-deep .mapa-marcador { border-radius: 50%; background: var(--verde-oscuro); border: 3px solid var(--blanco); box-shadow: 0 0 0 1px var(--verde-oscuro); }
    :host ::ng-deep .mapa-marcador--destacado { background: var(--lima); border: 4px solid var(--verde-oscuro); box-shadow: none; }
    :host ::ng-deep .mapa-marcador--vehiculo { border-radius: 6px; background: var(--lima); border: 3px solid var(--verde-oscuro); box-shadow: none; }
  `,
})
export class Mapa implements OnDestroy {
  readonly marcadores = input<Marcador[]>([]);
  readonly recorrido = input<[number, number][]>([]);
  readonly etiqueta = input('Mapa');
  readonly seleccionado = input<string | number | null>(null);
  readonly elegir = output<string | number>();

  private readonly lienzo = viewChild.required<ElementRef<HTMLDivElement>>('lienzo');
  private mapa?: L.Map;
  private capa = L.layerGroup();
  private observador?: ResizeObserver;

  constructor() {
    afterNextRender(() => {
      this.mapa = L.map(this.lienzo().nativeElement, { scrollWheelZoom: false }).setView([40.4168, -3.7038], 12);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; colaboradores de OpenStreetMap',
      }).addTo(this.mapa);
      this.capa.addTo(this.mapa);
      // Leaflet no se entera si su caja cambia de tamaño (al cargar datos, al girar el móvil)
      this.observador = new ResizeObserver(() => {
        this.mapa?.invalidateSize();
        this.dibujar();
      });
      this.observador.observe(this.lienzo().nativeElement);
      this.dibujar();
    });
    effect(() => {
      this.marcadores();
      this.recorrido();
      this.seleccionado();
      this.dibujar();
    });
  }

  private dibujar(): void {
    if (!this.mapa) return;
    this.capa.clearLayers();
    const puntos: L.LatLngExpression[] = [];
    if (this.recorrido().length > 1) {
      L.polyline(this.recorrido(), { color: '#0F3D2E', weight: 4, dashArray: '8 8' }).addTo(this.capa);
      puntos.push(...this.recorrido());
    }
    for (const m of this.marcadores()) {
      const tipo = m.id === this.seleccionado() ? 'destacado' : (m.tipo ?? 'normal');
      L.marker([m.lat, m.lng], { icon: ICONOS[tipo], title: m.titulo, alt: m.titulo, keyboard: true })
        .bindTooltip(m.titulo)
        .on('click', () => this.elegir.emit(m.id))
        .addTo(this.capa);
      puntos.push([m.lat, m.lng]);
    }
    if (puntos.length === 1) this.mapa.setView(puntos[0], 15);
    else if (puntos.length > 1) this.mapa.fitBounds(L.latLngBounds(puntos), { padding: [32, 32], maxZoom: 16 });
  }

  ngOnDestroy(): void {
    this.observador?.disconnect();
    this.mapa?.remove();
  }
}
