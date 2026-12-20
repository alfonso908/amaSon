# Componentes de acceso a datos y servicios en red

Dónde está cada cosa en el proyecto, qué se ha probado y qué falta.

## Componentes de acceso a datos (Acceso a Datos, RA6)

| Criterio | Dónde está | Estado |
|---|---|---|
| a) Ventajas e inconvenientes | [Más abajo](#por-qué-componentes) | Hecho |
| b) Herramientas | [Más abajo](#herramientas) | Hecho |
| c) Información en ficheros | `AlmacenAdjuntos` (FTP o carpeta), `ServicioInformes` (CSV), `ServicioRecibos` (XML para el banco), `FacturaPdf` | Hecho |
| d) Conectores | `app-dotnet/src/AmaSonApi/Repositories`: una interfaz por repositorio y su versión con `MySqlConnector` y consultas con parámetros | Hecho |
| e) Mapeo objeto-relacional | `AmasonContext` (Entity Framework Core con Pomelo) y los servicios de `AmaSon.Aplicacion` | Hecho |
| f) Bases objeto-relacionales y orientadas a objetos | | **Falta**: MySQL no lo es |
| g) Base nativa XML | | **Falta**: el XML de los recibos es un fichero, no una base de datos |
| h) Probados y documentados | `backend/AmaSon.Tests` y este documento | Hecho |
| i) Integrados en aplicaciones | La web, la app de reparto y la API para empresas | Hecho |

### Por qué componentes

Cada componente hace una cosa y los demás lo usan sin saber cómo está hecho. Se reciben por el constructor (inyección de dependencias).

| Ventajas, con un caso de aquí | Inconvenientes, con un caso de aquí |
|---|---|
| **Se cambia por dentro sin tocar el resto.** Los ficheros pasaron de una carpeta al FTP cambiando solo `AlmacenAdjuntos`. | **Un fallo afecta a todos los que lo usan.** Al llenarse el FTP fallaban a la vez documentos, correo y reclamaciones. |
| **Se reutiliza.** El mismo almacén sirve a documentos, adjuntos, firmas y reclamaciones. | **Más piezas.** Seguir una petición pasa por controlador, servicio, contexto y almacén. |
| **Se prueba por separado.** Las pruebas usan una base en memoria o un FTP simulado. | **Versiones que encajar.** Pomelo 9 obliga a seguir con Entity Framework Core 9 aunque la API use .NET 10. |
| **Las reglas están en un sitio.** Quién ve un documento se decide en `ServicioDocumentos`. | **El mapeo esconde las consultas.** Hay que vigilar qué SQL sale, sobre todo en los listados. |

### Herramientas

- **.NET SDK y NuGet**: compilar y gestionar las dependencias.
- **`dotnet ef`**: generar las entidades desde el esquema, que es el que manda.
- **xUnit** y `WebApplicationFactory`: probar los componentes y la API entera.
- **Angular CLI**: los componentes de la web y sus pruebas.
- **Docker Compose**: MySQL y el FTP iguales para todos.

### Los componentes

| Componente | Para qué | Operaciones principales | Si algo falla |
|---|---|---|---|
| `AlmacenAdjuntos` | Guardar y leer ficheros | `GuardarAsync`, `LeerAsync`, `MoverAsync`, `BorrarAsync`, `DisponibleAsync` | `AlmacenNoDisponibleException`; la API contesta 503 con un mensaje |
| `ServicioDocumentos` | Archivos por departamento, con permisos y versiones | `ListarAsync`, `SubirAsync`, `NuevaVersionAsync`, `RecuperarVersionAsync`, `RenombrarAsync`, `CompartirAsync` | `ExcepcionNegocio` con su código (400, 403, 404 o 409) |
| `ServicioArchivado` | Guardar solo facturas, informes y recibos | `GuardarAsync`, `DestinosAsync` | Lo que se estaba generando no se pierde: se avisa |
| `ServicioInformes` | Informes y su CSV para Excel | `GenerarAsync`, `CsvAsync` | `ExcepcionNegocio` |
| `AmasonContext` | Las tablas como objetos | Consultas LINQ y `SaveChangesAsync` | Los errores 45000 de los triggers se devuelven como 400 o 409 |
| `IRepartoRepository` y los demás de la app | Datos de la app de reparto con SQL directo | Los métodos de cada interfaz | La excepción de MySQL |

## Servicios en red (Programación de Servicios y Procesos, RA4)

| Criterio | Dónde está |
|---|---|
| Librerías de protocolos estándar | FluentFTP (FTPS), MailKit (SMTP e IMAP) y `HttpClient` (HTTP) |
| Clientes de esos protocolos | `AlmacenAdjuntos`, `EnviadorSmtp`, `LectorImap`, `ClienteRedsys`, `GeocodificadorNominatim`, `TrazadoCalles` |
| Servicios de red propios | `backend/AmaSon.Api` y `app-dotnet/src/AmaSonApi` |
| Requisitos para varios clientes a la vez | [Más abajo](#varios-clientes-a-la-vez) |
| Comunicación simultánea | Peticiones asíncronas, turnos con `SemaphoreSlim`, conexiones reutilizadas y tareas en segundo plano (`BackgroundService`) |
| Disponibilidad | `GET /salud` |
| Depurado y documentado | `AlmacenTests`, el resto de `AmaSon.Tests` y este documento |

### Por qué estas librerías

- **FluentFTP**: .NET recomienda no usar ya su `FtpWebRequest`. Además reutiliza conexiones y trae FTPS.
- **MailKit**: `SmtpClient` de .NET no lee buzones (IMAP).
- **`HttpClient` con `IHttpClientFactory`**: viene con .NET, reutiliza conexiones y deja poner un tiempo máximo a cada servicio.

### Varios clientes a la vez

El servidor FTP admite un número fijo de conexiones. Con el máximo de 5 que había, de 20 personas subiendo a la vez a 15 les fallaba. Ahora:

1. La API hace como mucho `Ftp:MaximoConexiones` operaciones a la vez (4) y las demás esperan su turno.
2. Las conexiones quedan abiertas para la siguiente: entrar cuesta unos 3 segundos, porque el servidor comprueba la contraseña con un cálculo lento a propósito.
3. Si el servidor está lleno por otro programa, se intenta hasta 4 veces. Si sigue lleno, se contesta 503 con un mensaje.
4. El FTP de docker pasa de 5 a 30 conexiones. Pure-FTPd admite la mitad de conexiones que puertos pasivos, diga lo que diga `FTP_MAX_CLIENTS`.

Medido en local con el FTP antiguo, el de 5 conexiones, y comprobando que cada fichero vuelve igual:

| Prueba | Antes | Ahora |
|---|---|---|
| 20 subidas a la vez | 5 bien y 15 con error 500 | 20 bien |
| 40 subidas a la vez | | 40 bien |

### Disponibilidad

`GET /salud` no pide sesión. Contesta 200 si responden la base de datos y los archivos, y 503 si falla algo, sin dar detalles:

```json
{ "estado": "fallo", "baseDatos": true, "archivos": false }
```
