import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { FormControl, Validators } from '@angular/forms';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from './core/sesion';
import { conCategoria, conPermiso, conRol } from './core/guards';
import { categoriasVisibles, ubicar } from './core/secciones';
import { interceptorSesion } from './core/interceptor';
import { interceptorCache } from './core/cache';
import { mensajeDeError } from './core/errores';
import { Perfil, Sesion } from './core/modelos';
import { mensajeError } from './ui/campo';
import { textoEstado } from './ui/etiqueta-estado';
import { BarraFases } from './ui/barra-fases';
import { passwordSegura } from './paginas/acceso/recuperar';
import { Registro } from './paginas/acceso/registro';
import { CarritoServicio } from './core/carrito';
import { Cuenta } from './paginas/cuenta';
import { Reclamaciones } from './paginas/reclamaciones';
import { Seguimiento } from './paginas/publico/seguimiento';
import { MisPedidos } from './paginas/tienda/compra';
import { FichaProducto } from './paginas/tienda/tienda';
import { ilustracionDe } from './ui/ilustracion-producto';
import { tamano } from './paginas/correo/correo-comun';
import { Bandeja } from './paginas/correo/bandeja';
import { rellenar, t, TextosServicio } from './core/textos';
import { cif, codigoPostal, correo, dia, dni, fecha, maximo, numero, obligatorio, periodo, revisar, telefono } from './core/validar';
import { CajaNegra, Empleados, Informes, mismoDocumento, reglasAjuste } from './paginas/oficina';
import { Flota } from './paginas/logistica/flota';
import { AltaPuntos } from './paginas/colaboradores';
import { DestinoArchivos } from './paginas/admin/destino-archivos';
import { errorAdjuntos } from './paginas/correo/escribir';
import { errorFotos, Vender } from './paginas/vendedor';
import { Enviar, precioEnvio } from './paginas/enviar';
import { toDataURL } from 'qrcode';
import { crearLector } from './ui/escaner';

/** Los textos de verdad están en database/textos.sql; aquí solo los que usan estas pruebas. */
const TEXTOS: Record<string, string> = {
  'estado.en_preparacion': 'En preparación', 'estado.enviado': 'Enviado', 'estado.en_reparto': 'En reparto',
  'estado.en_punto_recogida': 'En el punto de recogida', 'estado.entregado': 'Entregado', 'estado.pendiente': 'Pendiente',
  'comun.error.accion': 'No se ha podido completar la acción. Inténtalo de nuevo.',
  'comun.error.conexion': 'No hay conexión con el servidor. Comprueba tu conexión e inténtalo de nuevo.',
  'comun.error.inesperado': 'Ha ocurrido un error inesperado. Inténtalo de nuevo más tarde.',
  'comun.campo.este': 'Este campo', 'comun.campo.obligatorio': 'Rellena este campo.', 'comun.campo.minimo': 'Escribe al menos {n} caracteres.',
  'comun.fases': 'Fases del envío: {resumen}', 'comun.fase.hecha': 'hecho', 'comun.fase.pendiente': 'pendiente', 'comun.fase.sin_fecha': 'Pendiente',
  'acceso.password.letras_numeros': 'Usa letras y números.',
};

/** Carga los textos como la web: pidiéndolos a la API. Se quedan para el resto de pruebas. */
async function cargarTextos(idioma: 'es' | 'en' = 'es', textos = TEXTOS): Promise<void> {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const cargando = TestBed.inject(TextosServicio).cargar(idioma);
  TestBed.inject(HttpTestingController).expectOne((r) => r.url === '/api/textos' && r.params.get('idioma') === idioma).flush(textos);
  await cargando;
  TestBed.resetTestingModule();
}

beforeEach(async () => cargarTextos());

const perfil = (cambios: Partial<Perfil> = {}): Perfil => ({
  id: 3, nombre: 'Carlos', apellidos: null, email: null, nombreUsuario: 'carlos', rol: 'ventas', esEmpleado: true,
  departamento: 'Ventas', estadoPunto: null, idCliente: null, permisos: [{ codigo: 'pedidos', modulo: 'ventas', nivel: 'editar' }], idioma: null,
  ...cambios,
});

const sesion = (p: Perfil): Sesion => ({ tokenAcceso: 'acceso-1', expiraAcceso: '', tokenRefresh: 'refresco-1', perfil: p });

function configurar(p: Perfil | null) {
  localStorage.clear();
  if (p) localStorage.setItem('amason.sesion', JSON.stringify(sesion(p)));
  TestBed.configureTestingModule({
    providers: [provideRouter([]), provideHttpClient(withInterceptors([interceptorSesion])), provideHttpClientTesting()],
  });
}

const ejecutar = (guard: ReturnType<typeof conRol>, url = '/x') =>
  TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));

describe('Textos', () => {
  it('rellena los marcadores y, si falta una clave, muestra la clave', () => {
    expect(rellenar('Quedan {n} de {total}', { n: 2 })).toBe('Quedan 2 de {total}');
    expect(t('comun.campo.minimo', { n: 8 })).toBe('Escribe al menos 8 caracteres.');
    expect(t('no.existe')).toBe('no.existe');
  });

  it('al cambiar de idioma se cambian los textos y se recuerda el idioma', async () => {
    await cargarTextos('en', { 'estado.pendiente': 'Pending' });
    expect(textoEstado('pendiente')).toBe('Pending');
    expect(localStorage.getItem('amason.idioma')).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });

  it('cada estado se muestra con su texto', () => {
    expect(textoEstado('en_reparto')).toBe('En reparto');
    expect(textoEstado('pendiente')).toBe('Pendiente');
    expect(textoEstado('algo_nuevo')).toBe('algo nuevo');
  });

  it('los errores de validación se explican en español', () => {
    expect(mensajeError(new FormControl('', Validators.required), 'Dirección')).toBe('Rellena este campo.');
    expect(mensajeError(new FormControl('ab', passwordSegura), 'Contraseña')).toBe('Escribe al menos 8 caracteres.');
    expect(mensajeError(new FormControl('solamenteletras', passwordSegura))).toBe('Usa letras y números.');
    expect(new FormControl('Amason2026', passwordSegura).valid).toBeTrue();
  });

  it('los errores de la API muestran su título, nunca un detalle técnico', () => {
    expect(mensajeDeError(new HttpErrorResponse({ status: 409, error: { title: 'Ese correo ya está registrado.' } })))
      .toBe('Ese correo ya está registrado.');
    expect(mensajeDeError(new HttpErrorResponse({ status: 0 }))).toContain('No hay conexión');
    expect(mensajeDeError(new HttpErrorResponse({ status: 500, error: 'stack trace' }))).toContain('error inesperado');
  });
});

