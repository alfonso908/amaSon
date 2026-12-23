import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../app/core/errores';
import { T, t } from '../app/core/textos';
import { Aviso } from '../app/ui/aviso';
import { Planificacion, hoy } from './modelos';

/** Quién lleva estos paquetes: una ruta que aún no ha salido o una nueva, con su repartidor y su furgoneta. */
@Component({
  selector: 'app-elegir-ruta',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, T],
  template: `
    @if (error()) { <app-aviso tipo="error">{{ error() }}</app-aviso> }
    @if (plan(); as p) {
      <form (ngSubmit)="guardar()">
        <div><label for="er-quien">{{ 'elegir_ruta.quien' | t }}</label>
          <select id="er-quien" name="quien" [(ngModel)]="quien" (ngModelChange)="sugerir()">
            @for (r of rutas(); track r.id) { <option [value]="'ruta-' + r.id">{{ 'elegir_ruta.con' | t: { repartidor: r.repartidor, n: r.paradas.length } }}</option> }
            @for (r of libres(); track r.id) { <option [value]="'nuevo-' + r.id">{{ 'elegir_ruta.libre' | t: { repartidor: r.nombre } }}</option> }
          </select></div>
        @if (quien.startsWith('nuevo-')) {
          <div><label for="er-furgoneta">{{ 'elegir_ruta.furgoneta' | t }}</label>
            <select id="er-furgoneta" name="furgoneta" [(ngModel)]="vehiculo">@for (v of furgonetas(); track v.id) { <option [ngValue]="v.id">{{ v.matricula }}, {{ v.capacidadKg }} kg</option> }</select></div>
        }
        @if (rutas().length || (libres().length && furgonetas().length)) {
          <button type="submit" class="boton boton--principal" [disabled]="ocupado() || !paquetes().length">{{ 'elegir_ruta.boton' | t: { n: paquetes().length } }}</button>
        } @else { <p>{{ 'elegir_ruta.nadie' | t }}</p> }
      </form>
    }
  `,
  styles: `
    form { display: flex; flex-wrap: wrap; align-items: end; gap: 0.75rem 1rem; }
    form > div { display: grid; gap: 0.25rem; }
    label { font-weight: 500; }
    p { margin: 0; }
    app-aviso { display: block; margin-bottom: 0.75rem; }
  `,
})
export class ElegirRuta {
  readonly paquetes = input.required<number[]>();
  readonly fecha = input(hoy());
  /** Cambia cuando hay que volver a mirar quién está libre. */
  readonly version = input(0);
  readonly hecho = output<string>();
  private readonly http = inject(HttpClient);
  protected readonly plan = signal<Planificacion | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly ocupado = signal(false);
  protected quien = '';
  protected vehiculo: number | null = null;

  protected readonly rutas = computed(() => (this.plan()?.rutas ?? []).filter((r) => r.estado === 'planificada'));
  protected readonly libres = computed(() => (this.plan()?.repartidores ?? []).filter((r) => r.disponibilidad === 'disponible' && !r.ausente && !r.idRuta));
  protected readonly furgonetas = computed(() =>
    (this.plan()?.vehiculos ?? []).filter((v) => !v.idRuta && (v.estado === 'disponible' || (v.estado === 'en_ruta' && this.fecha() > hoy()))));

  constructor() {
    effect(() => {
      this.fecha();
      this.version();
      untracked(() => void this.cargar());
    });
  }

  private async cargar(): Promise<void> {
    try {
      this.plan.set(await firstValueFrom(this.http.get<Planificacion>('/api/logistica/planificacion', { params: { fecha: this.fecha(), atrasadas: true } })));
      const opciones = [...this.rutas().map((r) => `ruta-${r.id}`), ...this.libres().map((r) => `nuevo-${r.id}`)];
      if (!opciones.includes(this.quien)) this.quien = opciones[0] ?? '';
      this.sugerir();
    } catch (e) {
      this.error.set(mensajeDeError(e));
    }
  }

  protected sugerir(): void {
    if (!this.furgonetas().some((v) => v.id === this.vehiculo)) this.vehiculo = this.furgonetas()[0]?.id ?? null;
  }

  protected async guardar(): Promise<void> {
    this.ocupado.set(true);
    this.error.set(null);
    const [tipo, id] = this.quien.split('-');
    const puestos: number[] = [];
    try {
      if (tipo === 'ruta')
        for (const paquete of this.paquetes()) {
          await firstValueFrom(this.http.post(`/api/logistica/rutas/${id}/paradas`, { tipo: 'paquete', id: paquete }));
          puestos.push(paquete);
        }
      else
        await firstValueFrom(this.http.post('/api/logistica/rutas', { fecha: this.fecha(), idRepartidor: +id, idVehiculo: this.vehiculo, paquetes: this.paquetes() }));
      this.hecho.emit(t('elegir_ruta.hecho'));
    } catch (e) {
      this.error.set(mensajeDeError(e));
      // Si alguno sí ha entrado, la lista de quien nos usa ya no es la misma
      if (puestos.length) this.hecho.emit(t('elegir_ruta.a_medias', { n: puestos.length, total: this.paquetes().length }));
    } finally {
      this.ocupado.set(false);
      void this.cargar();
    }
  }
}
