using System.Diagnostics;
using System.Security.Claims;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Controllers;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using AmaSonReparto.Servicios;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

var total = 0;
void Verificar(bool ok, string nombre)
{
    if (!ok) throw new InvalidOperationException(nombre);
    Console.WriteLine($"OK {++total} {nombre}");
}

var ahora = DateTimeOffset.UtcNow;
Verificar(CalidadGps.Fiable(40, -3, 30, ahora.AddSeconds(-20), ahora), "GPS límite");
foreach (var precision in new double?[] { null, 0, -1, 31, double.NaN })
    Verificar(!CalidadGps.Fiable(40, -3, precision, ahora, ahora), $"GPS rechazado ({precision})");
Verificar(!CalidadGps.Reciente(ahora.AddSeconds(-21), ahora), "Lectura caducada");
Verificar(!CalidadGps.Reciente(ahora.AddSeconds(3), ahora), "Reloj adelantado");
Verificar(!CalidadGps.Coordenadas(91, 0) && !CalidadGps.Coordenadas(0, double.NaN), "Coordenadas inválidas");
Verificar(OpenRouteServiceCliente.CalleYPortal("Prado, 12, 3º A") == "Prado 12", "Conservar portal");
Verificar(OpenRouteServiceCliente.CalleYPortal("Prado 12, 3 A") == "Prado 12", "Omitir piso");
Verificar(OpenRouteServiceCliente.CalleYPortal("Prado, 14") != OpenRouteServiceCliente.CalleYPortal("Prado, 12"), "Caché separada");
Verificar(ValidadorDni.Error("12345678Z") == null && ValidadorDni.Error("12345678A") != null, "Control DNI");
Verificar(FirmaCompacta.EsValida(FirmaCompacta.Crear([[(0, 0), (1, 1)]])) && !FirmaCompacta.EsValida("firma:"), "Firma");

const string qr = "3f2c9a10-7b1e-11f0-9c55-0242ac120002";
Verificar(CodigoPaquete.Es($" {qr.ToUpperInvariant()} ", qr, "AMS000000007") && CodigoPaquete.Es("ams000000007", qr, "AMS000000007")
    && !CodigoPaquete.Es("AMS000000008", qr, "AMS000000007") && !CodigoPaquete.Es("", qr, null) && !CodigoPaquete.Es(null, qr, null),
    "Etiqueta por QR o por número");
Verificar(!CodigoPaquete.EsValido(" ") && !CodigoPaquete.EsValido(new string('A', 65)) && CodigoPaquete.EsValido(qr), "Longitud del código");
var lectura = new LecturaQr();
Verificar(lectura.EsNueva("A", ahora) && !lectura.EsNueva("A", ahora.AddSeconds(1.5)) && !lectura.EsNueva("A", ahora.AddSeconds(3))
    && lectura.EsNueva("B", ahora.AddSeconds(3.1)) && lectura.EsNueva("B", ahora.AddSeconds(6)), "Un QR delante de la cámara cuenta una vez");
Verificar(CodigoPaquete.NumeroCompleto("ams 11") == "AMS000000011" && CodigoPaquete.NumeroCompleto("11") == "AMS000000011"
    && CodigoPaquete.NumeroCompleto(qr) is null && CodigoPaquete.Id("11") == 11 && CodigoPaquete.Id("AMS11") is null
    && CodigoPaquete.Id("0") is null, "Buscar el paquete por lo que dicta el repartidor");
Verificar(CodigoPuntoRecogida.De(21) == "AMS-PR-0021" && CodigoPuntoRecogida.Parece(" ams-pr-0021 ")
    && !CodigoPuntoRecogida.Parece(qr) && CodigoPuntoRecogida.Es("ams-pr-0021", "AMS-PR-0021")
    && !CodigoPuntoRecogida.Es("AMS-PR-0070", "AMS-PR-0021") && !CodigoPuntoRecogida.Es("AMS-PR-0021", null),
    "QR del punto de recogida: es el del punto al que va");

