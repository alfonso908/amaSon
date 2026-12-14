import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { mensajeDeError } from '../../core/errores';
import { AdjuntoCorreo, BorradorGuardado, DestinatarioComprobado, MensajeCorreo } from '../../core/modelos';
import { Aviso } from '../../ui/aviso';
import { Confirmacion } from '../../ui/confirmacion';
import { CarpetasCorreo, CorreoServicio, ETIQUETA_DESTINATARIO, tamano } from './correo-comun';

const MAX_FICHERO = 10 * 1024 * 1024;

/**
 * Escribir, responder o seguir un borrador. Cada destinatario lleva su etiqueta (Pertenece, En la lista, No pertenece)
 * según lo que dice la API; aquí solo se avisa: es la API la que decide a quién se puede enviar.
 */
@Component({
  selector: 'app-escribir',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, CarpetasCorreo],
  template: `
    <div class="correo">
      <app-carpetas-correo class="carpetas" />

      <section class="escribir" aria-labelledby="titulo-escribir">
        <h1 id="titulo-escribir">{{ titulo() }}</h1>

        @if (cargando()) {
          <p role="status" class="secundario">Cargando…</p>
        } @else if (correo.estado()?.puedeEscribir === false) {
          <app-aviso tipo="alerta" titulo="No puedes escribir correos">
            Tu cuenta solo permite leer el correo. Si lo necesitas, pide el permiso a tu responsable.
          </app-aviso>
        } @else {
          @if (error(); as e) {
            <app-aviso tipo="error" titulo="No se ha podido hacer">{{ e }}</app-aviso>
          }
          @if (guardado(); as g) {
            <app-aviso tipo="exito" [titulo]="g" />
          }
          @if (descartados().length) {
            <app-aviso tipo="alerta" titulo="Algunos destinatarios no se han guardado en el borrador">
              {{ listaEmails(descartados()) }}: no se les puede escribir.
            </app-aviso>
          }

          <form class="formulario" (submit)="$event.preventDefault(); enviar()">
            <div class="campo">
              <label for="para">Para</label>
              <p class="ayuda" id="para-ayuda">Escribe el correo o el nombre y pulsa Intro. Puedes poner varios.</p>
              @if (destinatarios().length) {
                <ul class="chips" aria-label="Destinatarios">
                  @for (d of destinatarios(); track d.email) {
                    <li class="chip" [class.chip--fuera]="d.tipo === 'en_lista'" [class.chip--mal]="!d.puedeEnviar">
                      <span class="chip__texto">
                        <strong>{{ d.nombre ?? d.email }}</strong>
                        @if (d.nombre) {<span class="secundario"> {{ d.email }}</span>}
                      </span>
                      <span class="chip__tipo">{{ etiqueta[d.tipo] }}</span>
                      <button type="button" class="chip__quitar" (click)="quitar(d.email)" [attr.aria-label]="'Quitar ' + d.email">Quitar</button>
                      @if (!d.puedeEnviar && d.motivo) {
                        <span class="chip__motivo">{{ d.motivo }}</span>
                      }
                      @if (d.parecidoA) {
                        <span class="chip__motivo">Se parece a {{ d.parecidoA }}, de amaSón. Comprueba que es la dirección correcta.</span>
                      }
                    </li>
                  }
                </ul>
              }
              <input id="para" name="para" type="text" autocomplete="off" aria-describedby="para-ayuda"
                     [ngModel]="texto()" (ngModelChange)="escribiendo($event)"
                     (keydown.enter)="$event.preventDefault(); anadir(texto())" (keydown.comma)="$event.preventDefault(); anadir(texto())"
                     (blur)="anadirAlSalir()" />
              @if (sugerencias().length) {
                <ul class="sugerencias" aria-label="Sugerencias">
                  @for (s of sugerencias(); track s.email) {
                    <li>
                      <button type="button" (mousedown)="$event.preventDefault()" (click)="anadir(s.email)">
                        <span>{{ s.nombre ?? s.email }} <span class="secundario">{{ s.email }}</span></span>
                        <span class="chip__tipo">{{ etiqueta[s.tipo] }}</span>
                      </button>
                    </li>
                  }
                </ul>
              }
            </div>

            <div class="campo">
              <label for="asunto">Asunto</label>
              <input id="asunto" name="asunto" type="text" maxlength="255" [(ngModel)]="asunto" />
            </div>

            <div class="campo">
              <label for="cuerpo">Mensaje</label>
              <textarea id="cuerpo" name="cuerpo" rows="12" [(ngModel)]="cuerpo"></textarea>
            </div>

            <div class="campo">
              <label for="adjuntos">Adjuntos <span class="secundario">(opcional)</span></label>
              <p class="ayuda" id="adjuntos-ayuda">Hasta 10 MB por fichero y 20 MB en total.</p>
              <input id="adjuntos" type="file" multiple aria-describedby="adjuntos-ayuda" (change)="adjuntar($event)" [disabled]="subiendo()" />
              @if (subiendo()) {<p role="status" class="secundario">Subiendo…</p>}
              @if (adjuntos().length) {
                <ul class="adjuntos">
                  @for (a of adjuntos(); track a.id) {
                    <li>
                      <span>{{ a.nombre }} <span class="secundario">({{ tamano(a.tamanoBytes) }})</span></span>
                      <button type="button" class="boton boton--texto" (click)="quitarAdjunto(a)" [attr.aria-label]="'Quitar el adjunto ' + a.nombre">Quitar</button>
                    </li>
                  }
                </ul>
              }
            </div>

            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="ocupado()">
                {{ enviando() ? 'Enviando…' : 'Enviar' }}
              </button>
              <button type="button" class="boton" (click)="guardar()" [disabled]="ocupado()">Guardar borrador</button>
              @if (idBorrador()) {
                <button type="button" class="boton boton--peligro" (click)="descartar()" [disabled]="ocupado()">Borrar borrador</button>
              }
            </div>
          </form>
        }
      </section>
    </div>
  `,
  styles: `
    .correo { display: grid; grid-template-columns: 13rem minmax(0, 48rem); gap: 1.25rem; align-items: start; }
    h1 { margin: 0 0 1rem; }
    app-aviso { display: block; margin-bottom: 1rem; }
    .campo { display: grid; gap: 0.375rem; position: relative; }
    .campo label { font-weight: 500; }
    .ayuda { margin: 0; font-size: var(--t-s); color: var(--texto-secundario); }
    textarea { resize: vertical; font: inherit; }
    ul { list-style: none; margin: 0; padding: 0; }
    .chips { display: flex; flex-wrap: wrap; gap: 0.5rem; }
    .chip {
      display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem 0.5rem; max-width: 100%;
      padding: 0.25rem 0.25rem 0.25rem 0.75rem; border: 1px solid var(--borde); border-radius: var(--radio-control); background: var(--verde-claro);
    }
    .chip--fuera { background: var(--melocoton-suave); border-color: var(--melocoton); }
    .chip--mal { background: var(--blanco); border: 2px solid var(--error); }
    .chip__texto { overflow-wrap: anywhere; }
    .chip__tipo { font-size: var(--t-s); font-weight: 700; padding: 0 0.5rem; border-radius: 999px; background: var(--blanco); border: 1px solid var(--borde); white-space: nowrap; }
    .chip--mal .chip__tipo { color: var(--error); border-color: var(--error); }
    .chip__quitar { min-height: 44px; min-width: 44px; border: 0; background: none; color: var(--texto); text-decoration: underline; cursor: pointer; font: inherit; }
    .chip__motivo { flex-basis: 100%; font-size: var(--t-s); color: var(--error); font-weight: 500; padding-bottom: 0.25rem; }
    .sugerencias { border: 1px solid var(--borde); border-radius: var(--radio-control); background: var(--blanco); }
    .sugerencias li + li { border-top: 1px solid var(--borde); }
    .sugerencias button {
      width: 100%; min-height: 44px; display: flex; justify-content: space-between; align-items: center; gap: 0.75rem;
      padding: 0.5rem 0.75rem; border: 0; background: none; text-align: left; font: inherit; color: var(--texto); cursor: pointer;
    }
    .sugerencias button:hover, .sugerencias button:focus-visible { background: var(--verde-claro); }
    .adjuntos { display: grid; gap: 0.25rem; }
    .adjuntos li { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; overflow-wrap: anywhere; }
    @media (max-width: 48rem) { .correo { grid-template-columns: 1fr; } }
  `,
})
export class Escribir {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly confirmacion = inject(Confirmacion);
  protected readonly correo = inject(CorreoServicio);
  protected readonly etiqueta = ETIQUETA_DESTINATARIO;
  protected readonly tamano = tamano;

