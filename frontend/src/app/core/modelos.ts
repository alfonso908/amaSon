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
  idioma: string | null;
  /** Falta en las sesiones guardadas antes de que existiera. */
  esEmpresa?: boolean;
}

export interface Sesion {
  tokenAcceso: string;
  expiraAcceso: string;
  tokenRefresh: string;
  perfil: Perfil;
  /** Contraseña provisional: no hay sesión hasta que se ponga una propia en /restablecer. */
  tokenCambioPassword?: string | null;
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
  /** El nombre del punto de recogida, si se entrega en uno. */
  punto: string | null;
  /** Dónde y cuándo se dejó. "aproximada": no se guardó la posición y es la de la parada. */
  entrega: { latitud: number; longitud: number; fechaHora: string; aproximada: boolean } | null;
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
  fecha: string;
  /** De un día anterior y con algo por hacer todavía. */
  atrasada: boolean;
  idRepartidor: number;
  telefono: string | null;
}

export interface PuntoMapa {
  id: number;
  nombre: string;
  direccion: string;
  horario: string | null;
  telefono: string | null;
  latitud: number;
  longitud: number;
  enElPunto: number;
  enCamino: number;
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
  puntos: PuntoMapa[] | null;
  almacen: [number, number] | null;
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
  /** Dirección que ven los de fuera (amason.empresa+etiqueta@gmail.com). */
  direccionExterna?: string | null;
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
  /** El correo al que responde, si se puede ver. */
  respuestaA: number | null;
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
  /** Llegó sin una etiqueta válida: administración elige a quién entregarlo. */
  sinDestinatario?: boolean;
}

export interface TrabajadorCorreo {
  id: number;
  nombre: string;
  email: string;
}

export interface ContactoExterno {
  id: number;
  email: string;
  nombre: string | null;
  origen: 'correo_recibido' | 'punto_recogida' | 'cliente' | 'manual' | 'solicitud_empleado';
  estado: 'pendiente' | 'aprobado' | 'rechazado' | 'revocado';
  fechaAlta: string;
  revisadoPor: string | null;
  fechaRevision: string | null;
  parecidoA: string | null;
  retenidos: RetenidoContacto[];
  /** Quién pidió añadirlo y por qué, si lo pidió un trabajador. */
  solicitadoPor: string | null;
  motivo: string | null;
  /** Rol de la cuenta de amaSón que ya tiene; null si no tiene (para aprobarlo hay que darle uno). */
  rol: string | null;
}

// Tienda

export interface ProductoTienda {
  id: number;
  nombre: string;
  idCategoria: number | null;
  categoria: string | null;
  precio: number;
  ivaPorcentaje: number;
  precioConIva: number;
  imagenUrl: string | null;
  disponibilidad: 'disponible' | 'pocas' | 'agotado';
  quedan: number | null;
  valoracion: number | null;
  resenas: number;
  /** La empresa que lo vende: amaSón u otra del marketplace. */
  idProveedor: number;
  proveedor: string;
}

export interface PaginaProductos {
  total: number;
  pagina: number;
  porPagina: number;
  productos: ProductoTienda[];
  /** El nombre del proveedor por el que se filtra, si se filtra. */
  proveedor: string | null;
}

export interface CategoriaTienda {
  id: number;
  nombre: string;
  productos: number;
  /** Foto de uno de sus productos; null si ninguno tiene. */
  imagenUrl: string | null;
}

export interface ResenaVista {
  autor: string;
  puntuacion: number;
  comentario: string | null;
  fecha: string;
  mia: boolean;
}

export interface FichaProducto {
  producto: ProductoTienda;
  sku: string;
  descripcion: string | null;
  pesoKg: number;
  medidas: string | null;
  fragil: boolean;
  imagenes: { url: string; texto: string | null }[];
  resenas: ResenaVista[];
  similares: ProductoTienda[];
  puedoValorar: boolean;
  /** Costes con IVA. */
  envio: { domicilio: number; puntoRecogida: number; dias: number };
}

export type TipoEntrega = 'domicilio' | 'punto_recogida';

export interface LineaCarritoVista {
  idProducto: number;
  nombre: string;
  imagenUrl: string | null;
  precioConIva: number;
  cantidad: number;
  seleccionado: boolean;
  disponibilidad: string;
  quedan: number | null;
  importeConIva: number;
  aviso: string | null;
}

export interface Importes {
  subtotal: number;
  costeEnvio: number;
  impuestos: number;
  total: number;
}

export interface CarritoVista {
  lineas: LineaCarritoVista[];
  articulos: number;
  entrega: TipoEntrega;
  importes: Importes;
  sePuedeComprar: boolean;
}

export interface DireccionCliente {
  id: number;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  provincia: string | null;
  principal: boolean;
}

export interface OpcionesCompra {
  formasPago: string[];
  direcciones: DireccionCliente[];
  nombre: string;
  telefono: string | null;
}

export interface FormularioRedsys {
  url: string;
  ds_SignatureVersion: string;
  ds_MerchantParameters: string;
  ds_Signature: string;
}

