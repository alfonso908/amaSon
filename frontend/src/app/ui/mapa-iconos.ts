import * as L from 'leaflet';

/** Un color por ruta, los mismos que en la app móvil. El primero es el verde de marca. */
const COLORES_RUTA = ['#0F3D2E', '#2F6FDB', '#E0673A', '#8E44AD', '#1C9C74', '#C9A100', '#D6336C', '#5F6F68'];
/** Las terminadas, en tonos claros: se distinguen entre sí y de las que están en marcha. */
const COLORES_TERMINADA = ['#8DA0B8', '#D9A48F', '#B79AC8', '#8FBFAE', '#D3BC6A', '#DE9DB5', '#A3A3A3', '#9DB3E0'];

export const VERDE = COLORES_RUTA[0];

/** El color de cada ruta, por su id. */
export function coloresDeRutas(rutas: { id: number; terminada: boolean }[]): Map<number, string> {
  let enMarcha = 0;
  let terminadas = 0;
  return new Map(rutas.map((r) => [
    r.id,
    r.terminada ? COLORES_TERMINADA[terminadas++ % COLORES_TERMINADA.length] : COLORES_RUTA[enMarcha++ % COLORES_RUTA.length],
  ]));
}

/**
 * "destacado" usa el punto lima, igual que el logo. Los demás son los de la app móvil: "furgoneta" (gira con su rumbo
 * y lleva un anillo si está desviada), "parada" (entrega pendiente), "entrega" (hecha a domicilio),
 * "entrega_punto" (dejada en un punto), "punto" de recogida y "almacen".
 */
export type TipoMarcador = 'normal' | 'destacado' | 'furgoneta' | 'parada' | 'entrega' | 'entrega_punto' | 'punto' | 'almacen';

const svg = (ancho: number, alto: number, dibujo: string) =>
  `<svg xmlns="http://www.w3.org/2000/svg" width="${ancho}" height="${alto}" viewBox="0 0 ${ancho} ${alto}" aria-hidden="true">${dibujo}</svg>`;

const chincheta = (color: string, dentro: string) => svg(40, 50,
  '<path d="M20 49 C17 41 2 33 2 19 A18 18 0 0 1 38 19 C38 33 23 41 20 49 Z" fill="#fff" stroke="#0F3D2E" stroke-width="1.5"/>'
  + `<path d="M20 44 C17 38 5 31 5 19 A15 15 0 0 1 35 19 C35 31 23 38 20 44 Z" fill="${color}"/>`
  + `<circle cx="20" cy="19" r="11.5" fill="#C8F04B" stroke="#fff" stroke-width="1.5"/>${dentro}`);

const DIBUJOS: Record<Exclude<TipoMarcador, 'normal' | 'destacado'>, (color: string, alerta: boolean) => string> = {
  furgoneta: (color, alerta) => svg(56, 56,
    (alerta ? '<circle cx="28" cy="28" r="27" fill="#FF9A76" fill-opacity="0.35"/><circle cx="28" cy="28" r="25" fill="none" stroke="#FF9A76" stroke-width="4"/>' : '')
    + `<rect x="13" y="17" width="30" height="6" rx="3" fill="#fff"/><rect x="14.5" y="18.5" width="27" height="3" rx="1.5" fill="${color}"/>`
    + `<rect x="16" y="6" width="24" height="44" rx="8" fill="#fff"/><rect x="18.5" y="8.5" width="19" height="39" rx="6" fill="${color}"/>`
    + '<path d="M21 19 L22.5 12.5 Q28 10.5 33.5 12.5 L35 19 Q28 17 21 19 Z" fill="#C8F04B"/>'
    + '<rect x="21.5" y="23" width="13" height="20" rx="2" fill="#fff" fill-opacity="0.22"/><rect x="27.3" y="43" width="1.4" height="4.5" fill="#fff"/>'),
  parada: (color) => svg(22, 22, `<circle cx="11" cy="11" r="7.5" fill="#fff" stroke="${color}" stroke-width="4"/>`),
  entrega: (color) => chincheta(color,
    '<polyline points="14.5,19.5 18.5,23.5 25.5,15" fill="none" stroke="#0F3D2E" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/>'),
  entrega_punto: (color) => chincheta(color,
    '<path d="M13.5 17.5 L15 13 L25 13 L26.5 17.5 Z M14.5 18.5 L25.5 18.5 L25.5 25.5 L14.5 25.5 Z" fill="#0F3D2E"/><rect x="18" y="20.5" width="4" height="5" fill="#C8F04B"/>'),
  punto: () => svg(36, 36,
    '<rect x="1" y="1" width="34" height="34" rx="9" fill="#0F3D2E"/><rect x="3" y="3" width="30" height="30" rx="7.5" fill="#C8F04B"/>'
    + '<path d="M8 16 L10.5 9 L25.5 9 L28 16 Z M10 18 L26 18 L26 27 L10 27 Z" fill="#0F3D2E"/><rect x="15.5" y="20.5" width="5" height="6.5" fill="#C8F04B"/>'),
  almacen: () => svg(36, 36,
    '<rect x="1" y="1" width="34" height="34" rx="9" fill="#fff"/><rect x="3" y="3" width="30" height="30" rx="8" fill="#0F3D2E"/>'
    + '<path d="M10 17 L18 10 L26 17 L26 26 L10 26 Z" fill="#C8F04B"/><rect x="15.5" y="20" width="5" height="6" fill="#0F3D2E"/>'),
};