  readonly borrador = input<string>();
  readonly responder = input<string>();
  readonly todos = input<string>();

  protected readonly cargando = signal(false);
  protected readonly destinatarios = signal<DestinatarioComprobado[]>([]);
  protected readonly descartados = signal<DestinatarioComprobado[]>([]);
  protected readonly sugerencias = signal<DestinatarioComprobado[]>([]);
  protected readonly texto = signal('');
  protected asunto = '';
  protected cuerpo = '';
  protected readonly adjuntos = signal<AdjuntoCorreo[]>([]);
  protected readonly idBorrador = signal<number | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly guardado = signal<string | null>(null);
  protected readonly enviando = signal(false);
  protected readonly subiendo = signal(false);
  protected readonly guardando = signal(false);
  protected readonly ocupado = computed(() => this.enviando() || this.subiendo() || this.guardando());
  private esRespuestaATodos = false;
  private temporizador?: ReturnType<typeof setTimeout>;

  protected readonly titulo = computed(() =>
    this.responder() ? 'Responder' : this.borrador() ? 'Borrador' : 'Escribir correo');

  constructor() {
    this.correo.refrescar();
    inject(DestroyRef).onDestroy(() => clearTimeout(this.temporizador));
    effect(() => {
      const borrador = this.borrador();
      const responder = this.responder();
      const todos = this.todos();
      untracked(() => void this.preparar(borrador, responder, !!todos));
    });
  }

