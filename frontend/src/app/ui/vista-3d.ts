import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, effect, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import type * as Three from 'three';
import { T } from '../core/textos';

interface Recorte { x0: number; y0: number; x1: number; y1: number }
interface ModeloProducto {
  modelo: { ancho: number; alto: number; largo: number; posiciones: string; caras: string; vistas: Record<string, Recorte> };
  fotos: Record<string, string>;
}

const VISTAS = ['delante', 'detras', 'arriba', 'abajo'] as const;

/**
 * El producto en 3D, generado por la API a partir de sus fotos y medidas. El objeto entero se gira como se quiera:
 * arrastrando con el ratón o el dedo (con inercia) o con las flechas. Al aparecer da una vuelta para presentarse,
 * salvo con «reducir movimiento». Three.js solo se descarga al abrir un producto que tiene modelo.
 * Si no hay modelo avisa con «sinModelo» y la ficha enseña las fotos.
 */
@Component({
  selector: 'app-vista-3d',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [T],
  template: `
    <div #escena class="escena" tabindex="0" role="img"
         [style.background-image]="listo() || !foto() ? null : 'url(' + foto() + ')'"
         [attr.aria-label]="'producto.vista3d' | t: { nombre: nombre() }"
         (pointerdown)="empezar($event)" (pointermove)="mover($event)" (pointerup)="soltar($event)" (pointercancel)="soltar($event)"
         (keydown)="tecla($event)">
      @if (!listo()) {
        <p class="cargando pequeno">{{ 'producto.vista3d.cargando' | t }}</p>
      }
    </div>
    <div class="pie">
      <p class="pequeno secundario">{{ 'producto.vista3d.ayuda' | t }}</p>
      <button type="button" class="boton boton--texto" (click)="alFrente()" [disabled]="!listo()">{{ 'producto.vista3d.frente' | t }}</button>
    </div>
  `,
  styles: `
    :host { display: grid; gap: 0.5rem; }
    :host([hidden]) { display: none; }
    .escena { position: relative; aspect-ratio: 1; border-radius: var(--radio-panel); background: var(--verde-claro) center / contain no-repeat;
              cursor: grab; touch-action: none; user-select: none; outline-offset: 4px; overflow: hidden; }
    .escena:active { cursor: grabbing; }
    .escena ::ng-deep canvas { display: block; width: 100%; height: 100%; }
    .cargando { position: absolute; left: 1rem; bottom: 0.75rem; margin: 0; padding: 0.25rem 0.5rem; border-radius: var(--radio-control);
                background: var(--blanco); color: var(--texto); }
    .pie { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 0.5rem; }
    .pie p { margin: 0; }
  `,
})
export class Vista3d {
  readonly producto = input.required<number>();
  readonly nombre = input('');
  /** La foto principal, que se ve mientras llega el modelo. */
  readonly foto = input<string | null>(null);
  readonly sinModelo = output<void>();

  protected readonly listo = signal(false);
  private readonly escena = viewChild.required<ElementRef<HTMLElement>>('escena');
  private readonly http = inject(HttpClient);
  private readonly quieto = matchMedia('(prefers-reduced-motion: reduce)').matches;

  private three?: typeof Three;
  private renderer?: Three.WebGLRenderer;
  private camara?: Three.PerspectiveCamera;
  private escena3d?: Three.Scene;
  private objeto?: Three.Mesh;
  private observador?: ResizeObserver;
  private fotograma = 0;
  private arrastrando = false;
  private ultimo = { x: 0, y: 0 };
  private velocidad = { x: 0, y: 0 };
  private presentacion = 0;   // grados que quedan de la vuelta de presentación
  private intento = 0;

  constructor() {
    effect(() => {
      const id = this.producto();
      untracked(() => void this.cargar(id));
    });
    inject(DestroyRef).onDestroy(() => this.limpiar());
  }

  private async cargar(id: number): Promise<void> {
    const este = ++this.intento;
    this.limpiar();
    this.listo.set(false);
    try {
      const [m, three] = await Promise.all([
        firstValueFrom(this.http.get<ModeloProducto>(`/api/tienda/productos/${id}/modelo`)),
        import('three'),
      ]);
      if (este !== this.intento) return;
      this.three = three;
      await this.montar(m);
      if (este !== this.intento) return;
      this.listo.set(true);
    } catch {
      if (este === this.intento) this.sinModelo.emit();
    }
  }

