import { HttpClient } from '@angular/common/http';
import { Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, defer, finalize, firstValueFrom, map, of, shareReplay, switchMap, tap, throwError, timer } from 'rxjs';
import { Nivel, Perfil, Sesion } from './modelos';
import { CodigoIdioma, IDIOMAS, TextosServicio } from './textos';

/** Página a la que se va siempre al entrar. La pone la aplicación de logística; en la web depende de quién entra. */
export const INICIO = new InjectionToken<string>('inicio');

const CLAVE = 'amason.sesion';
const ORDEN_NIVEL: Record<Nivel, number> = { leer: 1, editar: 2, total: 3 };

/**
 * Sesión del usuario. Los permisos que guarda aquí solo sirven para mostrar u ocultar cosas:
 * la API los vuelve a comprobar en cada petición.
 * shortcut: los tokens se guardan en localStorage; si se exige más protección frente a XSS, pasar el refresh a una cookie httpOnly.
 */
@Injectable({ providedIn: 'root' })
export class SesionServicio {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly textos = inject(TextosServicio);
  private readonly sesion = signal<Sesion | null>(leerGuardada());
  private readonly inicio = inject(INICIO, { optional: true });
  private refrescando?: Observable<string>;

  readonly perfil = computed(() => this.sesion()?.perfil ?? null);
  readonly conSesion = computed(() => this.sesion() !== null);
  readonly esEmpleado = computed(() => this.perfil()?.esEmpleado ?? false);

  get tokenAcceso(): string | null {
    return this.sesion()?.tokenAcceso ?? null;
  }

  /** Devuelve el perfil, o el token para cambiar una contraseña provisional (entonces no hay sesión). */
  async iniciar(usuario: string, password: string): Promise<Perfil | { cambioPassword: string }> {
    const s = await firstValueFrom(this.http.post<Sesion>('/api/auth/login', { usuario, password }));
    if (s.tokenCambioPassword) return { cambioPassword: s.tokenCambioPassword };
    this.guardar(s);
    // El idioma que eligió el usuario la otra vez (lo guarda la API)
    const idioma = s.perfil.idioma as CodigoIdioma | null;
    if (idioma && idioma !== this.textos.idioma() && (IDIOMAS as readonly string[]).includes(idioma)) await this.textos.cargar(idioma);
    return s.perfil;
  }

  /**
   * Pide un token nuevo con el de refresco. Si hay varias peticiones a la vez, solo se hace una. Cada token de refresco vale
   * una vez y las pestañas lo comparten: si otra se ha adelantado, se sigue con la sesión que ha guardado ella.
   */
  refrescar(): Observable<string> {
    const refresh = this.sesion()?.tokenRefresh;
    if (!refresh) throw new Error('Sin sesión');
    const deOtraPestana = () => {
      const s = leerGuardada();
      return s && s.tokenRefresh !== refresh && s.perfil.id === this.perfil()?.id ? s : null;
    };
    this.refrescando ??= defer(() =>
      this.http.post<Sesion>('/api/auth/refresh', { tokenRefresh: deOtraPestana()?.tokenRefresh ?? refresh }),
    ).pipe(
      catchError((e: unknown) =>
        // La otra pestaña puede estar recibiendo ahora la suya
        timer(500).pipe(
          switchMap(() => {
            const s = deOtraPestana();
            return s ? of(s) : throwError(() => e);
          }),
        ),
      ),
      tap((s) => this.guardar(s)),
      map((s) => s.tokenAcceso),
      finalize(() => (this.refrescando = undefined)),
      shareReplay(1),
    );
    return this.refrescando;
  }

  async actualizarPerfil(): Promise<void> {
    const perfil = await firstValueFrom(this.http.get<Perfil>('/api/auth/yo'));
    const s = this.sesion();
    if (s) this.guardar({ ...s, perfil });
  }

  cerrar(irA = '/'): void {
    const refresh = this.sesion()?.tokenRefresh;
    // Que el token de refresco deje de valer también en el servidor; si falla, caduca solo
    if (refresh) this.http.post('/api/auth/salir', { tokenRefresh: refresh }).subscribe({ error: () => undefined });
    this.sesion.set(null);
    localStorage.removeItem(CLAVE);
    void this.router.navigateByUrl(irA);
  }

  tieneRol(...roles: string[]): boolean {
    const rol = this.perfil()?.rol;
    return !!rol && roles.includes(rol);
  }

  tienePermiso(codigo: string, nivel: Nivel = 'leer'): boolean {
    const p = this.perfil()?.permisos.find((x) => x.codigo === codigo);
    return !!p && ORDEN_NIVEL[p.nivel] >= ORDEN_NIVEL[nivel];
  }

  /** Página de inicio de cada tipo de usuario tras entrar. */
  inicioDe(perfil: Perfil | null = this.perfil()): string {
    if (!perfil) return '/';
    if (this.inicio) return this.inicio;
    if (perfil.rol === 'repartidor') return '/reparto';
    // Los empleados de oficina empiezan en su panel del día; sin ese permiso, en su cuenta (que explica qué permisos tienen)
    if (perfil.esEmpleado) return perfil.permisos.some((p) => p.codigo === 'panel') ? '/admin' : '/empleado';
    return '/cuenta';
  }

  private guardar(s: Sesion): void {
    this.sesion.set(s);
    localStorage.setItem(CLAVE, JSON.stringify(s));
  }
}

function leerGuardada(): Sesion | null {
  try {
    const texto = localStorage.getItem(CLAVE);
    return texto ? (JSON.parse(texto) as Sesion) : null;
  } catch {
    return null;
  }
}
