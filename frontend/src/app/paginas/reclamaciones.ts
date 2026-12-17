import { HttpClient } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../core/errores';
import { ClienteEncontrado, DepartamentoOpcion, Reclamacion, ReferenciaCliente } from '../core/modelos';
import { SesionServicio } from '../core/sesion';
import { Aviso } from '../ui/aviso';
import { maximo, obligatorio, validador } from '../core/validar';
import { Campo } from '../ui/campo';
import { irAlPrimerError } from '../ui/error-campo';
import { EstadoVista } from '../ui/estado-vista';
import { EtiquetaEstado } from '../ui/etiqueta-estado';
import { Tarjeta } from '../ui/tarjeta';

const CANALES: Record<string, string> = { telefono: 'Teléfono', email: 'Correo', web: 'Web', presencial: 'En persona' };
const MOTIVOS: Record<string, string> = {
  retraso: 'Retraso',
  paquete_danado: 'Paquete dañado',
  paquete_perdido: 'Paquete perdido',
  producto_defectuoso: 'Producto defectuoso',
  producto_equivocado: 'Producto equivocado',
  cobro_incorrecto: 'Cobro incorrecto',
  atencion_recibida: 'Atención recibida',
  otro: 'Otro',
};
const PRIORIDADES: Record<string, string> = { baja: 'Baja', media: 'Media', alta: 'Alta', urgente: 'Urgente' };

/**
 * Registro de las reclamaciones que llegan por teléfono o por correo. Primero se busca al cliente: sin cliente no
 * se puede registrar. El formulario sale con el permiso de editar, pero lo comprueba la API.
 */
