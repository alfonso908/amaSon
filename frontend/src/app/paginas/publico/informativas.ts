import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../../core/errores';
import { DatosContacto } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';
import { T } from '../../core/textos';

/** Datos de contacto, leídos de la configuración (los cambia administración). */
@Component({
  selector: 'app-contacto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, EstadoVista, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'comun.menu.contacto' | t }}</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (datos(); as d) {
          <dl class="datos">
            @if (d.email) {
              <div><dt>{{ 'perfil.correo' | t }}</dt><dd><a [href]="'mailto:' + d.email">{{ d.email }}</a></dd></div>
            }
            @if (d.telefono) {
              <div><dt>{{ 'contacto.telefono' | t }}</dt><dd><a [href]="'tel:' + d.telefono.replaceAll(' ', '')">{{ d.telefono }}</a></dd></div>
            }
            @if (d.direccion) {
              <div><dt>{{ 'contacto.oficinas' | t }}</dt><dd>{{ d.direccion }}</dd></div>
            }
          </dl>
        }
      </app-estado-vista>
      <section class="ayuda" aria-labelledby="titulo-ayuda">
        <h2 id="titulo-ayuda">{{ 'contacto.antes' | t }}</h2>
        <ul>
          <li>{{ 'contacto.ayuda.seguimiento.antes' | t }} <a routerLink="/seguimiento">{{ 'contacto.ayuda.seguimiento.enlace' | t }}</a>{{ 'contacto.ayuda.seguimiento.despues' | t }}</li>
          <li>{{ 'contacto.ayuda.pedido.antes' | t }} <a routerLink="/cuenta">{{ 'contacto.ayuda.pedido.enlace' | t }}</a> {{ 'contacto.ayuda.pedido.despues' | t }}</li>
          <li>{{ 'contacto.ayuda.punto.antes' | t }} <a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">{{ 'contacto.ayuda.punto.enlace' | t }}</a>.</li>
        </ul>
      </section>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 2rem; max-width: 48rem; }
    h1 { margin: 0; }
    .datos { display: grid; gap: 1.25rem; margin: 0; grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr)); }
    .datos div { border-top: 2px solid var(--verde-oscuro); padding-top: 0.75rem; }
    .datos dt { color: var(--texto-secundario); font-size: var(--t-s); }
    .datos dd { margin: 0; font-size: var(--t-l); font-weight: 500; }
    .datos a { display: inline-flex; min-height: 44px; align-items: center; }
    .ayuda ul { padding-left: 1.25rem; display: grid; gap: 0.5rem; }
  `,
})
export class Contacto {
  private readonly http = inject(HttpClient);
  protected readonly datos = signal<DatosContacto | null>(null);
  protected readonly cargando = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.http.get<DatosContacto>('/api/publico/contacto').subscribe({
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
}

/** Estructura básica: los textos de cada apartado los escribe otro grupo. */
@Component({
  selector: 'app-sobre-nosotros',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'sobre.titulo' | t }}</h1>
      <p class="entrada">{{ 'sobre.entrada' | t }}</p>

      @for (s of secciones; track s) {
        <section>
          <h2>{{ 'sobre.' + s + '.titulo' | t }}</h2>
          <p>{{ 'sobre.' + s + '.texto' | t }}</p>
        </section>
      }

      <section>
        <h2>{{ 'sobre.trabaja.titulo' | t }}</h2>
        <p>{{ 'sobre.trabaja.comercio' | t }} <a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">{{ 'sobre.trabaja.punto' | t }}</a>. {{ 'sobre.trabaja.empresa' | t }} <a routerLink="/contacto">{{ 'sobre.trabaja.escribenos' | t }}</a>.</p>
      </section>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 2rem; max-width: 48rem; }
    h1, p { margin: 0; }
    .entrada { font-size: var(--t-xl); line-height: 1.4; color: var(--verde-oscuro); }
  `,
})
export class SobreNosotros {
  protected readonly secciones = ['historia', 'como', 'valores', 'equipo'];
}

/** Pantallas de fases posteriores: se dice claramente que todavía no están. */
@Component({
  selector: 'app-proximamente',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ titulo() | t }}</h1>
      <p class="secundario">{{ 'proximamente.texto' | t }}</p>
      <a routerLink="/" class="boton">{{ 'comun.volver_inicio' | t }}</a>
    </div>
  `,
  styles: `.pagina { padding-block: 3rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; justify-items: start; } h1, p { margin: 0; }`,
})
export class Proximamente {
  /** Clave del título. */
  readonly titulo = input('proximamente.titulo');
}

@Component({
  selector: 'app-no-encontrada',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, T],
  template: `
    <div class="contenedor pagina">
      <h1>{{ 'no_encontrada.titulo' | t }}</h1>
      <p class="secundario">{{ 'no_encontrada.texto' | t }}</p>
      <div class="acciones">
        <a routerLink="/" class="boton boton--principal">{{ 'comun.ir_inicio.boton' | t }}</a>
        <a routerLink="/seguimiento" class="boton">{{ 'comun.pie.seguir' | t }}</a>
      </div>
    </div>
  `,
  styles: `.pagina { padding-block: 3rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; } h1, p { margin: 0; } .acciones { display: flex; flex-wrap: wrap; gap: 0.75rem; }`,
})
export class NoEncontrada {}
