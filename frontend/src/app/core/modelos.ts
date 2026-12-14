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
  /** Falta en las sesiones guardadas antes de que existiera. */
  esEmpresa?: boolean;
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
  horaEstimada: string | null;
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

export interface PosicionMapa {
  latitud: number;
  longitud: number;
  fechaHora: string;
  simulada: boolean;
}

export interface ParadaMapa {
  orden: number;
  numeroSeguimiento: string;
  estado: string;
  empresa: string;
  destinatario: string;
  direccion: string;
  horaEstimada: string | null;
  latitud: number | null;
  longitud: number | null;
}

export interface RutaMapa {
  id: number;
  estado: 'planificada' | 'en_curso' | 'finalizada';
  repartidor: string;
  matricula: string;
  tipoVehiculo: string;
  horaInicio: string | null;
  horaFin: string | null;
  distanciaKm: number | null;
  recorridoPrevisto: [number, number][];
  recorrido: PosicionMapa[];
  ultima: PosicionMapa | null;
  desvioKm: number | null;
  desviada: boolean;
  paradas: ParadaMapa[];
}

export interface VehiculoMapa {
  id: number;
  matricula: string;
  tipo: string;
  estado: string;
  capacidadKg: number;
}

export interface MapaLogistica {
  fecha: string;
  desvioMaxKm: number;
  rutas: RutaMapa[];
  vehiculos: VehiculoMapa[];
}

export interface EstadoSimulador {
  activo: boolean;
  intervaloSeg: number;
  velocidadKmh: number;
  aceleracion: number;
  desvioMaxKm: number;
}

export interface EstadoCorreo {
  email: string | null;
  activa: boolean;
  puedeEscribir: boolean;
  puedeEscribirFuera: boolean;
  sinLeer: number;
  pendientes: number;
  borradores: number;
}

export interface PersonaCorreo {
  nombre: string;
  email: string;
  externo: boolean;
}

export interface AdjuntoCorreo {
  id: number;
  nombre: string;
  tamanoBytes: number;
}

export interface ResumenMensaje {
  id: number;
  carpeta: string;
  de: PersonaCorreo;
  para: PersonaCorreo[];
  asunto: string;
  extracto: string;
  fecha: string;
  leido: boolean;
  adjuntos: number;
  externo: boolean;
}

export interface MensajeCorreo {
  id: number;
  carpeta: string;
  de: PersonaCorreo;
  para: PersonaCorreo[];
  asunto: string;
  cuerpo: string;
  fecha: string;
  externo: boolean;
  parecidoA: string | null;
  adjuntos: AdjuntoCorreo[];
  estadoContacto: string | null;
}

export interface DestinatarioComprobado {
  email: string;
  nombre: string | null;
  tipo: 'pertenece' | 'en_lista' | 'no_pertenece';
  puedeEnviar: boolean;
  motivo: string | null;
  parecidoA: string | null;
  externo: boolean;
}

export interface BorradorGuardado {
  id: number;
  descartados: DestinatarioComprobado[];
}

export interface RetenidoContacto {
  id: number;
  para: string;
  asunto: string;
  cuerpo: string;
  fecha: string;
  adjuntos: number;
}

export interface ContactoExterno {
  id: number;
  email: string;
  nombre: string | null;
  origen: 'correo_recibido' | 'punto_recogida' | 'cliente' | 'manual';
  estado: 'pendiente' | 'aprobado' | 'rechazado' | 'revocado';
  fechaAlta: string;
  revisadoPor: string | null;
  fechaRevision: string | null;
  parecidoA: string | null;
  retenidos: RetenidoContacto[];
}

export interface ProductoTienda {
  id: number;
  nombre: string;
  descripcion: string | null;
  categoria: string | null;
  imagenUrl: string | null;
  precio: number;
  ivaPorcentaje: number;
  stock: number;
  pesoKg: number;
  altoCm: number | null;
  anchoCm: number | null;
  largoCm: number | null;
  fragil: boolean;
}

export interface LineaPedida {
  idProducto: number;
  cantidad: number;
}

export type TipoEntrega = 'domicilio' | 'punto_recogida';

export interface ResumenPedido {
  lineas: { idProducto: number; nombre: string; cantidad: number; precioUnitario: number; importe: number }[];
  subtotal: number;
  costeEnvio: number;
  impuestos: number;
  total: number;
}

export interface DatosEnvio {
  nombre: string;
  telefono: string | null;
  direccion: string | null;
  ciudad: string | null;
  codigoPostal: string | null;
}

export interface PedidoCreado {
  idPedido: number;
  numeroSeguimiento: string;
  total: number;
  fechaEstimada: string;
}

export interface ClienteEncontrado {
  id: number;
  nombre: string;
  nifCif: string;
  email: string;
  telefono: string | null;
}

export interface ReferenciaCliente {
  idPedido: number | null;
  idPaquete: number | null;
  numeroSeguimiento: string | null;
  fecha: string | null;
}

export interface DepartamentoOpcion {
  id: number;
  nombre: string;
}

export interface Reclamacion {
  id: number;
  numero: string;
  fecha: string;
  fechaLimite: string | null;
  idCliente: number;
  cliente: string;
  nifCif: string;
  canal: string;
  motivo: string;
  asunto: string;
  descripcion: string;
  prioridad: string;
  estado: string;
  departamento: string;
  idPedido: number | null;
  numeroSeguimiento: string | null;
  registradoPor: string | null;
  tieneDocumento: boolean;
}
