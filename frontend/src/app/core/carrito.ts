import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { CarritoVista, TipoEntrega } from './modelos';
import { SesionServicio } from './sesion';

interface LineaLocal {
  idProducto: number;
  cantidad: number;
  seleccionado: boolean;
}

const CLAVE = 'amason.carrito';
export const MAXIMO_POR_LINEA = 99;

/**
 * Carrito. Sin sesión (o sin ser cliente) se guarda en el navegador y la API solo lo calcula;
 * un cliente con sesión lo tiene en la base de datos. Al iniciar sesión, lo del navegador se suma a lo guardado.
 * Los precios, el stock y los importes los pone siempre la API.
 */
@Injectable({ providedIn: 'root' })
export class CarritoServicio {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  private readonly local = signal<LineaLocal[]>(leerLocal());

  readonly vista = signal<CarritoVista | null>(null);
  readonly entrega = signal<TipoEntrega>('domicilio');
  readonly esCliente = computed(() => this.sesion.perfil()?.idCliente != null);
  /** Unidades en el carrito, para el contador de la cabecera. */
  readonly articulos = computed(() =>
    this.esCliente() ? (this.vista()?.articulos ?? 0) : this.local().reduce((n, l) => n + l.cantidad, 0),
  );

  constructor() {
    // Al entrar un cliente: lo que llevaba sin sesión pasa a su carrito
    effect(() => {
      if (!this.esCliente()) return;
      untracked(() => void this.fusionar().catch(() => undefined));
    });
  }

  async cargar(): Promise<CarritoVista> {
    const vista = this.esCliente()
      ? await firstValueFrom(this.http.get<CarritoVista>('/api/tienda/carrito', { params: { entrega: this.entrega() } }))
      : await firstValueFrom(this.http.post<CarritoVista>('/api/tienda/carrito/calcular', { lineas: this.local(), entrega: this.entrega() }));
    this.vista.set(vista);
    return vista;
  }

  /** Pone la cantidad de un producto (0 lo quita). Sin sesión, añadir suma a lo que ya había si se pide. */
  async cambiar(idProducto: number, cantidad: number, seleccionado = true): Promise<CarritoVista> {
    cantidad = Math.max(0, Math.min(MAXIMO_POR_LINEA, Math.floor(cantidad)));
    if (this.esCliente()) {
      const params = { entrega: this.entrega() };
      const vista = cantidad === 0
        ? await firstValueFrom(this.http.delete<CarritoVista>(`/api/tienda/carrito/${idProducto}`, { params }))
        : await firstValueFrom(this.http.put<CarritoVista>(`/api/tienda/carrito/${idProducto}`, { cantidad, seleccionado }, { params }));
      this.vista.set(vista);
      return vista;
    }
    // Se cambia en su sitio, para que la línea no salte al final de la lista
    const linea = { idProducto, cantidad, seleccionado };
    const lineas = this.local();
    this.guardarLocal(cantidad === 0 ? lineas.filter((l) => l.idProducto !== idProducto)
      : lineas.some((l) => l.idProducto === idProducto) ? lineas.map((l) => (l.idProducto === idProducto ? linea : l)) : [...lineas, linea]);
    return this.cargar();
  }

  /** Añade unidades a lo que ya hay. */
  async anadir(idProducto: number, cantidad: number): Promise<CarritoVista> {
    const actual = this.esCliente()
      ? (this.vista() ?? (await this.cargar())).lineas.find((l) => l.idProducto === idProducto)?.cantidad ?? 0
      : this.local().find((l) => l.idProducto === idProducto)?.cantidad ?? 0;
    return this.cambiar(idProducto, actual + cantidad);
  }

  /** Tras hacer el pedido la API ya ha quitado lo comprado: se vuelve a pedir el carrito. */
  async recargar(): Promise<void> {
    await this.cargar().catch(() => undefined);
  }

  private async fusionar(): Promise<void> {
    const lineas = this.local();
    if (lineas.length === 0) {
      await this.cargar();
      return;
    }
    this.vista.set(await firstValueFrom(this.http.post<CarritoVista>('/api/tienda/carrito/fusionar', { lineas, entrega: this.entrega() })));
    this.guardarLocal([]);
  }

  private guardarLocal(lineas: LineaLocal[]): void {
    this.local.set(lineas);
    localStorage.setItem(CLAVE, JSON.stringify(lineas));
  }
}

function leerLocal(): LineaLocal[] {
  try {
    const lineas = JSON.parse(localStorage.getItem(CLAVE) ?? '[]') as LineaLocal[];
    return Array.isArray(lineas) ? lineas.filter((l) => Number.isInteger(l.idProducto) && l.cantidad > 0) : [];
  } catch {
    return [];
  }
}