describe('Archivos', () => {
  const doc = (nombre: string, extra = {}) => ({ nombre, extension: 'xlsx', eliminado: false, nivel: 'total' as const, ...extra });

  it('un fichero con el mismo nombre y tipo es una versión nueva, también con el «(1)» que pone el navegador', () => {
    const docs = [doc('Tarifas'), doc('Ruta (2)')];
    expect(mismoDocumento(docs, 'tarifas', 'tarifas.XLSX')).toBe(docs[0]);
    expect(mismoDocumento(docs, 'tarifas (1)', 'tarifas (1).xlsx')).toBe(docs[0]);
    expect(mismoDocumento(docs, 'Ruta (2)', 'Ruta (2).xlsx')).toBe(docs[1]);
  });

  it('no pisa uno de otro tipo, eliminado o que solo se puede leer', () => {
    expect(mismoDocumento([doc('Tarifas')], 'Tarifas', 'Tarifas.pdf')).toBeUndefined();
    expect(mismoDocumento([doc('Tarifas', { eliminado: true }), doc('Tarifas', { nivel: 'leer' })], 'Tarifas', 'Tarifas.xlsx')).toBeUndefined();
  });
});

describe('Guards', () => {
  it('sin el permiso, vuelve al inicio del área de empleado diciendo cuál falta', () => {
    configurar(perfil());
    expect(ejecutar(conPermiso('pedidos', 'editar'))).toBeTrue();
    const r = ejecutar(conPermiso('pedidos', 'total')) as UrlTree;
    expect(r.toString()).toBe('/empleado?sinPermiso=pedidos');
  });

  it('sin sesión, manda a iniciar sesión y recuerda a dónde iba', () => {
    configurar(null);
    expect((ejecutar(conRol('cliente'), '/cuenta') as UrlTree).toString()).toBe('/acceso?volver=%2Fcuenta');
  });

  it('un cliente no entra en zonas de otro rol', () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, permisos: [] }));
    expect((ejecutar(conRol('repartidor')) as UrlTree).toString()).toBe('/cuenta');
  });
});

describe('Categorías del área de empleado', () => {
  const de = (...permisos: string[]) => categoriasVisibles((c) => permisos.includes(c));

  it('solo salen las categorías con alguna sección permitida, y en ellas solo esas secciones', () => {
    const categorias = de('pedidos', 'clientes', 'solicitudes');
    expect(categorias.map((c) => c.id)).toEqual(['ventas', 'administracion']);
    expect(categorias[0].secciones.map((s) => s.ruta)).toEqual(['/admin/pedidos', '/admin/clientes']);
    expect(categorias[1].secciones.map((s) => s.ruta)).toEqual(['/admin/solicitudes']);
    expect(de('correo', 'documentos', 'panel')).toEqual([]);
    // Con el permiso de pagos, contabilidad también paga las comisiones de los puntos
    expect(de('pagos')[0].secciones.map((s) => s.ruta)).toEqual(['/admin/pagos', '/admin/comisiones']);
  });

  it('cada pantalla cae en su categoría y su sección, también las fichas y con filtros', () => {
    expect(ubicar('/admin/pedidos/12?estado=pendiente')?.seccion?.ruta).toBe('/admin/pedidos');
    expect(ubicar('/logistica/rutas')?.seccion?.ruta).toBe('/logistica/rutas');
    expect(ubicar('/logistica')?.seccion?.ruta).toBe('/logistica');
    expect(ubicar('/area/compras')).toEqual({ categoria: jasmine.objectContaining({ id: 'compras' }), seccion: null });
    expect(ubicar('/admin')).toBeNull();
    expect(ubicar('/admin/documentos')).toBeNull();
    expect(ubicar('/admin/pedidosx')).toBeNull();
  });

  it('el inicio de un empleado es su panel del día; sin ese permiso, su cuenta', () => {
    configurar(perfil({ permisos: [{ codigo: 'panel', modulo: 'administracion', nivel: 'leer' }] }));
    expect(TestBed.inject(SesionServicio).inicioDe()).toBe('/admin');
    TestBed.resetTestingModule();
    configurar(perfil({ permisos: [] }));
    expect(TestBed.inject(SesionServicio).inicioDe()).toBe('/empleado');
  });

  it('el resumen de una categoría necesita alguna de sus secciones', () => {
    configurar(perfil());
    expect(ejecutar(conCategoria('ventas'))).toBeTrue();
    expect((ejecutar(conCategoria('contabilidad')) as UrlTree).toString()).toBe('/empleado?sinPermiso=albaranes');
  });
});

describe('Interceptor', () => {
  it('añade el token y, si caduca, lo renueva una vez y repite la petición', async () => {
    configurar(perfil());
    const http = TestBed.inject(HttpClient);
    const control = TestBed.inject(HttpTestingController);

    const respuesta = firstValueFrom(http.get<string>('/api/algo'));
    const primera = control.expectOne('/api/algo');
    expect(primera.request.headers.get('Authorization')).toBe('Bearer acceso-1');
    primera.flush(null, { status: 401, statusText: 'Unauthorized' });

    const refresco = control.expectOne('/api/auth/refresh');
    expect(refresco.request.body).toEqual({ tokenRefresh: 'refresco-1' });
    expect(refresco.request.headers.has('Authorization')).toBeFalse();
    refresco.flush({ ...sesion(perfil()), tokenAcceso: 'acceso-2' });

    const segunda = control.expectOne('/api/algo');
    expect(segunda.request.headers.get('Authorization')).toBe('Bearer acceso-2');
    segunda.flush('hecho');
    expect(await respuesta).toBe('hecho');
    expect(TestBed.inject(SesionServicio).tokenAcceso).toBe('acceso-2');
  });

  it('si no se puede renovar, cierra la sesión', async () => {
    configurar(perfil());
    const http = TestBed.inject(HttpClient);
    const control = TestBed.inject(HttpTestingController);

    const respuesta = firstValueFrom(http.get('/api/algo')).catch((e: HttpErrorResponse) => e.status);
    control.expectOne('/api/algo').flush(null, { status: 401, statusText: 'Unauthorized' });
    control.expectOne('/api/auth/refresh').flush({ title: 'Sesión caducada' }, { status: 401, statusText: 'Unauthorized' });

    expect(await respuesta).toBe(401);
    expect(TestBed.inject(SesionServicio).conSesion()).toBeFalse();
    expect(localStorage.getItem('amason.sesion')).toBeNull();
  });

  it('si otra pestaña ya ha gastado el token, sigue con la sesión que ha guardado ella', async () => {
    configurar(perfil());
    const http = TestBed.inject(HttpClient);
    const control = TestBed.inject(HttpTestingController);

    const respuesta = firstValueFrom(http.get<string>('/api/algo'));
    control.expectOne('/api/algo').flush(null, { status: 401, statusText: 'Unauthorized' });
    const refresco = control.expectOne('/api/auth/refresh');
    localStorage.setItem('amason.sesion', JSON.stringify({ ...sesion(perfil()), tokenAcceso: 'acceso-3', tokenRefresh: 'refresco-3' }));
    refresco.flush(null, { status: 401, statusText: 'Unauthorized' });
    await new Promise((r) => setTimeout(r, 600));

    const segunda = control.expectOne('/api/algo');
    expect(segunda.request.headers.get('Authorization')).toBe('Bearer acceso-3');
    segunda.flush('hecho');
    expect(await respuesta).toBe('hecho');
  });
});

