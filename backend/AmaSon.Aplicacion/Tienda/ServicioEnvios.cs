using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

/// <param name="Precio">Sin IVA.</param>
public sealed record TarifaEnvio(int Id, string Tipo, string Tamano, decimal PesoMaxKg, decimal Precio);

/// <param name="CosteRecogida">Lo que se suma si pasamos a recogerlo, sin IVA.</param>
/// <param name="Almacen">Dónde se lleva si no se contrata la recogida.</param>
/// <param name="CobroACuenta">Cuándo se cobraría un envío cargado a la cuenta de la empresa. Null si no puede: solo las que tienen cobro acumulado.</param>
public sealed record OpcionesEnvio(
    List<TarifaEnvio> Tarifas, decimal CosteRecogida, decimal IvaPorcentaje, string? Almacen, DateOnly RecogidaDesde, DateOnly RecogidaHasta,
    string Nombre, string? Telefono, List<DireccionCliente> Direcciones, DateOnly? CobroACuenta);

/// <param name="Nombre">Quién lo entrega (origen) o quién lo recibe (destino).</param>
public sealed record ExtremoEnvio(string? Nombre, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal);

/// <param name="Contenido">carta, regalo u otro. Una carta va con las tarifas de carta; lo demás, con las de paquete.</param>
/// <param name="FechaRecogida">Con la franja (manana o tarde), si quiere que pasemos a recogerlo. Sin ellas, lo lleva al almacén.</param>
/// <param name="IdPuntoOrigen">Si lo deja en un punto: la dirección de origen es la del punto y de allí lo recogemos nosotros.</param>
/// <param name="IdPuntoDestino">Si se recoge en un punto en vez de llevarlo a una dirección.</param>
/// <param name="ACuenta">Cargarlo a la cuenta de la empresa en vez de pagarlo ahora con tarjeta.</param>
public sealed record PeticionEnvio(
    string? Contenido, int? IdTarifa, decimal? PesoKg, ExtremoEnvio? Origen, ExtremoEnvio? Destino, string? EmailDestino,
    DateOnly? FechaRecogida, string? FranjaRecogida, bool ACuenta = false, int? IdPuntoOrigen = null, int? IdPuntoDestino = null);

/// <summary>
/// Envíos que contrata un cliente desde la web: cartas, regalos u otros. Es un pedido de tipo "envio" con su paquete y un
/// solo pago. Con tarjeta, queda confirmado al pagarse (no hay stock que revisar) y entra en el reparto. Las empresas con
/// cobro acumulado pueden cargarlo a su cuenta: entra ya, y se cobra en su día de cobro si antes no lo pagan con tarjeta.
/// </summary>
public sealed class ServicioEnvios(AmasonContext bd, ServicioPedidos pedidos)
{
    public const int DiasParaRecoger = 14;
    public static readonly string[] Contenidos = ["carta", "regalo", "otro"];

    /// <summary>A qué hora empieza y acaba cada franja.</summary>
    public static readonly IReadOnlyDictionary<string, (TimeOnly Desde, TimeOnly Hasta)> Franjas = new Dictionary<string, (TimeOnly, TimeOnly)>
    {
        ["manana"] = (new(9, 0), new(14, 0)), ["tarde"] = (new(15, 0), new(20, 0)),
    };

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    public async Task<OpcionesEnvio> OpcionesAsync(int yo, CancellationToken ct = default)
    {
        var cobro = CobroACuenta(await pedidos.ClienteAsync(yo, ct));
        var compra = await pedidos.OpcionesAsync(yo, ct);
        var tarifas = await bd.Tarifa.AsNoTracking().Where(t => t.Activa != false).OrderBy(t => t.TipoEnvio).ThenBy(t => t.PesoMaxKg)
            .Select(t => new TarifaEnvio(t.IdTarifa, t.TipoEnvio, t.Tamano, t.PesoMaxKg, t.Precio)).ToListAsync(ct);
        var almacen = await bd.Almacen.AsNoTracking().Where(a => a.Activo != false).OrderBy(a => a.IdAlmacen)
            .Select(a => a.Direccion + ", " + a.CodigoPostal + " " + a.Ciudad).FirstOrDefaultAsync(ct);
        return new OpcionesEnvio(tarifas, await AjusteAsync("coste_recogida", 0, ct), await AjusteAsync("iva_general", 21, ct), almacen,
            Hoy.AddDays(1), Hoy.AddDays(DiasParaRecoger), compra.Nombre, compra.Telefono, compra.Direcciones, cobro);
    }

