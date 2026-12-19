import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { SesionServicio } from '../../core/sesion';
import { T, t } from '../../core/textos';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { EstadoVista } from '../../ui/estado-vista';
import { EtiquetaEstado } from '../../ui/etiqueta-estado';
import { ESTILOS_OFICINA, PantallaOficina } from '../admin/comun';

interface DevolucionAdmin {
  id: number;
  numero: string;
  idPedido: number | null;
  cliente: string;
  productos: string[];
  motivo: string | null;
  estado: string;
  fecha: string;
  fechaRecogida: string | null;
  franjaRecogida: string | null;
  punto: string | null;
  verificada: boolean;
  reembolso: number | null;
  efectivo: number | null;
  fechaReembolso: string | null;
}

interface Reembolso {
  tarjeta: number;
  efectivo: number;
  dejaDeDeberse: number;
}

/** Lo que vuelve de los clientes. Al llegar al almacén, logística comprueba el paquete y se reembolsa. */
@Component({
  selector: 'app-devoluciones',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CurrencyPipe, DatePipe, FormsModule, Aviso, EstadoVista, EtiquetaEstado, T],
  template: `
    <h1>{{ 'devoluciones.titulo' | t }}</h1>
    <p class="intro secundario">{{ 'devoluciones.texto' | t }}</p>
    @if (hecho(); as h) {<app-aviso tipo="exito">{{ h }}</app-aviso>}
    @if (errorAccion(); as e) {<app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>}

    <div class="barra">
      <div>
        <label for="dev-estado">{{ 'comun.estado' | t }}</label>
        <select id="dev-estado" [(ngModel)]="estado" (ngModelChange)="cargar()">
          <option value="">{{ 'oficina.todos' | t }}</option>
          @for (e of estados; track e) {<option [value]="e">{{ 'estado.' + e | t }}</option>}
        </select>
      </div>
    </div>

    <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="!datos()?.length" [textoVacio]="'devoluciones.vacio' | t" (reintentar)="cargar()">
      <div class="tabla-contenedor">
        <table class="tabla tabla--tarjetas">
          <caption class="solo-lectores">{{ 'devoluciones.titulo' | t }}</caption>
          <thead>
            <tr>
              <th scope="col">{{ 'devoluciones.paquete' | t }}</th><th scope="col">{{ 'mis_pedidos.devolucion.motivo' | t }}</th>
              <th scope="col">{{ 'devoluciones.vuelta' | t }}</th><th scope="col">{{ 'comun.estado' | t }}</th><th scope="col">{{ 'devoluciones.reembolso' | t }}</th>
            </tr>
          </thead>
          <tbody>
            @for (d of datos(); track d.id) {
              <tr>
                <td>
                  <strong>{{ d.numero }}</strong><br />{{ d.cliente }}
                  @if (d.idPedido) {<br /><span class="pequeno secundario">{{ 'mis_pedidos.numero' | t: { n: d.idPedido } }}</span>}
                  @for (p of d.productos; track $index) {<br /><span class="pequeno">{{ p }}</span>}
                </td>
                <td [attr.data-etiqueta]="'mis_pedidos.devolucion.motivo' | t">{{ d.motivo }}</td>
                <td [attr.data-etiqueta]="'devoluciones.vuelta' | t">
                  {{ d.fecha | date: 'dd/MM/yyyy' }}<br /><span class="pequeno secundario">{{ vuelta(d) }}</span>
                </td>
                <td [attr.data-etiqueta]="'comun.estado' | t"><app-etiqueta-estado [estado]="d.estado" /></td>
                <td [attr.data-etiqueta]="'devoluciones.reembolso' | t">
                  @if (d.estado === 'recibida' && !d.verificada) {
                    @if (puedeVerificar) {
                      <button type="button" class="boton boton--oscuro" [disabled]="ocupado()" (click)="verificar(d)"
                              [attr.aria-label]="'devoluciones.verificar_de' | t: { numero: d.numero }">{{ 'devoluciones.verificar' | t }}</button>
                    } @else { {{ 'devoluciones.sin_verificar' | t }} }
                  } @else if (d.reembolso !== null) {
                    {{ d.reembolso | currency }}
                    @if (d.efectivo) {<br /><span class="pequeno secundario">{{ 'devoluciones.por_recoger' | t: { importe: (d.efectivo | currency) } }}</span>}
                    @if (d.fechaReembolso) {<br /><span class="pequeno secundario">{{ d.fechaReembolso | date: 'dd/MM/yyyy' }}</span>}
                  } @else {<span class="secundario">{{ 'devoluciones.aun_no' | t }}</span>}
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </app-estado-vista>
  `,
  styles: ESTILOS_OFICINA,
})
export class Devoluciones extends PantallaOficina<DevolucionAdmin[]> {
  private readonly confirmacion = inject(Confirmacion);
  protected readonly puedeVerificar = inject(SesionServicio).tienePermiso('rutas', 'total');
  protected readonly estados = ['pendiente', 'recogida', 'recibida', 'reembolsada'];
  protected estado = '';

  constructor() {
    super();
    void this.cargar();
  }

  protected url(): string {
    return '/api/logistica/devoluciones';
  }

  protected override parametros() {
    return { estado: this.estado };
  }

  protected vuelta(d: DevolucionAdmin): string {
    if (d.punto) return t('devoluciones.vuelta.punto', { punto: d.punto });
    if (!d.fechaRecogida) return t('devoluciones.vuelta.la_trae');
    const fecha = new Date(d.fechaRecogida + 'T00:00').toLocaleDateString('es-ES');
    return t('devoluciones.vuelta.casa', { fecha, franja: t('enviar.franja.' + d.franjaRecogida).toLowerCase() });
  }

  protected async verificar(d: DevolucionAdmin): Promise<void> {
    this.errorAccion.set(null);
    this.hecho.set(null);
    let r: Reembolso;
    try {
      r = await firstValueFrom(this.http.get<Reembolso>(`/api/logistica/devoluciones/${d.id}/reembolso`));
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e));
      return;
    }
    const ok = await this.confirmacion.preguntar({
      titulo: t('devoluciones.confirmar.titulo', { numero: d.numero }),
      mensaje: `${this.reparto(r)} ${t('devoluciones.confirmar.mensaje')}`,
      confirmar: t('devoluciones.confirmar'),
    });
    if (!ok) return;
    await this.accion(() => firstValueFrom(this.http.post(`/api/logistica/devoluciones/${d.id}/verificar`, {})), t('devoluciones.hecha', { numero: d.numero }));
  }

  private reparto(r: Reembolso): string {
    const euros = (n: number) => n.toLocaleString('es-ES', { style: 'currency', currency: 'EUR' });
    const partes = [
      r.tarjeta > 0 ? t('devoluciones.confirmar.tarjeta', { importe: euros(r.tarjeta) }) : '',
      r.efectivo > 0 ? t('devoluciones.confirmar.efectivo', { importe: euros(r.efectivo) }) : '',
      r.dejaDeDeberse > 0 ? t('devoluciones.confirmar.deuda', { importe: euros(r.dejaDeDeberse) }) : '',
    ].filter(Boolean);
    return partes.length ? partes.join(' ') : t('devoluciones.confirmar.nada');
  }
}
