import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../../core/errores';
import { DatosContacto } from '../../core/modelos';
import { EstadoVista } from '../../ui/estado-vista';

/** Datos de contacto, leídos de la configuración (los cambia administración). */
@Component({
  selector: 'app-contacto',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, EstadoVista],
  template: `
    <div class="contenedor pagina">
      <h1>Contacto</h1>
      <app-estado-vista [cargando]="cargando()" [error]="error()" (reintentar)="cargar()">
        @if (datos(); as d) {
          <dl class="datos">
            @if (d.email) {
              <div><dt>Correo</dt><dd><a [href]="'mailto:' + d.email">{{ d.email }}</a></dd></div>
            }
            @if (d.telefono) {
              <div><dt>Teléfono</dt><dd><a [href]="'tel:' + d.telefono.replaceAll(' ', '')">{{ d.telefono }}</a></dd></div>
            }
            @if (d.direccion) {
              <div><dt>Oficinas</dt><dd>{{ d.direccion }}</dd></div>
            }
          </dl>
        }
      </app-estado-vista>
      <section class="ayuda" aria-labelledby="titulo-ayuda">
        <h2 id="titulo-ayuda">Antes de escribirnos</h2>
        <ul>
          <li>Para saber dónde está un paquete, usa el <a routerLink="/seguimiento">seguimiento de envíos</a>: es más rápido.</li>
          <li>Si tienes un problema con un pedido, entra en <a routerLink="/cuenta">tu cuenta</a> y abre una reclamación desde el pedido.</li>
          <li>Si quieres que tu tienda sea punto de recogida, <a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">envía la solicitud</a>.</li>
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
  imports: [RouterLink],
  template: `
    <div class="contenedor pagina">
      <h1>Sobre amaSón</h1>
      <p class="entrada">Texto pendiente: presentación breve de la empresa.</p>

      <section>
        <h2>Nuestra historia</h2>
        <p>Texto pendiente: cómo y por qué nació amaSón.</p>
      </section>

      <section>
        <h2>Cómo trabajamos</h2>
        <p>Texto pendiente: reparto, seguimiento y puntos de recogida.</p>
      </section>

      <section>
        <h2>Nuestros valores</h2>
        <p>Texto pendiente: qué es importante para la empresa.</p>
      </section>

      <section>
        <h2>Nuestro equipo</h2>
        <p>Texto pendiente: departamentos y a qué se dedica cada uno.</p>
      </section>

      <section>
        <h2>Trabaje con nosotros</h2>
        <p>¿Tiene un comercio? <a routerLink="/registro" [queryParams]="{ tipo: 'punto' }">Solicite ser punto de recogida</a>. ¿Quiere que repartamos los paquetes de su empresa? <a routerLink="/contacto">Escríbanos</a>.</p>
      </section>
    </div>
  `,
  styles: `
    .pagina { padding-block: 2.5rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 2rem; max-width: 48rem; }
    h1, p { margin: 0; }
    .entrada { font-size: var(--t-xl); line-height: 1.4; color: var(--verde-oscuro); }
  `,
})
export class SobreNosotros {}

/** Pantallas de fases posteriores: se dice claramente que todavía no están. */
@Component({
  selector: 'app-proximamente',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <div class="contenedor pagina">
      <h1>{{ titulo() }}</h1>
      <p class="secundario">Esta sección todavía no está disponible.</p>
      <a routerLink="/" class="boton">Volver al inicio</a>
    </div>
  `,
  styles: `.pagina { padding-block: 3rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; justify-items: start; } h1, p { margin: 0; }`,
})
export class Proximamente {
  readonly titulo = input('Próximamente');
}

@Component({
  selector: 'app-no-encontrada',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <div class="contenedor pagina">
      <h1>No encontramos esta página</h1>
      <p class="secundario">Puede que el enlace esté mal escrito o que la página ya no exista.</p>
      <div class="acciones">
        <a routerLink="/" class="boton boton--principal">Ir al inicio</a>
        <a routerLink="/seguimiento" class="boton">Seguir un envío</a>
      </div>
    </div>
  `,
  styles: `.pagina { padding-block: 3rem; display: grid; grid-template-columns: minmax(0, 1fr); gap: 1rem; } h1, p { margin: 0; } .acciones { display: flex; flex-wrap: wrap; gap: 0.75rem; }`,
})
export class NoEncontrada {}