@Component({
  selector: 'app-reclamaciones',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, FormsModule, ReactiveFormsModule, Aviso, Campo, EstadoVista, EtiquetaEstado, Tarjeta],
  template: `
    <h1>Reclamaciones</h1>

    @if (registrada(); as r) {
      <app-aviso tipo="exito" [titulo]="'Reclamación ' + r.numero + ' registrada'">
        <p>Asociada a {{ r.cliente }}. Dale al cliente ese número como referencia.</p>
        <button type="button" class="boton" (click)="descargar(r)">Descargar el documento</button>
      </app-aviso>
    }
    @if (errorAccion(); as e) {<app-aviso tipo="error">{{ e }}</app-aviso>}

    @if (puedeEditar) {
      <app-tarjeta titulo="Registrar una reclamación">
        @if (cliente(); as c) {
          <div class="elegido">
            <p><strong>{{ c.nombre }}</strong><br /><span class="secundario">{{ c.nifCif }} · {{ c.email }}@if (c.telefono) { · {{ c.telefono }}}</span></p>
            <button type="button" class="boton" (click)="quitarCliente()">Cambiar de cliente</button>
          </div>

          <form class="formulario" [formGroup]="form" (ngSubmit)="registrar()" novalidate>
            <div class="formulario__fila">
              <app-campo etiqueta="Ha llegado por" [control]="form.controls.canal" [enviado]="enviado()">
                <select formControlName="canal">
                  <option value="">Elige una opción</option>
                  <option value="telefono">Teléfono</option>
                  <option value="email">Correo</option>
                </select>
              </app-campo>
              <app-campo etiqueta="Motivo" [control]="form.controls.motivo" [enviado]="enviado()">
                <select formControlName="motivo">
                  <option value="">Elige un motivo</option>
                  @for (m of listaMotivos; track m[0]) {<option [value]="m[0]">{{ m[1] }}</option>}
                </select>
              </app-campo>
              <app-campo etiqueta="Prioridad" [control]="form.controls.prioridad" [enviado]="enviado()">
                <select formControlName="prioridad">
                  @for (p of listaPrioridades; track p[0]) {<option [value]="p[0]">{{ p[1] }}</option>}
                </select>
              </app-campo>
            </div>
            <div class="formulario__fila">
              <app-campo etiqueta="Departamento que la resuelve" [control]="form.controls.departamento" [enviado]="enviado()">
                <select formControlName="departamento">
                  <option value="">Elige un departamento</option>
                  @for (d of departamentos(); track d.id) {<option [value]="d.id">{{ d.nombre }}</option>}
                </select>
              </app-campo>
              <app-campo etiqueta="Pedido o paquete" [obligatorio]="false" [control]="form.controls.referencia">
                <select formControlName="referencia">
                  <option value="">Ninguno en concreto</option>
                  @for (r of referencias(); track $index) {
                    <option [value]="$index">
                      {{ r.numeroSeguimiento ? 'Paquete ' + r.numeroSeguimiento + (r.idPedido ? ' (pedido ' + r.idPedido + ')' : '') : 'Pedido ' + r.idPedido + ' del ' + (r.fecha | date: 'dd/MM/yyyy') }}
                    </option>
                  }
                </select>
              </app-campo>
            </div>
            <app-campo etiqueta="Asunto" [control]="form.controls.asunto" [enviado]="enviado()">
              <input formControlName="asunto" autocomplete="off" />
            </app-campo>
            <app-campo etiqueta="Qué reclama" ayuda="Lo que ha contado por teléfono, o el texto de su correo." [control]="form.controls.descripcion" [enviado]="enviado()">
              <textarea formControlName="descripcion" rows="6"></textarea>
            </app-campo>
            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="ocupado()">{{ ocupado() ? 'Registrando…' : 'Registrar reclamación' }}</button>
            </div>
          </form>
        } @else {
          <form class="buscador" (submit)="$event.preventDefault(); buscarClientes()" role="search">
            <div>
              <label for="buscar-cliente">¿Qué cliente reclama?</label>
              <input id="buscar-cliente" name="cliente" type="search" autocomplete="off" [(ngModel)]="textoCliente"
                     placeholder="Nombre, DNI o CIF, correo o teléfono" />
            </div>
            <button type="submit" class="boton boton--oscuro" [disabled]="ocupado()">Buscar cliente</button>
          </form>
          <p class="secundario" role="status">{{ avisoClientes() }}</p>
          <ul class="clientes">
            @for (c of clientes(); track c.id) {
              <li>
                <span><strong>{{ c.nombre }}</strong><br /><span class="pequeno secundario">{{ c.nifCif }} · {{ c.email }}</span></span>
                <button type="button" class="boton" (click)="elegir(c)" [disabled]="ocupado()" [attr.aria-label]="'Elegir a ' + c.nombre">Elegir</button>
              </li>
            }
          </ul>
        }
      </app-tarjeta>
    }

    <section aria-labelledby="titulo-lista">
      <h2 id="titulo-lista">Registradas</h2>
      <form class="buscador" (submit)="$event.preventDefault(); cargar()" role="search">
        <div>
          <label for="buscar-reclamacion">Número, asunto o cliente</label>
          <input id="buscar-reclamacion" name="buscar" type="search" autocomplete="off" [(ngModel)]="texto" />
        </div>
        <button type="submit" class="boton">Buscar</button>
      </form>
      <app-estado-vista [cargando]="cargando()" [error]="error()" [vacio]="reclamaciones().length === 0"
                        textoVacio="No hay reclamaciones que mostrar." (reintentar)="cargar()">
        <ul class="lista">
          @for (r of reclamaciones(); track r.id) {
            <li>
              <div class="lista__cabecera">
                <h3>{{ r.numero }}: {{ r.asunto }}</h3>
                <app-etiqueta-estado [estado]="r.estado" />
              </div>
              <p><strong>{{ r.cliente }}</strong>&ngsp;<span class="secundario">({{ r.nifCif }})</span></p>
              <p class="pequeno secundario">
                {{ canales[r.canal] }}, {{ r.fecha | date: 'dd/MM/yyyy HH:mm' }} · {{ motivos[r.motivo] }} · Prioridad {{ prioridades[r.prioridad].toLowerCase() }} · {{ r.departamento }}
                @if (r.numeroSeguimiento) { · Paquete {{ r.numeroSeguimiento }}}
                @if (r.idPedido) { · Pedido {{ r.idPedido }}}
                @if (r.fechaLimite) { · Responder antes del {{ r.fechaLimite | date: 'dd/MM/yyyy' }}}
              </p>
              <details>
                <summary>Ver qué reclama</summary>
                <p class="descripcion">{{ r.descripcion }}</p>
                @if (r.registradoPor) {<p class="pequeno secundario">La registró {{ r.registradoPor }}.</p>}
              </details>
              @if (r.tieneDocumento) {
                <button type="button" class="boton" (click)="descargar(r)" [attr.aria-label]="'Descargar el documento de ' + r.numero">Descargar documento</button>
              }
            </li>
          }
        </ul>
      </app-estado-vista>
    </section>
  `,
  styles: `
    :host { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.5rem; }
    h1 { margin: 0; }
    .elegido { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 1rem; padding-bottom: 1rem; margin-bottom: 1rem; border-bottom: 1px solid var(--borde); }
    .elegido p { margin: 0; overflow-wrap: anywhere; }
    .buscador { display: flex; flex-wrap: wrap; gap: 0.75rem; align-items: end; margin-bottom: 1rem; }
    .buscador div { display: grid; gap: 0.375rem; flex: 1 1 16rem; max-width: 28rem; }
    .buscador label { font-weight: 500; }
    ul { list-style: none; margin: 0; padding: 0; }
    .clientes li { display: flex; justify-content: space-between; align-items: center; gap: 1rem; padding: 0.75rem 0; border-top: 1px solid var(--borde); overflow-wrap: anywhere; }
    .lista { display: grid; gap: 0.75rem; }
    .lista li { border: 1px solid var(--borde); border-radius: var(--radio-panel); padding: 1rem 1.25rem; display: grid; gap: 0.5rem; justify-items: start; }
    .lista p { margin: 0; }
    .lista__cabecera { display: flex; justify-content: space-between; align-items: start; gap: 1rem; width: 100%; }
    h3 { font-size: var(--t-l); margin: 0; overflow-wrap: anywhere; }
    summary { cursor: pointer; min-height: 44px; display: flex; align-items: center; font-weight: 500; color: var(--enlace); text-decoration: underline; }
    .descripcion { white-space: pre-wrap; overflow-wrap: anywhere; }
  `,
})
export class Reclamaciones {
  private readonly http = inject(HttpClient);
  protected readonly puedeEditar = inject(SesionServicio).tienePermiso('reclamaciones', 'editar');
  protected readonly canales = CANALES;
  protected readonly motivos = MOTIVOS;
  protected readonly prioridades = PRIORIDADES;
  protected readonly listaMotivos = Object.entries(MOTIVOS);
  protected readonly listaPrioridades = Object.entries(PRIORIDADES);

