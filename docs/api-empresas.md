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
| Tarifas y días de recogida | `GET /api/tienda/envios/opciones` |
| Contratar un envío o una recogida | `POST /api/tienda/envios` |
| Ver ese envío, con su número de seguimiento | `GET /api/tienda/pedidos/{idPedido}` |
| Cancelar un envío | `POST /api/tienda/pedidos/{idPedido}/cancelar` |
| Seguir un paquete | `GET /api/seguimiento/{numero}` |
| Sus paquetes | `GET /api/seguimiento/mios` |
| Sus facturas | `GET /api/empresa/facturas` |
| Lo nuevo desde la última vez | `GET /api/empresa/novedades?desde=2026-12-17T10:00:00` |

Los envíos que la empresa contrata en la web («Enviar un paquete») son suyos: salen en sus paquetes y en sus novedades.

### Contratar un envío

```json
{
  "contenido": "otro", "idTarifa": 3, "pesoKg": 1.5,
  "origen": { "nombre": "Moda Sur", "telefono": "912345001", "direccion": "Calle de Goya 30", "ciudad": "Madrid", "codigoPostal": "28001" },
  "destino": { "nombre": "Marta Ruiz", "telefono": "611222333", "direccion": "Calle de Serrano 50", "ciudad": "Madrid", "codigoPostal": "28001" },
  "emailDestino": null, "fechaRecogida": "2026-12-21", "franjaRecogida": "manana"
}
```

- `contenido`: carta, regalo u otro. Una carta lleva una tarifa de tipo carta; lo demás, de tipo paquete.
- Sin `fechaRecogida` ni `franjaRecogida` (manana o tarde), la empresa lleva el paquete al almacén.
- La respuesta trae `idPedido`. El envío se paga con tarjeta en la web, en **Mis pedidos**: hasta entonces logística no recibe el aviso ni entra en una ruta.
- Con `"aCuenta": true` se carga a la cuenta de la empresa: entra en el reparto ya y queda pendiente hasta su día de cobro. Solo para empresas con cobro acumulado (si no, 403); `cobroACuenta`, en las opciones, dice qué día sería. Hasta ese día se puede pagar con tarjeta en **Mis pedidos**.

### Cancelar un envío

`POST /api/tienda/pedidos/{idPedido}/cancelar`, sin cuerpo. Responde 204 si se ha cancelado.

- Se puede mientras el paquete no haya salido: sin pagar, o pagado o cargado a la cuenta mientras siga en preparación (el repartidor aún no lo ha recogido ni cargado).
- Lo pagado con tarjeta se devuelve solo. Lo cargado a la cuenta deja de cobrarse.
- Si su ruta ya ha empezado, al repartidor le llega el aviso de que no pase a recogerlo.
- No se puede (409) si ya ha salido, si ya está cancelado o si ya se ha cobrado en el recibo del banco: eso lo devuelve la oficina (escríbenos desde **Facturas y solicitudes**).
- El cambio sale también en las novedades, como un `envio` en estado `cancelado`.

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

## Credencial de seguimiento (PB-82)

En Mi cuenta → Empresa se genera o revoca una clave. La sesión de empresa puede llamar a `POST /api/empresa/credencial` para crearla o sustituirla y a `DELETE /api/empresa/credencial` para revocarla. El valor completo solo aparece en la respuesta del alta. La base guarda la huella SHA-256.

Envía la clave en la cabecera `X-Api-Key` a `GET /api/empresa/credencial/novedades?desde=2026-12-01T00:00:00` mediante HTTPS fuera del laboratorio local. El alcance se limita a las novedades de esa empresa. No la incluyas en una URL.