describe('BarraFases', () => {
  it('marca como hechas las fases hasta la última alcanzada', () => {
    const f = TestBed.createComponent(BarraFases);
    f.componentRef.setInput('eventos', [
      { estado: 'en_preparacion', fecha: '2026-12-10T09:25:00' },
      { estado: 'enviado', fecha: '2026-12-10T18:00:00', ciudad: 'Madrid' },
    ]);
    f.detectChanges();
    const paradas = [...(f.nativeElement as HTMLElement).querySelectorAll('li')];
    expect(paradas.map((p) => p.classList.contains('hecha'))).toEqual([true, true, false, false]);
    expect(paradas[1].classList).toContain('actual');
    expect(paradas[3].textContent).toContain('Pendiente');
  });
});

describe('BarraFases en un punto de recogida', () => {
  it('añade la fase del punto antes de entregado', () => {
    const f = TestBed.createComponent(BarraFases);
    f.componentRef.setInput('tipoEntrega', 'punto_recogida');
    f.componentRef.setInput('eventos', [
      { estado: 'en_preparacion', fecha: '2026-11-25T19:05:00' },
      { estado: 'en_punto_recogida', fecha: '2026-11-28T11:10:00' },
    ]);
    f.detectChanges();
    const paradas = [...(f.nativeElement as HTMLElement).querySelectorAll('li')];
    expect(paradas.length).toBe(5);
    expect(paradas[3].textContent).toContain('En el punto de recogida');
    expect(paradas[3].classList).toContain('actual');
    expect(paradas[4].classList).not.toContain('hecha');
  });
});

describe('Carrito sin sesión', () => {
  it('se guarda en el navegador, suma al añadir y la API solo calcula los importes', async () => {
    configurar(null);
    const carrito = TestBed.inject(CarritoServicio);
    const control = TestBed.inject(HttpTestingController);
    const vacio = { lineas: [], articulos: 0, entrega: 'domicilio', importes: { subtotal: 0, costeEnvio: 0, impuestos: 0, total: 0 }, sePuedeComprar: false };

    const primero = carrito.anadir(7, 1);
    control.expectOne('/api/tienda/carrito/calcular').flush(vacio);
    await primero;
    const segundo = carrito.anadir(7, 2);
    const calculo = control.expectOne('/api/tienda/carrito/calcular');
    expect(calculo.request.body).toEqual({ lineas: [{ idProducto: 7, cantidad: 3, seleccionado: true }], entrega: 'domicilio' });
    calculo.flush(vacio);
    await segundo;

    expect(carrito.articulos()).toBe(3);
    expect(JSON.parse(localStorage.getItem('amason.carrito')!)).toEqual([{ idProducto: 7, cantidad: 3, seleccionado: true }]);
  });
});

describe('Correo', () => {
  it('muestra el tamaño de los adjuntos en KB o MB', () => {
    expect(tamano(200)).toBe('1 KB');
    expect(tamano(48 * 1024)).toBe('48 KB');
    expect(tamano(1.25 * 1024 * 1024)).toBe('1,3 MB');
  });
});

describe('Envíos de una empresa', () => {
  it('ve todos sus envíos y los filtra por estado y destinatario', async () => {
    const empresa = perfil({ rol: 'cliente', esEmpleado: false, esEmpresa: true, idCliente: 4, permisos: [] });
    configurar(empresa);
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Cuenta);
    const pagina = f.nativeElement as HTMLElement;
    const envio = (numeroSeguimiento: string, estado: string, nombreDestinatario: string) =>
      ({ numeroSeguimiento, estado, nombreDestinatario, fechaEstimada: null, fechaEntrega: null, idPedido: null });
    control.expectOne('/api/auth/yo').flush(empresa);
    control.expectOne('/api/seguimiento/mios').flush([
      envio('AMS000000007', 'en_reparto', 'Carmen Ruiz'), envio('AMS000000008', 'en_reparto', 'Raúl Ortega'), envio('AMS000000006', 'entregado', 'Raúl Ortega'),
    ]);
    await f.whenStable();
    f.detectChanges();
    const numeros = () => [...pagina.querySelectorAll('tbody a')].map((a) => a.textContent);
    expect(numeros().length).toBe(3);
    expect([...pagina.querySelectorAll('option')].map((o) => o.textContent)).toEqual(['cuenta.filtro.todos', 'En reparto (2)', 'Entregado (1)']);

    const estado = pagina.querySelector('select')!;
    estado.value = 'en_reparto';
    estado.dispatchEvent(new Event('change'));
    const buscar = pagina.querySelector<HTMLInputElement>('input[type=search]')!;
    buscar.value = 'raul';
    buscar.dispatchEvent(new Event('input'));
    f.detectChanges();
    expect(numeros()).toEqual(['AMS000000008']);
  });
});