  protected readonly form = inject(NonNullableFormBuilder).group({
    canal: ['', Validators.required],
    motivo: ['', Validators.required],
    prioridad: ['media', Validators.required],
    departamento: ['', Validators.required],
    referencia: '',
    asunto: ['', validador(obligatorio, maximo(200))],
    descripcion: ['', validador(obligatorio, maximo(10000))],
  });

  protected textoCliente = '';
  protected texto = '';
  protected readonly clientes = signal<ClienteEncontrado[]>([]);
  protected readonly avisoClientes = signal('');
  protected readonly cliente = signal<ClienteEncontrado | null>(null);
  protected readonly referencias = signal<ReferenciaCliente[]>([]);
  protected readonly departamentos = signal<DepartamentoOpcion[]>([]);
  protected readonly reclamaciones = signal<Reclamacion[]>([]);
  protected readonly registrada = signal<Reclamacion | null>(null);
  protected readonly cargando = signal(true);
  protected readonly ocupado = signal(false);
  protected readonly enviado = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errorAccion = signal<string | null>(null);

  constructor() {
    void this.cargar();
  }

  protected async cargar(): Promise<void> {
    this.cargando.set(true);
    this.error.set(null);
    try {
      const buscar = this.texto.trim();
      this.reclamaciones.set(await firstValueFrom(this.http.get<Reclamacion[]>('/api/reclamaciones', { params: buscar ? { buscar } : {} })));
    } catch (e) {
      this.error.set(mensajeDeError(e));
    } finally {
      this.cargando.set(false);
    }
  }

