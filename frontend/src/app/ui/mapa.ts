import {
  ChangeDetectionStrategy, Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, viewChild,
} from '@angular/core';
import * as L from 'leaflet';
import { T } from '../core/textos';

export interface Marcador {
  id: string | number;
  lat: number;
  lng: number;
  titulo: string;
  /**
   * "destacado" usa el punto lima, igual que el logo; "vehiculo" es una furgoneta;
   * "alerta" es una furgoneta fuera de su ruta; "parada" es una entrega pendiente.
   */
  tipo?: 'normal' | 'destacado' | 'vehiculo' | 'alerta' | 'parada';
}

export interface Linea {
  puntos: [number, number][];
  /** "prevista": el recorrido planificado, discontinuo. "real": por donde ha ido de verdad, continuo. */
  tipo: 'prevista' | 'real';
  /** Las líneas de la ruta elegida se dibujan más gruesas; las demás, más claras. */
  apagada?: boolean;
}

const ICONOS = {
  normal: L.divIcon({ className: 'mapa-marcador', iconSize: [20, 20], iconAnchor: [10, 10] }),
  destacado: L.divIcon({ className: 'mapa-marcador mapa-marcador--destacado', iconSize: [26, 26], iconAnchor: [13, 13] }),
  vehiculo: L.divIcon({ className: 'mapa-marcador mapa-marcador--vehiculo', iconSize: [24, 24], iconAnchor: [12, 12] }),
  alerta: L.divIcon({ className: 'mapa-marcador mapa-marcador--alerta', iconSize: [28, 28], iconAnchor: [14, 14] }),
  parada: L.divIcon({ className: 'mapa-marcador mapa-marcador--parada', iconSize: [14, 14], iconAnchor: [7, 7] }),
};

/**
 * Mapa de OpenStreetMap con marcadores y líneas. Se encuadra solo la primera vez que tiene datos
 * (o si cambia de tamaño), para que refrescar posiciones no le quite el zoom a quien lo está mirando.
 */
@Component({
  selector: 'app-mapa',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `<div #lienzo class="lienzo" role="region" [attr.aria-label]="etiqueta() || ('comun.mapa' | t)"></div>`,
  styles: `
    :host { display: block; }
    .lienzo { height: var(--alto-mapa, 22rem); border-radius: var(--radio-panel); border: 1px solid var(--borde); z-index: 0; }
    :host ::ng-deep .mapa-marcador { border-radius: 50%; background: var(--verde-oscuro); border: 3px solid var(--blanco); box-shadow: 0 0 0 1px var(--verde-oscuro); }
    :host ::ng-deep .mapa-marcador--destacado { background: var(--lima); border: 4px solid var(--verde-oscuro); box-shadow: none; }
    :host ::ng-deep .mapa-marcador--vehiculo { border-radius: 6px; background: var(--lima); border: 3px solid var(--verde-oscuro); box-shadow: none; }
    :host ::ng-deep .mapa-marcador--alerta { border-radius: 6px; background: var(--melocoton); border: 4px solid var(--verde-oscuro); box-shadow: 0 0 0 4px var(--blanco); }
    :host ::ng-deep .mapa-marcador--parada { border-radius: 2px; background: var(--blanco); border: 3px solid var(--verde-oscuro); box-shadow: none; }
  `,
})
export class Mapa implements OnDestroy {
  readonly marcadores = input<Marcador[]>([]);
  readonly lineas = input<Linea[]>([]);
  readonly etiqueta = input('');
  readonly seleccionado = input<string | number | null>(null);
  readonly elegir = output<string | number>();

  private readonly lienzo = viewChild.required<ElementRef<HTMLDivElement>>('lienzo');
  private mapa?: L.Map;
  private capa = L.layerGroup();
  private observador?: ResizeObserver;
  private encuadrado = false;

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
        this.encuadrado = false;
        this.dibujar();
      });
      this.observador.observe(this.lienzo().nativeElement);
      this.dibujar();
    });
    effect(() => {
      this.marcadores();
      this.lineas();
      this.seleccionado();
      this.dibujar();
    });
  }

  /** Vuelve a encuadrar todo con los próximos datos (por ejemplo, al buscar otra cosa). */
  encuadrar(): void {
    this.encuadrado = false;
  }

  private dibujar(): void {
    if (!this.mapa) return;
    this.capa.clearLayers();
    const puntos: L.LatLngExpression[] = [];
    for (const l of this.lineas()) {
      if (l.puntos.length < 2) continue;
      L.polyline(l.puntos, {
        color: l.tipo === 'real' ? '#2F7A57' : '#0F3D2E',
        weight: l.apagada ? 3 : 5,
        opacity: l.apagada ? 0.35 : 0.9,
        dashArray: l.tipo === 'prevista' ? '8 8' : undefined,
      }).addTo(this.capa);
      puntos.push(...l.puntos);
    }
    for (const m of this.marcadores()) {
      const tipo = m.id === this.seleccionado() && m.tipo !== 'alerta' && m.tipo !== 'vehiculo' ? 'destacado' : (m.tipo ?? 'normal');
      L.marker([m.lat, m.lng], { icon: ICONOS[tipo], title: m.titulo, alt: m.titulo, keyboard: true, zIndexOffset: tipo === 'parada' ? 0 : 500 })
        .bindTooltip(m.titulo)
        .on('click', () => this.elegir.emit(m.id))
        .addTo(this.capa);
      puntos.push([m.lat, m.lng]);
    }
    if (this.encuadrado || puntos.length === 0) return;
    this.encuadrado = true;
    if (puntos.length === 1) this.mapa.setView(puntos[0], 15);
    else this.mapa.fitBounds(L.latLngBounds(puntos), { padding: [32, 32], maxZoom: 16 });
  }

  ngOnDestroy(): void {
    this.observador?.disconnect();
    this.mapa?.remove();
  }
}