describe('Reclamaciones', () => {
  it('se elige al cliente, se registra unida a él y se enseña el número', async () => {
    configurar(perfil({ permisos: [{ codigo: 'reclamaciones', modulo: 'ventas', nivel: 'editar' }] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Reclamaciones);
    const pagina = f.nativeElement as HTMLElement;
    const pintar = async () => {
      await f.whenStable();
      f.detectChanges();
    };
    const escribir = (selector: string, valor: string, evento = 'input') => {
      const campo = pagina.querySelector<HTMLInputElement>(selector)!;
      campo.value = valor;
      campo.dispatchEvent(new Event(evento));
    };
    const pulsar = (texto: string) => [...pagina.querySelectorAll('button')].find((b) => b.textContent!.trim() === texto)!.click();
    control.expectOne('/api/reclamaciones').flush([]);
    await pintar();

    escribir('#buscar-cliente', 'lucia');
    pulsar('Buscar cliente');
    control.expectOne('/api/reclamaciones/clientes?buscar=lucia').flush([{ id: 1, nombre: 'Lucía', nifCif: '12345678Z', email: 'l@example.com', telefono: null }]);
    await pintar();
    pulsar('Elegir');
    control.expectOne('/api/reclamaciones/clientes/1/referencias').flush([{ idPedido: 50, idPaquete: 7, numeroSeguimiento: 'AMS000000050', fecha: null }]);
    control.expectOne('/api/reclamaciones/departamentos').flush([{ id: 2, nombre: 'Administración' }]);
    await pintar();

    pulsar('Registrar reclamación');
    control.expectNone({ method: 'POST' });
    escribir('[formControlName=canal]', 'telefono', 'change');
    escribir('[formControlName=motivo]', 'retraso', 'change');
    escribir('[formControlName=departamento]', '2', 'change');
    escribir('[formControlName=referencia]', '0', 'change');
    escribir('[formControlName=asunto]', 'No llega');
    escribir('[formControlName=descripcion]', 'Lleva una semana de retraso.');
    pulsar('Registrar reclamación');
    const envio = control.expectOne({ method: 'POST' });
    expect(envio.request.body).toEqual({
      idCliente: 1, canal: 'telefono', motivo: 'retraso', asunto: 'No llega', descripcion: 'Lleva una semana de retraso.',
      prioridad: 'media', idDepartamento: 2, idPedido: 50, idPaquete: 7,
    });
    envio.flush({ id: 4, numero: 'REC-2026-0004', cliente: 'Lucía' });
    await new Promise((r) => setTimeout(r));
    control.expectOne('/api/reclamaciones').flush([]);
    await pintar();
    expect(pagina.textContent).toContain('Reclamación REC-2026-0004 registrada');
  });
});

describe('Devolución desde Mis pedidos', () => {
  it('pide el motivo, la solicita con el número del paquete y después enseña su QR', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 1, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(MisPedidos);
    const pagina = f.nativeElement as HTMLElement;
    f.componentRef.setInput('id', '9');
    const pintar = async () => {
      await f.whenStable();
      f.detectChanges();
    };
    const pulsar = (clave: string) => [...pagina.querySelectorAll('button')].find((b) => b.textContent!.trim() === clave)!.click();
    const pedido = (paquete: object) => ({
      resumen: { id: 9, fecha: '2026-12-10T10:00:00', tipo: 'compra', estado: 'entregado', formaPago: 'tarjeta', total: 10, articulos: 1, estadoPago: 'pagado', puedeCancelar: false, puedePagar: false },
      subtotal: 5, costeEnvio: 3, impuestos: 2, lineas: [], pagos: [], importeAPagar: null,
      paquetes: [{ numeroSeguimiento: 'AMS000000050', estado: 'entregado', tipoEntrega: 'domicilio', destino: 'Calle 1', codigoRecogida: null, fechaEstimada: null, codigoQr: 'QR-50', ...paquete }],
    });
    f.detectChanges();
    control.expectOne('/api/tienda/pedidos').flush([]);
    control.expectOne('/api/tienda/pedidos/9').flush(pedido({ devolver: 'domicilio', devolucion: null }));
    await pintar();

    pulsar('mis_pedidos.devolver');
    await pintar();
    pulsar('mis_pedidos.devolver.enviar');
    control.expectNone({ method: 'POST' });
    const motivo = pagina.querySelector<HTMLInputElement>('#motivo-devolucion')!;
    motivo.value = 'No es mi talla';
    motivo.dispatchEvent(new Event('input'));
    pulsar('mis_pedidos.devolver.enviar');
    const envio = control.expectOne('/api/tienda/pedidos/9/devolucion');
    const manana = new Date(Date.now() + 86_400_000).toLocaleDateString('sv');
    expect(envio.request.body).toEqual({ numeroSeguimiento: 'AMS000000050', motivo: 'No es mi talla', fechaRecogida: manana, franjaRecogida: 'manana' });
    envio.flush({ id: 1 });
    await new Promise((r) => setTimeout(r));
    control.expectOne('/api/tienda/pedidos/9')
      .flush(pedido({ devolver: null, devolucion: { estado: 'pendiente', fecha: '2026-12-16T10:00:00', motivo: 'No es mi talla', punto: null, fechaRecogida: manana, franjaRecogida: 'manana', reembolso: null, fechaReembolso: null, efectivo: null } }));
    await pintar();

    expect(pagina.textContent).toContain('mis_pedidos.devolucion.recogida');
    expect(pagina.textContent).toContain('mis_pedidos.devolucion.etiqueta');
    pulsar('mis_pedidos.devolucion.qr');
    f.detectChanges();
    expect(pagina.querySelector('app-etiqueta-qr')).not.toBeNull();
  });
});

describe('Escaparate', () => {
  it('cada producto sin foto tiene su dibujo, y si no, la caja', () => {
    expect(ilustracionDe('Lámpara LED de escritorio')).toBe('/ilustraciones/lampara.svg');
    expect(ilustracionDe('Libro de recetas de temporada')).toBe('/ilustraciones/recetas.svg');
    expect(ilustracionDe('Algo sin dibujo')).toBe('/ilustraciones/caja.svg');
  });

  it('añade al carrito los productos parecidos marcados, de una vez', async () => {
    configurar(null);
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(FichaProducto);
    const pagina = f.nativeElement as HTMLElement;
    const producto = (id: number) => ({ id, nombre: `P${id}`, idCategoria: 1, categoria: 'Hogar', precio: 10, ivaPorcentaje: 21, precioConIva: 12.1,
      imagenUrl: null, disponibilidad: 'disponible', quedan: null, valoracion: null, resenas: 0 });
    const vacio = { lineas: [], articulos: 0, entrega: 'domicilio', importes: { subtotal: 0, costeEnvio: 0, impuestos: 0, total: 0 }, sePuedeComprar: false };
    f.componentRef.setInput('id', '1');
    f.detectChanges();
    control.expectOne('/api/tienda/productos/1').flush({ producto: producto(1), sku: 'A', descripcion: null, pesoKg: 1, medidas: null, fragil: false,
      imagenes: [], resenas: [], similares: [producto(2), producto(3), producto(4)], puedoValorar: false, envio: { domicilio: 5.99, puntoRecogida: 3.57, dias: 3 } });
    await f.whenStable();
    f.detectChanges();

    const casillas = pagina.querySelectorAll<HTMLInputElement>('.marcar input');
    casillas[0].click();
    casillas[2].click();
    f.detectChanges();
    pagina.querySelector<HTMLButtonElement>('.varios button')!.click();
    for (let i = 0; i < 2; i++) {
      control.expectOne('/api/tienda/carrito/calcular').flush(vacio);
      await new Promise((r) => setTimeout(r));
    }
    f.detectChanges();

    expect(JSON.parse(localStorage.getItem('amason.carrito')!).map((l: { idProducto: number; cantidad: number }) => [l.idProducto, l.cantidad])).toEqual([[2, 1], [4, 1]]);
    expect(pagina.querySelector('.varios a')).not.toBeNull();
  });
});

describe('Elegir dónde se guarda un archivo', () => {
  it('propone la carpeta de siempre y deja elegida la que se crea', async () => {
    configurar(perfil({}));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(DestinoArchivos);
    const pagina = f.nativeElement as HTMLElement;
    const archivos = (carpetas: string[]) => ({ departamentos: [{ id: 6, nombre: 'Contabilidad' }], veTodos: true, departamento: 6, carpetas });
    f.componentRef.setInput('inicial', { departamento: 6, carpeta: 'Facturas' });
    f.detectChanges();
    control.expectOne('/api/documentos?departamento=6').flush(archivos([]));
    await f.whenStable();
    f.detectChanges();
    expect(f.componentInstance.valor()).toEqual({ departamento: 6, carpeta: 'Facturas' });

    const boton = () => pagina.querySelector<HTMLButtonElement>('button')!;
    boton().click();
    await f.whenStable();
    f.detectChanges();
    const nombre = pagina.querySelector<HTMLInputElement>('#destino-nueva')!;
    nombre.value = '../otra';
    nombre.dispatchEvent(new Event('input'));
    boton().click();   // no se pide nada a la API: control.verify lo comprueba
    control.verify();
    nombre.value = '2026';
    nombre.dispatchEvent(new Event('input'));
    boton().click();
    const alta = control.expectOne('/api/documentos/carpetas');
    expect(alta.request.body).toEqual({ departamento: 6, carpeta: 'Facturas', nombre: '2026' });
    alta.flush(null);
    await new Promise((r) => setTimeout(r));
    control.expectOne('/api/documentos?departamento=6').flush(archivos(['Facturas', 'Facturas/2026']));
    await f.whenStable();
    f.detectChanges();
    expect(f.componentInstance.valor()).toEqual({ departamento: 6, carpeta: 'Facturas/2026' });
  });
});

describe('El QR del pedido', () => {
  it('sale abierto al hacer el pedido', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 1, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(MisPedidos);
    f.componentRef.setInput('id', '9');
    f.componentRef.setInput('nuevo', '1');
    f.detectChanges();
    control.expectOne('/api/tienda/pedidos').flush([]);
    control.expectOne('/api/tienda/pedidos/9').flush({
      resumen: { id: 9, fecha: '2026-12-16T10:00:00', tipo: 'compra', estado: 'pendiente', formaPago: 'efectivo', total: 10, articulos: 1, estadoPago: 'pendiente', puedeCancelar: true, puedePagar: false },
      subtotal: 5, costeEnvio: 3, impuestos: 2, lineas: [], pagos: [], importeAPagar: null,
      paquetes: [{ numeroSeguimiento: 'AMS000000050', estado: 'en_preparacion', tipoEntrega: 'domicilio', destino: 'Calle 1', codigoRecogida: '1234', fechaEstimada: null, codigoQr: 'QR-50', devolver: null, devolucion: null }],
    });
    await f.whenStable();
    f.detectChanges();
    expect((f.nativeElement as HTMLElement).querySelector('app-etiqueta-qr')).not.toBeNull();
  });

  it('en Seguimiento se busca tal cual y se enseña el número del envío', async () => {
    configurar(null);
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Seguimiento);
    const qr = 'e14c0976-aaaa-bbbb-cccc-1234567890ab';
    f.componentRef.setInput('numero', qr);
    f.detectChanges();
    control.expectOne(`/api/seguimiento/${qr}`).flush({
      numeroSeguimiento: 'AMS000000050', estado: 'en_preparacion', acceso: 'publico', tipoEntrega: 'domicilio', fechaEstimada: null, horaEstimada: null, fechaEntrega: null,
      entregadoEn: null, ciudadActual: null, latitud: null, longitud: null, codigoRecogida: null, nombreDestinatario: null, direccionDestino: null, punto: null, eventos: [],
    });
    await f.whenStable();
    f.detectChanges();
    await f.whenStable();
    expect((f.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#numero-seguimiento')!.value).toBe('AMS000000050');
  });
});

describe('Validaciones de los formularios', () => {
  it('un campo vacío solo falla si es obligatorio', () => {
    expect(revisar('  ', obligatorio, telefono)).toBe('Rellena este campo.');
    expect(revisar('', telefono)).toBeNull();
    expect(revisar(0, obligatorio, numero({ min: 0 }))).toBeNull();
  });

  it('los datos de una persona o empresa se comprueban como en la API', () => {
    for (const [regla, buenos, malos] of [
      [dni, ['12345678Z', 'x1234567l'], ['12345678A', '1234567Z']],
      [cif, ['B28000016', 'a28100002'], ['I28000016', 'B2800001']],
      [telefono, ['600 123 456', '+34 600123456', '91-123.45.67'], ['12345', '600abc123', '1234567890123456']],
      [codigoPostal, ['28013', '01001', '52001'], ['2801', '53000', '00123']],
      [correo, ['ana@correo.es'], ['ana@correo', 'ana correo@x.es']],
      [maximo(3), ['abc'], ['abcd']],
    ] as const) {
      for (const b of buenos) expect(revisar(b, regla)).withContext(b).toBeNull();
      for (const m of malos) expect(revisar(m, regla)).withContext(m).not.toBeNull();
    }
  });

  it('los números tienen límites y decimales', () => {
    expect(revisar('3,25', numero({ decimales: 2 }))).toBeNull();
    expect(revisar(3.255, numero({ decimales: 2 }))).toBe('validar.decimales');
    expect(revisar(2.5, numero())).toBe('validar.entero');
    expect(revisar('tres', numero())).toBe('validar.numero');
    expect(revisar(101, numero({ min: 0, max: 100 }))).toBe('validar.entre');
    expect(revisar(0, numero({ min: 1 }))).toBe('validar.min');
  });

  it('el periodo de un informe no puede ir al revés, ser futuro ni pasar de un año', () => {
    expect(periodo(dia(-30), dia(), true)).toEqual({ desde: null, hasta: null });
    expect(periodo('', dia(), true).desde).toBe('Rellena este campo.');
    expect(periodo(dia(-1), dia(-5), true).hasta).toBe('validar.periodo_orden');
    expect(periodo(dia(-1), dia(1), true).hasta).toBe('validar.fecha_hasta');
    expect(periodo(dia(-400), dia(), true).hasta).toBe('validar.periodo_largo');
    expect(periodo('', dia(1))).toEqual({ desde: null, hasta: null });   // en un filtro las fechas son opcionales
    expect(revisar('2026-02-31x', fecha())).toBe('validar.fecha');
  });

  it('los adjuntos no pueden estar vacíos, ser programas ni pasar de 20 MB entre todos', () => {
    const mb = 1024 * 1024;
    expect(errorAdjuntos([{ name: 'a.pdf', size: 9 * mb }], 5 * mb)).toBeNull();
    expect(errorAdjuntos([{ name: 'a.pdf', size: 11 * mb }])).toBe('correo_escribir.error.grande');
    expect(errorAdjuntos([{ name: 'a.pdf', size: 0 }])).toBe('validar.adjunto_vacio');
    expect(errorAdjuntos([{ name: 'a.pdf.exe', size: 10 }])).toBe('validar.adjunto_programa');
    expect(errorAdjuntos([{ name: 'a.pdf', size: 9 * mb }], 12 * mb)).toBe('validar.adjuntos_total');
  });

  it('cada ajuste se comprueba según lo que es', () => {
    const falla = (clave: string, anterior: string, v: string) => revisar(v, ...reglasAjuste(clave, anterior)) !== null;
    expect(falla('dias_entrega', '3', '2.5')).toBeTrue();
    expect(falla('coste_envio_punto', '2.95', '3,25')).toBeFalse();
    expect(falla('iva_general', '21', '121')).toBeTrue();
    expect(falla('hora_inicio_reparto', '08:00', '25:00')).toBeTrue();
    expect(falla('email_contacto', 'a@b.es', 'a@b')).toBeTrue();
    expect(falla('direccion_empresa', 'Calle 1', 'Calle 2')).toBeFalse();
  });

  it('con un error no se envía: sale junto a su campo y se quita al corregirlo', async () => {
    configurar(perfil({ permisos: [{ codigo: 'informes', modulo: 'administracion', nivel: 'editar' }] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Informes);
    f.detectChanges();
    control.expectOne('/api/informes').flush([]);
    await f.whenStable();
    f.detectChanges();
    const hasta = (f.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#inf-hasta')!;
    hasta.value = '2020-01-01';
    hasta.dispatchEvent(new Event('input'));
    (f.nativeElement as HTMLElement).querySelector('form')!.dispatchEvent(new Event('submit'));
    f.detectChanges();
    await f.whenStable();
    control.expectNone((r) => r.method === 'POST');
    expect(hasta.getAttribute('aria-invalid')).toBe('true');
    const aviso = hasta.nextElementSibling!;
    expect(aviso.textContent).toBe('validar.periodo_orden');
    expect(hasta.getAttribute('aria-describedby')).toBe(aviso.id);

    hasta.value = dia();
    hasta.dispatchEvent(new Event('input'));
    f.detectChanges();
    await f.whenStable();
    expect(hasta.hasAttribute('aria-invalid')).toBeFalse();
    expect(hasta.nextElementSibling).toBeNull();
  });
});

describe('Vender en amaSón', () => {
  const abrir = async (solicitud: object) => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, esEmpresa: true, idCliente: 4, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Vender);
    f.detectChanges();
    control.expectOne('/api/vendedor/solicitud').flush({ descripcion: null, direccion: 'Calle 1', ciudad: 'Madrid', codigoPostal: '28013', fecha: null, motivoRechazo: null, activa: true, ...solicitud });
    return { f, control, html: f.nativeElement as HTMLElement };
  };

  it('sin aprobar no pide ni enseña productos', async () => {
    const { f, control, html } = await abrir({ estado: 'pendiente', fecha: '2026-12-17T10:00:00' });
    await f.whenStable();
    f.detectChanges();
    control.expectNone('/api/vendedor/productos');
    expect(html.querySelector('form')).toBeNull();
    expect(html.querySelector('.pestanas')).toBeNull();
  });

  it('un producto no se publica sin decir en qué almacén está', async () => {
    const { f, control, html } = await abrir({ estado: 'aprobada' });
    await new Promise((r) => setTimeout(r));
    control.expectOne('/api/vendedor/productos').flush([]);
    control.expectOne('/api/vendedor/pedidos').flush([]);
    await new Promise((r) => setTimeout(r));
    f.detectChanges();
    html.querySelector<HTMLButtonElement>('.boton--principal')!.click();
    f.detectChanges();
    control.expectOne('/api/tienda/categorias').flush([]);
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    f.detectChanges();
    control.expectNone((r) => r.method === 'POST');
    expect(html.querySelector('fieldset .error-campo')!.textContent).toBe('vender.origen.falta');
  });

  it('las fotos tienen su formato, su tamaño y su máximo', () => {
    expect(errorFotos([{ name: 'a.JPG', size: 10 }, { name: 'b.webp', size: 10 }])).toBeNull();
    expect(errorFotos([{ name: 'a.gif', size: 10 }])).toBe('vender.fotos.no_vale');
    expect(errorFotos([{ name: 'a.png', size: 6 * 1024 * 1024 }])).toBe('vender.fotos.no_vale');
    expect(errorFotos([{ name: 'a.png', size: 10 }], 6)).toBe('vender.fotos.muchas');
  });
});

describe('Registro', () => {
  it('un proveedor tiene que decir qué quiere vender; una empresa, no', async () => {
    configurar(null);
    const f = TestBed.createComponent(Registro);
    f.componentRef.setInput('tipo', 'proveedor');
    await f.whenStable();
    const html = f.nativeElement as HTMLElement;
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await f.whenStable();
    expect(html.querySelector('textarea')!.getAttribute('aria-invalid')).toBe('true');
    expect(html.querySelector('textarea')!.closest('app-campo')!.querySelector('.error')).not.toBeNull();
    html.querySelector<HTMLInputElement>('input[value=empresa]')!.click();
    await f.whenStable();
    expect(html.querySelector('textarea')).toBeNull();
    TestBed.inject(HttpTestingController).expectNone('/api/registro/cliente');
  });
});

describe('Enviar un paquete', () => {
  it('el precio se redondea como en la API', () => {
    expect(precioEnvio(4.5, 0, 21).total).toBeCloseTo(5.45, 5);
    expect(precioEnvio(4.5, 2, 21).total).toBeCloseTo(7.87, 5);
    expect(precioEnvio(1.5, 0, 21).iva).toBe(0.32);   // 0,315 sube
  });

  it('con recogida pide el día y la franja, y propone la dirección guardada', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 1, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Enviar);
    f.detectChanges();
    control.expectOne('/api/publico/puntos').flush([{ id: 16, nombre: 'Kiosco', direccion: 'Calle 1', ciudad: 'Madrid' }, { id: 17, nombre: 'Estanco', direccion: 'Calle 2', ciudad: 'Madrid' }]);
    control.expectOne('/api/tienda/envios/opciones').flush({
      tarifas: [{ id: 1, tipo: 'carta', tamano: 'S', pesoMaxKg: 0.1, precio: 1.5 }, { id: 3, tipo: 'paquete', tamano: 'S', pesoMaxKg: 2, precio: 4.5 }],
      costeRecogida: 0, ivaPorcentaje: 21, almacen: 'Calle 2, 28045 Madrid', recogidaDesde: dia(1), recogidaHasta: dia(14), nombre: 'Lucía', telefono: '600111222',
      direcciones: [{ id: 1, direccion: 'Calle de Alcalá 120', ciudad: 'Madrid', codigoPostal: '28009' }],
    });
    await new Promise((r) => setTimeout(r));
    f.detectChanges();
    await f.whenStable();
    f.detectChanges();
    const html = f.nativeElement as HTMLElement;
    expect(html.querySelector<HTMLInputElement>('#o-dir')!.value).toBe('Calle de Alcalá 120');
    expect(html.querySelectorAll('#e-tamano option').length).toBe(2);   // "Elige" y la de paquete
    html.querySelector<HTMLInputElement>('[name=recoger]')!.click();
    f.detectChanges();
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await new Promise((r) => setTimeout(r));
    f.detectChanges();
    control.expectNone((r) => r.method === 'POST');
    for (const id of ['e-tamano', 'e-peso', 'd-nombre', 'd-cp', 'e-dia', 'e-franja']) expect(html.querySelector('#' + id)!.getAttribute('aria-invalid')).withContext(id).toBe('true');
    expect(html.querySelector('#o-dir')!.hasAttribute('aria-invalid')).toBeFalse();
    expect(html.querySelector('[name=aCuenta]')).toBeNull();   // sin cobro acumulado, solo con tarjeta
  });

  it('de un punto a otro no pide direcciones ni recogida, y no deja repetir el punto', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 1, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Enviar);
    f.detectChanges();
    control.expectOne('/api/publico/puntos').flush([{ id: 16, nombre: 'Kiosco', direccion: 'Calle 1', ciudad: 'Madrid' }, { id: 17, nombre: 'Estanco', direccion: 'Calle 2', ciudad: 'Madrid' }]);
    control.expectOne('/api/tienda/envios/opciones').flush({
      tarifas: [{ id: 3, tipo: 'paquete', tamano: 'S', pesoMaxKg: 2, precio: 4.5 }],
      costeRecogida: 2, ivaPorcentaje: 21, almacen: null, recogidaDesde: dia(1), recogidaHasta: dia(14), nombre: 'Lucía', telefono: '600111222', direcciones: [], cobroACuenta: null,
    });
    const asentar = async () => {
      await new Promise((r) => setTimeout(r));
      f.detectChanges();
      await f.whenStable();
      f.detectChanges();
    };
    await asentar();
    const html = f.nativeElement as HTMLElement;
    const elegir = (id: string, texto: string) => {
      const s = html.querySelector<HTMLSelectElement>('#' + id)!;
      s.selectedIndex = [...s.options].findIndex((o) => o.value.endsWith(texto));
      s.dispatchEvent(new Event('change'));
    };
    const escribir = (id: string, valor: string) => {
      const i = html.querySelector<HTMLInputElement>('#' + id)!;
      i.value = valor;
      i.dispatchEvent(new Event('input'));
    };
    elegir('o-punto', ': 16');
    elegir('d-punto', ': 16');
    await asentar();
    for (const id of ['#o-dir', '#d-dir', '[name=recoger]']) expect(html.querySelector(id)).withContext(id).toBeNull();
    elegir('e-tamano', ': 3');
    escribir('e-peso', '1');
    escribir('d-nombre', 'Marta');
    escribir('d-tel', '611222333');
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await asentar();
    control.expectNone((r) => r.method === 'POST');
    expect(html.querySelector('#d-punto')!.getAttribute('aria-invalid')).toBe('true');
    elegir('d-punto', ': 17');
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await asentar();
    const { body } = control.expectOne((r) => r.method === 'POST').request;
    expect([body.idPuntoOrigen, body.idPuntoDestino, body.fechaRecogida]).toEqual([16, 17, null]);
  });

  it('una empresa con cobro acumulado puede cargarlo a su cuenta', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 4, permisos: [] }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Enviar);
    f.detectChanges();
    control.expectOne('/api/publico/puntos').flush([{ id: 16, nombre: 'Kiosco', direccion: 'Calle 1', ciudad: 'Madrid' }, { id: 17, nombre: 'Estanco', direccion: 'Calle 2', ciudad: 'Madrid' }]);
    control.expectOne('/api/tienda/envios/opciones').flush({
      tarifas: [], costeRecogida: 0, ivaPorcentaje: 21, almacen: null, recogidaDesde: dia(1), recogidaHasta: dia(14), nombre: 'Moda Sur', telefono: null, direcciones: [], cobroACuenta: dia(5),
    });
    await new Promise((r) => setTimeout(r));
    f.detectChanges();
    const html = f.nativeElement as HTMLElement;
    await new Promise((r) => setTimeout(r));   // ngModel conecta los campos en la siguiente vuelta
    const boton = () => html.querySelector('aside button')!.textContent!.trim();
    const antes = boton();
    html.querySelectorAll<HTMLInputElement>('[name=aCuenta]')[1].click();
    f.detectChanges();
    expect(boton()).not.toBe(antes);
  });
});

