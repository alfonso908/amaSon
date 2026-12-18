using System.Globalization;
using System.Text;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace AmaSon.Aplicacion.Reclamaciones;

public sealed record ClienteEncontrado(int Id, string Nombre, string NifCif, string Email, string? Telefono);

/// <summary>Un pedido o un paquete del cliente sobre el que puede reclamar.</summary>
public sealed record ReferenciaCliente(int? IdPedido, int? IdPaquete, string? NumeroSeguimiento, DateTime? Fecha);

public sealed record DepartamentoOpcion(int Id, string Nombre);

public sealed record PeticionReclamacion(
    int IdCliente, string? Canal, string? Motivo, string? Asunto, string? Descripcion, string? Prioridad,
    int IdDepartamento, int? IdPedido, int? IdPaquete);

public sealed record ReclamacionVista(
    int Id, string Numero, DateTime Fecha, DateOnly? FechaLimite, int IdCliente, string Cliente, string NifCif,
    string Canal, string Motivo, string Asunto, string Descripcion, string Prioridad, string Estado, string Departamento,
    int? IdPedido, string? NumeroSeguimiento, string? RegistradoPor, bool TieneDocumento);

public sealed record DocumentoReclamacion(int Id, byte[] Contenido, string Nombre);

/// <summary>
/// Reclamaciones que llegan por teléfono o por correo. Al registrarlas se guardan unidas al cliente y se genera su
/// documento. La fecha límite, el aviso al departamento y la primera entrada del historial los pone la base de datos.
/// </summary>
public sealed class ServicioReclamaciones(AmasonContext bd, AlmacenAdjuntos almacen)
{
    public const int MaximoLista = 200;
    private const int DescripcionMaxima = 10_000;
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    private static readonly Dictionary<string, string> Canales = new() { ["telefono"] = "Teléfono", ["email"] = "Correo" };

    private static readonly Dictionary<string, string> Motivos = new()
    {
        ["retraso"] = "Retraso", ["paquete_danado"] = "Paquete dañado", ["paquete_perdido"] = "Paquete perdido",
        ["producto_defectuoso"] = "Producto defectuoso", ["producto_equivocado"] = "Producto equivocado",
        ["cobro_incorrecto"] = "Cobro incorrecto", ["atencion_recibida"] = "Atención recibida", ["otro"] = "Otro"
    };

    private static readonly Dictionary<string, string> Prioridades = new()
    {
        ["baja"] = "Baja", ["media"] = "Media", ["alta"] = "Alta", ["urgente"] = "Urgente"
    };

    public Task<List<DepartamentoOpcion>> DepartamentosAsync(CancellationToken ct = default) =>
        bd.Departamento.AsNoTracking().OrderBy(d => d.Nombre).Select(d => new DepartamentoOpcion(d.IdDepartamento, d.Nombre)).ToListAsync(ct);

    /// <summary>Busca por nombre, DNI o CIF, correo o teléfono, que es lo que da quien llama o escribe.</summary>
    public async Task<List<ClienteEncontrado>> BuscarClientesAsync(string? texto, CancellationToken ct = default)
    {
        var t = Validaciones.Limpio(texto);
        if (t is null || t.Length < 3) return [];
        return await bd.Cliente.AsNoTracking()
            .Where(c => c.Nombre.Contains(t) || c.NifCif.Contains(t) || c.Email.Contains(t) || (c.Telefono != null && c.Telefono.Contains(t)))
            .OrderBy(c => c.Nombre).Take(10)
            .Select(c => new ClienteEncontrado(c.IdCliente, c.Nombre, c.NifCif, c.Email, c.Telefono))
            .ToListAsync(ct);
    }

    /// <summary>Los pedidos del cliente y sus paquetes (los de sus pedidos, los que envía y los de su empresa).</summary>
    public async Task<List<ReferenciaCliente>> ReferenciasAsync(int idCliente, CancellationToken ct = default)
    {
        var pedidos = await bd.Pedido.AsNoTracking().Where(p => p.IdCliente == idCliente).OrderByDescending(p => p.IdPedido)
            .Select(p => new ReferenciaCliente(p.IdPedido, null, null, p.Fecha)).ToListAsync(ct);
        var paquetes = await bd.Paquete.AsNoTracking()
            .Where(p => p.IdCliente == idCliente || p.IdEmpresaNavigation.IdCliente == idCliente
                || (p.IdPedidoNavigation != null && p.IdPedidoNavigation.IdCliente == idCliente))
            .OrderByDescending(p => p.IdPaquete)
            .Select(p => new
            {
                // El pedido solo si es de este cliente: la base de datos no deja unir la reclamación a uno ajeno
                IdPedido = p.IdPedidoNavigation != null && p.IdPedidoNavigation.IdCliente == idCliente ? p.IdPedido : null,
                p.IdPaquete, p.NumeroSeguimiento
            }).ToListAsync(ct);
        return [.. pedidos, .. paquetes.Select(p => new ReferenciaCliente(p.IdPedido, p.IdPaquete, p.NumeroSeguimiento, null))];
    }

