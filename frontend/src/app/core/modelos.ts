/** Tipos de las respuestas de la API (ver backend/AmaSon.Aplicacion). */

export type Nivel = 'leer' | 'editar' | 'total';

export interface PermisoUsuario {
  codigo: string;
  modulo: string;
  nivel: Nivel;
}

export interface Perfil {
  id: number;
  nombre: string;
  apellidos: string | null;
  email: string | null;
  nombreUsuario: string | null;
  rol: string;
  esEmpleado: boolean;
  departamento: string | null;
  estadoPunto: 'pendiente' | 'aprobada' | 'rechazada' | null;
  idCliente: number | null;
  permisos: PermisoUsuario[];
}

export interface Sesion {
  tokenAcceso: string;
  expiraAcceso: string;
  tokenRefresh: string;
  perfil: Perfil;
}

export interface EventoSeguimiento {
  estado: string;
  fecha: string;
  ciudad: string | null;
  latitud: number | null;
  longitud: number | null;
}

export interface PuntoVista {
  id: number;
  nombre: string;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  horario: string | null;
  latitud: number | null;
  longitud: number | null;
}

export interface Seguimiento {
  numeroSeguimiento: string;
  estado: string;
  acceso: 'publico' | 'empleado' | 'empresa' | 'cliente';
  tipoEntrega: 'domicilio' | 'punto_recogida';
  fechaEstimada: string | null;
  fechaEntrega: string | null;
  entregadoEn: string | null;
  ciudadActual: string | null;
  latitud: number | null;
  longitud: number | null;
  codigoRecogida: string | null;
  nombreDestinatario: string | null;
  direccionDestino: string | null;
  punto: PuntoVista | null;
  eventos: EventoSeguimiento[];
}

export interface PaqueteResumen {
  numeroSeguimiento: string;
  estado: string;
  fechaEstimada: string | null;
  fechaEntrega: string | null;
  nombreDestinatario: string;
  idPedido: number | null;
}

export interface PuntoRecogida {
  id: number;
  nombre: string;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  horario: string | null;
  telefono: string | null;
  latitud: number | null;
  longitud: number | null;
  distanciaKm: number | null;
}

export interface ProductoDestacado {
  id: number;
  nombre: string;
  precio: number;
  imagenUrl: string | null;
  disponible: boolean;
  valoracion: number | null;
  vendidos: number;
}

export interface DatosContacto {
  email: string | null;
  telefono: string | null;
  direccion: string | null;
}

export interface Mensaje {
  mensaje: string;
}
