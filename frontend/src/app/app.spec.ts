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
