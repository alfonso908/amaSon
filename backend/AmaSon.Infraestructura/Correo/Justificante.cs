using Microsoft.Extensions.Options;

namespace AmaSon.Infraestructura.Correo;

public sealed class Justificante(AlmacenAdjuntos almacen, EnviadorSmtp smtp, IOptions<OpcionesCorreo> opciones)
{
    public const int Maximo = 5 * 1024 * 1024;

    public async Task<string?> GuardarAsync(string? foto, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(foto)) return null;
        if (foto.Length > 4 * ((Maximo + 2) / 3)) throw new FormatException("La foto supera 5 MB.");
        var bytes = Convert.FromBase64String(foto);
        var extension = bytes is [0xff, 0xd8, 0xff, .., 0xff, 0xd9] ? ".jpg"
            : bytes is [137, 80, 78, 71, 13, 10, 26, 10, .., 73, 69, 78, 68, 174, 66, 96, 130] ? ".png" : null;
        if (extension == null || bytes.Length > Maximo) throw new FormatException("Adjunta una foto JPEG o PNG de hasta 5 MB.");
        return await almacen.GuardarAsync(new MemoryStream(bytes), "foto" + extension, ct, "incidencias");
    }

    public static string Identificador(int id, string foto) =>
        $"<incidencia-{id}-{Path.GetFileNameWithoutExtension(foto)}@amason.local>";

    public async Task AvisarAsync(string cuenta, string alias, int id, int paquete, string foto, CancellationToken ct)
    {
        var config = opciones.Value;
        if (string.IsNullOrWhiteSpace(config.PasswordApp)) throw new InvalidOperationException("Falta configurar SMTP.");
        var destino = cuenta.Insert(cuenta.IndexOf('@'), "+" + alias);
        var url = config.UrlWeb.TrimEnd('/') + "/logistica/pruebas-entrega?incidencia=" + id;
        await smtp.EnviarAsync(cuenta, config.PasswordApp.Replace(" ", ""), "amaSón · Reparto",
            new CorreoSaliente($"Entrega fallida · Paquete {paquete}", $"Flota, consulta el justificante con tu sesión en {url}", [destino], MessageId: Identificador(id, foto)), ct: ct);
    }
}