  private async montar({ modelo, fotos }: ModeloProducto): Promise<void> {
    const T3 = this.three!;
    const contenedor = this.escena().nativeElement;
    const geometria = new T3.BufferGeometry();
    geometria.setAttribute('position', new T3.BufferAttribute(new Float32Array(base64(modelo.posiciones)), 3));
    geometria.setIndex(new T3.BufferAttribute(new Uint32Array(base64(modelo.caras)), 1));
    geometria.computeVertexNormals();

    // Cada foto se proyecta desde su lado; la que falta se sustituye por la de delante
    const cargador = new T3.TextureLoader();
    const texturas = await Promise.all(VISTAS.map((v) => (fotos[v] ? cargador.loadAsync(fotos[v]).catch(() => null) : Promise.resolve(null))));
    const delante = texturas[0];
    if (!delante) throw new Error('Sin foto de delante');
    const recorte = (i: number) => {
      const r = modelo.vistas[VISTAS[i]] ?? modelo.vistas['delante'];
      return new T3.Vector4(r.x0, r.y0, r.x1, r.y1);
    };
    texturas.forEach((t) => {
      if (!t) return;
      t.flipY = false;   // los recortes cuentan desde arriba de la foto
      t.anisotropy = 4;
    });
    const material = new T3.ShaderMaterial({
      uniforms: {
        fotos: { value: texturas.map((t) => t ?? delante) },
        recortes: { value: [0, 1, 2, 3].map((i) => (texturas[i] ? recorte(i) : recorte(0))) },
        hay: { value: new T3.Vector4(...texturas.map((t) => (t ? 1 : 0))) },
        medidas: { value: new T3.Vector3(modelo.ancho, modelo.alto, modelo.largo) },
      },
      vertexShader: SOMBREADO_VERTICES,
      fragmentShader: SOMBREADO_COLOR,
    });
    this.objeto = new T3.Mesh(geometria, material);
    this.objeto.rotation.set(0.35, -0.6, 0);

    this.escena3d = new T3.Scene();
    this.escena3d.add(this.objeto);
    const radio = Math.hypot(modelo.ancho, modelo.alto, modelo.largo) / 2;
    this.camara = new T3.PerspectiveCamera(32, 1, radio / 10, radio * 10);
    this.camara.position.set(0, 0, (radio / Math.tan((16 * Math.PI) / 180)) * 1.08);
    this.renderer = new T3.WebGLRenderer({ antialias: true, alpha: true });
    this.renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
    contenedor.prepend(this.renderer.domElement);
    this.observador = new ResizeObserver(() => this.ajustar());
    this.observador.observe(contenedor);
    this.ajustar();
    if (!this.quieto) this.presentacion = 360;
    this.animar();
  }

  private ajustar(): void {
    const c = this.escena().nativeElement;
    if (!this.renderer || !this.camara || c.clientWidth === 0) return;
    this.renderer.setSize(c.clientWidth, c.clientHeight, false);
    this.camara.aspect = c.clientWidth / c.clientHeight;
    this.camara.updateProjectionMatrix();
    this.pintar();
  }

  /** Gira el objeto entero sobre los ejes de la pantalla, así se puede ver desde cualquier lado (también por debajo). */
  private girar(gradosX: number, gradosY: number): void {
    if (!this.objeto || !this.three) return;
    const T3 = this.three;
    const q = new T3.Quaternion()
      .setFromAxisAngle(new T3.Vector3(0, 1, 0), (gradosY * Math.PI) / 180)
      .multiply(new T3.Quaternion().setFromAxisAngle(new T3.Vector3(1, 0, 0), (gradosX * Math.PI) / 180));
    this.objeto.quaternion.premultiply(q);
  }

  /** Solo se dibuja mientras algo se mueve: parado no gasta batería. */
  private animar(): void {
    cancelAnimationFrame(this.fotograma);
    const paso = () => {
      let sigue = false;
      if (this.presentacion > 0) {
        const giro = Math.min(this.presentacion, Math.max(0.6, this.presentacion * 0.045));   // frena al acabar la vuelta
        this.girar(0, giro);
        this.presentacion -= giro;
        sigue = true;
      } else if (!this.arrastrando && Math.abs(this.velocidad.x) + Math.abs(this.velocidad.y) > 0.05) {
        this.velocidad.x *= 0.93;
        this.velocidad.y *= 0.93;
        this.girar(this.velocidad.x, this.velocidad.y);
        sigue = true;
      }
      this.pintar();
      if (sigue) this.fotograma = requestAnimationFrame(paso);
    };
    this.fotograma = requestAnimationFrame(paso);
  }

  private pintar(): void {
    if (this.renderer && this.escena3d && this.camara) this.renderer.render(this.escena3d, this.camara);
  }

  protected empezar(e: PointerEvent): void {
    if (!this.listo()) return;
    this.presentacion = 0;
    this.arrastrando = true;
    this.velocidad = { x: 0, y: 0 };
    this.ultimo = { x: e.clientX, y: e.clientY };
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  }