  private async preparar(borrador?: string, responder?: string, todos = false): Promise<void> {
    this.destinatarios.set([]);
    this.adjuntos.set([]);
    this.idBorrador.set(null);
    this.asunto = '';
    this.cuerpo = '';
    this.esRespuestaATodos = false;
    if (!borrador && !responder) return;
    this.cargando.set(true);
    try {
      const m = await firstValueFrom(this.http.get<MensajeCorreo>(`/api/correo/mensajes/${borrador ?? responder}`));
      if (borrador) {
        this.idBorrador.set(m.id);
        this.asunto = m.asunto;
        this.cuerpo = m.cuerpo;
        this.adjuntos.set(m.adjuntos);
        await this.comprobar(m.para.map((p) => p.email));
      } else {
        const yo = this.correo.estado()?.email?.toLowerCase();
        const para = [m.de.email, ...(todos ? m.para.map((p) => p.email) : [])].filter((e) => e.toLowerCase() !== yo);
        this.esRespuestaATodos = todos;
        this.asunto = /^re:/i.test(m.asunto) ? m.asunto : `Re: ${m.asunto}`;
        const citado = m.cuerpo.split('\n').map((l) => `> ${l}`).join('\n');
        const fecha = new Date(m.fecha).toLocaleString('es-ES', { dateStyle: 'long', timeStyle: 'short' });
        this.cuerpo = `\n\nEl ${fecha}, ${m.de.nombre} escribió:\n${citado}`;
        await this.comprobar([...new Set(para)]);
      }
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido cargar el correo.'));
    } finally {
      this.cargando.set(false);
    }
  }

  protected escribiendo(valor: string): void {
    this.texto.set(valor);
    clearTimeout(this.temporizador);
    const q = valor.trim();
    if (q.length < 2) {
      this.sugerencias.set([]);
      return;
    }
    this.temporizador = setTimeout(() => {
      this.http.get<DestinatarioComprobado[]>('/api/correo/destinatarios', { params: { q } }).subscribe({
        next: (s) => this.sugerencias.set(s.filter((x) => !this.destinatarios().some((d) => d.email === x.email))),
        error: () => this.sugerencias.set([]),
      });
    }, 250);
  }

  protected anadirAlSalir(): void {
    if (this.texto().includes('@')) void this.anadir(this.texto());
  }

  protected async anadir(valor: string): Promise<void> {
    const nuevos = valor.split(/[,;\s]+/).map((e) => e.trim()).filter((e) => e.length > 0);
    this.texto.set('');
    this.sugerencias.set([]);
    if (nuevos.length) await this.comprobar([...this.destinatarios().map((d) => d.email), ...nuevos]);
  }

  protected quitar(email: string): void {
    this.destinatarios.update((l) => l.filter((d) => d.email !== email));
  }

  /** La API clasifica cada dirección; lo que diga es lo que se muestra. */
  private async comprobar(direcciones: string[]): Promise<void> {
    if (!direcciones.length) {
      this.destinatarios.set([]);
      return;
    }
    try {
      const r = await firstValueFrom(this.http.post<DestinatarioComprobado[]>('/api/correo/destinatarios/comprobar', { direcciones }));
      this.destinatarios.set(r.filter((d, i) => r.findIndex((x) => x.email === d.email) === i));
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se han podido comprobar los destinatarios.'));
    }
  }

  private peticion() {
    return { para: this.destinatarios().map((d) => d.email), asunto: this.asunto, cuerpo: this.cuerpo };
  }

  protected async guardar(): Promise<boolean> {
    this.error.set(null);
    this.guardado.set(null);
    this.guardando.set(true);
    try {
      await this.guardarBorrador();
      this.guardado.set('Borrador guardado.');
      return true;
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido guardar el borrador.'));
      return false;
    } finally {
      this.guardando.set(false);
    }
  }

  private async guardarBorrador(): Promise<number> {
    const id = this.idBorrador();
    const r = await firstValueFrom(id
      ? this.http.put<BorradorGuardado>(`/api/correo/borradores/${id}`, this.peticion())
      : this.http.post<BorradorGuardado>('/api/correo/borradores', this.peticion()));
    this.idBorrador.set(r.id);
    this.descartados.set(r.descartados);
    this.correo.refrescar();
    return r.id;
  }