describe('interceptorCache', () => {
  it('repite una lectura reciente sin pedirla y la olvida tras un cambio', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([interceptorCache])), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpClient);
    const red = TestBed.inject(HttpTestingController);

    const primera = firstValueFrom(http.get<{ n: number }>('/api/prueba-cache'));
    red.expectOne('/api/prueba-cache').flush({ n: 1 });
    expect((await primera).n).toBe(1);

    const copia = await firstValueFrom(http.get<{ n: number }>('/api/prueba-cache'));
    expect(copia.n).toBe(1);
    copia.n = 99;   // editar lo recibido no cambia lo guardado
    expect((await firstValueFrom(http.get<{ n: number }>('/api/prueba-cache'))).n).toBe(1);
    red.expectNone('/api/prueba-cache');

    const cambio = firstValueFrom(http.post('/api/otra-cosa', {}));
    red.expectOne('/api/otra-cosa').flush({});
    await cambio;
    const tercera = firstValueFrom(http.get<{ n: number }>('/api/prueba-cache'));
    red.expectOne('/api/prueba-cache').flush({ n: 2 });
    expect((await tercera).n).toBe(2);
    red.verify();
  });
});

describe('TextosServicio', () => {
  afterEach(() => localStorage.removeItem('amason.textos.es'));

  it('con la API caída usa la última copia y nunca enseña la clave', async () => {
    localStorage.setItem('amason.textos.es', JSON.stringify({ 'prueba.copia': 'Desde la copia' }));
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const textos = TestBed.inject(TextosServicio);
    const red = TestBed.inject(HttpTestingController);

    textos.iniciar();
    expect(t('prueba.copia')).toBe('Desde la copia');
    red.expectOne((r) => r.url === '/api/textos').flush('caída', { status: 503, statusText: 'Service Unavailable' });
    await Promise.resolve();
    expect(t('prueba.copia')).toBe('Desde la copia');

    const nueva = textos.cargar('es');
    red.expectOne((r) => r.url === '/api/textos').flush({ 'prueba.copia': 'De la API' });
    await nueva;
    expect(t('prueba.copia')).toBe('De la API');
    expect(JSON.parse(localStorage.getItem('amason.textos.es')!)['prueba.copia']).toBe('De la API');
  });
});