export interface PedidoCreado {
  idPedido: number;
  pago: FormularioRedsys | null;
}

export interface ResultadoPago {
  idPedido: number;
  autorizado: boolean;
  /** El número del envío, si lo pagado es un envío contratado. */
  seguimiento: string | null;
  mensaje: string;
}

export interface PedidoResumen {
  id: number;
  fecha: string;
  tipo: string;
  estado: string;
  formaPago: string;
  total: number;
  articulos: number;
  estadoPago: string;
  puedeCancelar: boolean;
  puedePagar: boolean;
}

export interface DevolucionPedido {
  estado: string;
  fecha: string;
  motivo: string | null;
  /** El punto donde ya lo ha dejado. */
  punto: string | null;
  /** Cuándo lo recogen en casa; sin fecha, lo lleva el cliente a un punto. */
  fechaRecogida: string | null;
  franjaRecogida: string | null;
  reembolso: number | null;
  fechaReembolso: string | null;
  /** Dinero que todavía tiene que ir a recoger, con el código que le piden. */
  efectivo: { importe: number; punto: string | null; codigo: string } | null;
}

export interface PaquetePedido {
  numeroSeguimiento: string;
  estado: string;
  tipoEntrega: TipoEntrega;
  destino: string;
  codigoRecogida: string | null;
  fechaEstimada: string | null;
  devolucion: DevolucionPedido | null;
  /** Por dónde lo recibió, si se puede devolver. Lo recibido en casa se puede recoger allí; todo se puede llevar a un punto. */
  devolver: TipoEntrega | null;
  codigoQr: string | null;
  /** De un envío contratado: qué es, desde dónde sale y cuándo se recoge (sin fecha, lo lleva el cliente). */
  origen: { contenido: string; nombre: string | null; direccion: string; fechaRecogida: string | null; franjaRecogida: string | null } | null;
}

