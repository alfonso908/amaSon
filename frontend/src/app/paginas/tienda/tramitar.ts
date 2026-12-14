import { HttpClient } from '@angular/common/http';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subscription, firstValueFrom, forkJoin } from 'rxjs';
import { CarritoServicio } from '../../core/carrito';
import { mensajeDeError } from '../../core/errores';
import { DatosEnvio, PedidoCreado, PuntoRecogida, ResumenPedido, TipoEntrega } from '../../core/modelos';
import { SesionServicio } from '../../core/sesion';
import { Aviso } from '../../ui/aviso';
import { Campo } from '../../ui/campo';
import { EstadoVista } from '../../ui/estado-vista';
import { Tarjeta } from '../../ui/tarjeta';

/** Último paso de la compra: entrega, pago, resumen y confirmación. Los importes los calcula siempre la API. */
@Component({
  selector: 'app-tramitar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, CurrencyPipe, DatePipe, Aviso, Campo, EstadoVista, Tarjeta],
  template: `
    <div class="contenedor pagina">
      @if (creado(); as c) {
        <h1>Pedido recibido</h1>
        <app-aviso tipo="exito" [titulo]="'Pedido n.º ' + c.idPedido">
          <p>Tu paquete ya está en preparación. La oficina revisará el pedido y lo confirmará.</p>
        </app-aviso>
        <dl>
          <dt>Número de seguimiento</dt><dd><a [routerLink]="['/seguimiento', c.numeroSeguimiento]">{{ c.numeroSeguimiento }}</a></dd>
          <dt>Total</dt><dd>{{ c.total | currency }} (pendiente de pago)</dd>
          <dt>Entrega prevista</dt><dd>{{ c.fechaEstimada | date: 'dd/MM/yyyy' }}</dd>
        </dl>
        <p><a routerLink="/cuenta" class="boton">Ver mis envíos</a></p>
      } @else {
        <h1>Tramitar pedido</h1>
        @if (!esCliente) {
          <app-aviso tipo="alerta" titulo="Necesitas una cuenta de cliente">
            <p>Con esta cuenta no se puede comprar en la tienda.</p>
          </app-aviso>
        } @else {
          <app-estado-vista [cargando]="cargando()" [error]="errorCarga()" [vacio]="carrito.lineas().length === 0"
                            textoVacio="Tu carrito está vacío." (reintentar)="cargar()">
            <a vacio routerLink="/productos" class="boton boton--principal">Ver la tienda</a>
            <form class="rejilla" [formGroup]="form" (ngSubmit)="confirmar()" novalidate>
              <div class="formulario">
                <fieldset>
                  <legend>Entrega</legend>
                  <label class="opcion"><input type="radio" formControlName="tipoEntrega" value="domicilio" /> A domicilio</label>
                  <label class="opcion"><input type="radio" formControlName="tipoEntrega" value="punto_recogida" /> En un punto de recogida</label>
                </fieldset>

                <app-campo etiqueta="Nombre de quien lo recibe" [control]="form.controls.nombre" [enviado]="enviado()">
                  <input formControlName="nombre" autocomplete="name" />
                </app-campo>
                <app-campo etiqueta="Teléfono" [control]="form.controls.telefono" [enviado]="enviado()">
                  <input type="tel" formControlName="telefono" autocomplete="tel" />
                </app-campo>

                @if (enPunto()) {
                  <app-campo etiqueta="Punto de recogida" [control]="form.controls.punto" [enviado]="enviado()">
                    <select formControlName="punto">
                      <option value="">Elige un punto</option>
                      @for (p of puntos(); track p.id) {
                        <option [value]="p.id">{{ p.nombre }} · {{ p.direccion }}, {{ p.ciudad }}</option>
                      }
                    </select>
                  </app-campo>
                } @else {
                  <app-campo etiqueta="Dirección" [control]="form.controls.direccion" [enviado]="enviado()">
                    <input formControlName="direccion" autocomplete="street-address" />
                  </app-campo>
                  <div class="formulario__fila">
                    <app-campo etiqueta="Ciudad" [control]="form.controls.ciudad" [enviado]="enviado()">
                      <input formControlName="ciudad" autocomplete="address-level2" />
                    </app-campo>
                    <app-campo etiqueta="Código postal" [control]="form.controls.codigoPostal" [enviado]="enviado()">
                      <input formControlName="codigoPostal" autocomplete="postal-code" inputmode="numeric" />
                    </app-campo>
                  </div>
                }

                <fieldset>
                  <legend>Pago</legend>
                  <label class="opcion"><input type="radio" formControlName="formaPago" value="tarjeta" /> Tarjeta</label>
                  <label class="opcion"><input type="radio" formControlName="formaPago" value="efectivo" /> Efectivo</label>
                  <p class="pequeno secundario">El pago con tarjeta en la web todavía no está disponible: ahora no se te cobrará nada y el pedido quedará pendiente de pago.</p>
                </fieldset>
              </div>

              <app-tarjeta titulo="Resumen" [suave]="true">
                @if (resumen(); as r) {
                  <ul class="lineas">
                    @for (l of r.lineas; track l.idProducto) {
                      <li><span>{{ l.cantidad }} × {{ l.nombre }}</span><span>{{ l.importe | currency }}</span></li>
                    }
                  </ul>
                  <dl class="importes">
                    <dt>Subtotal</dt><dd>{{ r.subtotal | currency }}</dd>
                    <dt>Envío</dt><dd>{{ r.costeEnvio | currency }}</dd>
                    <dt>IVA</dt><dd>{{ r.impuestos | currency }}</dd>
                    <dt class="final">Total</dt><dd class="final">{{ r.total | currency }}</dd>
                  </dl>
                } @else if (!error()) {
                  <p role="status">Calculando…</p>
                }
                @if (error()) {
                  <app-aviso tipo="error">
                    <p>{{ error() }}</p>
                    <a routerLink="/carrito">Revisar el carrito</a>
                  </app-aviso>
                }
                <button type="submit" class="boton boton--principal boton--ancho" [disabled]="enviando() || !resumen()">
                  {{ enviando() ? 'Creando el pedido…' : 'Confirmar pedido' }}
                </button>
                <p class="pequeno secundario nota">Consulta los <a routerLink="/terminos" target="_blank">términos y condiciones<span class="solo-lectores"> (se abre en otra pestaña)</span></a>.</p>
              </app-tarjeta>
            </form>
          </app-estado-vista>
        }
      }
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; }
    h1 { margin: 0; }
    .rejilla { display: grid; grid-template-columns: minmax(0, 1.5fr) minmax(0, 1fr); gap: 2rem; align-items: start; }
    .opcion { display: flex; align-items: center; gap: 0.625rem; min-height: 44px; }
    .opcion input { flex: none; }
    .lineas { list-style: none; margin: 0 0 1rem; padding: 0 0 1rem; border-bottom: 1px solid var(--borde); display: grid; gap: 0.5rem; }
    .lineas li { display: flex; justify-content: space-between; gap: 1rem; }
    dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.375rem 1.5rem; margin: 0; }
    dd { margin: 0; }
    .importes { margin-bottom: 1.25rem; }
    .importes dd { text-align: right; }
    .final { font-size: var(--t-xl); font-weight: 700; }
    app-tarjeta app-aviso { margin-bottom: 1rem; }
    .nota { margin: 0.75rem 0 0; }
    @media (max-width: 48rem) { .rejilla { grid-template-columns: minmax(0, 1fr); } }
  `,
})
export class Tramitar {
  private readonly http = inject(HttpClient);
  protected readonly carrito = inject(CarritoServicio);
  protected readonly esCliente = inject(SesionServicio).perfil()?.idCliente != null;
  private peticionResumen?: Subscription;