var ruta = new RutaRepartoDto(1, new DateOnly(2026, 12, 16), "en_curso", "QA",
    [new(1, 1, "A", "Prado 1", "28014"), new(2, 2, "B", "Prado 1", "28014"),
     new(3, 3, "C", "Prado 1", "28015")])
{
    Devoluciones = [new(4, false, "Prado 1", "28014", TipoEntrega.Cliente, null),
                    new(5, true, "Prado 2", "28014", TipoEntrega.Cliente, null)],
    PermiteConfirmar = true
};
var numeros = RutaRepartoDto.NumerarParadas(ruta.Visitas);
Verificar(numeros.Count == 4 && numeros[1] == numeros[2] && numeros[1] == numeros[-4] && numeros[3] == 2, "Portal mixto y otro CP");
using var cache = new MemoryCache(new MemoryCacheOptions());
using var http = new HttpClient();
var config = new ConfigurationBuilder().Build();
var ors = new OpenRouteServiceCliente(http, config, cache);
var repo = new RutasPrueba(ruta);
var api = new RutasController(repo, new RepartoPrueba(), new PlanificadorRutas(ors, config, cache, NullLogger<PlanificadorRutas>.Instance), ors)
{
    ControllerContext = new() { HttpContext = new DefaultHttpContext() }
};
Verificar((await api.Mia(null, null, 1, default)).Result is UnauthorizedResult, "Sin identidad");
api.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")]));
async Task<int?> Estado(int id, double? lat = null) =>
    ((await api.Mia(lat, null, id, default)).Result as ObjectResult)?.StatusCode;
Verificar(await Estado(1, 40) == 400, "Origen incompleto");
Verificar(await Estado(7) == 404, "Cancelado o ajeno");
var entrega = (await api.Mia(null, null, 2, default)).Value;
Verificar(entrega is { TotalParadas: 2, NumeroParada: 1, CodigoPedido: "B", PermiteConfirmar: true, Aviso: not null }, "Sin proveedor se conserva la tarea");
Verificar((await api.Mia(null, null, -4, default)).Value is { PermiteConfirmar: false, NumeroParada: 1 }, "No entregar devolución");
Verificar(entrega is { PaquetesParada: 2, RecogidasParada: 1 }
    && (await api.Mia(null, null, -4, default)).Value is { PaquetesParada: 2, RecogidasParada: 1 }
    && (await api.Mia(null, null, 3, default)).Value is { PaquetesParada: 1, RecogidasParada: 0 },
    "Resumen de parada mixta por dirección y CP");
repo.Ruta = ruta with { Entregas = [new(8, 8, "D", "Plaza", "28014")] };
Verificar(await Estado(2) == 404 && (await api.Mia(null, null, 8, default)).Value?.CodigoPedido == "D", "Reasignación");
repo.Ruta = ruta with { Entregas = [], Devoluciones = [] };
Verificar((await api.Mia(null, null, null, default)).Value is { Vuelta: true, IdPaquete: null, Aviso: not null }
    && (await api.Mia(null, null, 2, default)).Value is { Vuelta: true }, "Sin paradas: vuelta al almacén");
Verificar(LlegadaRuta.EnDestino(new(40, -3), new(40.0005, -3))
    && !LlegadaRuta.EnDestino(new(40, -3), new(40.002, -3))
    && !LlegadaRuta.EnDestino(null, new(40, -3)), "Cierre con GPS dentro del radio de llegada");
repo.Ruta = ruta with { Estado = "planificada", Entregas = [], Devoluciones = [] };
Verificar((await api.Mia(null, null, null, default)).Value is { Vuelta: false }, "Sin salir no hay vuelta");
var cargaCentral = new EntregaDto(2, null, "QR2", "Almacén central", "28053", Orden: 1)
    { EsCarga = true, Ubicacion = new(40.39, -3.69) };
var cargaVendedor = new EntregaDto(8, null, "QR8", "Almacén del vendedor", "28014", Orden: 2)
    { EsCarga = true, Ubicacion = new(40.42, -3.72) };
repo.Ruta = ruta with { CargasPendientes = [cargaVendedor, cargaCentral] };
Verificar(repo.Ruta.Visitas.Select(v => v.IdPaquete).SequenceEqual([2, 8])
    && (await api.Mia(null, null, null, default)).Value is { EsCarga: true, PermiteCargar: true, PermiteConfirmar: false, PuntoDestino: { Latitud: 40.39 } },
    "Carga los paquetes en sus almacenes antes de navegar a las entregas");
repo.Ruta = ruta with { Entregas = [], Devoluciones = [] };
repo.Salida = new("Base Norte", "Calle Base", 40.48, -3.7, EsBase: true);
Verificar((await api.Mia(null, null, null, default)).Value is { Vuelta: true, VueltaABase: true, PuntoDestino: { Latitud: 40.48 } },
    "El destino de vuelta es la base de la furgoneta");
repo.Ruta = null;
Verificar(await Estado(8) == 404, "Sin ruta");
var nav = new Navegacion(new RutaDto { Puntos = [[40, -3], [40.01, -3]], DuracionSegundos = 180 });
Verificar(!nav.Actualizar(40, -3).HaLlegado, "Salida");
Verificar(!nav.Actualizar(40, -3.1).HayQueRecalcular && !nav.Actualizar(40, -3.1).HayQueRecalcular
    && nav.Actualizar(40, -3.1).HayQueRecalcular, "Tres desvíos");