    /// <summary>Las más recientes primero, como mucho <see cref="MaximoLista"/>.</summary>
    public async Task<List<ReclamacionVista>> ListarAsync(string? buscar, CancellationToken ct = default)
    {
        var q = bd.Reclamacion.AsNoTracking();
        if (Validaciones.Limpio(buscar) is { } t)
            q = q.Where(r => r.Numero.Contains(t) || r.Asunto.Contains(t) || r.IdClienteNavigation.Nombre.Contains(t) || r.IdClienteNavigation.NifCif.Contains(t));
        return await Vistas(q.OrderByDescending(r => r.IdReclamacion).Take(MaximoLista)).ToListAsync(ct);
    }

    public async Task<ReclamacionVista> RegistrarAsync(PeticionReclamacion p, int yo, CancellationToken ct = default)
    {
        var canal = Opcion(p.Canal, Canales, "por dónde ha llegado la reclamación");
        var motivo = Opcion(p.Motivo, Motivos, "el motivo");
        var prioridad = Opcion(p.Prioridad, Prioridades, "la prioridad");
        var asunto = Obligatorio(p.Asunto, "el asunto", 200);
        var descripcion = Obligatorio(p.Descripcion, "la descripción", DescripcionMaxima);

        var empleado = await bd.Empleado.AsNoTracking().Include(e => e.IdUsuarioNavigation).FirstOrDefaultAsync(e => e.IdUsuario == yo, ct)
            ?? throw new ExcepcionNegocio(403, "Solo los trabajadores registran reclamaciones.");
        var cliente = await bd.Cliente.AsNoTracking().FirstOrDefaultAsync(c => c.IdCliente == p.IdCliente, ct)
            ?? throw new ExcepcionNegocio(400, "Elige el cliente que reclama.");
        var departamento = await bd.Departamento.AsNoTracking().FirstOrDefaultAsync(d => d.IdDepartamento == p.IdDepartamento, ct)
            ?? throw new ExcepcionNegocio(400, "Elige el departamento que tiene que resolverla.");

        ReferenciaCliente? referencia = null;
        if (p.IdPedido is not null || p.IdPaquete is not null)
            referencia = (await ReferenciasAsync(p.IdCliente, ct)).FirstOrDefault(r => r.IdPaquete == p.IdPaquete && r.IdPedido == p.IdPedido)
                ?? throw new ExcepcionNegocio(409, "Ese pedido o paquete no es del cliente que reclama.");

        var carpeta = Oficina.ServicioDocumentos.Ruta(p.IdDepartamento, (await Oficina.ServicioArchivado.DestinoAsync(bd, "reclamacion", ct)).Carpeta);
        var ahora = DateTime.Now;
        for (var intento = 1; ; intento++)
        {
            var numero = await SiguienteNumeroAsync(ahora.Year, ct);
            var reclamacion = new Reclamacion
            {
                Numero = numero, IdCliente = p.IdCliente, IdPedido = p.IdPedido, IdPaquete = p.IdPaquete, Canal = canal, Motivo = motivo,
                Asunto = asunto, Descripcion = descripcion, Prioridad = prioridad, Estado = "abierta",
                IdDepartamento = p.IdDepartamento, Fecha = ahora, RegistradoPor = yo
            };
            var texto = Documento(reclamacion, cliente, departamento.Nombre, referencia?.NumeroSeguimiento, NombreDe(empleado.IdUsuarioNavigation));
            using var contenido = new MemoryStream([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(texto)]);
            var ruta = await almacen.GuardarAsync(contenido, "reclamacion.txt", ct, carpeta);
            var nombre = $"Reclamación {numero} - {cliente.Nombre}";
            reclamacion.IdDocumentoNavigation = new Documento
            {
                Nombre = nombre.Length > 150 ? nombre[..150] : nombre, Tipo = "reclamacion", RutaFichero = ruta,
                IdDepartamento = p.IdDepartamento, SubidoPor = yo, FechaSubida = ahora, Version = 1
            };
            bd.Reclamacion.Add(reclamacion);
            try
            {
                await bd.SaveChangesAsync(ct);
                return await Vistas(bd.Reclamacion.AsNoTracking().Where(r => r.IdReclamacion == reclamacion.IdReclamacion)).SingleAsync(ct);
            }
            catch (Exception ex)
            {
                if (reclamacion.IdReclamacion > 0 && bd.Entry(reclamacion).State == EntityState.Unchanged) throw;   // ya está guardada
                await almacen.BorrarAsync(ruta, CancellationToken.None);
                bd.ChangeTracker.Clear();
                // Dos personas a la vez han cogido el mismo número: se prueba con el siguiente
                if (intento < 3 && ex is DbUpdateException { InnerException: MySqlException { Number: 1062 } }) continue;
                throw;
            }
        }
    }