  protected mover(e: PointerEvent): void {
    if (!this.arrastrando) return;
    const dx = e.clientX - this.ultimo.x;
    const dy = e.clientY - this.ultimo.y;
    this.ultimo = { x: e.clientX, y: e.clientY };
    this.velocidad = { x: dy * 0.45, y: dx * 0.45 };
    this.girar(this.velocidad.x, this.velocidad.y);
    this.pintar();
  }

  protected soltar(e: PointerEvent): void {
    if (!this.arrastrando) return;
    this.arrastrando = false;
    (e.currentTarget as HTMLElement).releasePointerCapture?.(e.pointerId);
    if (this.quieto) this.velocidad = { x: 0, y: 0 };
    else this.animar();
  }

  protected tecla(e: KeyboardEvent): void {
    const giros: Record<string, [number, number]> = { ArrowLeft: [0, -15], ArrowRight: [0, 15], ArrowUp: [-15, 0], ArrowDown: [15, 0] };
    const g = giros[e.key];
    if (!g || !this.listo()) return;
    e.preventDefault();
    this.presentacion = 0;
    this.girar(g[0], g[1]);
    this.pintar();
  }

  protected alFrente(): void {
    if (!this.objeto) return;
    this.presentacion = 0;
    this.velocidad = { x: 0, y: 0 };
    this.objeto.rotation.set(0.35, -0.6, 0);
    this.pintar();
  }

  private limpiar(): void {
    cancelAnimationFrame(this.fotograma);
    this.observador?.disconnect();
    if (this.objeto) {
      this.objeto.geometry.dispose();
      const m = this.objeto.material as Three.ShaderMaterial;
      new Set(m.uniforms['fotos'].value as Three.Texture[]).forEach((t) => t.dispose());
      m.dispose();
    }
    this.renderer?.domElement.remove();
    this.renderer?.dispose();
    this.renderer = this.objeto = this.escena3d = this.camara = this.observador = undefined;
  }
}

function base64(texto: string): ArrayBuffer {
  const bin = atob(texto);
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  return bytes.buffer;
}

const SOMBREADO_VERTICES = /* glsl */ `
  varying vec3 vPos;
  varying vec3 vNormal;
  varying vec3 vNormalVista;
  void main() {
    vPos = position;
    vNormal = normal;
    vNormalVista = normalize(normalMatrix * normal);
    gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
  }
`;

// Cada punto toma el color de las fotos que lo ven de frente: delante, detrás, arriba o abajo, según hacia dónde mira.
// Los lados (sin foto) toman el borde de las fotos de delante y detrás. La luz va con la cámara: siempre se ve iluminado.
const SOMBREADO_COLOR = /* glsl */ `
  uniform sampler2D fotos[4];
  uniform vec4 recortes[4];
  uniform vec4 hay;
  uniform vec3 medidas;
  varying vec3 vPos;
  varying vec3 vNormal;
  varying vec3 vNormalVista;

  vec3 muestra(sampler2D foto, vec4 r, vec2 uv) {
    return texture2D(foto, mix(r.xy, r.zw, clamp(uv, 0.002, 0.998))).rgb;
  }

  void main() {
    vec3 u = vPos / medidas + 0.5;
    vec3 n = normalize(vNormal);
    vec3 delante = muestra(fotos[0], recortes[0], vec2(u.x, 1.0 - u.y));
    vec3 detras = muestra(fotos[1], recortes[1], vec2(hay.y > 0.5 ? 1.0 - u.x : u.x, 1.0 - u.y));
    vec3 arriba = hay.z > 0.5 ? muestra(fotos[2], recortes[2], vec2(u.x, u.z)) : muestra(fotos[0], recortes[0], vec2(u.x, 0.0));
    vec3 abajo = hay.w > 0.5 ? muestra(fotos[3], recortes[3], vec2(u.x, 1.0 - u.z)) : muestra(fotos[0], recortes[0], vec2(u.x, 1.0));
    vec3 lado = mix(detras, delante, u.z);

    float wDelante = pow(max(n.z, 0.0), 3.0);
    float wDetras = pow(max(-n.z, 0.0), 3.0);
    float wArriba = pow(max(n.y, 0.0), 3.0);
    float wAbajo = pow(max(-n.y, 0.0), 3.0);
    float wLado = pow(abs(n.x), 3.0);
    vec3 color = (delante * wDelante + detras * wDetras + arriba * wArriba + abajo * wAbajo + lado * wLado)
               / max(wDelante + wDetras + wArriba + wAbajo + wLado, 0.0001);

    float luz = 0.62 + 0.38 * max(dot(normalize(vNormalVista), normalize(vec3(0.35, 0.55, 1.0))), 0.0);
    gl_FragColor = vec4(color * luz, 1.0);
  }
`;
