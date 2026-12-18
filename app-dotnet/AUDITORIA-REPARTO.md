# amaSón · Operación de reparto

16 de diciembre de 2026 · Base de comparación [872d639](https://github.com/alfonso908/amaSon/commit/872d63932427d65c69f8d1993316664004bda1a4) · rama-adri

## 1. Descubrimiento

El repartidor necesita identificar la próxima tarea, llegar al portal correcto y aportar la prueba de entrega. Una misma dirección y CP puede tener varios paquetes y devoluciones. El indicador operativo es la parada, mientras que la prueba corresponde a un único paquete. Se mantiene la asignación dirigida por logística. Introducir aceptar o rechazar exigiría reglas de redistribución, plazos y responsables que hoy faltan.

Se revisaron la solución .NET 10, los lanzadores, los contratos compartidos, las páginas y servicios de reparto, el mapa, el cliente HTTP, los controladores y las consultas críticas. MAUI usa Shell, Mapsui/SkiaSharp, OpenStreetMap y ZXing. La API ASP.NET Core emite JWT de ocho horas, autoriza por rol, consulta MySQL y delega geocodificación, ordenación y trazado en OpenRouteService. El plan se almacena en memoria y la ruta operativa se consulta de nuevo. Administración asigna y vigila, el punto de recogida recibe paquetes y presenta su QR. Esos roles se revisaron como integraciones, sin recorrer sus pantallas.

La interfaz se ejecutó en una copia de Windows con sesión de prueba inyectada y HTTP en bucle local. Los pedidos y coordenadas son ficticios. El cliente entregable sigue usando su configuración normal. La API real se probó aparte con una conexión local deliberadamente inalcanzable. El lanzador iniciar-local.bat usa la conexión configurada y puede acceder a datos reales. Evitarlo para simulaciones.

## 2. Diagnóstico y requisitos funcionales

| Etapa | Antes y evidencia | Resultado o siguiente decisión |
|---|---|---|
| Acceso | Token en SecureStorage, identidad en preferencias. Login podía mostrar excepciones y aceptaba un rol desconocido como repartidor | Validación de sesión, límite de 35 s y bloqueo de reentrada. Inicio, Pedidos y Mapa vuelven al login ante 401 al leer. Falta restauración validada tras cierre |
| Jornada | Inicio cambia planificada a en curso con transacción y bloqueo de vehículo. Sin control explícito de disponibilidad o cierre en la app | Se conserva el inicio. Sin pendientes no equivale a cierre confirmado. Definir liquidación, incidencias abiertas y devolución del vehículo antes de automatizar |
| Asignación y carga | Inicio muestra primera visita pero Mapa podía escoger otra si faltaba geocodificación. No hay manifiesto de carga verificado | Inicio solicita el ID mostrado. Proponer conciliación por QR antes de salida para rutas de alta densidad |
| Pedidos | Recorrido manual de grupos, varias tareas en un portal contadas como varias paradas por la API | Búsqueda por CP, dirección o código, actualización directa y numeración común por dirección literal y CP. Estados finales consultables sin navegación |
| Recogidas | Clave negativa para devolución, diferenciada del depósito de un envío en un punto | Se distingue la recogida al llegar y en paradas mixtas. Sigue sin haber operación de cierre de devolución desde el móvil |
| Geocodificación | El primer separador eliminaba el portal de «Prado, 12» y unificaba la caché con «Prado, 14» | Se conserva un portal numérico separado. Validar portales compuestos, urbanizaciones y calles con números sobre una muestra local anonimizada |
| Conducción | La tarjeta tapaba el vehículo en una ventana pequeña. El origen teórico se dibujaba como posición observada | Vista previa sin vehículo ficticio, área reservada a la cartografía, giro y seguimiento alternables, distancia y tiempo de conducción, dirección completa y señal de aproximación |
| Falta de trazado | Sin clave o sin origen se perdía la tarea | La API mantiene código y dirección. Copiar y Navegar permiten continuar fuera de la app. Sin red no se garantiza que el navegador disponga de mapa |
| Verificación | Al cancelar sin GPS se reutilizaba el destino y aparecía «Has llegado». La misma sustitución podía enviar el portal como evidencia | Separación de origen y destino, ubicación reciente y precisa antes de enviar, simulación avisada en la entrega, guardas de pulsaciones y cámara. Mantener QR + DNI/NIE + firma o QR de punto |
| Fallo de entrega y contacto | Sin canal operativo de incidencias, teléfono verificado ni soporte integrado | Proponer motivo estructurado, hora, reintento y resolución por logística. No marcar entregado por proximidad ni guardar datos sensibles en borradores sin protección |
| Avisos e historial | Consulta de devoluciones cada 30 s, avisos de administración cada 10 s e historial de hasta 50 rutas | Conservar avisos e historial. Falta detectar cambios de dirección o cancelación en navegación sin esperar al recálculo. Pedidos permite actualizar |
| Fin y recuperación | Resumen e historial. El servidor comprueba estado y pertenencia con bloqueo transaccional y contempla reenvíos de entregas ya registradas | Mantener reintento explícito y verificar estado en caso de respuesta perdida. No se ha probado la transacción real |

El vínculo entre dirección y parada sigue siendo textual. La conversión de calle y portal es una heurística. No se fusionan direcciones similares sin una clave fiable. Un código tecleado en vez de escaneado acredita una coincidencia, pero no demuestra por sí solo la posesión del paquete.

## 3. Propuesta de interacción y sistema visual

1. Abrir Inicio, comprobar estado, tipo de tarea y progreso. Comenzar la ruta o continuar con una pulsación. Ver recorrido conserva la relación de paradas ordenadas y los marcadores de entrega y recogida.
2. Para una excepción, abrir Pedidos y buscar el código. Elegir la tarjeta conserva el número original. El filtro no renumera paradas. Las tareas tramitadas son informativas.
3. En Mapa, leer primero la maniobra y después el destino. Alternar entre la posición y el recorrido cuando hay seguimiento. Usar Navegar, o tocar la dirección para copiarla, con el vehículo detenido. Navegar comunica el destino al proveedor elegido por el dispositivo. Copiar lo deja en el portapapeles. El tema del mapa se elige en Mi cuenta.
4. Verificar el paquete y el receptor. Cancelar mantiene la parada. Confirmar exige una ubicación válida y respuesta de la API. Una devolución nunca habilita el flujo de entrega.

La app usa el mismo diseño que la web: fuente Red Hat Display, cabecera verde con las secciones y tarjetas sin sombra. Verde #0F3D2E para texto y maniobras, lima #C8F04B para acción principal y blanco para lectura. Errores #A3341A sobre melocotón suave, estados suaves acompañados por texto. Titulares de 19–32, direcciones de 16–17 y controles de 14. Separaciones de 6–16, tarjetas redondeadas, acciones secundarias de 48 unidades como mínimo y principal de 52 en Mapa. La animación de progreso existente dura 420 ms. Se mantienen los estados de carga y vibración de lectura existentes. Se añadió anuncio accesible al copiar. Pendiente comprobar TalkBack, escalado al 200 %, contraste al sol, reducción de movimiento y tema nocturno completo. La app sigue forzando tema claro.

Vistas modificadas en esta iteración: Login, Inicio, Pedidos, Mapa y Entrega. No se crearon ni eliminaron vistas. El escáner independiente se retiró en la base anterior. La lectura integrada en Entrega permanece. Se proponen panel de incidencia y revisión de cierre únicamente al disponer de estados de servidor.

## 4. Prioridades y requisitos no funcionales

Estimaciones orientativas para una persona en jornadas, sin contar homologación ni despliegue. A significa alto y M medio.

| Clase y estado | Cambio | Repartidor / negocio | Urgencia | Complejidad / esfuerzo | Riesgo y dependencia | Beneficio verificable |
|---|---|---|---|---|---|---|
| Crítica aplicada | Separar GPS, prueba y simulación | A / A | Inmediata | M · 2–3 | Interiores, permisos y antigüedad de lectura | Cancelar no provoca llegada. El portal no sustituye al GPS |
| Crítica aplicada | Proteger errores y sesión, desactivar copia Android | A / A | Inmediata | M · 1–2 | Comprobar reinstalación y diagnóstico en soporte | Sin excepción SQL en respuesta |
| Alta aplicada | Numeración, portal y destino explícito | A / A | Alta | M · 2–3 | Requiere API actualizada, direcciones heterogéneas | Mismo número para tareas en un portal |
| Rápida aplicada | Buscar, actualizar, copiar y abrir navegador | A / M | Alta | Baja · 1–2 | Disponibilidad de aplicaciones externas | Acceso directo desde la parada |
| Alta aplicada | Paneles, contraste, cámara y señal | A / A | Alta | M · 2–3 | Diferencias Android/Windows | Posición fuera del panel |
| Crítica pendiente | Incidencia, cliente ausente y cierre de jornada | A / A | Alta | Alta · 5–10 | Modelo y permisos, responsable de reasignación | Cada intento tiene resolución y trazabilidad |
| Alta pendiente | Sincronización incremental por versión de ruta y sesión recuperable | A / A | Alta | Alta · 4–8 | Caducidad, cambios simultáneos y caché por usuario | Detectar cancelaciones sin recalcular el plan completo |
| Alta pendiente | Modo desconectado con caducidad y conciliación | A / A | Alta | Alta · 8–15 | Cifrado, borrado al salir, deduplicación, cobertura de mapas | Consultar último manifiesto y distinguir envío pendiente de confirmado |
| Evolutiva | Tema nocturno y preferencias de voz y háptica | M / M | Media | M · 3–6 | Estilo cartográfico y QA con accesibilidad | Menos distracción y mejor lectura |
| Evolutiva | Contacto intermediado, instrucciones y segunda visita | A / M | Media | Alta · 5–10 | Datos autorizados y canal de soporte | Resolver más incidencias durante la parada |

No se añade otra prueba fotográfica o PIN sin necesidad operativa. Tampoco se replica información del receptor en una nueva base local. La referencia de [Uber sobre pedidos agrupados](https://help.uber.com/driving-and-delivering/article/batched-order-help?nodeId=6f1933e6-c4d3-450e-be1e-284605188893) respalda distinguir viaje y entregas. [Google Maps sin conexión](https://support.google.com/maps/answer/6291838?hl=es&co=GENIE.Platform%3DAndroid) requiere cobertura del recorrido descargado y limita las alternativas y el tráfico. Abrir un navegador externo no proporciona sincronización offline a amaSón.

## 5. Implementación e inventario técnico

Rutas relativas a app-dotnet. No hay migraciones, cambios de contratos JSON obligatorios ni dependencias nuevas.

| Archivos | Responsabilidad |
|---|---|
| src/AmaSon.Shared/Dtos/RutaRepartoDto.cs | Numeración reutilizable y tolerancia a IDs repetidos en el plan |
| src/AmaSonApi/Controllers/RutasController.cs, Services/OpenRouteServiceCliente.cs | Destino aun sin trazado, numeración y clave de caché por calle y portal |
| src/AmaSonApi/Program.cs | Respuestas 409 y 503 sin texto SQL, registro por código |
| src/AmaSonReparto/Pages/LoginPage.xaml.cs, EntregaPage.xaml.cs | Límites de espera, validación de rol, cámara y firma durante envío |
| Pages/InicioPage.xaml y .xaml.cs | Próxima tarea explícita, resumen mixto, porcentaje, mapa y avisos |
| Pages/PedidosPage.xaml y .xaml.cs | Búsqueda sobre grupos, recarga y protección contra navegación duplicada |
| Pages/MapaPage.xaml y .xaml.cs | Paneles, accesos externos, vista previa, GPS, devolución y simulación |
| Servicios/CalidadGps.cs y Navegacion.cs | Coordenadas y antigüedad, defensa frente a índices de maniobra inválidos |
| Resources/Styles/Colors.xaml y Styles.xaml, Platforms/Android/AndroidManifest.xml | Contraste, acciones de ruta, consulta geo y exclusión de backup Android |
| tests/Reparto/Program.cs y Reparto.csproj | Ejecutor de regresión sin credenciales ni red externa |

El envío de posición ya limitaba la frecuencia a cinco segundos. Se mantiene la detección de desvío tras tres lecturas y un mínimo de 30 s entre recálculos. Se detiene la escucha al abandonar Mapa y al simular. La app considera reciente una lectura de hasta 20 s con tolerancia de reloj de 2 s y acepta precisión positiva de hasta 30 m. Si hace falta, vuelve a solicitarla durante un máximo de 10 s al confirmar. Es una decisión provisional de producto. En interiores o sin permiso se puede bloquear una entrega, también en Windows sin localización. Falta un procedimiento de excepción auditado. La API sigue validando coordenadas y pertenencia, sin poder certificar la antigüedad o procedencia de la lectura de otros clientes.

## 6. Validación

| Prueba | Resultado observado |
|---|---|
| Compilación .NET 10.0.403 Debug | API, Windows y Android con JDK 21.0.10 sin errores ni avisos en la última ejecución. Sin instalación ni publicación |
| Pruebas automáticas | 25 comprobaciones correctas en el ejecutor. Incluye GPS, portal, DNI, firma, portal mixto, origen incompleto, devolución, reasignación, acceso sin identidad, pérdida de proveedor, desvío y llegada |
| Medición local | 500 actualizaciones con una línea de 2.000 puntos tardaron 115 y 137 ms en dos ejecuciones. Solo cálculo en PC, sin red, mapas ni renderizado. No representa batería ni FPS en Android |
| API real aislada | Salud 200. Sin token, ruta actual, historial, trayecto y POST de entrega devolvieron 401. Login ficticio con MySQL local inaccesible devolvió 503 sin dirección ni excepción del conector |
| UI de Windows con respuestas de prueba | Inicio, avisos, recorrido, Pedidos, búsqueda 002, Mapa, verificación manual y cancelación, simulación hasta llegada y salida. Error 503 → Reintentar → 204 sin ruta, historial vacío y 401 → Login |
| Comparación | Antes, cancelar mostraba llegada. Después, se conservan 330 m. Buscar 002 muestra solo la segunda tarea con su número. En la segunda revisión se reservó la altura de los paneles para que la flecha quedara visible durante la demo |

Para repetir desde app-dotnet, usar `rtk dotnet run --project tests/Reparto`. Un fallo de aserción finaliza con error. Para compilar usar `rtk dotnet build src/AmaSonApi` y `rtk dotnet build src/AmaSonReparto -p:EnWindows=true`. Para Android seguir las rutas de SDK y JDK del README sin usar la tarea de instalación. El arnés visual, las capturas y la copia de prueba quedan fuera de Git. Las capturas son de ventanas reales con datos sintéticos, sin equivalencia geográfica garantizada con el callejero.

## 7. Iteración y condiciones previas a producción

- **Verificado en código**. La simulación sigue enviando posiciones identificadas como simuladas a la API, que puede activar vigilancia de desvío. Usarla únicamente con servidor de pruebas. Separar flotas por entorno antes de operar. El manifiesto permite HTTP para desarrollo. Revisar la excepción de tráfico claro en el empaquetado de producción. Revisar también el tratamiento de los parámetros GPS en registros del proxy.
- **Riesgos pendientes**. Sin conectividad no hay cola confirmada ni mapa offline propio. Una pérdida de señal detiene la actualización de posición, pero la última indicación puede quedar visible. Las coordenadas coincidentes pueden ocultar marcadores distintos. La caché y la vigilancia en memoria requieren afinidad o estado compartido para varias réplicas. El acceso a devoluciones carga la ruta completa durante el sondeo. Medir consultas antes de introducir un endpoint incremental.
- **Próxima validación**. En entorno local con MySQL aislado y Android físico, recorrer una jornada con dos cuentas, una devolución y una cancelación a mitad de trayecto. Verificar inicio concurrente, QR equivocado, permiso denegado, ruido GPS, giro, navegación externa, entrega repetida tras timeout, cierre inesperado y sesión caducada. Comparar consumo y memoria durante una ruta larga, modo ahorro, segundo plano, luz exterior, fuentes grandes y lector de pantalla. Medir tiempo hasta primera maniobra, tasa de confirmación, incidencias por parada y solicitudes por hora sin registrar datos personales.
- **Sin verificar**. Inicio de sesión válido real, QR físico, firma con envío, transacciones MySQL, planificación en vivo, ruta completa, notificaciones del sistema, portapapeles y navegación externa en dispositivo. No se validaron todas las combinaciones de pantallas, botones o estados. No se ha desplegado la API. Una app conectada a la versión publicada puede seguir recibiendo el conteo anterior.
