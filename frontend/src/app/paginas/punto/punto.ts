import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { ResumenPunto } from '../../core/modelos';
import { T, t } from '../../core/textos';
import { codigoEntrega, dni, obligatorio, revisar } from '../../core/validar';
import { CampoError, Errores } from '../../ui/error-campo';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { Escaner } from '../../ui/escaner';
import { EstadoVista } from '../../ui/estado-vista';
import { DatosEtiqueta, EtiquetaQr } from '../../ui/etiqueta-qr';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { Firma } from '../../ui/firma';
import { Solicitudes } from '../../ui/solicitudes';

/**
 * Pantalla del punto de recogida: paquetes que esperan, entregarlos con código, DNI y firma, recibir devoluciones,
 * imprimir sus etiquetas con QR, ver las comisiones y escribir a la oficina. La API comprueba que todo es de su punto.
 */
@Component({
  selector: 'app-punto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'contenedor pagina' },
  imports: [FormsModule, CurrencyPipe, DatePipe, Aviso, CampoError, Escaner, EstadoVista, EtiquetaQr, EtiquetaEstado, Firma, Solicitudes, T],
  template: `
    <h1>{{ datos()?.nombre ?? ('punto.titulo' | t) }}</h1>

    @if (hecho()) { <app-aviso tipo="exito">{{ hecho() }}</app-aviso> }
    @if (errorAccion()) { <app-aviso tipo="error">{{ errorAccion() }}</app-aviso> }
    @if (etiqueta(); as e) { <app-etiqueta-qr id="etiqueta-qr" [datos]="e" (cerrar)="etiqueta.set(null)" /> }

    <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
      @if (datos(); as d) {
        <div class="columnas">
          <section class="bloque bloque--destacado" aria-labelledby="titulo-entregar">
            <h2 id="titulo-entregar">{{ 'punto.entregar' | t }}</h2>
            @if (aEntregar(); as numero) {
              <form class="formulario" (ngSubmit)="entregar()">
                <p>{{ 'punto.entregar.paquete' | t: { numero } }}</p>
                <div class="campo">
                  <label for="codigo-recogida">{{ 'reparto.entrega.codigo' | t }}</label>
                  <input id="codigo-recogida" name="codigo" [(ngModel)]="entrega.codigo" inputmode="numeric" maxlength="4" autocomplete="off" required campoError="codigo" [errores]="errores" />
                  <span class="pequeno secundario">{{ 'reparto.entrega.codigo.ayuda' | t }}</span>
                </div>
                <div class="campo">
                  <label for="dni-recoge">{{ 'reparto.entrega.dni' | t }}</label>
                  <input id="dni-recoge" name="dni" [(ngModel)]="entrega.dni" maxlength="9" autocapitalize="characters" autocomplete="off" required campoError="dni" [errores]="errores" />
                </div>
                <app-firma #firma [etiqueta]="'reparto.entrega.firma' | t" campoError="firma" [errores]="errores" (pointerdown)="errores.quitar('firma')" />
                <div class="formulario__acciones">
                  <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'reparto.entrega.confirmar' | t }}</button>
                  <button type="button" class="boton boton--texto" (click)="aEntregar.set(null)">{{ 'reparto.cerrar' | t }}</button>
                </div>
              </form>
            } @else {
              <p class="pequeno secundario">{{ 'punto.entregar.texto' | t }}</p>
              <app-escaner [ocupado]="ocupado()" [boton]="'punto.continuar' | t" (leido)="aEntregar.set($event)" />
            }
          </section>

          <section class="bloque" aria-labelledby="titulo-devolucion">
            <h2 id="titulo-devolucion">{{ 'punto.devolucion' | t }}</h2>
            <p class="pequeno secundario">{{ 'punto.devolucion.texto' | t }}</p>
            <form class="formulario" (ngSubmit)="recibirDevolucion()">
              <div class="campo">
                <label for="dev-numero">{{ 'pruebas.numero' | t }}</label>
                <input id="dev-numero" name="numero" [(ngModel)]="devolucion.numero" autocapitalize="characters" autocomplete="off" placeholder="AMS000000001" maxlength="64" required campoError="numero" [errores]="errores" />
              </div>
              <div class="campo">
                <label for="dev-motivo">{{ 'punto.devolucion.motivo' | t }}</label>
                <input id="dev-motivo" name="motivo" [(ngModel)]="devolucion.motivo" maxlength="255" aria-describedby="dev-motivo-ayuda" />
                <p id="dev-motivo-ayuda" class="pequeno secundario">{{ 'punto.devolucion.motivo.ayuda' | t }}</p>
              </div>
              <div><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'punto.devolucion.recibir' | t }}</button></div>
            </form>
          </section>

          <section class="bloque" aria-labelledby="titulo-reembolso">
            <h2 id="titulo-reembolso">{{ 'punto.reembolso' | t }}</h2>
            <p class="pequeno secundario">{{ 'punto.reembolso.texto' | t }}</p>
            <form class="formulario" (ngSubmit)="reembolsar()">
              <div class="campo">
                <label for="ree-numero">{{ 'pruebas.numero' | t }}</label>
                <input id="ree-numero" name="numeroReembolso" [(ngModel)]="reembolso.numero" autocapitalize="characters" autocomplete="off" placeholder="AMS000000001" maxlength="64" required campoError="numeroReembolso" [errores]="errores" />
              </div>
              <div class="campo">
                <label for="ree-codigo">{{ 'punto.reembolso.codigo' | t }}</label>
                <input id="ree-codigo" name="codigoReembolso" [(ngModel)]="reembolso.codigo" inputmode="numeric" autocomplete="off" maxlength="4" required campoError="codigoReembolso" [errores]="errores" />
              </div>
              <div><button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">{{ 'punto.reembolso.ver' | t }}</button></div>
            </form>
          </section>
        </div>

        <section aria-labelledby="titulo-espera">
          <h2 id="titulo-espera">{{ 'punto.espera' | t: { n: d.enEspera.length } }}</h2>
          @if (d.enEspera.length === 0) {
            <p class="vacio">{{ 'punto.espera.vacio' | t }}</p>
          } @else {
            <ul class="tarjetas">
              @for (p of d.enEspera; track p.id) {
                <li class="tarjeta" [class.tarjeta--aviso]="p.fueraDePlazo">
                  <p class="tarjeta__numero">{{ p.numero }}</p>
                  <p>{{ p.destinatario }}</p>
                  <p class="pequeno secundario">{{ 'punto.de' | t: { empresa: p.empresa } }}</p>
                  <p class="pequeno" [class.fuera]="p.fueraDePlazo">
                    {{ (p.fueraDePlazo ? 'punto.espera.fuera' : 'punto.espera.dias') | t: { dias: p.dias, plazo: d.diasPlazo } }}
                  </p>
                  <div class="tarjeta__acciones">
                    <button type="button" class="boton boton--principal" [disabled]="ocupado()" (click)="abrirEntrega(p.numero)">{{ 'reparto.entregar' | t }}</button>
                    <button type="button" class="boton" (click)="imprimir(p.codigoQr, p.numero, [p.destinatario, t('punto.etiqueta.recoger')])">{{ 'punto.etiqueta' | t }}</button>
                  </div>
                </li>
              }
            </ul>
          }
        </section>

        <section aria-labelledby="titulo-devoluciones">
          <h2 id="titulo-devoluciones">{{ 'punto.devoluciones' | t }}</h2>
          @if (d.devoluciones.length === 0) {
            <p class="vacio">{{ 'punto.devoluciones.vacio' | t }}</p>
          } @else {
            <ul class="tarjetas">
              @for (dv of d.devoluciones; track dv.id) {
                <li class="tarjeta">
                  <div class="tarjeta__cabecera"><p class="tarjeta__numero">{{ dv.numero }}</p><app-etiqueta-estado [estado]="dv.estado" /></div>
                  <p>{{ dv.motivo }}</p>
                  <p class="pequeno secundario">{{ dv.fecha | date: 'dd/MM/yyyy HH:mm' }}. {{ 'punto.devolver_a' | t: { empresa: dv.empresa } }}</p>
                  @if (dv.estado === 'pendiente') {
                    <div class="tarjeta__acciones">
                      <button type="button" class="boton" (click)="imprimir(dv.codigoQr, dv.numero, [t('punto.devolver_a', { empresa: dv.empresa }), t('punto.etiqueta.devolucion')])">{{ 'punto.etiqueta' | t }}</button>
                    </div>
                  }
                </li>
              }
            </ul>
          }
        </section>

        <section aria-labelledby="titulo-comisiones">
          <h2 id="titulo-comisiones">{{ 'punto.comisiones' | t }}</h2>
          <p>
            {{ 'punto.comisiones.resumen' | t: { pendiente: (d.comisionPendiente | currency: 'EUR'), pagada: (d.comisionPagada | currency: 'EUR') } }}
            @if (d.porcentajeComision !== null) { {{ 'punto.comisiones.porcentaje' | t: { n: d.porcentajeComision } }} }
          </p>
          @if (d.comisiones.length === 0) {
            <p class="vacio">{{ 'punto.comisiones.vacio' | t }}</p>
          } @else {
            <div class="tabla-contenedor">
              <table class="tabla">
                <caption class="solo-lectores">{{ 'punto.comisiones' | t }}</caption>
                <thead><tr><th scope="col">{{ 'punto.col.fecha' | t }}</th><th scope="col">{{ 'rutas.col.numero' | t }}</th><th scope="col">{{ 'punto.col.importe' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th></tr></thead>
                <tbody>
                  @for (c of d.comisiones; track c.id) {
                    <tr>
                      <td>{{ c.fecha | date: 'dd/MM/yyyy' }}</td>
                      <td>{{ c.numero }}</td>
                      <td>{{ c.importe | currency: 'EUR' }}</td>
                      <td><app-etiqueta-estado [estado]="c.pagada ? 'pagada' : 'pendiente'" /></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </section>
      }
    </app-estado-vista>

    <app-solicitudes class="separado" [etiquetas]="['incidencia', 'cambio_datos', 'otro']" />
  `,
  styles: `
    :host { display: grid; gap: 1.5rem; }
    h1, h2, p { margin: 0; }
    h2 { font-size: var(--t-l); margin-bottom: 0.75rem; }
    section { display: grid; gap: 0.5rem; align-content: start; }
    .columnas { display: grid; grid-template-columns: repeat(auto-fit, minmax(20rem, 1fr)); gap: 1.25rem; align-items: start; }
    .bloque { padding: 1rem; border: 1px solid var(--borde); border-radius: var(--radio-panel); background: var(--blanco); }
    .bloque--destacado { border: 2px solid var(--verde-oscuro); }
    .campo { display: grid; gap: 0.25rem; }
    .campo label { font-weight: 500; }
    .vacio { padding: 1.25rem; border: 1px dashed #b8c4b5; border-radius: var(--radio-panel); text-align: center; }
    .tarjetas { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(16rem, 1fr)); gap: 0.75rem; }
    .tarjeta { display: grid; gap: 0.25rem; padding: 1rem; border: 1px solid var(--borde); border-left: 6px solid var(--verde-oscuro); border-radius: var(--radio-panel); background: var(--blanco); }
    .tarjeta--aviso { border-left-color: var(--melocoton); }
    .tarjeta__cabecera { display: flex; justify-content: space-between; gap: 0.5rem; align-items: center; }
    .tarjeta__numero { font-weight: 700; letter-spacing: 0.03em; }
    .tarjeta__acciones { display: flex; flex-wrap: wrap; gap: 0.5rem; margin-top: 0.5rem; }
    .fuera { font-weight: 700; color: #8a3a1c; }
    .separado { display: block; padding-top: 1rem; border-top: 1px solid var(--borde); }
  `,
})
export class Punto {
  private readonly http = inject(HttpClient);
  private readonly firma = viewChild<Firma>('firma');
  protected readonly t = t;

