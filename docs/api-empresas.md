# API para los programas de las empresas

Las empresas que venden en amaSón, y las que usan su logística, pueden conectar su propio programa a la API. Entran con la cuenta de su empresa, igual que en la web: no hay claves aparte.

## Entrar

`POST /api/auth/login` con `{ "usuario": "...", "password": "..." }`. La respuesta trae `tokenAcceso`; se manda en cada petición como `Authorization: Bearer <token>`.

## Empresa que vende en el marketplace

| Qué | Ruta |
|-----|------|
| Ver sus productos | `GET /api/vendedor/productos` |
| Dar de alta un producto | `POST /api/vendedor/productos` |
| Cambiar precio, stock o datos | `PUT /api/vendedor/productos/{id}` |
| Activar o retirar un producto | `PUT /api/vendedor/productos/{id}/activo` |
| Subir o quitar fotos (.jpg) | `POST /api/vendedor/productos/{id}/fotos`, `DELETE /api/vendedor/productos/{id}/fotos/{idFoto}` |
| Ver todas sus ventas | `GET /api/vendedor/pedidos` |
| Lo nuevo desde la última vez | `GET /api/vendedor/novedades?desde=2026-12-17T10:00:00` |

## Empresa que usa la logística

| Qué | Ruta |
|-----|------|
| Seguir un paquete | `GET /api/seguimiento/{numero}` |
| Sus paquetes | `GET /api/seguimiento/mios` |
| Sus facturas | `GET /api/empresa/facturas` |
| Lo nuevo desde la última vez | `GET /api/empresa/novedades?desde=2026-12-17T10:00:00` |

Los envíos que la empresa contrata en la web («Enviar un paquete») son suyos: salen en sus paquetes y en sus novedades.

## Novedades

amaSón no llama al programa de la empresa: es el programa el que pregunta cada poco (por ejemplo, cada minuto). La respuesta es:

```json
{
  "hasta": "2026-12-17T10:42:13",
  "cambios": [
    { "tipo": "pedido", "fecha": "...", "estado": "pendiente", "idPedido": 81, "idProducto": 20, "producto": "Chaleco", "cantidad": 2, "numeroSeguimiento": "AMS-..." },
    { "tipo": "envio", "fecha": "...", "estado": "en_reparto", "numeroSeguimiento": "AMS-...", "idPedido": 81, "ciudad": "Madrid" }
  ]
}
```

- `pedido`: alguien ha comprado uno de sus productos. Solo en `/api/vendedor/novedades`.
- `envio`: un paquete ha cambiado de estado (en_preparacion, enviado, en_reparto, en_punto_recogida, entregado, cancelado, devuelto).
- En la siguiente consulta se pasa `desde` = el `hasta` recibido, y así no se repite ni se pierde nada.
- Sin `desde`, devuelve lo del último día. Nunca va más de 30 días atrás.
- Como mucho son 500 cambios por consulta. Si llegan 500, se vuelve a preguntar enseguida.
- Nunca incluye datos de los compradores.

## Errores

Los errores llegan con un código claro (400, 403, 404, 409) y un mensaje en español en el cuerpo.
