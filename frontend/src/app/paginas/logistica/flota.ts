import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { SesionServicio } from '../../core/sesion';
import { T } from '../../core/textos';

interface Base { idAlmacen: number; nombre: string; direccion: string; ciudad: string; codigoPostal: string; activo: boolean }
interface Vehiculo { idVehiculo: number; idAlmacen: number; matricula: string; tipo: string; capacidadKg: number; estado: string }

@Component({
  selector: 'app-flota', imports: [FormsModule, T], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ 'flota.titulo' | t }}</h1>
    <p role="status">{{ aviso() }}</p>
    <div class="columnas">
      <section>
        <h2>{{ 'flota.bases' | t }}</h2>
        @if (editar) {
          <form (ngSubmit)="guardar('almacenes', base.idAlmacen, base)" ngNativeValidate>
            <label>Nombre<input name="nombre" required maxlength="100" [(ngModel)]="base.nombre"></label>
            <label>Dirección<input name="direccion" required maxlength="255" [(ngModel)]="base.direccion"></label>
            <label>Ciudad<input name="ciudad" required maxlength="100" [(ngModel)]="base.ciudad"></label>
            <label>Código postal<input name="cp" required pattern="[0-9]{5}" inputmode="numeric" [(ngModel)]="base.codigoPostal"></label>
            <label><input type="checkbox" name="activa" [(ngModel)]="base.activo"> Activa</label>
            <button class="boton boton--oscuro" [disabled]="ocupado()">{{ 'flota.guardar' | t }}</button>
            @if (base.idAlmacen) { <button class="boton" type="button" (click)="base=nueva()">Cancelar</button> }
          </form>
        }
        @for (a of bases(); track a.idAlmacen) {
          <article><strong>{{ a.nombre }} {{ a.activo ? '' : ' · Baja' }}</strong>
            <p>{{ a.direccion }}, {{ a.codigoPostal }} {{ a.ciudad }}</p>
            @if (editar) { <button class="boton" (click)="seleccionar(a)">{{ 'admin.editar' | t }}</button> }
            @if (total) { <button class="boton" [disabled]="ocupado()" (click)="borrar('almacenes', a.idAlmacen, a.nombre)">{{ 'flota.eliminar' | t }}</button> }
          </article>
        }
      </section>
      <section>
        <h2>{{ 'flota.vehiculos' | t }}</h2>
        @if (editar) {
          <form (ngSubmit)="guardar('vehiculos', vehiculo.idVehiculo, vehiculo)" ngNativeValidate>
            <label>Matrícula<input name="matricula" required maxlength="10" [(ngModel)]="vehiculo.matricula"></label>
            <label>Tipo<select name="tipo" [(ngModel)]="vehiculo.tipo"><option value="furgoneta">Furgoneta</option><option value="camion">Camión</option><option value="moto">Moto</option></select></label>
            <label>Capacidad (kg)<input name="kg" type="number" step="0.01" min="0.01" max="999999.99" required [(ngModel)]="vehiculo.capacidadKg"></label>
            <label>Base<select name="base" required [(ngModel)]="vehiculo.idAlmacen">
              <option [ngValue]="0" disabled>Elige una base</option>
              @for (a of bases(); track a.idAlmacen) { <option [ngValue]="a.idAlmacen" [disabled]="!a.activo">{{ a.nombre }}</option> }
            </select></label>
            <label><input type="checkbox" name="baja" [(ngModel)]="vehiculo.baja"> De baja</label>
            <button class="boton boton--oscuro" [disabled]="ocupado() || !vehiculo.idAlmacen">{{ 'flota.guardar' | t }}</button>
            @if (vehiculo.idVehiculo) { <button class="boton" type="button" (click)="vehiculo=nuevo()">Cancelar</button> }
          </form>
        }
        @for (v of vehiculos(); track v.idVehiculo) {
          <article><strong>{{ v.matricula }} · {{ v.tipo }} · {{ v.capacidadKg }} kg</strong>
            <p>{{ nombre(v.idAlmacen) }} · {{ v.estado }}</p>
            @if (editar) { <button class="boton" (click)="seleccionarVehiculo(v)">{{ 'admin.editar' | t }}</button> }
            @if (total) { <button class="boton" [disabled]="ocupado()" (click)="borrar('vehiculos', v.idVehiculo, v.matricula)">{{ 'flota.eliminar' | t }}</button> }
          </article>
        }
      </section>
    </div>`,
  styles: `
    .columnas { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,23rem),1fr)); gap:2rem }
    form { display:flex; flex-wrap:wrap; gap:.8rem; align-items:end }
    label { flex:1 1 11rem; min-width:0 }
    input:not([type=checkbox]),select { display:block; width:100%; min-width:0; padding:.55rem }
    article { padding:1rem 0; border-top:1px solid #bac4cb; margin-top:1rem; overflow-wrap:anywhere }
    button { margin-right:.4rem }
  `
})
export class Flota {
  private http = inject(HttpClient);
  private sesion = inject(SesionServicio);
  editar = this.sesion.tienePermiso('vehiculos','editar');
  total = this.sesion.tienePermiso('vehiculos','total');
  bases = signal<Base[]>([]);
  vehiculos = signal<Vehiculo[]>([]);
  aviso = signal('');
  ocupado = signal(false);
  nueva() { return { idAlmacen:0, nombre:'', direccion:'', ciudad:'', codigoPostal:'', activo:true }; }
  nuevo() { return { idVehiculo:0, idAlmacen:0, matricula:'', tipo:'camion', capacidadKg:1000, baja:false }; }
  base = this.nueva();
  vehiculo = this.nuevo();
  seleccionar(a: Base) { this.base = {...a}; }
  seleccionarVehiculo(v: Vehiculo) { this.vehiculo = {...v, baja:v.estado==='baja'}; }
  nombre(id: number) { return this.bases().find(a => a.idAlmacen===id)?.nombre ?? 'Sin base'; }

  constructor() { void this.actualizar(); }
  async actualizar(operacion?: () => Promise<unknown>) {
    this.ocupado.set(true);
    try {
      if (operacion) await operacion();
      this.bases.set(await firstValueFrom(this.http.get<Base[]>('/api/logistica/almacenes')));
      this.vehiculos.set(await firstValueFrom(this.http.get<Vehiculo[]>('/api/logistica/vehiculos')));
      this.aviso.set(operacion ? 'Cambios guardados.' : '');
    } catch (e) { this.aviso.set(mensajeDeError(e)); }
    finally { this.ocupado.set(false); }
  }
  guardar(tipo: string, id: number, datos: object) {
    const url = '/api/logistica/' + tipo;
    void this.actualizar(async () => {
      await firstValueFrom(id ? this.http.put(url+'/'+id,datos) : this.http.post(url,datos));
      if (tipo==='almacenes') this.base=this.nueva(); else this.vehiculo=this.nuevo();
    });
  }
  borrar(tipo: string, id: number, nombre: string) {
    if (confirm('¿Eliminar ' + nombre + '?')) void this.actualizar(() => firstValueFrom(this.http.delete('/api/logistica/'+tipo+'/'+id)));
  }
}
