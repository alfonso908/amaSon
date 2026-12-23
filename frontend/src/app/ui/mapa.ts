import {
  ChangeDetectionStrategy, Component, ElementRef, OnDestroy, afterNextRender, booleanAttribute, effect, input, output, viewChild,
} from '@angular/core';
import * as L from 'leaflet';
import { T, t } from '../core/textos';
import { MEDIDAS, TipoMarcador, VERDE, icono } from './mapa-iconos';

/** Lo que se lee al tocar una marca, en un globo encima de ella. */
export interface Ficha {
  titulo: string;
  lineas: (string | null | undefined)[];
  enlace?: { texto: string; url: string };
}

export interface Marcador {
  id: string | number;
  lat: number;
  lng: number;
  titulo: string;
  tipo?: TipoMarcador;
  color?: string;
  /** La ruta a la que pertenece: al elegirla con [foco], el mapa se acerca a ella y las demás se apagan. */
  grupo?: string | number;
  /** No cuenta para encuadrar el mapa (los puntos de recogida, que son de toda la ciudad). */
  fuera?: boolean;
  ficha?: Ficha;
  origenGps?: 'simulado' | 'real';
  rumbo?: number;
  alerta?: boolean;
  etiqueta?: string;
}

export interface Linea {
  puntos: [number, number][];
  color?: string;
  /** Las terminadas. */
  discontinua?: boolean;
  /** Por donde ha ido de verdad la furgoneta: una línea fina de puntos. */
  huella?: boolean;
  grupo?: string | number;
}

/** Píxeles alrededor de una marca en los que hay "otra en el mismo sitio". */
const RADIO_TOQUE = 28;

/**
 * Mapa de OpenStreetMap con marcadores y líneas. Se encuadra solo la primera vez que tiene datos, si cambia de tamaño
 * o al elegir una ruta, para que refrescar posiciones no le quite el zoom a quien lo está mirando.
 */
@Component({
  selector: 'app-mapa',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  host: { '[class.suave]': 'suave()' },
  template: `<div #lienzo class="lienzo" role="region" [attr.aria-label]="etiqueta() || ('comun.mapa' | t)"></div>`,
  styles: `
    :host { display: block; }
    .lienzo { height: var(--alto-mapa, 22rem); border-radius: var(--radio-panel); border: 1px solid var(--borde); z-index: 0; background: var(--verde-claro); }
    :host(.suave) ::ng-deep .leaflet-tile-pane { opacity: 0.5; }
    :host ::ng-deep .mapa-marcador { border-radius: 50%; background: var(--verde-oscuro); border: 3px solid var(--blanco); box-shadow: 0 0 0 1px var(--verde-oscuro); }
    :host ::ng-deep .mapa-marcador--destacado { background: var(--lima); border: 4px solid var(--verde-oscuro); box-shadow: none; }
    :host ::ng-deep .mapa-icono svg { display: block; }
    :host ::ng-deep .mapa-icono__etiqueta {
      position: absolute; left: 50%; transform: translateX(-50%); padding: 0 0.375rem; border: 2px solid; border-radius: 6px;
      background: var(--blanco); color: var(--verde-oscuro); font: 700 var(--t-xs)/1.5 var(--fuente); white-space: nowrap;
    }
    :host ::ng-deep .leaflet-popup-content-wrapper { border-radius: var(--radio-panel); }
    :host ::ng-deep .leaflet-popup-content { margin: 0.75rem 0.875rem; font: 400 var(--t-s)/1.4 var(--fuente); color: var(--texto); }
    :host ::ng-deep .ficha { display: grid; gap: 0.25rem; overflow-wrap: anywhere; }
    :host ::ng-deep .ficha p { margin: 0; }
    :host ::ng-deep .ficha__titulo { display: flex; align-items: center; gap: 0.5rem; font-size: var(--t-m); }
    :host ::ng-deep .ficha__punto { flex: none; width: 0.75rem; height: 0.75rem; border-radius: 50%; }
    :host ::ng-deep .ficha__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 0.375rem; }
    :host ::ng-deep .ficha__acciones .boton { min-height: 36px; padding: 0.25rem 0.75rem; font-size: var(--t-s); color: var(--verde-oscuro); }
  `,
})
export class Mapa implements OnDestroy {
  readonly marcadores = input<Marcador[]>([]);
  /** Si se indica, solo cambian furgonetas y huella entre dos versiones del mapa. */
  readonly versionBase = input<number>();
  readonly lineas = input<Linea[]>([]);
  readonly etiqueta = input('');
  readonly seleccionado = input<string | number | null>(null);
  /** El grupo (ruta) elegido: se encuadra y los demás se ven más claros. */
  readonly foco = input<string | number | null>(null);
  /** Fondo más claro, para que destaquen las rutas. */
  readonly suave = input(false, { transform: booleanAttribute });
  readonly elegir = output<string | number>();
  readonly elegirGrupo = output<string | number>();

