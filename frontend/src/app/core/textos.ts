import { HttpClient } from '@angular/common/http';
import { Injectable, Pipe, PipeTransform, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { firstValueFrom } from 'rxjs';

// Una sola copia de los textos para toda la web: así también los usan funciones sueltas (estados, errores)
const textosCargados = signal<Record<string, string>>({});

export type Parametros = Record<string, string | number | null | undefined>;

export const CLAVE_IDIOMA = 'amason.idioma';
export const IDIOMAS = ['es', 'en'] as const;
export type CodigoIdioma = (typeof IDIOMAS)[number];

/**
 * Textos de las pantallas. Están en la base de datos (tabla texto, en español e inglés) y se piden todos
 * de una vez al abrir la web y al cambiar de idioma. La última copia se guarda en el navegador: al abrir se
 * enseña al momento y, si la API tarda o no responde, la web se sigue viendo con textos y no con claves.
 */
@Injectable({ providedIn: 'root' })
export class TextosServicio {
  private readonly http = inject(HttpClient);
  readonly idioma = signal<CodigoIdioma>(idiomaGuardado());

  private reintento?: ReturnType<typeof setTimeout>;

  /** Al abrir: con copia guardada no se espera a la API (se actualiza por detrás). */
  iniciar(): Promise<void> | void {
    const copia = copiaGuardada(this.idioma());
    if (!copia) return this.cargar();
    textosCargados.set(copia);
    void this.cargar();
  }

  async cargar(idioma: CodigoIdioma = this.idioma()): Promise<void> {
    clearTimeout(this.reintento);
    try {
      const textos = await firstValueFrom(this.http.get<Record<string, string>>('/api/textos', { params: { idioma } }));
      textosCargados.set(textos);
      localStorage.setItem(CLAVE_COPIA + idioma, JSON.stringify(textos));
    } catch {
      const copia = copiaGuardada(idioma);
      if (copia) textosCargados.set(copia);
      // Sin textos la web se ve con las claves (mejor eso que no abrir), y se vuelve a pedir cada 5 segundos:
      // en cuanto la API responde, los textos aparecen sin recargar la página
      this.reintento = setTimeout(() => void this.cargar(this.idioma()), 5000);
    }
    this.idioma.set(idioma);
    localStorage.setItem(CLAVE_IDIOMA, idioma);
    document.documentElement.lang = idioma;
  }
}

/** El texto de una clave en el idioma elegido, con sus marcadores {nombre} rellenos. */
export function t(clave: string, parametros?: Parametros): string {
  const texto = textosCargados()[clave] ?? clave;
  return parametros ? rellenar(texto, parametros) : texto;
}

export function rellenar(texto: string, parametros: Parametros): string {
  return texto.replace(/\{(\w+)\}/g, (marca, nombre: string) => (nombre in parametros ? String(parametros[nombre] ?? '') : marca));
}

const CLAVE_COPIA = 'amason.textos.';

function copiaGuardada(idioma: CodigoIdioma): Record<string, string> | null {
  try {
    return JSON.parse(localStorage.getItem(CLAVE_COPIA + idioma) ?? 'null');
  } catch {
    return null;
  }
}

function idiomaGuardado(): CodigoIdioma {
  const guardado = localStorage.getItem(CLAVE_IDIOMA);
  return (IDIOMAS as readonly string[]).includes(guardado ?? '') ? (guardado as CodigoIdioma) : 'es';
}

/** {{ 'inicio.titulo' | t }} o {{ 'producto.quedan' | t: { n: 3 } }}. Impuro: cambia al cambiar de idioma. */
@Pipe({ name: 't', pure: false })
export class T implements PipeTransform {
  transform(clave: string, parametros?: Parametros): string {
    return t(clave, parametros);
  }
}

/** Los títulos de las rutas son claves de texto: se traducen y se les añade el nombre de la tienda. */
@Injectable({ providedIn: 'root' })
export class TituloTraducido extends TitleStrategy {
  private readonly titulo = inject(Title);

  override updateTitle(estado: RouterStateSnapshot): void {
    const clave = this.buildTitle(estado);
    this.titulo.setTitle(clave ? `${t(clave)} · amaSón` : 'amaSón');
  }
}