describe('Escáner', () => {
  it('la cámara lee el QR de la etiqueta aunque el navegador no traiga lector', async () => {
    const codigo = '3f2c9a10-7b1e-11f0-9c55-0242ac120002';
    const qr = new Image();
    qr.src = await toDataURL(codigo, { width: 360, margin: 1, errorCorrectionLevel: 'M' });
    await qr.decode();

    // Una cámara de mentira: la etiqueta, algo girada y sobre un fondo gris
    const lienzo = document.createElement('canvas');
    lienzo.width = 1280;
    lienzo.height = 720;
    const pincel = lienzo.getContext('2d')!;
    const pintar = (conQr: boolean) => {
      pincel.resetTransform();
      pincel.fillStyle = '#999';
      pincel.fillRect(0, 0, 1280, 720);
      pincel.translate(640, 360);
      pincel.rotate(0.2);
      pincel.fillStyle = '#fff';
      pincel.fillRect(-220, -220, 440, 440);
      if (conQr) pincel.drawImage(qr, -180, -180);
    };
    const video = document.createElement('video');
    video.muted = true;
    pintar(false);
    video.srcObject = lienzo.captureStream(30);
    const navegador = window as unknown as { BarcodeDetector?: unknown };
    const suyo = navegador.BarcodeDetector;
    navegador.BarcodeDetector = undefined;
    const leer = await crearLector().finally(() => (navegador.BarcodeDetector = suyo));
    let conQr = false;
    const reloj = setInterval(() => pintar(conQr), 30);
    try {
      await video.play();
      expect(await leer(video)).toBeNull();
      conQr = true;
      let leido: string | null = null;
      for (let i = 0; i < 40 && !leido; i++) {
        await new Promise((r) => setTimeout(r, 50));
        leido = await leer(video);
      }
      expect(leido).toBe(codigo);
    } finally {
      clearInterval(reloj);
      video.pause();
      video.srcObject = null;
    }
  });
});