  private readonly lienzo = viewChild.required<ElementRef<HTMLDivElement>>('lienzo');
  private mapa?: L.Map;
  private capa = L.layerGroup();
  private directo = L.layerGroup();
  private versionDibujada?: number;
  private globo?: L.Popup;
  private grupoDelGlobo?: string | number;
  private moviles = new Map<Marcador['id'], { origen: Marcador['origenGps']; marca: L.Marker }>();
  private fotograma = 0;
  private observador?: ResizeObserver;
  private encuadrado = false;
  private focoAnterior: string | number | null = null;

  constructor() {
    afterNextRender(() => {
      this.mapa = L.map(this.lienzo().nativeElement, { scrollWheelZoom: false }).setView([36.7213, -4.4214], 12);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; colaboradores de OpenStreetMap',
      }).addTo(this.mapa);
      this.capa.addTo(this.mapa);
      this.directo.addTo(this.mapa);
      // Leaflet no se entera si su caja cambia de tamaño (al cargar datos, al girar el móvil)
      this.observador = new ResizeObserver(() => {
        this.mapa?.invalidateSize();
        if (this.globo?.isOpen()) return;   // a quien está leyendo una ficha no se le mueve el mapa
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
      if (this.foco() !== this.focoAnterior) {
        this.focoAnterior = this.foco();
        this.encuadrado = false;
        if (this.grupoDelGlobo === undefined || this.grupoDelGlobo !== this.foco()) this.globo?.remove();   // el de la furgoneta que se acaba de tocar se queda
      }
      this.dibujar();
    });
  }

  /** Vuelve a encuadrar todo con los próximos datos (por ejemplo, al buscar otra cosa) y cierra la ficha abierta. */
  encuadrar(): void {
    this.encuadrado = false;
    this.globo?.remove();
  }

  private dibujar(): void {
    if (!this.mapa) return;
    const version = this.versionBase();
    const soloDirecto = this.encuadrado && version !== undefined && this.versionDibujada === version;
    this.versionDibujada = version;
    if (!soloDirecto) this.capa.clearLayers();
    this.directo.clearLayers();
    const foco = this.foco();
    const puntos: L.LatLngExpression[] = [];
    // La ruta elegida, la última: queda encima
    const lineas = [...this.lineas()].sort((a, b) => Number(a.grupo === foco) - Number(b.grupo === foco));
    for (const l of lineas) {
      if (l.puntos.length < 2 || (soloDirecto && !l.huella)) continue;
      const elegida = foco !== null && l.grupo === foco;
      const apagada = foco !== null && !elegida;
      L.polyline(l.puntos, {
        color: l.color ?? VERDE,
        weight: l.huella ? 3 : elegida ? 7 : 5,
        opacity: apagada ? 0.25 : 0.95,
        dashArray: l.huella ? '1 7' : l.discontinua ? '12 10' : undefined,
        interactive: false,
      }).addTo(l.huella ? this.directo : this.capa);
      if (l.grupo !== undefined && !l.huella)   // Una línea invisible más ancha, para acertar con el dedo
        L.polyline(l.puntos, { weight: 24, opacity: 0 }).on('click', () => this.elegirGrupo.emit(l.grupo!)).addTo(this.capa);
      if (!apagada) puntos.push(...l.puntos);
    }
    const etiquetas: L.Point[] = [];
    const anteriores = this.moviles;
    this.moviles = new Map();
    const movimientos: Array<(t: number) => void> = [];
    const animar = !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    cancelAnimationFrame(this.fotograma);
    for (const m of this.marcadores()) {
      if (soloDirecto && m.tipo !== 'furgoneta') continue;
      const tipo = m.id === this.seleccionado() && (m.tipo ?? 'normal') === 'normal' ? 'destacado' : (m.tipo ?? 'normal');
      const apagada = foco !== null && m.grupo !== undefined && m.grupo !== foco;
      let bajada = 0;
      if (m.etiqueta) {
        const sitio = this.mapa.latLngToContainerPoint([m.lat, m.lng]);
        bajada = etiquetas.filter((e) => Math.abs(e.x - sitio.x) < 130 && Math.abs(e.y - sitio.y) < 30).length * 24;
        etiquetas.push(sitio);
      }
      const marca = L.marker([m.lat, m.lng], {
        icon: icono({ tipo, color: m.color ?? VERDE, rumbo: m.rumbo, alerta: m.alerta, etiqueta: m.etiqueta, bajada }),
        title: m.titulo, alt: m.titulo, keyboard: true, opacity: apagada ? 0.35 : 1,
        zIndexOffset: MEDIDAS[tipo].capa + (foco !== null && m.grupo === foco ? 100 : 0),
      }).on('click', () => {
        if (m.ficha) this.abrirFicha(m);
        if (!m.ficha || m.tipo === 'furgoneta') this.elegir.emit(m.id);
      });
      if (!m.ficha) marca.bindTooltip(Object.assign(document.createElement('span'), { textContent: m.titulo }));   // un texto suelto, Leaflet lo toma por HTML
      if (m.origenGps) {
        this.moviles.set(m.id, { origen: m.origenGps, marca });
        const anterior = anteriores.get(m.id);
        const a = anterior?.origen === m.origenGps ? anterior.marca.getLatLng() : undefined;
        const b = marca.getLatLng();
        // Solo interpolar muestras cercanas. Un reinicio o un corte no dibuja un viaje ficticio.
        if (animar && a && !a.equals(b) && a.distanceTo(b) < (m.origenGps === 'real' ? 100 : 400)) {
          marca.setLatLng(a);
          movimientos.push(t => marca.setLatLng([a.lat + (b.lat - a.lat) * t, a.lng + (b.lng - a.lng) * t]));
        }
      }
      marca.addTo(tipo === 'furgoneta' ? this.directo : this.capa);
      if (!apagada && !m.fuera && (foco === null || m.grupo === foco)) puntos.push([m.lat, m.lng]);
    }
    if (movimientos.length) {
      const inicio = performance.now();
      const mover = (ahora: number) => {
        const t = Math.max(0, Math.min(1, (ahora - inicio) / 500));
        for (const paso of movimientos) paso(t);
        if (t < 1) this.fotograma = requestAnimationFrame(mover);
      };
      this.fotograma = requestAnimationFrame(mover);
    }
    if (this.encuadrado || puntos.length === 0) return;
    this.encuadrado = true;
    if (puntos.length === 1) this.mapa.setView(puntos[0], 15);
    // Más margen por arriba, para que quepan enteras las chinchetas
    else this.mapa.fitBounds(L.latLngBounds(puntos), { paddingTopLeft: [32, 56], paddingBottomRight: [32, 32], maxZoom: 16 });
  }

