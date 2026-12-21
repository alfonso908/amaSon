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
| f) Bases objeto-relacionales y orientadas a objetos | `HistoricoRutas`, con PostgreSQL | Hecho con una objeto-relacional. No hay ninguna orientada a objetos pura |
| g) Base nativa XML | `HistoricoRemesas`, con BaseX y XQuery | Hecho |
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
- **Docker Compose**: MySQL y el FTP iguales para todos; PostgreSQL y BaseX, para quien los quiera.

### Los componentes

| Componente | Para qué | Operaciones principales | Si algo falla |
|---|---|---|---|
| `AlmacenAdjuntos` | Guardar y leer ficheros | `GuardarAsync`, `LeerAsync`, `MoverAsync`, `BorrarAsync`, `DisponibleAsync` | `AlmacenNoDisponibleException`; la API contesta 503 con un mensaje |
| `ServicioDocumentos` | Archivos por departamento, con permisos y versiones | `ListarAsync`, `SubirAsync`, `NuevaVersionAsync`, `RecuperarVersionAsync`, `RenombrarAsync`, `CompartirAsync` | `ExcepcionNegocio` con su código (400, 403, 404 o 409) |
| `ServicioArchivado` | Guardar solo facturas, informes y recibos | `GuardarAsync`, `DestinosAsync` | Lo que se estaba generando no se pierde: se avisa |
| `ServicioInformes` | Informes y su CSV para Excel | `GenerarAsync`, `CsvAsync` | `ExcepcionNegocio` |
| `AmasonContext` | Las tablas como objetos | Consultas LINQ y `SaveChangesAsync` | Los errores 45000 de los triggers se devuelven como 400 o 409 |
| `HistoricoRutas` | Cómo quedó cada ruta al terminar | `GuardarAsync`, `BuscarAsync` | Al guardar, se apunta en el registro y la ruta termina igual. Al buscar, `HistoricoNoDisponibleException`: la API contesta 503 |
| `HistoricoRemesas` | Los ficheros de recibos para el banco | `GuardarAsync`, `BuscarAsync`, `LeerAsync` | Lo mismo |
| `IRepartoRepository` y los demás de la app | Datos de la app de reparto con SQL directo | Los métodos de cada interfaz | La excepción de MySQL |

### PostgreSQL: rutas terminadas como objetos

Cuando una ruta termina, lo que no se ha entregado pasa a otra, y en MySQL ya no se sabe que estuvo en la primera. `HistoricoRutas` guarda la ruta entera antes de que cambie. El esquema está en `database/rutas_postgres.sql`:

- `punto_ruta` y `parada_ruta` son **tipos propios**. Una parada lleva un punto dentro.
- `ruta_terminada` guarda sus paradas en una **lista de objetos**, sin tabla aparte ni `JOIN`.
- `sin_hacer` es una **función del objeto**: se lee como una columna más.

Npgsql convierte cada tipo en su clase de C# (`MapComposite`). Esto busca las rutas en las que estuvo un paquete:

```sql
SELECT r.id_ruta, r.fecha, r.sin_hacer FROM ruta_terminada r
WHERE EXISTS (SELECT 1 FROM unnest(r.paradas) p WHERE p.numero = 'AMS000000001');
```

No guarda nombres ni direcciones de clientes, solo el número de seguimiento y el código postal. Se ve en Logística, Rutas del día.

### BaseX: los recibos del banco en XML

El fichero para el banco ya es XML (SEPA pain.008). `HistoricoRemesas` lo guarda tal cual, sin pasarlo a tablas, y busca dentro con XQuery por empresa, pedido o cuenta. Lo que se escribe va en variables, nunca dentro de la consulta. Esto suma lo cobrado a cada empresa:

```xquery
for $r in db:get('remesas')//*:DrctDbtTxInf
group by $empresa := string($r/*:Dbtr/*:Nm)
return $empresa || ': ' || sum($r/*:InstdAmt)
```

Se ve en Contabilidad, Pagos. La pantalla enseña empresa, importe y concepto, pero no la cuenta.

### Ventajas e inconvenientes de cada base

| Base | A favor | En contra |
|---|---|---|
| Relacional (MySQL) | Datos sin repetir, con claves ajenas y triggers. Es la principal | Un objeto con listas se reparte en varias tablas |
| Objeto-relacional (PostgreSQL) | El objeto se guarda y se lee entero | Los tipos son propios de PostgreSQL, y dentro de la lista no hay claves ajenas |
| Nativa XML (BaseX) | Guarda el documento original y busca por su estructura | Un lenguaje más (XQuery) y otro servidor que mantener |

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
