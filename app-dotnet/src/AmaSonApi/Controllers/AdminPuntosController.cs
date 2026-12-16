using System.Net.Mail;
using System.Text.RegularExpressions;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

// Puntos de recogida (tiendas y kioscos colaboradores): solo para el administrador.
[ApiController]
[Route("api/admin/puntos")]
[Authorize(Roles = Roles.Administrador)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class AdminPuntosController(
    IPuntoRecogidaRepository puntos, OpenRouteServiceCliente ors, ILogger<AdminPuntosController> logger) : ControllerBase
{
    private const int LongitudMinimaPassword = 8;

    // GET api/admin/puntos
    [HttpGet]
    public Task<IReadOnlyList<PuntoAdminDto>> Listar(CancellationToken cancellationToken) =>
        puntos.ListarAsync(cancellationToken);

    // GET api/admin/puntos/mapa
    // Los puntos aprobados y activos con su posición, para el mapa. Los que no la tienen guardada (por ejemplo, los creados
    // desde la app) se buscan por su dirección; si no se encuentran, no salen.
    [HttpGet("mapa")]
    public async Task<IReadOnlyList<PuntoAdminDto>> Mapa(CancellationToken cancellationToken)
    {
        var resultado = new List<PuntoAdminDto>();
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(10));
        foreach (var punto in (await puntos.ListarAsync(cancellationToken)).Where(punto => punto is { Activo: true, Aprobado: true }))
        {
            if (punto is { Latitud: not null, Longitud: not null })
            {
                resultado.Add(punto);
                continue;
            }
            if (!ors.TieneClave || plazo.IsCancellationRequested)
                continue;

            try
            {
                var lugar = await ors.BuscarEntregaAsync(new EntregaDto(0, null, "", punto.Direccion, punto.CodigoPostal,
                    TipoEntrega.PuntoRecogida), plazo.Token);
                if (lugar is not null)
                    resultado.Add(punto with { Latitud = lugar.Ubicacion.Latitud, Longitud = lugar.Ubicacion.Longitud });
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is HttpRequestException
                or System.Text.Json.JsonException or InvalidDataException or OperationCanceledException)
            {
                logger.LogWarning("No se pudo ubicar el punto {PuntoId} ({TipoError}).", punto.Id, error.GetType().Name);
            }
        }
        return resultado;
    }

    // POST api/admin/puntos   con un JSON: { "nombre", "cif", "direccion", "codigoPostal", "ciudad",
    //                                        "telefono", "horario", "email", "password" }
    [HttpPost]
    public async Task<ActionResult<PuntoAdminDto>> Crear(NuevoPuntoRequest peticion, CancellationToken cancellationToken)
    {
        var punto = new NuevoPuntoRequest
        {
            Nombre = peticion.Nombre.Trim(),
            Cif = peticion.Cif.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", ""),
            Direccion = peticion.Direccion.Trim(),
            CodigoPostal = peticion.CodigoPostal.Trim(),
            Ciudad = peticion.Ciudad.Trim(),
            Telefono = peticion.Telefono.Trim(),
            Horario = peticion.Horario.Trim(),
            Email = peticion.Email.Trim().ToLowerInvariant(),
            Password = ""
        };

        // Los tamaños son los de las columnas de punto_colaborador y usuario
        if (punto.Nombre == "" || punto.Direccion == "" || punto.Ciudad == "")
            return Problem(statusCode: 400, detail: "Escribe el nombre, la dirección y la ciudad del punto.");
        if (punto.Nombre.Length > 100 || punto.Direccion.Length > 255 || punto.Ciudad.Length > 100
            || punto.Horario.Length > 100 || punto.Telefono.Length > 20)
            return Problem(statusCode: 400, detail: "Alguno de los datos es demasiado largo.");
        if (!CifValido().IsMatch(punto.Cif))
            return Problem(statusCode: 400, detail: "Escribe un CIF o NIF válido (9 caracteres, por ejemplo B29123456).");
        if (!CodigoPostalValido().IsMatch(punto.CodigoPostal))
            return Problem(statusCode: 400, detail: "El código postal tiene que tener 5 números.");
        if (!EmailValido(punto.Email))
            return Problem(statusCode: 400, detail: "Escribe un email válido.");
        if (peticion.Password.Length < LongitudMinimaPassword)
            return Problem(statusCode: 400, detail: $"La contraseña debe tener al menos {LongitudMinimaPassword} caracteres.");

        // Nunca se guarda la contraseña, solo su hash BCrypt
        var hash = BCrypt.Net.BCrypt.HashPassword(peticion.Password);
        var nuevo = await puntos.CrearAsync(punto, hash, cancellationToken);
        if (nuevo is null)
            return Problem(statusCode: 409, detail: "Ya existe una cuenta con ese email o un punto con ese CIF.");

        return Created($"api/admin/puntos/{nuevo.Id}", nuevo);
    }

    // Letra o número, 7 números y letra o número: B29123456, 12345678Z, X1234567L
    [GeneratedRegex("^[A-Z0-9][0-9]{7}[A-Z0-9]$")]
    private static partial Regex CifValido();

    [GeneratedRegex("^[0-9]{5}$")]
    private static partial Regex CodigoPostalValido();

    private static bool EmailValido(string email) =>
        email.Length <= 150
        && MailAddress.TryCreate(email, out var direccion)
        && direccion.Address == email
        && direccion.Host.Contains('.');
}