/** Tamaño, punto del dibujo que cae en el sitio y cuánto sube la ficha para no tapar la marca. */
export const MEDIDAS: Record<TipoMarcador, { lado: [number, number]; ancla: [number, number]; alto: number; capa: number }> = {
  normal: { lado: [20, 20], ancla: [10, 10], alto: 12, capa: 500 },
  destacado: { lado: [26, 26], ancla: [13, 13], alto: 15, capa: 500 },
  furgoneta: { lado: [56, 56], ancla: [28, 28], alto: 28, capa: 2000 },
  parada: { lado: [22, 22], ancla: [11, 11], alto: 12, capa: 0 },
  entrega: { lado: [40, 50], ancla: [20, 49], alto: 50, capa: 1000 },
  entrega_punto: { lado: [40, 50], ancla: [20, 49], alto: 50, capa: 1000 },
  punto: { lado: [36, 36], ancla: [18, 18], alto: 20, capa: 500 },
  almacen: { lado: [36, 36], ancla: [18, 18], alto: 20, capa: 600 },
};

export interface AspectoMarcador {
  tipo: TipoMarcador;
  color: string;
  /** Solo la furgoneta: hacia dónde va, en grados desde el norte. */
  rumbo?: number;
  alerta?: boolean;
  /** Texto fijo debajo de la marca, que no gira con ella. */
  etiqueta?: string;
  /** Cuánto baja la etiqueta, para que se lean las de dos furgonetas juntas. */
  bajada?: number;
}

export function icono(a: AspectoMarcador): L.DivIcon {
  const { lado, ancla } = MEDIDAS[a.tipo];
  if (a.tipo === 'normal' || a.tipo === 'destacado')
    return L.divIcon({ className: `mapa-marcador mapa-marcador--${a.tipo}`, iconSize: lado, iconAnchor: ancla });

  const caja = document.createElement('div');
  const dibujo = document.createElement('div');
  dibujo.className = 'mapa-icono__dibujo';
  dibujo.innerHTML = DIBUJOS[a.tipo](a.color, !!a.alerta);   // solo formas fijas y colores de las listas de arriba
  if (a.rumbo) dibujo.style.transform = `rotate(${a.rumbo}deg)`;
  caja.append(dibujo);
  if (a.etiqueta) {
    const etiqueta = document.createElement('span');
    etiqueta.className = 'mapa-icono__etiqueta';
    etiqueta.textContent = a.etiqueta;
    etiqueta.style.borderColor = a.color;
    etiqueta.style.top = `${lado[1] + (a.bajada ?? 0)}px`;
    caja.append(etiqueta);
  }
  return L.divIcon({ className: 'mapa-icono', html: caja, iconSize: lado, iconAnchor: ancla });
}

/** Hacia dónde va, con las últimas posiciones: desde la última que está a más de unos 10 metros. */
export function rumboDe(posiciones: { latitud: number; longitud: number }[]): number {
  const fin = posiciones.at(-1);
  if (!fin) return 0;
  const aMetros = Math.cos((fin.latitud * Math.PI) / 180);
  for (let i = posiciones.length - 2; i >= 0; i--) {
    const x = (fin.longitud - posiciones[i].longitud) * aMetros * 111_320;
    const y = (fin.latitud - posiciones[i].latitud) * 111_320;
    if (Math.hypot(x, y) > 10) return Math.round(((Math.atan2(x, y) * 180) / Math.PI + 360) % 360);
  }
  return 0;
}