describe('Bandeja de correo', () => {
  it('enseña los correos nuevos sola, sin pulsar Revisar, y deja de pedirlos al salir', async () => {
    spyOnProperty(document, 'hidden').and.returnValue(false);   // con la ventana de las pruebas tapada, no se piden
    jasmine.clock().install();
    try {
      TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
      const control = TestBed.inject(HttpTestingController);
      const correo = (id: number) => ({ id, asunto: 'Asunto ' + id, extracto: '', leido: false, externo: false, adjuntos: 0, fecha: '2026-12-20T09:00:00', de: { nombre: 'Ana', email: 'a@b.es' }, para: [] });
      const carpeta = () => control.match('/api/correo/carpetas/entrada');
      const vista = TestBed.createComponent(Bandeja);
      const asentar = async () => {
        for (let i = 0; i < 5; i++) await Promise.resolve();
        vista.detectChanges();
      };
      vista.detectChanges();
      carpeta().forEach((r) => r.flush([correo(1)]));
      await asentar();
      const filas = () => vista.nativeElement.querySelectorAll('.fila').length;
      expect(filas()).toBe(1);

      jasmine.clock().tick(15_000);
      const [peticion] = carpeta();
      peticion.flush([correo(2), correo(1)]);
      await asentar();
      expect(filas()).toBe(2);

      // Un corte no borra lo que se estaba viendo
      jasmine.clock().tick(15_000);
      carpeta()[0].flush(null, { status: 503, statusText: 'x' });
      await asentar();
      expect(filas()).toBe(2);

      vista.destroy();
      jasmine.clock().tick(60_000);
      expect(carpeta().length).toBe(0);
    } finally {
      jasmine.clock().uninstall();
    }
  });
});