export interface PedidoDetalle {
  resumen: PedidoResumen;
  subtotal: number;
  costeEnvio: number;
  impuestos: number;
  lineas: { idProducto: number; nombre: string; cantidad: number; precioConIva: number; importeConIva: number }[];
  paquetes: PaquetePedido[];
  pagos: { id: number; importe: number; metodo: string; estado: string; numeroPlazo: number | null; fechaPrevista: string | null; fecha: string }[];
  importeAPagar: number | null;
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

// Fase 7: rutas del día y reparto

/** recogida: pasar a por un paquete al almacén de un vendedor o a casa de quien lo envía. */
export type TipoParada = 'paquete' | 'devolucion' | 'recogida';

export interface ParadaPlan {
  tipo: TipoParada;
  id: number;
  orden: number;
  numero: string;
  estado: string;
  tipoEntrega: string;
  destinatario: string;
  direccion: string;
  horaEstimada: string | null;
  pesoKg: number;
  latitud: number | null;
  longitud: number | null;
  /** De una recogida a domicilio: manana o tarde. */
  franja: string | null;
  /** La empresa cliente de la que es el paquete (amaSón u otra). */
  empresa: string | null;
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
  revisadaPor: string | null;
  paradas: ParadaPlan[];
  recorrido: [number, number][];
  /** Lo que se calcula que dura, ida y vuelta al almacén. */
  minutos: number | null;
  /** Hora a la que se calcula que vuelve al almacén (HH:mm:ss). */
  horaVuelta: string | null;
}

export interface PendientePlan {
  tipo: TipoParada;
  id: number;
  numero: string;
  estado: string;
  destinatario: string;
  direccion: string;
  pesoKg: number;
  /** Dónde hay que recogerlo, si no está en el almacén de amaSón. */
  origen: string | null;
  fechaRecogida: string | null;
  franja: string | null;
  /** Lo lleva el cliente al almacén. */
  loTrae: boolean;
  /** La empresa cliente de la que es el paquete (amaSón u otra). */
  empresa: string | null;
  /** Por qué no se va a poder repartir así: demasiado_pesado. */
  aviso: MotivoSinRuta | null;
}

/** Una empresa cuyos paquetes reparte logística: amaSón (propia) o una colaboradora. */
export interface EmpresaCliente {
  id: number;
  nombre: string;
  tipo: 'propia' | 'colaboradora';
  activa: boolean;
  porPreparar: number;
  enCamino: number;
  enPunto: number;
  /** En los últimos 30 días. */
  entregados: number;
  incidencias: number;
}

export interface PaqueteEmpresaCliente {
  id: number;
  numero: string;
  estado: string;
  destinatario: string;
  destino: string;
  pesoKg: number;
  fechaEstimada: string | null;
  ruta: number | null;
  /** Hay que pasar a recogerlo antes de entregarlo. */
  recoger: boolean;
}

export interface RepartidorPlan {
  id: number;
  nombre: string;
  disponibilidad: string | null;
  ausente: boolean;
  idRuta: number | null;
}

export interface VehiculoPlan {
  id: number;
  matricula: string;
  tipo: string;
  estado: string;
  capacidadKg: number;
  kilometros: number;
  idRuta: number | null;
  motivoTaller: string | null;
}

export interface Planificacion {
  fecha: string;
  almacen: [number, number] | null;
  rutas: RutaPlan[];
  sinRuta: PendientePlan[];
  repartidores: RepartidorPlan[];
  vehiculos: VehiculoPlan[];
  /** A la que salen las rutas (HH:mm:ss). */
  horaInicio: string;
  /** Lo que puede durar una ruta. */
  jornadaMinutos: number;
}

/** Optimizar: los menos vehículos y km sin pasar de la jornada. Equilibrar: entre todos los repartidores libres. */
export type CriterioReparto = 'optimizar' | 'equilibrar';

export type MotivoSinRuta = 'sin_mapa' | 'demasiado_pesado' | 'sin_sitio' | 'sin_vehiculos';

export interface NoAsignada {
  tipo: TipoParada;
  id: number;
  numero: string;
  pesoKg: number;
  motivo: MotivoSinRuta;
}

export interface ResultadoOrden {
  kmAntes: number;
  kmDespues: number;
}

export interface ResultadoPropuesta {
  rutas: number;
  paradas: number;
  sinSitio: string[];
  sinCoordenadas: string[];
  /** Todo lo que se queda sin ruta, con su motivo. */
  noAsignadas: NoAsignada[] | null;
  distanciaKm: number;
  repartidoresLibres: number;
}

export interface PruebaEntrega {
  id: number;
  numero: string;
  estado: string;
  destinatario: string;
  fechaEntrega: string | null;
  entregadoEn: string | null;
  dniReceptor: string | null;
  tieneFirma: boolean;
  repartidor: string | null;
  eventos: { fecha: string; estado: string; origen: string; quien: string | null }[];
  incidencias: { id: number; fecha: string; tipo: string; descripcion: string | null; tieneFoto: boolean; quien: string | null }[];
}

export interface ParadaReparto {
  tipo: TipoParada;
  id: number;
  orden: number;
  numero: string;
  estado: string;
  tipoEntrega: string;
  destinatario: string;
  direccion: string;
  telefono: string | null;
  punto: string | null;
  horaEstimada: string | null;
  latitud: number | null;
  longitud: number | null;
  /** De una recogida a domicilio: manana o tarde. */
  franja: string | null;
}

export interface AvisoReparto {
  id: number;
  claveTexto: string | null;
  parametros: string | null;
  mensaje: string;
  numero: string | null;
  fecha: string;
}

export interface RepartoHoy {
  ruta: {
    id: number;
    fecha: string;
    estado: 'planificada' | 'en_curso' | 'finalizada';
    revisada: boolean;
    matricula: string;
    horaInicio: string | null;
    horaFin: string | null;
    distanciaKm: number | null;
    recorrido: [number, number][];
    paradas: ParadaReparto[];
  } | null;
  avisos: AvisoReparto[];
}

export interface Solicitud {
  id: number;
  etiqueta: string;
  asunto: string;
  mensaje: string;
  fecha: string;
  estado: string;
  respuesta: string | null;
  fechaRespuesta: string | null;
}

// Fase 8: puntos y empresas colaboradoras

export interface ResumenPunto {
  nombre: string;
  porcentajeComision: number | null;
  diasPlazo: number;
  enEspera: { id: number; numero: string; codigoQr: string; destinatario: string; empresa: string; llegada: string | null; dias: number; fueraDePlazo: boolean }[];
  devoluciones: { id: number; numero: string; codigoQr: string; destinatario: string; empresa: string; motivo: string | null; estado: string; fecha: string }[];
  comisiones: { id: number; fecha: string; numero: string; importe: number; pagada: boolean }[];
  comisionPendiente: number;
  comisionPagada: number;
}

export interface FacturasEmpresa {
  modalidad: 'inmediato' | 'acumulado';
  diaCobro: number | null;
  proximoCobro: string | null;
  pendiente: number;
  facturas: { id: number; numero: string; fecha: string; total: number; pagado: number; formaPago: string; vencimiento: string | null; estado: string }[];
  /** La cuenta donde se le cobra, con el IBAN tapado; null si no la ha dado. */
  domiciliacion: { iban: string; desde: string } | null;
}

export interface PuntoAlta {
  id: number;
  nombre: string;
  cif: string;
  email: string;
  telefono: string | null;
  direccion: string;
  ciudad: string;
  codigoPostal: string;
  horario: string | null;
  propio: boolean;
  porcentajeComision: number | null;
  estado: 'pendiente' | 'aprobada' | 'rechazada';
  activo: boolean;
  fechaSolicitud: string;
  fechaAprobacion: string | null;
  aprobadoPor: string | null;
  enMapa: boolean;
  /** Lo que ofrece. El código vuelve a empezar en cada punto. */
  servicios: { codigo: number; nombre: string; descripcion: string | null }[];
  entregados: number;
  recogidos: number;
}
