import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { SesionServicio } from '../app/core/sesion';
import { T, t } from '../app/core/textos';
import { cuentaAmason, dni, maximo, obligatorio, password, revisar, telefono } from '../app/core/validar';
import { ESTILOS_OFICINA, PantallaOficina } from '../app/paginas/admin/comun';
import { Aviso } from '../app/ui/aviso';
import { Confirmacion } from '../app/ui/confirmacion';
import { ContactoRepartidor } from '../app/ui/contacto-repartidor';
import { CampoError, Errores } from '../app/ui/error-campo';
import { EstadoVista } from '../app/ui/estado-vista';
import { EtiquetaEstado } from '../app/ui/etiqueta-estado';
import { Repartidor } from './modelos';

interface Formulario { id: number; nombre: string; apellidos: string; dni: string; telefono: string; cuenta: string; password: string }

/** Los repartidores: altas, datos, si trabajan hoy y cómo llamarles. */
@Component({
  selector: 'app-repartidores',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, CampoError, ContactoRepartidor, EstadoVista, EtiquetaEstado, T],
  template: `
    <div class="cabecera-ficha">
      <h1>{{ 'repartidores.titulo' | t }}</h1>
      @if (puedeCrear() && !form()) { <button type="button" class="boton boton--principal" (click)="abrir()">{{ 'repartidores.nuevo' | t }}</button> }
    </div>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    @if (form(); as f) {
      <form class="panel" (ngSubmit)="guardar(f)" novalidate>
        <h2>{{ f.id ? ('repartidores.editar' | t: { nombre: f.nombre }) : ('repartidores.nuevo' | t) }}</h2>
        <div class="campos">
          <div><label for="r-nombre">{{ 'oficina.empleados.nombre' | t }}</label><input id="r-nombre" name="nombre" maxlength="100" [(ngModel)]="f.nombre" campoError="nombre" [errores]="errores" /></div>
          <div><label for="r-apellidos">{{ 'repartidores.apellidos' | t }}</label><input id="r-apellidos" name="apellidos" maxlength="150" [(ngModel)]="f.apellidos" /></div>
          <div><label for="r-telefono">{{ 'contacto.telefono' | t }}</label><input id="r-telefono" name="telefono" type="tel" maxlength="20" [(ngModel)]="f.telefono" campoError="telefono" [errores]="errores" /></div>
          <div><label for="r-dni">{{ 'repartidores.dni' | t }}</label><input id="r-dni" name="dni" maxlength="9" [(ngModel)]="f.dni" campoError="dni" [errores]="errores" /></div>
          @if (!f.id) {
            <div><label for="r-cuenta">{{ 'repartidores.cuenta' | t }}</label><input id="r-cuenta" name="cuenta" maxlength="64" autocapitalize="none" autocomplete="off" aria-describedby="r-cuenta-ayuda" [(ngModel)]="f.cuenta" campoError="cuenta" [errores]="errores" />
              <small id="r-cuenta-ayuda">{{ 'repartidores.cuenta.ayuda' | t }}</small></div>
            <div><label for="r-clave">{{ 'repartidores.password' | t }}</label><input id="r-clave" name="password" maxlength="100" autocomplete="off" aria-describedby="r-clave-ayuda" [(ngModel)]="f.password" campoError="password" [errores]="errores" />
              <small id="r-clave-ayuda">{{ 'repartidores.password.ayuda' | t }}</small></div>
          }
        </div>
        <div class="acciones">
          <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ (f.id ? 'admin.guardar' : 'repartidores.alta') | t }}</button>
          <button type="button" class="boton" [disabled]="ocupado()" (click)="form.set(null)">{{ 'oficina.documentos.cancelar' | t }}</button>
        </div>
      </form>
    }
    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="datos()?.length === 0" [textoVacio]="'repartidores.vacio' | t" (reintentar)="cargar()">
      <ul class="lista">
        @for (r of datos(); track r.id) {
          <li class="panel">
            <div class="quien">
              <h2>{{ r.nombre }} {{ r.apellidos }}</h2>
              <app-etiqueta-estado [estado]="estado(r)" />
              <p class="secundario">{{ r.cuenta }}@if (r.matricula) {. {{ (r.estadoRuta === 'en_curso' ? 'repartidores.en_calle' : 'repartidores.con_ruta') | t: { matricula: r.matricula, id: r.idRuta } }}}@if (r.avisosSinLeer) {. {{ 'repartidores.avisos' | t: { n: r.avisosSinLeer } }}}</p>
            </div>
            @if (r.activo) { <app-contacto-repartidor [idRepartidor]="r.id" [nombre]="r.nombre" [telefono]="r.telefono" /> }
            @if (puedeEditar()) {
              <div class="acciones">
                @if (r.activo) {
                  <label [for]="'d' + r.id">{{ 'repartidores.hoy' | t }}</label>
                  <select [id]="'d' + r.id" [ngModel]="r.disponibilidad" (ngModelChange)="disponibilidad(r, $event)" [disabled]="ocupado()">
                    <option value="disponible">{{ 'repartidores.trabaja' | t }}</option><option value="vacaciones">{{ 'estado.vacaciones' | t }}</option><option value="baja">{{ 'estado.baja' | t }}</option>
                  </select>
                  <button type="button" class="boton boton--texto" (click)="abrir(r)">{{ 'repartidores.cambiar' | t }}</button>
                }
                @if (puedeCrear()) { <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="activar(r)">{{ (r.activo ? 'repartidores.dar_baja' : 'repartidores.dar_alta') | t }}</button> }
              </div>
            }
          </li>
        }
      </ul>
    </app-estado-vista>
  `,
  styles: [ESTILOS_OFICINA, `
    .campos { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 15rem), 1fr)); gap: 1rem; margin-bottom: 1rem; }
    .campos > div { display: grid; gap: 0.25rem; align-content: start; }
    small { color: var(--texto-secundario); }
    .lista { list-style: none; margin: 0; padding: 0; }
    .lista li { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 18rem), 1fr)); gap: 1rem 1.5rem; align-items: center; margin-bottom: 0.75rem; }
    .lista h2 { margin: 0 0.5rem 0 0; display: inline; }
    .lista p { margin: 0.25rem 0 0; overflow-wrap: anywhere; }
    select { width: auto; }
  `],
})
export class Repartidores extends PantallaOficina<Repartidor[]> {
  private readonly sesion = inject(SesionServicio);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly errores = new Errores();
  protected readonly form = signal<Formulario | null>(null);
  protected readonly puedeEditar = computed(() => this.sesion.tienePermiso('repartidores', 'editar'));
  protected readonly puedeCrear = computed(() => this.sesion.tienePermiso('repartidores', 'total'));

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/logistica/repartidores';
  }

  protected estado(r: Repartidor): string {
    return !r.activo ? 'inactivo' : r.ausente ? 'vacaciones' : r.estadoRuta === 'en_curso' ? 'en_ruta' : (r.disponibilidad ?? 'baja');
  }

  protected abrir(r?: Repartidor): void {
    this.hecho.set(null);
    this.errorAccion.set(null);
    this.errores.limpiar();
    this.form.set({ id: r?.id ?? 0, nombre: r?.nombre ?? '', apellidos: r?.apellidos ?? '', dni: r?.dni ?? '', telefono: r?.telefono ?? '', cuenta: '', password: '' });
  }

  protected async guardar(f: Formulario): Promise<void> {
    if (!this.valido(f)) return;
    const cuerpo = { nombre: f.nombre, apellidos: f.apellidos, dni: f.dni || null, telefono: f.telefono, ...(f.id ? {} : { cuenta: f.cuenta, password: f.password }) };
    const url = '/api/logistica/repartidores';
    if (await this.accion(() => firstValueFrom(f.id ? this.http.put(`${url}/${f.id}`, cuerpo) : this.http.post(url, cuerpo)), t(f.id ? 'repartidores.guardado' : 'repartidores.creado', { nombre: f.nombre })))
      this.form.set(null);
  }

  private valido(f: Formulario): boolean {
    return this.errores.comprobar({
      nombre: revisar(f.nombre, obligatorio, maximo(100)), telefono: revisar(f.telefono, obligatorio, telefono), dni: revisar(f.dni, dni),
      ...(f.id ? {} : { cuenta: revisar(f.cuenta, obligatorio, cuentaAmason), password: revisar(f.password, obligatorio, password) }),
    });
  }

  protected async disponibilidad(r: Repartidor, valor: string): Promise<void> {
    if (!(await this.accion(() => firstValueFrom(this.http.put(`/api/logistica/repartidores/${r.id}/disponibilidad`, { disponibilidad: valor })), t('repartidores.guardado', { nombre: r.nombre }))))
      this.datos.update((l) => l?.map((x) => ({ ...x })) ?? null);   // el desplegable vuelve a lo que hay de verdad
  }

  protected async activar(r: Repartidor): Promise<void> {
    if (r.activo && !(await this.confirmacion.preguntar({ titulo: t('repartidores.baja.titulo', { nombre: r.nombre }), mensaje: t('repartidores.baja.mensaje'), confirmar: t('repartidores.dar_baja'), peligro: true }))) return;
    await this.accion(() => firstValueFrom(this.http.put(`/api/logistica/repartidores/${r.id}/activo`, { activo: !r.activo })), t('repartidores.guardado', { nombre: r.nombre }));
  }
}
