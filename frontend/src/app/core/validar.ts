import { ValidatorFn } from '@angular/forms';
import { t } from './textos';

/**
 * Reglas de los formularios: cada una mira un valor y devuelve qué le falla, ya con su texto, o null. Son las mismas
 * que aplica la API, que es quien decide; aquí sirven para avisar en el campo antes de enviar.
 */
export type Regla = (valor: unknown) => string | null;

const texto = (v: unknown) => (v === null || v === undefined ? '' : String(v).trim());
const LETRAS_DNI = 'TRWAGMYFPDXBNJZSQVHLCKE';

/** Lo primero que falla, o null. Un campo vacío solo falla si es obligatorio. */
export function revisar(valor: unknown, ...reglas: Regla[]): string | null {
  for (const r of reglas) {
    if (!texto(valor) && r !== obligatorio) continue;
    const fallo = r(valor);
    if (fallo) return fallo;
  }
  return null;
}

/** Las mismas reglas para un formulario reactivo (app-campo enseña el mensaje). */
export function validador(...reglas: Regla[]): ValidatorFn {
  return (c) => {
    const mensaje = revisar(c.value, ...reglas);
    return mensaje ? { mensaje } : null;
  };
}

export const obligatorio: Regla = (v) => (texto(v) ? null : t('comun.campo.obligatorio'));

export const maximo = (n: number): Regla => (v) => (texto(v).length > n ? t('comun.campo.maximo', { n }) : null);

export const correo: Regla = (v) => (/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(texto(v)) && texto(v).length <= 150 ? null : t('comun.campo.email'));

/** De 9 a 15 cifras, con prefijo si lo lleva. */
export const telefono: Regla = (v) => {
  const x = texto(v);
  const cifras = x.replace(/\D/g, '').length;
  return /^\+?[0-9 ().-]+$/.test(x) && x.length <= 20 && cifras >= 9 && cifras <= 15 ? null : t('validar.telefono');
};

/** Cinco cifras que empiezan por una provincia (01 a 52). */
export const codigoPostal: Regla = (v) => (/^(0[1-9]|[1-4]\d|5[0-2])\d{3}$/.test(texto(v)) ? null : t('validar.codigo_postal'));

/** DNI o NIE con su letra bien calculada. */
export function esDniONie(v: string): boolean {
  const x = v.trim().toUpperCase();
  if (!/^([0-9]{8}|[XYZ][0-9]{7})[A-Z]$/.test(x)) return false;
  const numero = Number('XYZ'.includes(x[0]) ? 'XYZ'.indexOf(x[0]) + x.slice(1, 8) : x.slice(0, 8));
  return LETRAS_DNI[numero % 23] === x[8];
}

/** IBAN con sus cifras de control (resto 1 al dividir entre 97); los españoles, de 24 caracteres. */
export const iban: Regla = (v) => {
  const x = texto(v).replace(/ /g, '').toUpperCase();
  const bien = /^[A-Z]{2}\d{2}[A-Z0-9]{11,30}$/.test(x) && (!x.startsWith('ES') || x.length === 24)
    && [...x.slice(4) + x.slice(0, 4)].reduce((r, c) => Number(`${r}${parseInt(c, 36)}`) % 97, 0) === 1;
  return bien ? null : t('validar.iban');
};

export const dni: Regla = (v) => (esDniONie(texto(v)) ? null : t('validar.dni'));

/** Solo la forma: el carácter de control no se calcula porque los CIF de prueba del grupo no lo llevan bien. */
export const cif: Regla = (v) => (/^[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J]$/.test(texto(v).toUpperCase()) ? null : t('validar.cif'));

/** Al menos 8 caracteres, con letras y números. */
export const password: Regla = (v) => {
  const x = v === null || v === undefined ? '' : String(v);
  if (x.length < 8) return t('comun.campo.minimo', { n: 8 });
  return /\p{L}/u.test(x) && /\d/.test(x) ? null : t('acceso.password.letras_numeros');
};

export interface LimitesNumero {
  min?: number;
  max?: number;
  /** Cuántos decimales se admiten; 0 (lo normal) es un número entero. */
  decimales?: number;
}

export const numero = ({ min, max, decimales = 0 }: LimitesNumero = {}): Regla => (v) => {
  const x = texto(v).replace(',', '.');
  const n = Number(x);
  if (!/^-?\d+(\.\d+)?$/.test(x) || !Number.isFinite(n)) return t('validar.numero');
  if ((x.split('.')[1] ?? '').replace(/0+$/, '').length > decimales) return decimales ? t('validar.decimales', { n: decimales }) : t('validar.entero');
  if (min !== undefined && max !== undefined && (n < min || n > max)) return t('validar.entre', { min: escrito(min), max: escrito(max) });
  if (min !== undefined && n < min) return t('validar.min', { n: escrito(min) });
  return max !== undefined && n > max ? t('validar.max', { n: escrito(max) }) : null;
};

const escrito = (n: number) => new Intl.NumberFormat(document.documentElement.lang || 'es').format(n);

/** Fecha de un input date (aaaa-mm-dd). */
export const fecha = ({ desde, hasta }: { desde?: string; hasta?: string } = {}): Regla => (v) => {
  const x = texto(v);
  if (!/^\d{4}-\d{2}-\d{2}$/.test(x) || Number.isNaN(Date.parse(x))) return t('validar.fecha');
  if (desde && x < desde) return t('validar.fecha_desde', { fecha: fechaEscrita(desde) });
  return hasta && x > hasta ? t('validar.fecha_hasta', { fecha: fechaEscrita(hasta) }) : null;
};

const fechaEscrita = (f: string) => f.split('-').reverse().join('/');

/** El día de hoy (o dentro de unos días) como lo da un input date. */
export function dia(dentroDe = 0): string {
  const d = new Date();
  d.setDate(d.getDate() + dentroDe);
  return d.toLocaleDateString('sv');
}

const DIAS_INFORME = 366;

/** Qué falla en un periodo, campo a campo. Un informe pide las dos fechas, sin días futuros y de un año como mucho. */
export function periodo(desde: string, hasta: string, informe = false): { desde: string | null; hasta: string | null } {
  const reglas = informe ? [obligatorio, fecha({ hasta: dia() })] : [fecha()];
  const e = { desde: revisar(desde, ...reglas), hasta: revisar(hasta, ...reglas) };
  if (e.desde || e.hasta || !desde || !hasta) return e;
  if (hasta < desde) e.hasta = t('validar.periodo_orden');
  else if (informe && (Date.parse(hasta) - Date.parse(desde)) / 86_400_000 > DIAS_INFORME) e.hasta = t('validar.periodo_largo');
  return e;
}

/** La parte de delante de una cuenta nombre@amason.com. */
export const cuentaAmason: Regla = (v) =>
  /^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$/.test(texto(v).toLowerCase().replace(/@amason\.com$/, '')) ? null : t('lista_confianza.alta.e.cuenta');

/** Dirección de una imagen: https o de la propia web. */
export const imagen: Regla = (v) => (/^(https:\/\/|\/)\S+$/.test(texto(v)) ? null : t('validar.imagen'));

/** El código de 4 cifras que tiene quien recibe el paquete. */
export const codigoEntrega: Regla = (v) => (/^\d{4}$/.test(texto(v)) ? null : t('reparto.entrega.falta_codigo'));
