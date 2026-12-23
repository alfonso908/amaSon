import { PaginaDe } from '../app/paginas/admin/comun';

export type Situacion = 'por_confirmar' | 'sin_ruta' | 'preparado' | 'en_calle' | 'en_punto' | 'entregado' | 'devuelto' | 'cancelado' | 'sin_pagar';
export type Paso = 'confirmar' | 'ruta' | 'cargar' | 'salir' | 'entregar' | 'dejar' | 'terminar';

export interface RutaDeEnvio {
  id: number;
  estado: string;
  fecha: string;
  idRepartidor: number;
  repartidor: string;
  telefono: string | null;
  matricula: string;
}

export interface EnvioLogistica {
  id: number;
  numero: string;
  tipo: 'compra' | 'envio' | 'empresa';
  situacion: Situacion;
  estado: string;
  idPedido: number | null;
  fecha: string | null;
  empresa: string;
  destinatario: string;
  telefono: string | null;
  direccion: string;
  tipoEntrega: string;
  punto: string | null;
  telefonoPunto: string | null;
  origen: string | null;
  fechaRecogida: string | null;
  franja: string | null;
  pesoKg: number;
  ruta: RutaDeEnvio | null;
  incidencias: number;
}

export interface EnviosPagina {
  lista: PaginaDe<EnvioLogistica>;
  conteo: Partial<Record<Situacion, number>>;
}

export interface EnvioDetalle {
  envio: EnvioLogistica;
  siguiente: Paso | null;
  cliente: string | null;
  lineas: { producto: string; cantidad: number }[];
  eventos: { estado: string; fecha: string; quien: string | null }[];
  incidencias: { id: number; fecha: string; tipo: string; descripcion: string | null; tieneFoto: boolean; quien: string | null }[];
}

export interface Repartidor {
  id: number;
  nombre: string;
  apellidos: string | null;
  telefono: string | null;
  dni: string | null;
  cuenta: string;
  nombreUsuario: string | null;
  disponibilidad: string | null;
  ausente: boolean;
  activo: boolean;
  debeCambiarPassword: boolean;
  idRuta: number | null;
  estadoRuta: string | null;
  matricula: string | null;
  avisosSinLeer: number;
}

export interface Parada {
  tipo: 'paquete' | 'devolucion' | 'recogida';
  id: number;
  orden: number;
  numero: string;
  estado: string;
  destinatario: string;
  direccion: string;
  horaEstimada: string | null;
}

export interface RutaPlan {
  id: number;
  estado: 'planificada' | 'en_curso' | 'finalizada';
  idRepartidor: number;
  repartidor: string;
  idVehiculo: number;
  matricula: string;
  capacidadKg: number;
  cargaKg: number;
  distanciaKm: number | null;
  paradas: Parada[];
  horaVuelta: string | null;
  fecha: string;
}

export interface Pendiente {
  tipo: 'paquete' | 'devolucion';
  id: number;
  numero: string;
  destinatario: string;
  direccion: string;
  pesoKg: number;
  origen: string | null;
  fechaRecogida: string | null;
  aviso: string | null;
}

export interface Planificacion {
  fecha: string;
  rutas: RutaPlan[];
  sinRuta: Pendiente[];
  repartidores: { id: number; nombre: string; disponibilidad: string | null; ausente: boolean; idRuta: number | null }[];
  vehiculos: { id: number; matricula: string; tipo: string; estado: string; capacidadKg: number; idRuta: number | null }[];
}

/** Hoy en AAAA-MM-DD, en hora local. */
export const hoy = (): string => new Date().toLocaleDateString('sv-SE');