  protected async adjuntar(evento: Event): Promise<void> {
    const campo = evento.target as HTMLInputElement;
    const ficheros = Array.from(campo.files ?? []);
    campo.value = '';
    if (!ficheros.length) return;
    this.error.set(null);
    const grandes = ficheros.filter((f) => f.size > MAX_FICHERO);
    if (grandes.length) {
      this.error.set(`${grandes.map((f) => f.name).join(', ')}: cada fichero puede tener como mucho 10 MB.`);
      return;
    }
    this.subiendo.set(true);
    try {
      // Los adjuntos van en el borrador: si no hay, se crea
      const id = this.idBorrador() ?? (await this.guardarBorrador());
      for (const f of ficheros) {
        const datos = new FormData();
        datos.append('fichero', f, f.name);
        const a = await firstValueFrom(this.http.post<AdjuntoCorreo>(`/api/correo/borradores/${id}/adjuntos`, datos));
        this.adjuntos.update((l) => [...l, a]);
      }
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido adjuntar el fichero.'));
    } finally {
      this.subiendo.set(false);
    }
  }

  protected async quitarAdjunto(a: AdjuntoCorreo): Promise<void> {
    this.error.set(null);
    try {
      await firstValueFrom(this.http.delete(`/api/correo/borradores/${this.idBorrador()}/adjuntos/${a.id}`));
      this.adjuntos.update((l) => l.filter((x) => x.id !== a.id));
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido quitar el adjunto.'));
    }
  }

  protected async enviar(): Promise<void> {
    this.error.set(null);
    this.guardado.set(null);
    if (this.texto().trim()) await this.anadir(this.texto());
    const lista = this.destinatarios();
    if (!lista.length) {
      this.error.set('Pon al menos un destinatario.');
      return;
    }
    const noValen = lista.filter((d) => !d.puedeEnviar);
    if (noValen.length) {
      this.error.set(`Quita a ${this.listaEmails(noValen)}: no se les puede escribir.`);
      return;
    }
    if (!this.asunto.trim()) {
      this.error.set('Escribe un asunto.');
      return;
    }

    const fuera = lista.filter((d) => d.externo);
    if (fuera.length) {
      const dentro = lista.length - fuera.length;
      const riesgos = [
        this.adjuntos().length ? `Lleva ${this.adjuntos().length === 1 ? "un adjunto" : `${this.adjuntos().length} adjuntos`}.` : null,
        dentro ? `También va a ${dentro === 1 ? "una persona" : `${dentro} personas`} de amaSón, que verán las direcciones de fuera.` : null,
        this.esRespuestaATodos ? 'Es una respuesta a todos.' : null,
      ].filter((r): r is string => r !== null);
      const si = await this.confirmacion.preguntar({
        titulo: 'Este correo sale de amaSón',
        mensaje: 'Revisa que estas direcciones de fuera son las correctas. Una vez enviado no se puede recuperar.',
        detalles: [...fuera.map((d) => (d.nombre ? `${d.nombre} <${d.email}>` : d.email)), ...riesgos],
        confirmar: 'Enviar fuera',
        volver: 'Revisar',
        peligro: riesgos.length > 0,
      });
      if (!si) return;
    }

    this.enviando.set(true);
    try {
      const id = this.idBorrador();
      await firstValueFrom(id
        ? this.http.post(`/api/correo/borradores/${id}/enviar`, this.peticion())
        : this.http.post('/api/correo/enviar', this.peticion()));
      this.correo.aviso.set('Correo enviado.');
      this.correo.refrescar();
      void this.router.navigate(['/correo', 'enviados']);
    } catch (e) {
      // Si Gmail falla, la API lo deja en borradores
      this.error.set(mensajeDeError(e, 'No se ha podido enviar el correo.'));
      this.correo.refrescar();
    } finally {
      this.enviando.set(false);
    }
  }

  protected async descartar(): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: 'Borrar el borrador',
      mensaje: 'Se borra el borrador con sus adjuntos. No se puede deshacer.',
      confirmar: 'Borrar borrador',
      peligro: true,
    });
    if (!si) return;
    try {
      await firstValueFrom(this.http.delete(`/api/correo/borradores/${this.idBorrador()}`));
      this.correo.aviso.set('Borrador borrado.');
      this.correo.refrescar();
      void this.router.navigate(['/correo', 'borradores']);
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se ha podido borrar el borrador.'));
    }
  }

  protected listaEmails(l: DestinatarioComprobado[]): string {
    return l.map((d) => d.email).join(', ');
  }
}