    public async Task<DocumentoReclamacion> DocumentoAsync(int id, CancellationToken ct = default)
    {
        var r = await bd.Reclamacion.AsNoTracking().Include(x => x.IdDocumentoNavigation).FirstOrDefaultAsync(x => x.IdReclamacion == id, ct)
            ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa reclamación.");
        if (r.IdDocumentoNavigation is not { Eliminado: false } d)
            throw new ExcepcionNegocio(404, "Esa reclamación no tiene documento.");
        var contenido = await almacen.LeerAsync(d.RutaFichero, ct)
            ?? throw new ExcepcionNegocio(404, "El fichero del documento no está en este servidor.");
        return new DocumentoReclamacion(d.IdDocumento, contenido, $"{r.Numero}{Path.GetExtension(d.RutaFichero)}");
    }

    public static string Documento(Reclamacion r, Cliente c, string departamento, string? seguimiento, string registradoPor)
    {
        var lineas = new List<string>
        {
            "amaSón · RECLAMACIÓN", "",
            $"Número: {r.Numero}",
            $"Fecha: {r.Fecha.ToString("dd/MM/yyyy HH:mm", Espanol)}",
            $"Recibida por: {Canales[r.Canal]}",
            $"Registrada por: {registradoPor}",
            $"Departamento: {departamento}",
            $"Prioridad: {Prioridades[r.Prioridad]}", "",
            "CLIENTE",
            $"Nombre: {c.Nombre}",
            $"{(c.Tipo == "empresa" ? "CIF" : "DNI o NIE")}: {c.NifCif}",
            $"Correo: {c.Email}",
            $"Teléfono: {c.Telefono ?? "No consta"}", "",
            "RECLAMACIÓN",
            $"Motivo: {Motivos[r.Motivo]}"
        };
        if (r.IdPedido is not null) lineas.Add($"Pedido: {r.IdPedido}");
        if (seguimiento is not null) lineas.Add($"Paquete: {seguimiento}");
        lineas.AddRange([$"Asunto: {r.Asunto}", "", r.Descripcion, ""]);
        return string.Join("\r\n", lineas);
    }

    /// <summary>REC-2026-0001, REC-2026-0002… La cuenta empieza de nuevo cada año.</summary>
    private async Task<string> SiguienteNumeroAsync(int ano, CancellationToken ct)
    {
        var prefijo = $"REC-{ano}-";
        var usados = await bd.Reclamacion.Where(r => r.Numero.StartsWith(prefijo)).Select(r => r.Numero).ToListAsync(ct);
        var ultimo = usados.Select(n => int.TryParse(n[prefijo.Length..], out var v) ? v : 0).DefaultIfEmpty(0).Max();
        return $"{prefijo}{ultimo + 1:D4}";
    }

    private static IQueryable<ReclamacionVista> Vistas(IQueryable<Reclamacion> q) => q.Select(r => new ReclamacionVista(
        r.IdReclamacion, r.Numero, r.Fecha, r.FechaLimite, r.IdCliente, r.IdClienteNavigation.Nombre, r.IdClienteNavigation.NifCif,
        r.Canal, r.Motivo, r.Asunto, r.Descripcion, r.Prioridad, r.Estado, r.IdDepartamentoNavigation.Nombre,
        r.IdPedido, r.IdPaqueteNavigation != null ? r.IdPaqueteNavigation.NumeroSeguimiento : null,
        r.RegistradoPorNavigation != null
            ? r.RegistradoPorNavigation.IdUsuarioNavigation.Nombre + " " + (r.RegistradoPorNavigation.IdUsuarioNavigation.Apellidos ?? "")
            : null,
        r.IdDocumentoNavigation != null && !r.IdDocumentoNavigation.Eliminado));

    private static string NombreDe(Usuario u) => $"{u.Nombre} {u.Apellidos}".Trim();

    private static string Opcion(string? valor, Dictionary<string, string> validas, string que) =>
        valor is not null && validas.ContainsKey(valor) ? valor : throw new ExcepcionNegocio(400, $"Elige {que}.");

    private static string Obligatorio(string? valor, string que, int maximo)
    {
        var v = Validaciones.Limpio(valor) ?? throw new ExcepcionNegocio(400, $"Falta {que}.");
        return v.Length <= maximo ? v : throw new ExcepcionNegocio(400, $"{char.ToUpper(que[0])}{que[1..]} no puede tener más de {maximo} caracteres.");
    }
}
