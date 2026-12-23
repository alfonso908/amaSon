# API del marketplace para amaSón

Gestiona por API todas las empresas vendedoras, sus productos y sus ventas. Cada empresa tiene la suya, que solo llega a lo propio: [api-empresas.md](api-empresas.md).

## Entrar

`POST /api/auth/login` con `{ "usuario": "...", "password": "..." }` de una cuenta de la oficina. La respuesta trae `tokenAcceso`, que se manda como `Authorization: Bearer <token>` y dura 15 minutos, y `tokenRefresh`, que vale una sola vez en `POST /api/auth/refresh` para pedir los siguientes. Usa una cuenta solo para el programa, con los permisos justos.

## Rutas

Todas empiezan por `/api/admin/marketplace`.

| Qué | Ruta | Permiso |
|-----|------|---------|
| Resumen: vendedores, productos y ventas de 30 días | `GET /` | empresas |
| Empresas y solicitudes | `GET /vendedores?estado=pendiente` | empresas |
| Aprobar o rechazar | `POST /vendedores/{vendedor}/aprobar`, `POST /vendedores/{vendedor}/rechazar` con `{ "motivo": "..." }` | empresas (editar) |
| Suspender o reactivar a una empresa | `PUT /vendedores/{vendedor}/activo` con `{ "activo": false }` | empresas (editar) |
| Productos de todas | `GET /productos?q=&vendedor=&activo=&sinStock=&pagina=` | productos |
| Productos de una | `GET /vendedores/{vendedor}/productos`, `GET /vendedores/{vendedor}/productos/{id}` | productos |
| Publicar | `POST /vendedores/{vendedor}/productos` | productos (editar) |
| Cambiar solo algunos datos | `PATCH /vendedores/{vendedor}/productos/{id}` | productos (editar) |
| Cambiar todos los datos | `PUT /vendedores/{vendedor}/productos/{id}` | productos (editar) |
| Publicar o retirar | `PUT /vendedores/{vendedor}/productos/{id}/activo` | productos (editar) |
| Fotos | `POST /vendedores/{vendedor}/productos/{id}/fotos`, `DELETE .../fotos/{idFoto}` | productos (editar) |
| Ventas | `GET /ventas?vendedor=&desde=&hasta=&q=&pagina=`, `GET /vendedores/{vendedor}/ventas` | pedidos |

- `{vendedor}` es el `id` que devuelve `GET /vendedores`, el mismo que `idVendedor` en productos y ventas.
- Las listas de productos y ventas van de 50 en 50, con `total`, `pagina` y `paginas`.
- Las ventas no llevan datos del comprador.
- Los pedidos se confirman o cancelan en `/api/admin/pedidos/{id}`, con el permiso de pedidos.

## Publicar un producto

```json
{ "nombre": "Bufanda", "precio": 12, "ivaPorcentaje": 21, "stock": 8, "pesoKg": 0.2, "origenEnvio": "amason", "altoCm": 5, "anchoCm": 20, "largoCm": 30 }
```

El precio va sin IVA. `origenEnvio` es `amason` (lo guarda amaSón) o `vendedor` (sale de su almacén). Con `PATCH` basta lo que cambia, por ejemplo `{ "stock": 3 }`. Para no pisar lo que se venda mientras tanto, manda también `stockVisto` con el stock que tenías: solo se aplica la diferencia.

## Errores

400 (dato mal), 401 (sin entrar), 403 (sin permiso), 404 (no existe o no es de ese vendedor) y 409 (no se puede ahora), con el motivo en `title`.