  /** La ficha de la marca tocada. Si hay más en el mismo sitio, se va pasando de una a otra. */
  private abrirFicha(tocada: Marcador): void {
    const sitio = this.punto(tocada);
    const foco = this.foco();
    const juntas = this.marcadores()
      .filter((m) => m.ficha && m.id !== tocada.id && (foco === null || m.grupo === undefined || m.grupo === foco))
      .map((m) => ({ m, lejos: this.punto(m).distanceTo(sitio) }))
      .filter((x) => x.lejos <= RADIO_TOQUE)
      .sort((a, b) => a.lejos - b.lejos)
      .map((x) => x.m);
    this.mostrarFicha([tocada, ...juntas], 0);
  }

  private punto(m: Marcador): L.Point {
    return this.mapa!.latLngToContainerPoint([m.lat, m.lng]);
  }

  private mostrarFicha(marcas: Marcador[], n: number): void {
    const m = marcas[n];
    const ficha = m.ficha!;
    // Con textContent: los datos vienen de fuera y no se interpretan como HTML
    const crear = (etiqueta: string, clase = '', texto = '') => {
      const e = document.createElement(etiqueta);
      e.className = clase;
      e.textContent = texto;
      return e;
    };
    const boton = (texto: string, hacer: () => void) => {
      const b = crear('button', 'boton', texto) as HTMLButtonElement;
      b.type = 'button';
      b.addEventListener('click', hacer);
      return b;
    };
    const caja = crear('div', 'ficha');
    const titulo = crear('p', 'ficha__titulo');
    const color = crear('span', 'ficha__punto');
    color.style.background = m.color ?? VERDE;
    titulo.append(color, crear('strong', '', ficha.titulo));
    caja.append(titulo, ...ficha.lineas.filter((l) => !!l).map((l) => crear('p', '', l!)));
    const acciones = crear('div', 'ficha__acciones');
    if (ficha.enlace) {
      const a = crear('a', 'boton', ficha.enlace.texto) as HTMLAnchorElement;
      a.href = ficha.enlace.url;
      if (!ficha.enlace.url.startsWith('tel:')) a.target = '_blank';
      a.rel = 'noopener';
      acciones.append(a);
    }
    if (marcas.length > 1)
      acciones.append(boton(t('mapa.siguiente', { n: n + 1, total: marcas.length }), () => this.mostrarFicha(marcas, (n + 1) % marcas.length)));
    acciones.append(boton(t('mapa.cerrar'), () => this.globo?.remove()));
    caja.append(acciones);
    L.DomEvent.disableClickPropagation(caja);

    // Suelto en el mapa, no atado a la marca: así no se cierra cada vez que se refrescan las posiciones
    this.globo?.remove();
    this.grupoDelGlobo = m.grupo;
    this.globo = L.popup({ offset: [0, 8 - MEDIDAS[m.tipo ?? 'normal'].alto], closeButton: false, minWidth: 220, maxWidth: 280,
      autoPanPaddingTopLeft: [52, 12], autoPanPaddingBottomRight: [12, 12] })   // a la izquierda están los botones de acercar
      .setLatLng([m.lat, m.lng]).setContent(caja).openOn(this.mapa!);
  }

  ngOnDestroy(): void {
    cancelAnimationFrame(this.fotograma);
    this.observador?.disconnect();
    this.mapa?.remove();
  }
}
