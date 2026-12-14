import { Injectable, computed, signal } from '@angular/core';
import { LineaPedida } from './modelos';

const CLAVE = 'amason.carrito';
export const CANTIDAD_MAXIMA = 999;

/** Carrito guardado en el navegador: funciona sin iniciar sesión. Solo guarda qué y cuánto; los precios los pone la API. */
@Injectable({ providedIn: 'root' })
export class CarritoServicio {
  private readonly guardadas = signal<LineaPedida[]>(leerGuardado());
  readonly lineas = this.guardadas.asReadonly();
  readonly unidades = computed(() => this.lineas().reduce((suma, l) => suma + l.cantidad, 0));

  cantidadDe(idProducto: number): number {
    return this.lineas().find((l) => l.idProducto === idProducto)?.cantidad ?? 0;
  }

  /** Deja el producto con esa cantidad (lo añade si no estaba). */
  poner(idProducto: number, cantidad: number): void {
    const valida = Math.min(Math.max(Math.trunc(cantidad) || 1, 1), CANTIDAD_MAXIMA);
    this.guardar(
      this.cantidadDe(idProducto)
        ? this.lineas().map((l) => (l.idProducto === idProducto ? { idProducto, cantidad: valida } : l))
        : [...this.lineas(), { idProducto, cantidad: valida }],
    );
  }

  quitar(idProducto: number): void {
    this.guardar(this.lineas().filter((l) => l.idProducto !== idProducto));
  }

  vaciar(): void {
    this.guardar([]);
  }

  private guardar(lineas: LineaPedida[]): void {
    this.guardadas.set(lineas);
    localStorage.setItem(CLAVE, JSON.stringify(lineas));
  }
}

function leerGuardado(): LineaPedida[] {
  try {
    const datos: unknown = JSON.parse(localStorage.getItem(CLAVE) ?? '[]');
    return Array.isArray(datos)
      ? datos.filter((l) => Number.isInteger(l?.idProducto) && Number.isInteger(l?.cantidad) && l.cantidad > 0)
      : [];
  } catch {
    return [];
  }
}