  protected async buscarClientes(): Promise<void> {
    const buscar = this.textoCliente.trim();
    this.clientes.set([]);
    if (buscar.length < 3) {
      this.avisoClientes.set('Escribe al menos 3 letras o números.');
      return;
    }
    await this.accion(async () => {
      const lista = await firstValueFrom(this.http.get<ClienteEncontrado[]>('/api/reclamaciones/clientes', { params: { buscar } }));
      this.clientes.set(lista);
      this.avisoClientes.set(
        lista.length === 0 ? 'No hay ningún cliente con esos datos. Tiene que estar dado de alta para registrar su reclamación.'
          : lista.length === 10 ? 'Se muestran los 10 primeros. Si no está, escribe algo más concreto.'
          : `${lista.length} ${lista.length === 1 ? 'cliente encontrado' : 'clientes encontrados'}.`,
      );
    });
  }

  protected async elegir(c: ClienteEncontrado): Promise<void> {
    await this.accion(async () => {
      const [referencias, departamentos] = await Promise.all([
        firstValueFrom(this.http.get<ReferenciaCliente[]>(`/api/reclamaciones/clientes/${c.id}/referencias`)),
        firstValueFrom(this.http.get<DepartamentoOpcion[]>('/api/reclamaciones/departamentos')),
      ]);
      this.referencias.set(referencias);
      this.departamentos.set(departamentos);
      this.form.controls.referencia.reset();
      this.registrada.set(null);
      this.cliente.set(c);
    });
  }

  protected quitarCliente(): void {
    this.cliente.set(null);
    this.clientes.set([]);
    this.avisoClientes.set('');
  }

  protected async registrar(): Promise<void> {
    this.enviado.set(true);
    const cliente = this.cliente();
    if (this.form.invalid) return irAlPrimerError();
    if (this.ocupado() || !cliente) return;
    const f = this.form.getRawValue();
    const referencia = f.referencia === '' ? null : this.referencias()[Number(f.referencia)];
    await this.accion(async () => {
      const creada = await firstValueFrom(
        this.http.post<Reclamacion>('/api/reclamaciones', {
          idCliente: cliente.id,
          canal: f.canal,
          motivo: f.motivo,
          asunto: f.asunto,
          descripcion: f.descripcion,
          prioridad: f.prioridad,
          idDepartamento: Number(f.departamento),
          idPedido: referencia?.idPedido ?? null,
          idPaquete: referencia?.idPaquete ?? null,
        }),
      );
      this.registrada.set(creada);
      this.form.reset();
      this.enviado.set(false);
      this.textoCliente = '';
      this.texto = '';
      this.quitarCliente();
      window.scrollTo({ top: 0 });
      await this.cargar();
    });
  }

  protected async descargar(r: Reclamacion): Promise<void> {
    await this.accion(async () => {
      // Con la sesión puesta: un enlace normal no llevaría el token
      const respuesta = await firstValueFrom(
        this.http.get(`/api/reclamaciones/${r.id}/documento`, { responseType: 'blob', observe: 'response' }),
      );
      const extension = /filename="?[^";]*(\.[a-z0-9]+)"?/i.exec(respuesta.headers.get('Content-Disposition') ?? '')?.[1] ?? '.txt';
      const url = URL.createObjectURL(respuesta.body!);
      const enlace = document.createElement('a');
      enlace.href = url;
      enlace.download = r.numero + extension;
      enlace.click();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    }, 'No se ha podido descargar el documento. Puede que su fichero esté en otro servidor.');
  }

  private async accion(hacer: () => Promise<void>, porDefecto?: string): Promise<void> {
    this.ocupado.set(true);
    this.errorAccion.set(null);
    try {
      await hacer();
    } catch (e) {
      this.errorAccion.set(mensajeDeError(e, porDefecto));
    } finally {
      this.ocupado.set(false);
    }
  }
}
