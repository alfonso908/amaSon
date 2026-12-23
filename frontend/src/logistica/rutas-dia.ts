import { DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { cadaSegundos } from '../app/core/refresco';
import { SesionServicio } from '../app/core/sesion';
import { T, t } from '../app/core/textos';
import { PantallaOficina } from '../app/paginas/admin/comun';
import { Aviso } from '../app/ui/aviso';
import { Confirmacion } from '../app/ui/confirmacion';
import { ContactoRepartidor } from '../app/ui/contacto-repartidor';
import { EstadoVista } from '../app/ui/estado-vista';
import { EtiquetaEstado } from '../app/ui/etiqueta-estado';
import { ElegirRuta } from './elegir-ruta';
import { Planificacion, Repartidor, RutaPlan, hoy } from './modelos';

/** Las rutas de un día: arriba lo que falta por repartir y debajo cada ruta con lo único que toca hacer con ella. */
@Component({
  selector: 'app-rutas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, FormsModule, RouterLink, Aviso, ContactoRepartidor, ElegirRuta, EstadoVista, EtiquetaEstado, T],
  template: `
    <div class="cabecera">
      <h1>{{ 'logistica_app.rutas' | t }}</h1>
      <div class="dia"><label for="rutas-dia">{{ 'mapa_logistica.dia' | t }}</label><input id="rutas-dia" type="date" [min]="hoy" [ngModel]="fecha()" (ngModelChange)="cambiarDia($event)" /></div>
    </div>
    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <section class="panel" aria-labelledby="t-sin">
          <h2 id="t-sin">{{ 'rutas_app.sin_ruta' | t: { n: d.sinRuta.length } }}</h2>
          @if (d.sinRuta.length) {
            <div class="reparto">
              <div>
                <p>{{ 'rutas_app.solo' | t }}</p>
                <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="proponer()">{{ 'rutas_app.solo.boton' | t: { n: d.sinRuta.length } }}</button>
              </div>
              <div>
                <p>{{ 'rutas_app.a_mano' | t }}</p>
                <app-elegir-ruta [paquetes]="elegidos()" [fecha]="fecha()" [version]="version()" (hecho)="repartidos($event)" />
              </div>
            </div>
            <ul class="pendientes">
              @for (p of d.sinRuta; track p.tipo + p.id) {
                <li>
                  @if (p.tipo === 'paquete') { <input type="checkbox" [id]="'p' + p.id" [checked]="marcados().has(p.id)" (change)="marcar(p.id)" /> } @else { <span class="hueco"></span> }
                  <label [attr.for]="p.tipo === 'paquete' ? 'p' + p.id : null"><strong>{{ p.numero }}</strong>@if (p.tipo === 'devolucion') { ({{ 'rutas_app.devolucion' | t }}) } {{ p.destinatario }}, {{ p.direccion }}
                    <small>{{ p.pesoKg | number: '1.0-2' }} kg@if (p.origen) {. {{ 'logistica_app.recoger_en' | t: { origen: p.origen } }}}</small></label>
                </li>
              }
            </ul>
          } @else { <p>{{ 'rutas_app.todo_repartido' | t }}</p> }
        </section>

        @for (r of rutas(); track r.id) {
          <article class="panel ruta" [attr.aria-labelledby]="'r' + r.id">
            <header>
              <h2 [id]="'r' + r.id">{{ r.repartidor }}</h2><app-etiqueta-estado [estado]="r.estado" />
            </header>
            <p>{{ 'rutas_app.resumen' | t: { id: r.id, matricula: r.matricula, n: entregas(r).length, km: (r.distanciaKm | number: '1.0-1') } }}</p>
            @if (r.fecha < fecha()) { <p class="atrasada">{{ 'mapa_logistica.atrasada' | t: { fecha: (r.fecha | date: 'dd/MM/yyyy') } }}</p> }
            @if (r.estado !== 'finalizada') { <app-contacto-repartidor [idRepartidor]="r.idRepartidor" [nombre]="r.repartidor" [telefono]="telefonos()[r.idRepartidor]" /> }
            @if (paso(r); as p) {
              <div class="toca">
                <p>{{ 'rutas_app.paso.' + p | t: { n: porCargar(r).length, quedan: quedan(r) } }}</p>
                <button type="button" class="boton" [class.boton--principal]="p !== 'terminar' || !quedan(r)" [disabled]="ocupado()" (click)="hacer(r, p)">{{ 'rutas_app.boton.' + p | t }}</button>
              </div>
            }
            <details>
              <summary>{{ 'rutas.ver_paradas' | t: { n: r.paradas.length } }}</summary>
              <ol>
                @for (x of r.paradas; track x.tipo + x.id) {
                  <li><a [routerLink]="['/envios', x.numero]">{{ x.numero }}</a> {{ x.destinatario }}, {{ x.direccion }}@if (x.horaEstimada) {. {{ 'mapa_logistica.llegada' | t: { hora: x.horaEstimada.slice(0, 5) } }}} <app-etiqueta-estado [estado]="x.estado" />
                    @if (x.tipo === 'devolucion' && x.estado === 'pendiente' && r.estado === 'en_curso') { <button type="button" class="boton" [disabled]="ocupado()" (click)="recoger(x.id)">{{ 'rutas_app.recoger_devolucion' | t }}</button> }
                    @if (r.estado === 'planificada' && x.tipo !== 'recogida') { <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="quitar(r.id, x.tipo, x.id)">{{ 'rutas_app.quitar' | t }}</button> }</li>
                }
              </ol>
              @if (r.estado === 'planificada') { <button type="button" class="boton boton--texto" [disabled]="ocupado()" (click)="deshacer(r)">{{ 'rutas_app.deshacer' | t }}</button> }
            </details>
          </article>
        }
        <p><a routerLink="/rutas/ajustar">{{ 'rutas_app.ajustar' | t }}</a></p>
      }
    </app-estado-vista>
  `,
  styles: `
    .cabecera { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: end; gap: 0.75rem 2rem; margin-bottom: 1.25rem; }
    h1 { margin: 0; }
    .dia { display: grid; gap: 0.25rem; }
    label { font-weight: 500; }
    app-aviso { display: block; margin-bottom: 1rem; }
    .panel { background: var(--blanco); border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1.25rem; margin-bottom: 1.25rem; }
    .panel h2 { font-size: var(--t-xl); margin: 0 0 0.5rem; }
    .reparto { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 20rem), 1fr)); gap: 1.25rem 2rem; margin-bottom: 1rem; }
    .reparto p { margin: 0 0 0.75rem; }
    .pendientes { list-style: none; margin: 0; padding: 0; border-top: 1px solid var(--borde); }
    .pendientes li { display: flex; align-items: center; gap: 0.75rem; min-height: 44px; padding: 0.375rem 0; border-bottom: 1px solid var(--borde); }
    .pendientes input { width: 1.375rem; height: 1.375rem; min-height: 0; flex: none; }
    .pendientes label { flex: 1; font-weight: 400; padding-block: 0.375rem; }
    .hueco { width: 1.375rem; flex: none; }
    small { display: block; color: var(--texto-secundario); font-size: var(--t-s); }
    .ruta header { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem; }
    .ruta header h2 { margin: 0; }
    .ruta > p { margin: 0.25rem 0 0.75rem; }
    .toca { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem 1.5rem; margin-top: 1rem; padding: 0.875rem 1rem; background: var(--verde-claro); border-radius: var(--radio-control); }
    .toca p { margin: 0; }
    .ruta > .atrasada { color: var(--error); font-weight: 700; }
    summary { cursor: pointer; padding-block: 0.625rem; font-weight: 500; }
    ol { display: grid; gap: 0.625rem; margin: 0 0 0.75rem; padding-left: 1.5rem; }
  `,
})
export class Rutas extends PantallaOficina<Planificacion> {
  private readonly confirmacion = inject(Confirmacion);
  private readonly sesion = inject(SesionServicio);
  protected readonly hoy = hoy();
  protected readonly fecha = signal(hoy());
  protected readonly marcados = signal<ReadonlySet<number>>(new Set());
  protected readonly version = signal(0);
  protected readonly telefonos = signal<Record<number, string | null>>({});
  /** Solo los que siguen sin ruta: al recargar puede que alguno ya la tenga. */
  protected readonly elegidos = computed(() => (this.datos()?.sinRuta ?? []).filter((p) => p.tipo === 'paquete' && this.marcados().has(p.id)).map((p) => p.id));
  /** Primero lo que está por salir, después lo que está en la calle y al final lo terminado. */
  protected readonly rutas = computed(() => {
    const orden = { planificada: 0, en_curso: 1, finalizada: 2 };
    return [...(this.datos()?.rutas ?? [])].sort((a, b) => orden[a.estado] - orden[b.estado] || a.id - b.id);
  });

  constructor() {
    super();
    void this.cargar();
    void this.cargarTelefonos();
    cadaSegundos(20, () => {
      if (!this.ocupado()) void this.cargar();
    });
  }

  protected url(): string {
    return '/api/logistica/planificacion';
  }

  protected override parametros(): Record<string, string | boolean> {
    return { fecha: this.fecha(), atrasadas: true };
  }

  private async cargarTelefonos(): Promise<void> {
    if (!this.sesion.tienePermiso('repartidores')) return;
    try {
      const lista = await firstValueFrom(this.http.get<Repartidor[]>('/api/logistica/repartidores'));
      this.telefonos.set(Object.fromEntries(lista.map((r) => [r.id, r.telefono])));
    } catch {
      // Sin teléfonos la pantalla sigue sirviendo: se ven en Repartidores
    }
  }

  protected cambiarDia(fecha: string): void {
    if (!fecha) return;
    this.fecha.set(fecha);
    this.marcados.set(new Set());
    void this.cargar();
  }

  protected marcar(id: number): void {
    this.marcados.update((s) => {
      const n = new Set(s);
      if (!n.delete(id)) n.add(id);
      return n;
    });
  }

  protected entregas(r: RutaPlan) {
    return r.paradas.filter((p) => p.tipo === 'paquete');
  }

  /** Lo que sale del almacén y aún no está en la furgoneta (lo que se recoge por el camino no cuenta). */
  protected porCargar(r: RutaPlan) {
    const porElCamino = new Set(r.paradas.filter((p) => p.tipo === 'recogida').map((p) => p.id));
    return this.entregas(r).filter((p) => p.estado === 'en_preparacion' && !porElCamino.has(p.id));
  }

  protected quedan(r: RutaPlan): number {
    return this.entregas(r).filter((p) => ['en_preparacion', 'enviado', 'en_reparto'].includes(p.estado)).length;
  }

  protected paso(r: RutaPlan): 'cargar' | 'salir' | 'terminar' | null {
    if (r.estado === 'en_curso') return 'terminar';
    if (r.estado !== 'planificada' || this.fecha() !== hoy()) return null;
    return this.porCargar(r).length ? 'cargar' : 'salir';
  }

  protected async hacer(r: RutaPlan, paso: 'cargar' | 'salir' | 'terminar'): Promise<void> {
    if (paso === 'terminar' && this.quedan(r) && !(await this.confirmacion.preguntar({
      titulo: t('rutas_app.terminar.titulo', { repartidor: r.repartidor }), mensaje: t('rutas_app.terminar.mensaje', { n: this.quedan(r) }), confirmar: t('rutas_app.boton.terminar'), peligro: true })))
      return;
    if (await this.accion(() => this.mandar(`rutas/${r.id}/${paso}`), t(`rutas_app.hecho.${paso}`, { repartidor: r.repartidor }))) this.version.update((v) => v + 1);
  }

  protected async proponer(): Promise<void> {
    let texto = '';
    if (await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ rutas: number; paradas: number; sinSitio: string[]; sinCoordenadas: string[] }>('/api/logistica/rutas/proponer', null, { params: { fecha: this.fecha() } }));
      const fuera = [...r.sinSitio, ...r.sinCoordenadas];
      texto = t(fuera.length ? 'rutas_app.solo.hecho_fuera' : 'rutas_app.solo.hecho', { n: r.paradas, fuera: fuera.join(', ') });
    }, '')) this.repartidos(texto);
  }

  protected repartidos(texto: string): void {
    this.hecho.set(texto);
    this.marcados.set(new Set());
    this.version.update((v) => v + 1);
    void this.cargar();
  }

  protected async quitar(ruta: number, tipo: string, id: number): Promise<void> {
    if (await this.accion(() => this.mandar(`rutas/${ruta}/paradas/quitar`, { tipo, id }), t('rutas_app.hecho.quitar'))) this.version.update((v) => v + 1);
  }

  protected async recoger(id: number): Promise<void> {
    await this.accion(() => this.mandar(`devoluciones/${id}/recoger`), t('rutas_app.hecho.devolucion'));
  }

  protected async deshacer(r: RutaPlan): Promise<void> {
    if (!(await this.confirmacion.preguntar({ titulo: t('rutas_app.deshacer.titulo', { repartidor: r.repartidor }), mensaje: t('rutas_app.deshacer.mensaje'), confirmar: t('rutas_app.deshacer'), peligro: true }))) return;
    if (await this.accion(() => firstValueFrom(this.http.delete(`/api/logistica/rutas/${r.id}`)), t('rutas_app.hecho.deshacer'))) this.version.update((v) => v + 1);
  }

  private mandar(ruta: string, cuerpo: unknown = null): Promise<unknown> {
    return firstValueFrom(this.http.post(`/api/logistica/${ruta}`, cuerpo));
  }
}