Verificar(nav.Actualizar(40.01, -3).HaLlegado, "Llegada");
Verificar(Navegacion.NivelZoom(1200, 0) == 15 && Navegacion.NivelZoom(80, 15) == 18
    && Navegacion.NivelZoom(115, 18) == 18 && Navegacion.NivelZoom(150, 18) == 17, "Zoom y margen de giro");
Verificar(ValidadorDni.FiltrarEntrada("a12.345 6789-zEXTRA") == "12345678Z"
    && ValidadorDni.FiltrarEntrada("1234567890") == "12345678", "Filtrado y pegado DNI");
Verificar(!ValidadorDni.EsValido("X1234567L") && !ValidadorDni.EsValido("12345678-Z")
    && ValidadorDni.EsValido("00000000t"), "Formato DNI estricto y ceros iniciales");
Verificar(ValidadorDni.Editar("12345678Z", "129345678Z") == ("12345678Z", 2)
    && ValidadorDni.Editar("12345678Z", "12345678a") == ("12345678A", 9)
    && ValidadorDni.Editar("12345678Z", "12345678Z0") == ("12345678Z", 9)
    && ValidadorDni.Editar("1234", "12a34") == ("1234", 2), "Edición intermedia, letra y límite de DNI");
var demo = new Simulacion();
var inicioDemo = demo.Paso(nav, .1);
demo.Desviar = true;
for (var i = 0; i < 40; i++) demo.Paso(nav, .1);
var fuera = demo.Paso(nav, .1);
Verificar(fuera.FueraDeRuta && !fuera.HaLlegado && nav.DistanciaAlTrazado(fuera.Lat, fuera.Lon) > 200
    && demo.Avance == 6, "Desvío físico sin avanzar por la ruta");
demo.Desviar = false;
for (var i = 0; i < 40; i++) demo.Paso(nav, .1);
var vuelta = demo.Paso(nav, .1);
Verificar(!vuelta.FueraDeRuta && vuelta.Lat == inicioDemo.Lat && vuelta.Lon == inicioDemo.Lon, "Regreso al punto de salida");
var aDemo = new PosicionFurgonetaDto(1, "QA", "SIM", 40, -3, 350, DateTimeOffset.UtcNow) { Simulada = true };
var bDemo = aDemo with { Latitud = 40.002, Rumbo = 10 };
var medio = Simulacion.Interpolar(aDemo, bDemo, .5);
Verificar(Math.Abs(medio.Latitud - 40.001) < .000001 && medio.Rumbo == 0
    && Simulacion.Interpolar(aDemo with { Simulada = false }, bDemo, .5) == bDemo, "Giro corto y separación de GPS");
var gpsMedio = Simulacion.Interpolar(aDemo with { Simulada = false }, bDemo with { Simulada = false }, .5);
Verificar(gpsMedio.Latitud == medio.Latitud && !gpsMedio.Simulada, "Interpolación entre dos posiciones reales");
var lenta = new TaskCompletionSource();
var recibidas = new List<(double Lat, bool Simulada)>();
var envios = new EnvioPosiciones(async (lat, lon, sim, ct) =>
{
    recibidas.Add((lat, sim));
    await lenta.Task;
});
var primero = envios.PublicarAsync(40, -3, false, default);
await envios.PublicarAsync(41, -3, false, default);
await envios.PublicarAsync(42, -3, true, default);
Verificar(recibidas.Count == 1, "Sin envíos simultáneos");
lenta.SetResult();
await primero;
Verificar(recibidas.SequenceEqual([(40d, false), (42d, true)]), "Red lenta conserva solo la última posición y su origen");
await envios.PublicarAsync(43, -3, false, new CancellationToken(true));
Verificar(recibidas.Count == 2, "No se envía tras salir del mapa");
var cruce = new Navegacion(new RutaDto { Puntos = [[40,-3], [40.001,-3], [40.002,-3]] });
Verificar(cruce.Actualizar(40.0015, -3).Tramo == 1, "Corte del trazado en el segundo tramo");
Verificar(Navegacion.Aproximacion(nav.Actualizar(40.009, -3))
    && !Navegacion.Aproximacion(nav.Actualizar(40.009, -3.1))
    && !Navegacion.Aproximacion(nav.Actualizar(40.01, -3)), "Aproximación solo en ruta antes de llegar");
