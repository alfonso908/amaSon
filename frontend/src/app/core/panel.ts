import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Params } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from './errores';
import { SesionServicio } from './sesion';
import { t } from './textos';

export interface AlertaVista {
  id: number;
  tipo: string;
  mensaje: string;
  claveTexto: string | null;
  parametros: string | null;
  fecha: string;
  leida: boolean;
  departamento: string | null;
  paquete: string | null;
}

/** El aviso en el idioma de quien lo lee si su clave tiene texto; si no, el que guardó la base de datos. */
export function textoAlerta(a: AlertaVista): string {
  if (!a.claveTexto) return a.mensaje;
  let parametros: Record<string, string | number> = {};
  try {
    parametros = a.parametros ? JSON.parse(a.parametros) : {};
  } catch {
    return a.mensaje;
  }
  const texto = t(a.claveTexto, parametros);
  return texto === a.claveTexto ? a.mensaje : texto;
}

/** Lo que devuelve /api/admin/panel: la API manda null en lo que el usuario no puede ver. */
export interface PanelDia {
  pedidosPorRevisar: number | null;
  pedidosSinAlbaran: number | null;
  albaranesPorFacturar: number | null;
  correosSinLeer: number | null;
  facturasSinPagar: number | null;
  facturasVencidas: number | null;
  reclamacionesAbiertas: number | null;
  solicitudes: { clave: string; n: number }[] | null;
  contactosPendientes: number | null;
  productosStockBajo: number | null;
  alertasSinLeer: number;
  ultimasAlertas: AlertaVista[];
  empresasPorAprobar: number | null;
}

/** Una tarea del día: una cifra que lleva a la pantalla donde se resuelve. */
export interface Cifra {
  n: number;
  texto: string;
  ruta: string;
  filtro: Params;
  /** Si hay algo, conviene mirarlo hoy. */
  aviso: boolean;
}

/** Las tareas del día que puede ver el usuario, en el orden del panel. */
export function cifrasDe(p: PanelDia): Cifra[] {
  const solicitudes = p.solicitudes?.reduce((total, s) => total + s.n, 0) ?? null;
  const todas: (Omit<Cifra, 'n'> & { n: number | null })[] = [
    { n: p.pedidosPorRevisar, texto: 'admin.panel.pedidos_revisar', ruta: '/admin/pedidos', filtro: { estado: 'pendiente' }, aviso: true },
    { n: p.pedidosSinAlbaran, texto: 'admin.panel.sin_albaran', ruta: '/admin/pedidos', filtro: { estado: 'en_curso' }, aviso: false },
    { n: p.albaranesPorFacturar, texto: 'admin.panel.por_facturar', ruta: '/admin/albaranes', filtro: { pendientes: 'facturar' }, aviso: true },
    { n: p.facturasSinPagar, texto: 'admin.panel.facturas_sin_pagar', ruta: '/admin/facturas', filtro: { estado: 'sin_pagar' }, aviso: false },
    { n: p.facturasVencidas, texto: 'admin.panel.facturas_vencidas', ruta: '/admin/facturas', filtro: { estado: 'vencida' }, aviso: true },
    { n: p.correosSinLeer, texto: 'admin.panel.correos', ruta: '/correo/entrada', filtro: {}, aviso: false },
    { n: p.contactosPendientes, texto: 'admin.panel.contactos', ruta: '/lista-confianza', filtro: {}, aviso: true },
    { n: p.empresasPorAprobar, texto: 'admin.panel.empresas', ruta: '/admin/vendedores', filtro: {}, aviso: true },
    { n: p.productosStockBajo, texto: 'admin.panel.stock_bajo', ruta: '/admin/productos', filtro: { estado: 'stock_bajo' }, aviso: true },
    { n: p.reclamacionesAbiertas, texto: 'admin.panel.reclamaciones', ruta: '/reclamaciones', filtro: {}, aviso: true },
    { n: solicitudes, texto: 'admin.panel.solicitudes', ruta: '/admin/solicitudes', filtro: {}, aviso: true },
  ];
  return todas.filter((c): c is Cifra => c.n !== null);
}

/**
 * El panel del día, pedido una vez y compartido: lo usan la barra superior (alertas y correos sin leer),
 * el inicio y los resúmenes de cada categoría. Solo se pide con el permiso «panel».
 */
@Injectable({ providedIn: 'root' })
export class PanelServicio {
  private readonly http = inject(HttpClient);
  private readonly sesion = inject(SesionServicio);
  readonly datos = signal<PanelDia | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  private ultimaCarga = 0;
  /** De quién son los datos: si entra otra persona en el mismo navegador, no se le enseñan los del anterior. */
  private deQuien: number | null = null;
  private enCurso: Promise<void> | null = null;

  /** Vuelve a pedirlo. Con reciente, no lo pide si se cargó hace menos de 30 segundos (al cambiar de pantalla). */
  cargar(reciente = false): Promise<void> {
    const usuario = this.sesion.perfil()?.id ?? null;
    if (usuario !== this.deQuien) {
      this.datos.set(null);
      this.deQuien = usuario;
    }
    if (!this.sesion.tienePermiso('panel')) {
      this.datos.set(null);
      return Promise.resolve();
    }
    if (this.enCurso) return this.enCurso;
    if (reciente && this.datos() && Date.now() - this.ultimaCarga < 30_000) return Promise.resolve();
    this.enCurso = this.pedir(usuario).finally(() => (this.enCurso = null));
    return this.enCurso;
  }

  private async pedir(usuario: number | null): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const datos = await firstValueFrom(this.http.get<PanelDia>('/api/admin/panel'));
      if (usuario !== this.deQuien) return;
      this.datos.set(datos);
      this.ultimaCarga = Date.now();
    } catch (e) {
      this.error.set(mensajeDeError(e, t('admin.error.cargar')));
    } finally {
      this.cargando.set(false);
    }
  }
}
