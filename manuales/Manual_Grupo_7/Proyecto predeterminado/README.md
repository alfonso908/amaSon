# amaSón · Manual de usuario (web)

Web del manual de usuario de **amaSón**, la empresa de paquetería y tienda del proyecto
intermodular. Está hecha con HTML, CSS y JavaScript propios: no necesita instalar nada
para abrirse.

## Cómo verla

Abre `index.html` con el navegador (doble clic). La portada lleva al manual completo en
`manual.html`.

Si prefieres servirla por HTTP:

```powershell
py -m http.server 8000
```

Y entra en <http://localhost:8000>.

## Qué incluye

- **Portada** (`index.html`): presentación, perfiles de usuario y convenciones.
- **Manual** (`manual.html`): los 13 capítulos del manual (introducción, primeros pasos,
  web pública, clientes, empresas, puntos de recogida, repartidores, área de empleado,
  ventas/compras/contabilidad, logística y administración, app del administrador,
  preguntas frecuentes y glosario).
- **PDF originales** en `assets/pdf/`, enlazados desde la cabecera del manual.

## Funcionalidades

- **Cambio de idioma ES / EN** en toda la web: traduce los textos, los títulos, las
  etiquetas accesibles y el `lang` del documento. La elección se guarda en el navegador.
- **Índice lateral** con el apartado actual marcado en verde oscuro mientras se lee.
- **Buscador del índice** para filtrar los apartados del manual.
- **Diseño adaptable**: por debajo de 900 px el menú lateral pasa a ser un desplegable
  y el menú de la cabecera se colapsa.
- **Navegación por teclado** con enlace para saltar al contenido y foco visible.
- **Botón de imprimir** con una hoja de estilos específica para papel.
- **Barra de progreso de lectura** y botón para volver arriba.

## Reglas de diseño aplicadas

Tomadas del documento de diseño del manual:

- Colores: verde oscuro `#0F3D2E`, lima `#C8F04B`, blanco `#FFFFFF`, verde muy claro
  `#F3F6EF`, texto `#16241D`, texto secundario `#5A6B62`, enlaces `#2F7A57`, bordes
  `#E2E8DE`, melocotón `#FF9A76` y error `#A3341A`.
- Tipografía **Red Hat Display** (se carga de Google Fonts; si no hay conexión se usa la
  del sistema), base de 16 px, interlineado 1,5, h1 de 36 px, h2 de 28 px y h3 de 23 px.
- Controles de 44 px de alto mínimo, con esquinas de 8 px; tarjetas con borde de 1 px y
  esquinas de 12 px.
- Contenido centrado con un máximo de 1.120 px y párrafos de 68 caracteres.
- Avisos y notas con franja de color a la izquierda; los estados siempre llevan texto.

## Estructura

```
.
├── index.html
├── manual.html
├── assets
│   ├── css
│   │   └── estilos.css
│   ├── img
│   │   └── *.svg          (capturas ilustradas del manual)
│   ├── js
│   │   └── app.js
│   └── pdf
│       ├── manual-usuario.pdf
│       └── user-manual.pdf
└── README.md
```

## Notas

- Las capturas del manual son ilustraciones SVG hechas para esta web, con la misma
  paleta y estructura que las pantallas descritas.
- El contenido se ha resumido a partir del manual original de 49 páginas, manteniendo
  todos sus capítulos y apartados.
- No se ha añadido Bootstrap: todo el estilo y el comportamiento están hechos a medida,
  sin dependencias externas salvo la fuente opcional.
