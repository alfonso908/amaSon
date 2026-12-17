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
import { T, t } from '../../core/textos';
import { CampoError, Errores } from '../../ui/error-campo';

const MAX_FICHERO = 10 * 1024 * 1024;
const MAX_CORREO = 20 * 1024 * 1024;
const PROGRAMAS = /\.(exe|msi|bat|cmd|com|scr|pif|ps1|vbs|vbe|js|jse|wsf|wsh|hta|jar|dll|lnk|reg|cpl|apk)$/i;

/** Qué falla en los ficheros elegidos, o null. "ya" es lo que ocupan los que el correo ya lleva. */
export function errorAdjuntos(ficheros: Pick<File, 'name' | 'size'>[], ya = 0): string | null {
  const nombres = (l: Pick<File, 'name'>[]) => ({ nombres: l.map((f) => f.name).join(', ') });
  const grandes = ficheros.filter((f) => f.size > MAX_FICHERO);
  if (grandes.length) return t('correo_escribir.error.grande', nombres(grandes));
  const vacios = ficheros.filter((f) => f.size === 0);
  if (vacios.length) return t('validar.adjunto_vacio', nombres(vacios));
  const programas = ficheros.filter((f) => PROGRAMAS.test(f.name));
  if (programas.length) return t('validar.adjunto_programa', nombres(programas));
  return ficheros.reduce((n, f) => n + f.size, ya) > MAX_CORREO ? t('validar.adjuntos_total') : null;
}

/**
 * Escribir, responder o seguir un borrador. Cada destinatario lleva su etiqueta (Pertenece, En la lista, No pertenece)
 * según lo que dice la API; aquí solo se avisa: es la API la que decide a quién se puede enviar.
 */