  protected readonly form = inject(NonNullableFormBuilder).group({
    tipoEntrega: 'domicilio' as TipoEntrega,
    nombre: ['', [Validators.required, Validators.maxLength(150)]],
    telefono: ['', [Validators.required, Validators.maxLength(20)]],
    direccion: ['', [Validators.required, Validators.maxLength(150)]],
    ciudad: ['', [Validators.required, Validators.maxLength(100)]],
    codigoPostal: ['', [Validators.required, Validators.pattern(/^[0-9]{5}$/)]],
    punto: [{ value: '', disabled: true }, Validators.required],
    formaPago: 'tarjeta',
  });

  protected readonly enPunto = signal(false);
  protected readonly puntos = signal<PuntoRecogida[]>([]);
  protected readonly resumen = signal<ResumenPedido | null>(null);
  protected readonly creado = signal<PedidoCreado | null>(null);
  protected readonly cargando = signal(true);
  protected readonly enviado = signal(false);
  protected readonly enviando = signal(false);
  protected readonly errorCarga = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.peticionResumen?.unsubscribe());
    this.form.controls.tipoEntrega.valueChanges.pipe(takeUntilDestroyed()).subscribe((tipo) => {
      const { direccion, ciudad, codigoPostal, punto } = this.form.controls;
      const enPunto = tipo === 'punto_recogida';
      // Los campos que no tocan se desactivan: así no bloquean la validación
      for (const [control, activo] of [[direccion, !enPunto], [ciudad, !enPunto], [codigoPostal, !enPunto], [punto, enPunto]] as const) {
        if (activo) control.enable();
        else control.disable();
      }
      this.enPunto.set(enPunto);
      this.calcular();
    });
    if (this.esCliente && this.carrito.lineas().length) this.cargar();
    else this.cargando.set(false);
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.errorCarga.set(null);
    forkJoin({
      datos: this.http.get<DatosEnvio>('/api/tienda/datos-envio'),
      puntos: this.http.get<PuntoRecogida[]>('/api/publico/puntos'),
    }).subscribe({
      next: ({ datos, puntos }) => {
        this.form.patchValue({
          nombre: datos.nombre, telefono: datos.telefono ?? '', direccion: datos.direccion ?? '',
          ciudad: datos.ciudad ?? '', codigoPostal: datos.codigoPostal ?? '',
        });
        this.puntos.set(puntos);
        this.cargando.set(false);
        this.calcular();
      },
      error: (e) => {
        this.errorCarga.set(mensajeDeError(e));
        this.cargando.set(false);
      },
    });
  }

  /** Pide los importes a la API. Si llega un mensaje, se queda a la vista junto al resumen nuevo. */
  private calcular(mensaje: string | null = null): void {
    this.peticionResumen?.unsubscribe();
    this.resumen.set(null);
    this.error.set(mensaje);
    this.peticionResumen = this.http
      .post<ResumenPedido>('/api/tienda/resumen', { lineas: this.carrito.lineas(), tipoEntrega: this.form.controls.tipoEntrega.value })
      .subscribe({ next: (r) => this.resumen.set(r), error: (e) => this.error.set(mensajeDeError(e)) });
  }

  protected async confirmar(): Promise<void> {
    this.enviado.set(true);
    const resumen = this.resumen();
    if (this.form.invalid || this.enviando() || !resumen) return;
    const f = this.form.getRawValue();
    const enPunto = f.tipoEntrega === 'punto_recogida';
    this.enviando.set(true);
    this.error.set(null);
    try {
      const creado = await firstValueFrom(
        this.http.post<PedidoCreado>('/api/tienda/pedidos', {
          lineas: this.carrito.lineas(),
          tipoEntrega: f.tipoEntrega,
          idPunto: enPunto ? Number(f.punto) : null,
          nombreDestinatario: f.nombre,
          telefono: f.telefono,
          direccion: enPunto ? null : f.direccion,
          ciudad: enPunto ? null : f.ciudad,
          codigoPostal: enPunto ? null : f.codigoPostal,
          formaPago: f.formaPago,
          totalVisto: resumen.total,
        }),
      );
      this.carrito.vaciar();
      this.creado.set(creado);
      window.scrollTo({ top: 0 });
    } catch (e) {
      this.calcular(mensajeDeError(e));
    } finally {
      this.enviando.set(false);
    }
  }
}