  protected readonly datos = signal<ResumenPunto | null>(null);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);
  protected readonly hecho = signal<string | null>(null);
  /** Número (o QR) del paquete que se está entregando. */
  protected readonly aEntregar = signal<string | null>(null);
  protected readonly etiqueta = signal<DatosEtiqueta | null>(null);

  protected readonly errores = new Errores();
  protected entrega = { codigo: '', dni: '' };
  protected devolucion = { numero: '', motivo: '' };
  protected reembolso = { numero: '', codigo: '' };
  private readonly confirmacion = inject(Confirmacion);

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.error.set(null);
    this.http.get<ResumenPunto>('/api/punto').subscribe({
      next: (d) => {
        this.datos.set(d);
        this.cargando.set(false);
      },
      error: (e) => {
        this.error.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  protected imprimir(codigoQr: string, numero: string, lineas: string[]): void {
    this.etiqueta.set({ codigoQr, numero, lineas });
    this.mostrar('etiqueta-qr');
  }

  protected abrirEntrega(numero: string): void {
    this.aEntregar.set(numero);
    this.mostrar('titulo-entregar');
  }

  /** El formulario o la etiqueta salen arriba: se lleva la vista hasta ellos tras pintarlos. */
  private mostrar(id: string): void {
    setTimeout(() => document.getElementById(id)?.scrollIntoView({ block: 'start' }), 0);
  }

  protected async entregar(): Promise<void> {
    const firma = this.firma();
    const bien = this.errores.comprobar({
      codigo: revisar(this.entrega.codigo, obligatorio, codigoEntrega), dni: revisar(this.entrega.dni, obligatorio, dni),
      firma: !firma || firma.vacia() ? t('reparto.entrega.falta_firma') : null,
    });
    if (!bien || !firma) return;
    const cuerpo = { codigo: this.aEntregar(), codigoRecogida: this.entrega.codigo.trim(), dni: this.entrega.dni.trim(), firma: firma.png() };
    await this.accion(async () => {
      const r = await firstValueFrom(this.http.post<{ numero: string }>('/api/punto/entregar', cuerpo));
      this.aEntregar.set(null);
      this.entrega = { codigo: '', dni: '' };
      return t('reparto.entregado', { numero: r.numero });
    });
  }

  protected async recibirDevolucion(): Promise<void> {
    if (!this.errores.comprobar({ numero: revisar(this.devolucion.numero, obligatorio) })) return;
    const numero = this.devolucion.numero.trim().toUpperCase();
    await this.accion(async () => {
      await firstValueFrom(this.http.post('/api/punto/devoluciones', { codigo: numero, motivo: this.devolucion.motivo }));
      this.devolucion = { numero: '', motivo: '' };
      return t('punto.devolucion.recibida', { numero });
    });
  }

  /** Primero se enseña cuánto es; solo al confirmar queda como entregado. */
  protected async reembolsar(): Promise<void> {
    const { numero, codigo } = this.reembolso;
    if (!this.errores.comprobar({ numeroReembolso: revisar(numero, obligatorio), codigoReembolso: revisar(codigo, obligatorio, codigoEntrega) })) return;
    const pedir = (pagar: boolean) => firstValueFrom(this.http.post<{ numero: string; cliente: string; importe: number }>('/api/punto/reembolsos',
      { codigo: numero.trim(), codigoRecogida: codigo.trim(), pagar }));
    const euros = (n: number) => n.toLocaleString('es-ES', { style: 'currency', currency: 'EUR' });
    let r: { numero: string; cliente: string; importe: number } | null = null;
    await this.accion(async () => {
      r = await pedir(false);
      return '';
    }, false);
    if (!r) return;
    const { importe, cliente } = r as { importe: number; cliente: string };
    const ok = await this.confirmacion.preguntar({
      titulo: t('punto.reembolso.titulo', { importe: euros(importe) }),
      mensaje: t('punto.reembolso.mensaje', { importe: euros(importe), cliente }),
      confirmar: t('punto.reembolso.entregado'),
    });
    if (!ok) return;
    await this.accion(async () => {
      await pedir(true);
      this.reembolso = { numero: '', codigo: '' };
      return t('punto.reembolso.hecho', { importe: euros(importe), cliente });
    });
  }

  private async accion(hacer: () => Promise<string>, recargar = true): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    this.hecho.set(null);
    try {
      this.hecho.set(await hacer());
      if (recargar) this.cargar();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
    } finally {
      this.ocupado.set(false);
    }
  }
}
