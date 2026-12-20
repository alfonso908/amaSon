import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { bajarTexto } from '../core/ficheros';
import { T, t } from '../core/textos';
import { Aviso } from '../ui/aviso';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { PantallaOficina } from './admin/comun';

const ESTILOS = `
  :host { display: block; }
  h2 { margin: 0 0 0.25rem; font-size: var(--t-l); }
  .intro { max-width: 65ch; margin: 0 0 1rem; }
  .barra { display: flex; flex-wrap: wrap; gap: 0.75rem 1rem; align-items: end; margin-bottom: 1rem; }
  .barra > div { display: grid; gap: 0.375rem; }
  label { font-weight: 500; }
  .lista { list-style: none; margin: 0; padding: 0; }
  .lista > li { padding: 0.75rem 0; border-top: 1px solid var(--borde); }
  .cabecera { display: flex; flex-wrap: wrap; gap: 0.25rem 1rem; align-items: center; }
  summary { padding: 0.625rem 0; width: fit-content; font-weight: 500; color: var(--verde-oscuro); cursor: pointer; }
  app-etiqueta-estado { margin-left: 0.375rem; }
  details ul { margin: 0; padding-left: 1.25rem; display: grid; gap: 0.375rem; overflow-wrap: anywhere; }
  app-aviso { display: block; margin-bottom: 1rem; }
`;

interface RemesasGuardadas {
  disponible: boolean;
  remesas: { id: string; creada: string; cobro: string; total: number; recibos: { titular: string; importe: number; concepto: string }[] }[];
}

/** Los ficheros de recibos ya preparados para el banco: buscar dentro de ellos y volver a descargarlos. */
@Component({
  selector: 'app-remesas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, T, Aviso, EstadoVista],
  template: `
    @if (error() || datos()?.disponible) {
      <section aria-labelledby="titulo-remesas">
        <h2 id="titulo-remesas">{{ 'historico.remesas' | t }}</h2>
        <p class="intro">{{ 'historico.remesas.texto' | t }}</p>
        <form class="barra" (ngSubmit)="cargar()">
          <div><label for="q-remesas">{{ 'historico.remesas.buscar' | t }}</label>
            <input id="q-remesas" name="texto" type="search" maxlength="100" autocomplete="off" [(ngModel)]="texto" /></div>
          <button type="submit" class="boton" [disabled]="cargando()">{{ 'historico.buscar' | t }}</button>
        </form>
        @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}
        <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.remesas?.length" [textoVacio]="'historico.vacio' | t" (reintentar)="cargar()">
          <ul class="lista">
            @for (r of datos()?.remesas; track r.id) {
              <li>
                <div class="cabecera">
                  <strong>{{ 'historico.remesas.cobro' | t: { fecha: (r.cobro | date: ('formato.fecha' | t)) ?? '' } }}</strong>
                  <span>{{ r.total | currency }}</span>
                  <span class="secundario">{{ 'historico.remesas.creada' | t: { fecha: (r.creada | date: ('formato.dia_hora' | t)) ?? '' } }}</span>
                  <button type="button" class="boton" [disabled]="ocupado()" (click)="bajar(r.id)" [attr.aria-label]="'historico.remesas.bajar_id' | t: { id: r.id }">{{ 'historico.remesas.bajar' | t }}</button>
                </div>
                <details>
                  <summary>{{ 'historico.remesas.recibos' | t: { n: r.recibos.length } }}</summary>
                  <ul>@for (x of r.recibos; track $index) {<li>{{ x.titular }}: {{ x.importe | currency }}. {{ x.concepto }}</li>}</ul>
                </details>
              </li>
            }
          </ul>
        </app-estado-vista>
      </section>
    }
  `,
  styles: ESTILOS,
})
export class Remesas extends PantallaOficina<RemesasGuardadas> {
  protected texto = '';

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/admin/recibos/historico';
  }

  protected override parametros() {
    return { texto: this.texto.trim() };
  }

  protected async bajar(id: string): Promise<void> {
    await this.accion(async () => {
      const f = await firstValueFrom(this.http.get<{ nombre: string; xml: string }>(`/api/admin/recibos/historico/${id}`));
      bajarTexto(f.xml, f.nombre, 'application/xml');
    }, '', false);
  }
}

interface RutasTerminadas {
  disponible: boolean;
  rutas: {
    id: number; fecha: string; repartidor: string; matricula: string; horaInicio: string | null; horaFin: string | null; distanciaKm: number | null; sinHacer: number;
    paradas: { orden: number; tipo: 'paquete' | 'devolucion' | 'recogida'; numero: string; estado: string; cp: string | null }[];
  }[];
}

/** Cómo quedaron las rutas terminadas, aunque después un paquete haya pasado a otra ruta. */
@Component({
  selector: 'app-rutas-terminadas',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, DecimalPipe, FormsModule, T, EstadoVista, EtiquetaEstado],
  template: `
    @if (error() || datos()?.disponible) {
      <section aria-labelledby="titulo-terminadas">
        <h2 id="titulo-terminadas">{{ 'historico.rutas' | t }}</h2>
        <p class="intro">{{ 'historico.rutas.texto' | t }}</p>
        <form class="barra" (ngSubmit)="cargar()">
          <div><label for="q-terminadas">{{ 'historico.rutas.buscar' | t }}</label>
            <input id="q-terminadas" name="numero" type="search" maxlength="20" autocomplete="off" placeholder="AMS000000001" [(ngModel)]="numero" /></div>
          <button type="submit" class="boton" [disabled]="cargando()">{{ 'historico.buscar' | t }}</button>
        </form>
        <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.rutas?.length" [textoVacio]="'historico.vacio' | t" (reintentar)="cargar()">
          <ul class="lista">
            @for (r of datos()?.rutas; track r.id) {
              <li>
                <div class="cabecera">
                  <strong>{{ 'mapa_logistica.ruta' | t: { id: r.id } }}, {{ r.fecha | date: ('formato.fecha' | t) }}</strong>
                  <span>{{ r.repartidor }}, {{ r.matricula }}</span>
                  @if (r.horaInicio && r.horaFin) {<span>{{ r.horaInicio.slice(0, 5) }} - {{ r.horaFin.slice(0, 5) }}</span>}
                  @if (r.distanciaKm) {<span>{{ r.distanciaKm | number: '1.0-1' }} km</span>}
                </div>
                <details>
                  <summary>{{ (r.sinHacer ? 'historico.rutas.paradas_sin' : 'historico.rutas.paradas') | t: { n: r.paradas.length, sin: r.sinHacer } }}</summary>
                  <ul>@for (p of r.paradas; track $index) {<li>{{ pasa[p.tipo] | t }} {{ p.numero }}@if (p.cp) { ({{ p.cp }})} <app-etiqueta-estado [estado]="p.estado" /></li>}</ul>
                </details>
              </li>
            }
          </ul>
        </app-estado-vista>
      </section>
    }
  `,
  styles: ESTILOS,
})
export class RutasTerminadasLista extends PantallaOficina<RutasTerminadas> {
  protected numero = '';
  protected readonly pasa = { paquete: 'rutas.entregar', devolucion: 'rutas.recoger', recogida: 'rutas.recoger_paquete' };

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/logistica/rutas/terminadas';
  }

  protected override parametros() {
    return { numero: this.numero.trim() };
  }
}