@Component({
  selector: 'app-escribir',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, Aviso, CampoError, CarpetasCorreo, T],
  template: `
    <div class="correo">
      <app-carpetas-correo class="carpetas" />

      <section class="escribir" aria-labelledby="titulo-escribir">
        <h1 id="titulo-escribir">{{ titulo() }}</h1>

        @if (cargando()) {
          <p role="status" class="secundario">{{ 'comun.cargando' | t }}</p>
        } @else if (correo.estado()?.puedeEscribir === false) {
          <app-aviso tipo="alerta" [titulo]="'correo_escribir.no_puedes' | t">
            {{ 'correo_escribir.no_puedes.texto' | t }}
          </app-aviso>
        } @else {
          @if (error(); as e) {
            <app-aviso tipo="error" [titulo]="'comun.no_se_ha_podido' | t">{{ e }}</app-aviso>
          }
          @if (guardado(); as g) {
            <app-aviso tipo="exito" [titulo]="g" />
          }
          @if (mezcla()) {
            <app-aviso tipo="alerta" [titulo]="'correo_escribir.mezcla' | t">{{ 'correo_escribir.mezcla.texto' | t }}</app-aviso>
          }
          @if (descartados().length) {
            <app-aviso tipo="alerta" [titulo]="'correo_escribir.descartados' | t">
              {{ 'correo_escribir.no_se_puede' | t: { emails: listaEmails(descartados()) } }}
            </app-aviso>
          }

          <form class="formulario" (submit)="$event.preventDefault(); enviar()">
            <div class="campo">
              <label for="para">{{ 'correo.para' | t }}</label>
              <p class="ayuda" id="para-ayuda">{{ 'correo_escribir.para.ayuda' | t }}</p>
              @if (destinatarios().length) {
                <ul class="chips" [attr.aria-label]="'correo_escribir.destinatarios' | t">
                  @for (d of destinatarios(); track d.email) {
                    <li class="chip" [class.chip--fuera]="d.tipo === 'en_lista'" [class.chip--mal]="!d.puedeEnviar">
                      <span class="chip__texto">
                        <strong>{{ d.nombre ?? d.email }}</strong>
                        @if (d.nombre) {<span class="secundario"> {{ d.email }}</span>}
                      </span>
                      <span class="chip__tipo">{{ etiqueta[d.tipo] | t }}</span>
                      <button type="button" class="chip__quitar" (click)="quitar(d.email)" [attr.aria-label]="'correo_escribir.quitar_a' | t: { nombre: d.email }">{{ 'correo_escribir.quitar' | t }}</button>
                      @if (!d.puedeEnviar && d.motivo) {
                        <span class="chip__motivo">{{ d.motivo }}</span>
                      }
                      @if (d.parecidoA) {
                        <span class="chip__motivo">{{ 'correo_escribir.parecido' | t: { parecido: d.parecidoA } }}</span>
                      }
                    </li>
                  }
                </ul>
              }
              <input id="para" name="para" type="text" autocomplete="off" aria-describedby="para-ayuda" campoError="para" [errores]="errores"
                     [ngModel]="texto()" (ngModelChange)="escribiendo($event)"
                     (keydown.enter)="$event.preventDefault(); anadir(texto())" (keydown.comma)="$event.preventDefault(); anadir(texto())"
                     (blur)="anadirAlSalir()" />
              @if (sugerencias().length) {
                <ul class="sugerencias" [attr.aria-label]="'correo_escribir.sugerencias' | t">
                  @for (s of sugerencias(); track s.email) {
                    <li>
                      <button type="button" (mousedown)="$event.preventDefault()" (click)="anadir(s.email)">
                        <span>{{ s.nombre ?? s.email }} <span class="secundario">{{ s.email }}</span></span>
                        <span class="chip__tipo">{{ etiqueta[s.tipo] | t }}</span>
                      </button>
                    </li>
                  }
                </ul>
              }
            </div>

            <div class="campo">
              <label for="asunto">{{ 'correo_escribir.asunto' | t }}</label>
              <input id="asunto" name="asunto" type="text" maxlength="200" [(ngModel)]="asunto" campoError="asunto" [errores]="errores" />
            </div>

            <div class="campo">
              <label for="cuerpo">{{ 'contacto.mensaje' | t }}</label>
              <textarea id="cuerpo" name="cuerpo" rows="12" maxlength="60000" [(ngModel)]="cuerpo"></textarea>
            </div>

            <div class="campo">
              <label for="adjuntos">{{ 'correo.adjuntos' | t }} <span class="secundario">{{ 'comun.campo.opcional' | t }}</span></label>
              <p class="ayuda" id="adjuntos-ayuda">{{ 'correo_escribir.adjuntos.ayuda' | t }}</p>
              <input id="adjuntos" type="file" multiple aria-describedby="adjuntos-ayuda" campoError="adjuntos" [errores]="errores" (change)="adjuntar($event)" [disabled]="subiendo()" />
              @if (subiendo()) {<p role="status" class="secundario">{{ 'correo_escribir.subiendo' | t }}</p>}
              @if (adjuntos().length) {
                <ul class="adjuntos">
                  @for (a of adjuntos(); track a.id) {
                    <li>
                      <span>{{ a.nombre }} <span class="secundario">({{ tamano(a.tamanoBytes) }})</span></span>
                      <button type="button" class="boton boton--texto" (click)="quitarAdjunto(a)" [attr.aria-label]="'correo_escribir.quitar_adjunto' | t: { nombre: a.nombre }">{{ 'correo_escribir.quitar' | t }}</button>
                    </li>
                  }
                </ul>
              }
            </div>

            <div class="formulario__acciones">
              <button type="submit" class="boton boton--principal" [disabled]="ocupado()">
                {{ (enviando() ? 'comun.enviando' : 'correo_escribir.enviar') | t }}
              </button>
              <button type="button" class="boton" (click)="guardar()" [disabled]="ocupado()">{{ 'correo_escribir.guardar' | t }}</button>
              @if (idBorrador()) {
                <button type="button" class="boton boton--peligro" (click)="descartar()" [disabled]="ocupado()">{{ 'correo_escribir.borrar' | t }}</button>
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
  /** Un correo va solo a compañeros o solo a contactos de fuera: la API no deja mezclarlos. */
  protected readonly mezcla = computed(() => {
    const validos = this.destinatarios().filter((d) => d.puedeEnviar);
    return validos.some((d) => d.tipo === 'en_lista') && validos.some((d) => d.tipo === 'pertenece');
  });
  protected readonly ocupado = computed(() => this.enviando() || this.subiendo() || this.guardando());
  protected readonly errores = new Errores();
  private esRespuestaATodos = false;
  /** Si es una respuesta, el correo al que responde: así queda en el mismo hilo. */
  private respuestaA: number | null = null;
  private temporizador?: ReturnType<typeof setTimeout>;

  protected readonly titulo = computed(() =>
    t(this.responder() ? 'correo.responder' : this.borrador() ? 'correo_escribir.borrador' : 'correo.escribir'));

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
    this.respuestaA = null;
    if (!borrador && !responder) return;
    this.cargando.set(true);
    try {
      const m = await firstValueFrom(this.http.get<MensajeCorreo>(`/api/correo/mensajes/${borrador ?? responder}`));
      if (borrador) {
        this.idBorrador.set(m.id);
        this.respuestaA = m.respuestaA;
        this.asunto = m.asunto;
        this.cuerpo = m.cuerpo;
        this.adjuntos.set(m.adjuntos);
        await this.comprobar(m.para.map((p) => p.email));
      } else {
        const yo = this.correo.estado()?.email?.toLowerCase();
        const para = [m.de.email, ...(todos ? m.para.map((p) => p.email) : [])].filter((e) => e.toLowerCase() !== yo);
        this.esRespuestaATodos = todos;
        this.respuestaA = m.id;
        this.asunto = /^re:/i.test(m.asunto) ? m.asunto : `Re: ${m.asunto}`;
        const citado = m.cuerpo.split('\n').map((l) => `> ${l}`).join('\n');
        const fecha = new Date(m.fecha).toLocaleString(document.documentElement.lang || 'es', { dateStyle: 'long', timeStyle: 'short' });
        this.cuerpo = `\n\n${t('correo_escribir.cita', { fecha, nombre: m.de.nombre })}\n${citado}`;
        await this.comprobar([...new Set(para)]);
      }
    } catch (e) {
      this.error.set(mensajeDeError(e, t('correo.error.abrir')));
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
    this.errores.quitar('para');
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
      this.error.set(mensajeDeError(e, t('correo_escribir.error.comprobar')));
    }
  }

  private peticion() {
    return { para: this.destinatarios().map((d) => d.email), asunto: this.asunto, cuerpo: this.cuerpo, respuestaA: this.respuestaA };
  }

  protected async guardar(): Promise<boolean> {
    this.error.set(null);
    this.guardado.set(null);
    this.guardando.set(true);
    try {
      await this.guardarBorrador();
      this.guardado.set(t('correo_escribir.guardado'));
      return true;
    } catch (e) {
      this.error.set(mensajeDeError(e, t('correo_escribir.error.guardar')));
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
    if (!this.errores.comprobar({ adjuntos: errorAdjuntos(ficheros, this.adjuntos().reduce((n, a) => n + a.tamanoBytes, 0)) })) return;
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
      this.error.set(mensajeDeError(e, t('correo_escribir.error.adjuntar')));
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
      this.error.set(mensajeDeError(e, t('correo_escribir.error.quitar_adjunto')));
    }
  }

  protected async enviar(): Promise<void> {
    this.error.set(null);
    this.guardado.set(null);
    if (this.texto().trim()) await this.anadir(this.texto());
    const lista = this.destinatarios();
    const para = lista.length ? null : t('correo_escribir.error.sin_destinatarios');
    if (!this.errores.comprobar({ para, asunto: this.asunto.trim() ? null : t('correo_escribir.error.sin_asunto') })) return;
    const noValen = lista.filter((d) => !d.puedeEnviar);
    if (noValen.length) {
      this.error.set(t('correo_escribir.error.quita', { emails: this.listaEmails(noValen) }));
      return;
    }
    const fuera = lista.filter((d) => d.externo);
    if (fuera.length) {
      const dentro = lista.length - fuera.length;
      const riesgos = [
        this.adjuntos().length ? t(this.adjuntos().length === 1 ? 'correo_escribir.riesgo.adjunto' : 'correo_escribir.riesgo.adjuntos', { n: this.adjuntos().length }) : null,
        dentro ? t(dentro === 1 ? 'correo_escribir.riesgo.persona' : 'correo_escribir.riesgo.personas', { n: dentro }) : null,
        this.esRespuestaATodos ? t('correo_escribir.riesgo.todos') : null,
      ].filter((r): r is string => r !== null);
      const si = await this.confirmacion.preguntar({
        titulo: t('correo_escribir.fuera.titulo'),
        mensaje: t('correo_escribir.fuera.mensaje'),
        detalles: [...fuera.map((d) => (d.nombre ? `${d.nombre} <${d.email}>` : d.email)), ...riesgos],
        confirmar: t('correo_escribir.fuera.confirmar'),
        volver: t('correo_escribir.fuera.revisar'),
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
      this.correo.aviso.set(t('correo_escribir.enviado'));
      this.correo.refrescar();
      void this.router.navigate(['/correo', 'enviados']);
    } catch (e) {
      // Si Gmail falla, la API lo deja en borradores
      this.error.set(mensajeDeError(e, t('correo_escribir.error.enviar')));
      this.correo.refrescar();
    } finally {
      this.enviando.set(false);
    }
  }

  protected async descartar(): Promise<void> {
    const si = await this.confirmacion.preguntar({
      titulo: t('correo_escribir.borrar.titulo'),
      mensaje: t('correo_escribir.borrar.mensaje'),
      confirmar: t('correo_escribir.borrar'),
      peligro: true,
    });
    if (!si) return;
    try {
      await firstValueFrom(this.http.delete(`/api/correo/borradores/${this.idBorrador()}`));
      this.correo.aviso.set(t('correo_escribir.borrado'));
      this.correo.refrescar();
      void this.router.navigate(['/correo', 'borradores']);
    } catch (e) {
      this.error.set(mensajeDeError(e, t('correo_escribir.error.borrar')));
    }
  }

  protected listaEmails(l: DestinatarioComprobado[]): string {
    return l.map((d) => d.email).join(', ');
  }
}