Verificar(Navegacion.Portal("Prado, 12 bis, 3º A") == "12 bis" && Navegacion.Portal("Prado 8A") == "8A"
    && Navegacion.Portal("Prado, 28014") == null && Navegacion.Portal("Prado s/n") == null, "Portal sin CP ni piso");
Verificar(Navegacion.EsNoche(0, 20) && Navegacion.EsNoche(0, 6) && !Navegacion.EsNoche(0, 7)
    && !Navegacion.EsNoche(0, 19) && !Navegacion.EsNoche(1, 21) && Navegacion.EsNoche(2, 12), "Tema automático y manual");
var desvio = nav.Actualizar(40, -3.1) with { HayQueRecalcular = true };
Verificar(!Navegacion.PuedeRecalcular(desvio, true, false, TimeSpan.MaxValue)
    && Navegacion.PuedeRecalcular(desvio, false, false, TimeSpan.MaxValue)
    && !Navegacion.PuedeRecalcular(desvio, false, true, TimeSpan.MaxValue)
    && !Navegacion.PuedeRecalcular(desvio, false, false, TimeSpan.FromSeconds(10)), "Recálculo condicionado por cobertura y simulación");
Verificar(CalidadGps.DesplazamientoPlausible(75, TimeSpan.FromSeconds(1))
    && !CalidadGps.DesplazamientoPlausible(350, TimeSpan.FromSeconds(1))
    && CalidadGps.DesplazamientoPlausible(350, TimeSpan.FromSeconds(10))
    && !CalidadGps.DesplazamientoPlausible(0, TimeSpan.Zero), "Descartar saltos y duplicados GPS");
var larga = new Navegacion(new RutaDto { Puntos = Enumerable.Range(0, 2000).Select(i => new[] { 40 + i * .00001, -3 }).ToList() });
var reloj = Stopwatch.StartNew();
for (var i = 0; i < 500; i++) larga.Actualizar(40 + i * .00001, -3);
Console.WriteLine($"500 lecturas × 2000 puntos en {reloj.ElapsedMilliseconds} ms");

sealed class RutasPrueba(RutaRepartoDto inicial) : IRutaRepartoRepository
{
    public RutaRepartoDto? Ruta { get; set; } = inicial;
    public Task<RutaRepartoDto?> BuscarActualAsync(int id, CancellationToken token) => Task.FromResult(Ruta);
    public Task<IReadOnlyList<ResumenRutaDto>> HistorialAsync(int id, CancellationToken token) => throw new NotSupportedException();
    public Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken token) => throw new NotSupportedException();
    public Task<IReadOnlyList<RutaAsignada>> ListarOtrasAsync(CancellationToken token) => throw new NotSupportedException();
    public Task<IReadOnlyList<RutaAsignada>> ListarDelDiaAsync(DateOnly fecha, CancellationToken token) => throw new NotSupportedException();
    public AlmacenRuta? Salida { get; set; }
    public Task<AlmacenRuta?> BuscarAlmacenAsync(int idRuta, CancellationToken token) => Task.FromResult(Salida);
}

// Solo lo que usa el mapa del repartidor: no hay devoluciones que asignar
sealed class RepartoPrueba : IRepartoRepository
{
    public Task<int> AsignarDevolucionesAsync(int idRepartidor, CancellationToken token) => Task.FromResult(0);
    public Task<string?> ComenzarRutaAsync(int idRepartidor, int idRuta, CancellationToken token) => throw new NotSupportedException();
    public Task<string?> FinalizarRutaAsync(int idRepartidor, int idRuta, bool enDestino, CancellationToken token) => throw new NotSupportedException();
    public Task<(EscaneoDto? Escaneo, string? Error)> EscanearAsync(int idRepartidor, string codigo, CancellationToken token) => throw new NotSupportedException();
    public Task<(EntregaHechaDto? Entrega, string? Error, bool Nueva)> ConfirmarEntregaAsync(int idRepartidor, int idRuta,
        ConfirmarEntregaRequest peticion, CoordenadaDto posicion, CancellationToken token) => throw new NotSupportedException();
    public Task<(string? Error, bool Nueva)> DesviarAPuntoAsync(int idRepartidor, int idRuta, ClienteAusenteRequest peticion,
        CancellationToken token) => throw new NotSupportedException();
    public Task GuardarPosicionAsync(int idRepartidor, double latitud, double longitud, bool simulada, CancellationToken token) =>
        throw new NotSupportedException();
    public Task<IReadOnlyDictionary<int, PosicionRuta>> PosicionesAsync(CancellationToken token) => throw new NotSupportedException();
}