    /// <summary>Si quiere que pasemos a recogerlo, con el día y la franja comprobados. Sin ninguno de los dos, lo lleva él.</summary>
    internal static bool HayRecogida(DateOnly? fecha, string? franja)
    {
        if (fecha is null && franja is null) return false;
        if (fecha is not { } dia || dia <= Hoy || dia > Hoy.AddDays(DiasParaRecoger))
            throw new ExcepcionNegocio(400, $"Elige un día de recogida entre mañana y dentro de {DiasParaRecoger} días.");
        if (franja is null || !Franjas.ContainsKey(franja)) throw new ExcepcionNegocio(400, "Elige la franja: por la mañana o por la tarde.");
        return true;
    }

    private static DateOnly? CobroACuenta(Cliente c) =>
        c is { Tipo: "empresa", ModalidadPago: "acumulado", DiaCobro: { } dia } ? Cobros.ProximoDiaCobro(Hoy, dia) : null;

    public async Task<PedidoCreado> CrearAsync(int yo, PeticionEnvio p, CancellationToken ct = default)
    {
        var cliente = await pedidos.ClienteAsync(yo, ct);
        var cobro = p.ACuenta
            ? CobroACuenta(cliente) ?? throw new ExcepcionNegocio(403, "Tu cuenta no tiene cobro acumulado. Paga el envío con tarjeta o pídenos que lo activemos.")
            : (DateOnly?)null;
        if (!Contenidos.Contains(p.Contenido)) throw new ExcepcionNegocio(400, "Elige qué quieres enviar.");
        var tipo = p.Contenido == "carta" ? "carta" : "paquete";
        var tarifa = await bd.Tarifa.AsNoTracking().FirstOrDefaultAsync(t => t.IdTarifa == p.IdTarifa && t.TipoEnvio == tipo && t.Activa != false, ct)
                     ?? throw new ExcepcionNegocio(400, "Elige el tamaño del envío.");
        if (p.PesoKg is not (>= 0.01m) || decimal.Round(p.PesoKg.Value, 2) != p.PesoKg)
            throw new ExcepcionNegocio(400, "Escribe el peso en kg, con dos decimales como mucho.");
        if (p.PesoKg > tarifa.PesoMaxKg)
            throw new ExcepcionNegocio(400, $"Ese tamaño admite hasta {tarifa.PesoMaxKg.ToString("0.##", CultureInfo.GetCultureInfo("es-ES"))} kg. Elige uno mayor.");
        if (p.IdPuntoOrigen is { } mismo && mismo == p.IdPuntoDestino) throw new ExcepcionNegocio(400, "El punto de origen y el de destino tienen que ser distintos.");
        var origen = Comprobar(await EnPuntoAsync(p.Origen, p.IdPuntoOrigen, ct), "de quien lo envía");
        var destino = Comprobar(await EnPuntoAsync(p.Destino, p.IdPuntoDestino, ct), "de quien lo recibe");
        var email = Validaciones.Limpio(p.EmailDestino);
        if (email is not null && !Validaciones.EsEmail(email)) throw new ExcepcionNegocio(400, "El correo de quien lo recibe no es válido.");

        var recoger = HayRecogida(p.FechaRecogida, p.FranjaRecogida);
        if (recoger && p.IdPuntoOrigen is not null) throw new ExcepcionNegocio(400, "Si lo dejas en un punto, no pasamos a recogerlo a tu dirección.");
        // De un punto lo recoge la ruta del día siguiente, sin coste
        var (dia, franja) = p.IdPuntoOrigen is null ? (p.FechaRecogida, p.FranjaRecogida) : (Hoy.AddDays(1), "manana");

        var precio = tarifa.Precio + (recoger ? await AjusteAsync("coste_recogida", 0, ct) : 0);
        var impuestos = Math.Round(precio * await AjusteAsync("iva_general", 21, ct) / 100, 2, MidpointRounding.AwayFromZero);

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct) : null;
        var pedido = new Pedido
        {
            IdCliente = cliente.IdCliente, Tipo = "envio", Fecha = DateTime.Now, Canal = "web",
            Estado = p.ACuenta ? "en_curso" : "pendiente", FormaPago = p.ACuenta ? "fecha_indicada" : "tarjeta",
            Subtotal = 0, CosteEnvio = precio, Impuestos = impuestos, Total = precio + impuestos,
        };
        bd.Pedido.Add(pedido);
        await bd.SaveChangesAsync(ct);
        var diasEntrega = (int)await AjusteAsync("dias_entrega", 3, ct);
        bd.Paquete.Add(new Paquete
        {
            NumeroSeguimiento = await pedidos.NuevoNumeroSeguimientoAsync(ct), CodigoQr = Guid.NewGuid().ToString(),
            CodigoRecogida = RandomNumberGenerator.GetInt32(0, 10000).ToString("D4"),
            IdEmpresa = await EmpresaClienteAsync(cliente.IdCliente, ct),
            IdCliente = cliente.IdCliente, IdPedido = pedido.IdPedido, IdTarifa = tarifa.IdTarifa,
            TipoEntrega = p.IdPuntoDestino is null ? "domicilio" : "punto_recogida", IdPunto = p.IdPuntoDestino, IdPuntoOrigen = p.IdPuntoOrigen,
            Contenido = p.Contenido, PesoKg = p.PesoKg.Value, Estado = "en_preparacion",
            NombreOrigen = origen.Nombre, TelefonoOrigen = origen.Telefono, DireccionOrigen = origen.Calle, CpOrigen = origen.Cp,
            NombreDestinatario = destino.Nombre, TelefonoDestino = destino.Telefono, DireccionDestino = destino.Calle, CpDestino = destino.Cp,
            EmailDestinatario = email, FechaRecogida = dia, FranjaRecogida = franja,
            FechaEstimada = (dia ?? Hoy).ToDateTime(TimeOnly.MinValue).AddDays(diasEntrega),
        });
        var pago = new Pago
        {
            IdPedido = pedido.IdPedido, Importe = pedido.Total, Metodo = p.ACuenta ? "transferencia" : "tarjeta", Estado = "pendiente",
            Fecha = DateTime.Now, FechaPrevista = cobro,
        };
        bd.Pago.Add(pago);
        await bd.SaveChangesAsync(ct);
        if (p.ACuenta)
        {
            await pedidos.AvisarLogisticaAsync(pedido.IdPedido, ct);
            await bd.SaveChangesAsync(ct);
        }
        var formulario = p.ACuenta ? null : await pedidos.IniciarPagoAsync(pago, pedido.IdPedido, ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return new PedidoCreado(pedido.IdPedido, formulario);
    }

    /// <summary>Quién es y la dirección del punto elegido, si lo hay. Nunca se usa la dirección que mande la web para un punto.</summary>
    private async Task<ExtremoEnvio?> EnPuntoAsync(ExtremoEnvio? e, int? idPunto, CancellationToken ct)
    {
        if (idPunto is null) return e;
        var punto = await bd.PuntoColaborador.AsNoTracking().FirstOrDefaultAsync(x => x.IdUsuario == idPunto && x.Estado == "aprobada" && x.Activo != false, ct)
                    ?? throw new ExcepcionNegocio(400, "Ese punto ya no está disponible. Elige otro.");
        return new ExtremoEnvio(e?.Nombre, e?.Telefono, punto.Direccion, punto.Ciudad, punto.CodigoPostal);
    }

    /// <summary>Nombre, teléfono y dirección, ya comprobados. La calle lleva la ciudad, como en el resto de paquetes.</summary>
    private static (string Nombre, string Telefono, string Calle, string Cp) Comprobar(ExtremoEnvio? e, string quien)
    {
        var nombre = ServicioFichas.Texto(e?.Nombre, 150, $"el nombre {quien}", obligatorio: true)!;
        var telefono = Validaciones.TelefonoLimpio(e?.Telefono) ?? throw new ExcepcionNegocio(400, $"Escribe el teléfono {quien}.");
        var direccion = ServicioFichas.Texto(e?.Direccion, 150, $"la dirección {quien}", obligatorio: true)!;
        var ciudad = ServicioFichas.Texto(e?.Ciudad, 100, $"la ciudad {quien}", obligatorio: true)!;
        if (!Validaciones.EsCodigoPostal(e?.CodigoPostal)) throw new ExcepcionNegocio(400, $"El código postal {quien} no es válido: son 5 cifras, por ejemplo 28013.");
        return (nombre, telefono, $"{direccion}, {ciudad}", e!.CodigoPostal!.Trim());
    }

    /// <summary>
    /// De qué empresa cliente de logística es el envío: la colaboradora de quien lo contrata, si es una empresa dada de alta,
    /// para que lo vea en sus paquetes y en sus novedades; si no (un particular), de amaSón.
    /// </summary>
    private async Task<int> EmpresaClienteAsync(int idCliente, CancellationToken ct) =>
        await bd.Empresa.Where(e => e.IdCliente == idCliente && e.Tipo == "colaboradora" && e.Activa != false)
            .Select(e => (int?)e.IdEmpresa).FirstOrDefaultAsync(ct)
        ?? await bd.Empresa.Where(e => e.Tipo == "propia").Select(e => e.IdEmpresa).FirstAsync(ct);

    private async Task<decimal> AjusteAsync(string clave, decimal porDefecto, CancellationToken ct) =>
        decimal.TryParse(await bd.Configuracion.Where(c => c.Clave == clave).Select(c => c.Valor).FirstOrDefaultAsync(ct),
            NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : porDefecto;
}
