import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { FormControl, Validators } from '@angular/forms';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot, UrlTree } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from './core/sesion';
import { conPermiso, conRol } from './core/guards';
import { interceptorSesion } from './core/interceptor';
import { mensajeDeError } from './core/errores';
import { Perfil, Sesion } from './core/modelos';
import { mensajeError } from './ui/campo';
import { textoEstado } from './ui/etiqueta-estado';
import { BarraFases } from './ui/barra-fases';
import { passwordSegura } from './paginas/acceso/recuperar';
import { CarritoServicio } from './core/carrito';
import { Tramitar } from './paginas/tienda/tramitar';
import { Cuenta } from './paginas/cuenta';
import { Reclamaciones } from './paginas/reclamaciones';
import { tamano } from './paginas/correo/correo-comun';

const perfil = (cambios: Partial<Perfil> = {}): Perfil => ({
  id: 3, nombre: 'Carlos', apellidos: null, email: null, nombreUsuario: 'carlos', rol: 'ventas', esEmpleado: true,
  departamento: 'Ventas', estadoPunto: null, idCliente: null, permisos: [{ codigo: 'pedidos', modulo: 'ventas', nivel: 'editar' }],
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

describe('Correo', () => {
  it('muestra el tamaño de los adjuntos en KB o MB', () => {
    expect(tamano(200)).toBe('1 KB');
    expect(tamano(48 * 1024)).toBe('48 KB');
    expect(tamano(1.25 * 1024 * 1024)).toBe('1,3 MB');
  });
});

describe('Carrito', () => {
  it('suma las unidades, limita la cantidad y se guarda en el navegador', () => {
    configurar(null);
    const carrito = TestBed.inject(CarritoServicio);
    carrito.poner(1, 2);
    carrito.poner(5, 5000);
    carrito.poner(1, NaN);
    expect(carrito.lineas()).toEqual([{ idProducto: 1, cantidad: 1 }, { idProducto: 5, cantidad: 999 }]);
    carrito.quitar(5);
    expect(carrito.unidades()).toBe(1);
    expect(JSON.parse(localStorage.getItem('amason.carrito')!)).toEqual([{ idProducto: 1, cantidad: 1 }]);
  });
});

describe('Tramitar pedido', () => {
  it('crea el pedido con los datos de la pantalla, vacía el carrito y enseña el seguimiento', async () => {
    configurar(perfil({ rol: 'cliente', esEmpleado: false, idCliente: 1, permisos: [] }));
    const carrito = TestBed.inject(CarritoServicio);
    carrito.poner(1, 2);
    const control = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(Tramitar);
    const pagina = f.nativeElement as HTMLElement;

    control.expectOne('/api/tienda/datos-envio')
      .flush({ nombre: 'Lucía', telefono: '600111222', direccion: 'Calle de Alcalá 120', ciudad: 'Madrid', codigoPostal: '28009' });
    control.expectOne('/api/publico/puntos').flush([]);
    const resumen = control.expectOne('/api/tienda/resumen');
    expect(resumen.request.body).toEqual({ lineas: [{ idProducto: 1, cantidad: 2 }], tipoEntrega: 'domicilio' });
    resumen.flush({ lineas: [], subtotal: 3, costeEnvio: 4.95, impuestos: 1.67, total: 9.62 });
    f.detectChanges();

    pagina.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    const pedido = control.expectOne('/api/tienda/pedidos');
    expect(pedido.request.body).toEqual(jasmine.objectContaining({
      direccion: 'Calle de Alcalá 120', idPunto: null, formaPago: 'tarjeta', totalVisto: 9.62,
    }));
    pedido.flush({ idPedido: 12, numeroSeguimiento: 'AMS123456789', total: 9.62, fechaEstimada: '2026-12-17T10:00:00' });
    await f.whenStable();
    f.detectChanges();

    expect(pagina.textContent).toContain('AMS123456789');
    expect(carrito.unidades()).toBe(0);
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
    expect([...pagina.querySelectorAll('option')].map((o) => o.textContent)).toEqual(['Todos (3)', 'En reparto (2)', 'Entregado (1)']);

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
