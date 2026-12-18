import { HttpClient } from '@angular/common/http';
import { Injectable, effect, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from './sesion';

/** Cuántos avisos sin leer tiene el cliente o la empresa, para el número del menú y de su cuenta. */
@Injectable({ providedIn: 'root' })
export class AvisosServicio {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  readonly sinLeer = signal(0);

  constructor() {
    // Al entrar o salir se vuelve a contar
    effect(() => {
      this.sesion.perfil();
      void this.refrescar();
    });
  }

  /** Solo los clientes y las empresas: los empleados tienen sus alertas en la oficina. */
  async refrescar(): Promise<void> {
    if (!this.sesion.perfil()?.idCliente) {
      this.sinLeer.set(0);
      return;
    }
    try {
      this.sinLeer.set((await firstValueFrom(this.http.get<{ total: number }>('/api/avisos/sin-leer'))).total);
    } catch {
      // Sin el número el menú sigue funcionando
    }
  }
}
