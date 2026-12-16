/** Ilustraciones del escaparate (public/ilustraciones), por las palabras del nombre. La primera que encaja gana. */
const ILUSTRACIONES: [RegExp, string][] = [
  [/auricular/, 'auriculares'],
  [/altavo/, 'altavoz'],
  [/cargador/, 'cargador'],
  [/bateria/, 'bateria'],
  [/raton/, 'raton'],
  [/teclado/, 'teclado'],
  [/mochila/, 'mochila'],
  [/camiseta/, 'camiseta'],
  [/gorra/, 'gorra'],
  [/boligrafo/, 'boligrafos'],
  [/cuaderno/, 'cuadernos'],
  [/agenda/, 'agenda'],
  [/receta/, 'recetas'],
  [/guia|libro/, 'guia'],
  [/lampara/, 'lampara'],
  [/sarten/, 'sarten'],
  [/toalla/, 'toallas'],
  [/vela/, 'vela'],
  [/botella/, 'botella'],
  [/esterilla/, 'esterilla'],
  [/mancuerna/, 'mancuernas'],
];

/** El dibujo de un producto sin foto. Si no hay uno suyo, una caja de amaSón. */
export function ilustracionDe(nombre: string): string {
  const limpio = nombre.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
  return `/ilustraciones/${ILUSTRACIONES.find(([palabra]) => palabra.test(limpio))?.[1] ?? 'caja'}.svg`;
}
