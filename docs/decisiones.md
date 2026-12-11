# Decisiones

Decisiones tomadas durante el desarrollo y datos que faltan en la base de datos. El esquema (`amason_esquema_v6.sql`) no se modifica.

## Aprobadas

1. **.NET 10 en lugar de .NET 8.** El equipo de desarrollo tiene instalado el runtime de ASP.NET Core 10 (LTS). La arquitectura es la misma.
2. **Refresh token y recuperación de contraseña sin tabla.** Se usan tokens firmados con caducidad corta. El refresh token lleva un sello derivado del `password_hash`: si cambia la contraseña, deja de valer. El enlace de recuperación hace lo mismo y caduca a los 30 minutos.
3. **Coordenadas del destino.** `paquete` no tiene latitud ni longitud. Al proponer las rutas se geocodifica la dirección con Nominatim (OpenStreetMap) y el recorrido se guarda como línea entre paradas en `ruta.recorrido_previsto`.
4. **Enlaces de pago.** Se crea un `pago` en estado `pendiente` con su `referencia_redsys`; el enlace lleva a la pasarela REDSYS para ese pago.
5. **Códigos de permiso.** El esquema solo trae `correo_externo` y `lista_confianza`. El resto se cargan como datos en `database/datos_prueba.sql` (ver la tabla de permisos más abajo).
6. **Correo interno recibido por IMAP.** Un `mensaje` entrante exige un contacto externo, y un empleado no puede serlo. El correo entre empleados ya se guarda como saliente con sus destinatarios, así que el servicio IMAP lo salta por `message_id` o porque el remitente es un empleado.

7. **Correo real, sin Mailpit.** El correo se envía por SMTP (`smtp.gmail.com:587`) y se recibe por IMAP (`imap.gmail.com:993`) con la contraseña de aplicación de cada cuenta de Gmail. Los correos de la aplicación (recuperar contraseña) salen de la cuenta del sistema, configurada en `Correo:CuentaSistema` (por defecto, `amason.empresa@gmail.com`).
8. **Paquete esperando en un punto y paquete recogido.** El esquema v6 no los distingue. Se añadirán campos distintos en una nueva versión del esquema, que hará el equipo de base de datos; las pantallas de punto y repartidor esperan a esa versión.
9. **EF Core 9 sobre .NET 10.** Pomelo (el proveedor de MySQL) solo tiene versión estable para EF Core 9, que funciona sobre .NET 10.
10. **Capas.** Api → Aplicación → Infraestructura → Dominio. El dominio tiene las entidades generadas desde la base de datos; Infraestructura, el `DbContext`, el correo y el cifrado; Aplicación, los casos de uso.

## Menores

- **Carrito sin sesión.** `carrito.id_cliente` es obligatorio, así que sin sesión el carrito vive en el navegador (`localStorage`) y se pasa a la base de datos al iniciar sesión.
- **Contraseñas de la aplicación.** Se guardan con el hasher de ASP.NET Identity (PBKDF2).
- **Contraseñas de aplicación de Gmail.** Se cifran con ASP.NET Data Protection; las claves se guardan fuera del repositorio.
- **Caja negra.** Cada petición que modifica datos (POST, PUT, PATCH, DELETE) y cada acceso a un documento se guarda en `registro_actividad` con su resultado.
- **Recuperar contraseña.** Solo clientes, empresas y puntos. Los trabajadores no leen su Gmail fuera de la aplicación, así que su contraseña la cambia el administrador.
- **Inicio de sesión.** El mismo mensaje si el usuario no existe, la contraseña es incorrecta o la cuenta está desactivada. Máximo 10 intentos por minuto y dirección IP en login y recuperación.
- **Permisos.** Se comprueban en cada petición contra `usuario_permiso`; un usuario desactivado pierde todos sus permisos al momento, aunque su token no haya caducado.
- **Errores.** Todas las respuestas de error tienen el mismo formato (`ProblemDetails`, con el mensaje para el usuario en `title`).
- **Rol "empresa colaboradora".** Es un usuario con rol `empresa` cuyo `cliente` está enlazado desde `empresa.id_cliente`.
- **Seguimiento.** Sin sesión solo se ve la ciudad. El cliente del pedido o el que hizo el envío ve la ubicación exacta (la furgoneta si va en reparto) y el código de recogida. La empresa colaboradora ve sus envíos con ubicación exacta, pero sin el código, que es solo del destinatario. Los trabajadores con el permiso `paquetes` ven la ubicación sin el código.
- **Contable sin el permiso `paquetes`.** La plantilla de contabilidad no lo incluye en los datos de prueba: contabilidad no necesita saber dónde está un paquete.
- **Sesión en Angular.** Los tokens se guardan en `localStorage` y el de acceso se renueva solo al caducar. Si más adelante se quiere más protección frente a XSS, el de refresco puede pasar a una cookie `httpOnly`.
- **Fuente y mapas.** Red Hat Display se sirve desde la propia aplicación (`@fontsource`), sin pedirla a Google. Los mapas usan las teselas públicas de OpenStreetMap.
- **Contacto.** La página muestra los datos de `configuracion` (`email_contacto`, `telefono_contacto`, `direccion_empresa`), sin formulario: el correo se hace en la fase del webmail.
- **Un solo inicio de sesión.** No hay un acceso aparte para empleados: todos entran por la misma pantalla y la aplicación los lleva a su área según el rol que devuelve la API. El perfil muestra el tipo de cuenta, el rol y el departamento.
- **Sin "Enviar un paquete".** Los clientes no envían paquetes desde la web: amaSón reparte los productos de su tienda y los de las empresas colaboradoras.