describe('Lo de la exposición', () => {
  const montar = async <C,>(clase: new () => C, permisos: Perfil['permisos'], responder: (c: HttpTestingController) => void) => {
    configurar(perfil({ permisos }));
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(clase);
    f.detectChanges();
    responder(control);
    const asentar = async () => {
      await new Promise((r) => setTimeout(r));
      f.detectChanges();
      await f.whenStable();
      f.detectChanges();
    };
    await asentar();
    return { control, asentar, html: f.nativeElement as HTMLElement };
  };
  const flota = {
    bases: [{ id: 1, nombre: 'Madrid', direccion: 'Calle 1', ciudad: 'Madrid', codigoPostal: '28001', activa: true, enMapa: true, vehiculos: 1, rutas: 0 }],
    vehiculos: [{ id: 4, matricula: '1234BCD', tipo: 'camion', capacidadKg: 900, kilometros: 10, estado: 'disponible', idBase: 1, base: 'Madrid', rutas: 0, proximaRuta: null }],
  };

  it('un vehículo nuevo solo puede ser furgoneta o monovolumen; un camión que ya estaba conserva su tipo', async () => {
    const { control, asentar, html } = await montar(Flota, [{ codigo: 'vehiculos', modulo: '', nivel: 'total' }], (c) => c.expectOne('/api/logistica/flota').flush(flota));
    const tipos = () => [...html.querySelectorAll<HTMLOptionElement>('#v-tipo option')].map((o) => o.value);
    html.querySelectorAll<HTMLButtonElement>('section:last-of-type .cabecera-ficha button')[0].click();
    await asentar();
    expect(tipos()).toEqual(['furgoneta', 'monovolumen']);
    html.querySelector('section:last-of-type form')!.dispatchEvent(new Event('submit'));
    await asentar();
    control.expectNone((r) => r.method === 'POST');
    expect(html.querySelector('#v-mat')!.getAttribute('aria-invalid')).toBe('true');
    html.querySelectorAll<HTMLButtonElement>('section:last-of-type tbody button')[0].click();
    await asentar();
    expect(tipos()).toEqual(['furgoneta', 'monovolumen', 'camion']);
  });

  it('con solo lectura la flota se ve, pero no se puede cambiar', async () => {
    const { html } = await montar(Flota, [{ codigo: 'vehiculos', modulo: '', nivel: 'leer' }], (c) => c.expectOne('/api/logistica/flota').flush(flota));
    expect(html.textContent).toContain('1234BCD');
    expect(html.querySelectorAll('button').length).toBe(0);
  });

  it('la caja negra filtra por usuario y acción, y el CSV lleva el mismo filtro', async () => {
    const { control, asentar, html } = await montar(CajaNegra, [{ codigo: 'caja_negra', modulo: '', nivel: 'leer' }], (c) => {
      c.expectOne((r) => r.url === '/api/caja-negra').flush({ registros: [], total: 0 });
      c.expectOne('/api/caja-negra/opciones').flush({ acciones: ['iniciar_sesion', 'borrar_documento'], tablas: ['documento'], usuarios: [{ id: 3, nombre: 'Carlos' }] });
    });
    for (const [id, valor] of [['cn-usuario', '3'], ['cn-accion', 'iniciar_sesion']]) {
      const s = html.querySelector<HTMLSelectElement>('#' + id)!;
      s.value = valor;
      s.dispatchEvent(new Event('change'));
    }
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await asentar();
    const { params } = control.expectOne((r) => r.url === '/api/caja-negra').request;
    expect([params.get('idUsuario'), params.get('accion'), params.get('desde')]).toEqual(['3', 'iniciar_sesion', null]);
    html.querySelector<HTMLButtonElement>('form button[type=button]')!.click();
    await asentar();
    control.expectOne('/api/caja-negra/csv?accion=iniciar_sesion&idUsuario=3');
  });

  it('un punto enseña sus contadores y sus servicios se añaden con su propio código', async () => {
    const { control, asentar, html } = await montar(AltaPuntos, [{ codigo: 'puntos', modulo: '', nivel: 'editar' }], (c) =>
      c.expectOne((r) => r.url === '/api/logistica/puntos').flush([{
        id: 16, nombre: 'Kiosco', cif: 'B1', email: 'k@example.com', telefono: null, direccion: 'Calle 1', ciudad: 'Madrid', codigoPostal: '28001', horario: null, propio: false,
        porcentajeComision: 10, estado: 'aprobada', activo: true, fechaSolicitud: '2026-01-01', fechaAprobacion: null, aprobadoPor: null, enMapa: true,
        servicios: [{ codigo: 1, nombre: 'Recogida', descripcion: null }], entregados: 41, recogidos: 73,
      }]));
    expect(html.querySelector('.datos')!.textContent).toMatch(/41[\s\S]*73/);
    html.querySelector<HTMLDetailsElement>('.servicios')!.open = true;
    await asentar();
    await asentar();
    const nombre = html.querySelector<HTMLInputElement>('#s-nom-16')!;
    nombre.value = 'Embalaje';
    nombre.dispatchEvent(new Event('input'));
    html.querySelector('.servicios form')!.dispatchEvent(new Event('submit'));
    await asentar();
    const { body } = control.expectOne((r) => r.method === 'POST' && r.url === '/api/logistica/puntos/16/servicios').request;
    expect([body.codigo, body.nombre]).toEqual([null, 'Embalaje']);
  });

  it('solo se pueden borrar los roles propios', async () => {
    const { html } = await montar(Empleados, [{ codigo: 'empleados', modulo: '', nivel: 'total' }], (c) => {
      c.expectOne((r) => r.url === '/api/empleados').flush([]);
      c.expectOne('/api/empleados/roles').flush([
        { id: 1, nombre: 'Direccion', departamento: 'Dirección', propio: false, personas: 1, permisos: 20 },
        { id: 30, nombre: 'Lector', departamento: 'Ventas', propio: true, personas: 0, permisos: 2 },
      ]);
    });
    const filas = [...html.querySelectorAll('.roles li')];
    expect(filas.map((x) => x.querySelectorAll('button').length)).toEqual([0, 1]);
  });
});
