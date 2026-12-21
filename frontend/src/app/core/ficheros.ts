import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

/** Lo que el navegador enseña sin ejecutar nada. Ni HTML ni SVG: pueden llevar código y un adjunto viene de fuera. */
const SE_VEN: Record<string, string> = {
  pdf: 'application/pdf', png: 'image/png', jpg: 'image/jpeg', jpeg: 'image/jpeg', gif: 'image/gif', webp: 'image/webp',
  txt: 'text/plain;charset=utf-8', csv: 'text/plain;charset=utf-8',
};

function tipo(nombre: string): string | undefined {
  return SE_VEN[nombre.split('.').pop()?.toLowerCase() ?? ''];
}

export function seVe(nombre: string): boolean {
  return tipo(nombre) !== undefined;
}

function bajar(blob: Blob, nombre: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = nombre;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/** Descarga un texto que ya se tiene, sin pedirlo a la API. */
export function bajarTexto(texto: string, nombre: string, tipo: string): void {
  bajar(new Blob([texto], { type: tipo }), nombre);
}

/**
 * Descarga con la sesión puesta: un enlace normal no llevaría el token. Si la API dice que además lo ha guardado en
 * Archivos (o que no ha podido), lo devuelve; si no dice nada, null.
 */
export async function descargar(http: HttpClient, url: string, nombre: string): Promise<boolean | null> {
  const r = await firstValueFrom(http.get(url, { responseType: 'blob', observe: 'response' }));
  bajar(r.body!, nombre);
  const guardado = r.headers.get('X-Guardado');
  return guardado === null ? null : guardado === 'si';
}

/** Lo abre en una pestaña nueva, con el tipo que corresponde a su extensión y no el que diga el fichero. */
export async function verFichero(http: HttpClient, url: string, nombre: string): Promise<void> {
  // Se abre antes de pedirlo: después de esperar, el navegador la bloquearía
  const pestana = window.open('', '_blank');
  try {
    const blob = new Blob([await firstValueFrom(http.get(url, { responseType: 'blob' }))], { type: tipo(nombre) });
    if (!pestana) return bajar(blob, nombre);
    const enlace = URL.createObjectURL(blob);
    pestana.location.href = enlace;
    setTimeout(() => URL.revokeObjectURL(enlace), 60_000);
  } catch (e) {
    pestana?.close();
    throw e;
  }
}
