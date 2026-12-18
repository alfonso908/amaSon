using System.Globalization;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Oficina;

public sealed record AjusteVista(string Clave, string Valor, string? Descripcion, string? ModificadoPor, DateTime Fecha);

public sealed record TarifaVista(int Id, string TipoEnvio, string Tamano, decimal PesoMaxKg, decimal Precio, bool Activa);

public sealed record Ajustes(List<AjusteVista> Generales, List<TarifaVista> Tarifas);

public sealed record PeticionAjuste(string? Valor);

public sealed record PeticionTarifa(decimal? PesoMaxKg, decimal? Precio, bool? Activa);

/// <summary>
/// Ajustes generales (configuracion) y tarifas. Un valor nuevo tiene que ser del mismo tipo que el que había:
/// número, sí/no, hora o el nombre de un departamento. El simulador se enciende desde el mapa de logística y los destinos
/// de los archivos se eligen en Archivos.
/// </summary>
public sealed class ServicioAjustes(AmasonContext bd)
{
    private static readonly string[] NoEditables = ["simulador_activo"];

    public async Task<Ajustes> LeerAsync(CancellationToken ct = default)
    {
        var generales = await bd.Configuracion.AsNoTracking().Where(c => !NoEditables.Contains(c.Clave) && !c.Clave.StartsWith(ServicioArchivado.Prefijo)).OrderBy(c => c.Clave)
            .Select(c => new AjusteVista(c.Clave, c.Valor, c.Descripcion,
                c.ModificadoPorNavigation == null ? null : c.ModificadoPorNavigation.Nombre, c.FechaModificacion))
            .ToListAsync(ct);
        var tarifas = await bd.Tarifa.AsNoTracking().OrderBy(t => t.TipoEnvio).ThenBy(t => t.PesoMaxKg)
            .Select(t => new TarifaVista(t.IdTarifa, t.TipoEnvio, t.Tamano, t.PesoMaxKg, t.Precio, t.Activa != false))
            .ToListAsync(ct);
        return new Ajustes(generales, tarifas);
    }

    public async Task GuardarAsync(int yo, string clave, PeticionAjuste p, CancellationToken ct = default)
    {
        var c = await bd.Configuracion.FirstOrDefaultAsync(x => x.Clave == clave && !NoEditables.Contains(x.Clave) && !x.Clave.StartsWith(ServicioArchivado.Prefijo), ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese ajuste.");
        var valor = Validaciones.Limpio(p.Valor) ?? throw new ExcepcionNegocio(400, "Escribe el valor.");
        if (valor.Length > 255) throw new ExcepcionNegocio(400, "El valor puede tener como mucho 255 caracteres.");
        valor = await ComprobarAsync(c.Clave, c.Valor, valor, ct);
        c.Valor = valor;
        c.ModificadoPor = yo;
        await bd.SaveChangesAsync(ct);
    }

    public static bool EsNumero(string v) => decimal.TryParse(v, NumberStyles.Number, CultureInfo.InvariantCulture, out _);

    private async Task<string> ComprobarAsync(string clave, string anterior, string valor, CancellationToken ct)
    {
        if (EsNumero(anterior))
        {
            valor = valor.Replace(',', '.');
            if (!decimal.TryParse(valor, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) || n < 0)
                throw new ExcepcionNegocio(400, "Tiene que ser un número igual o mayor que 0.");
            if (!anterior.Contains('.') && n != Math.Floor(n)) throw new ExcepcionNegocio(400, "Tiene que ser un número entero.");
            if (clave.StartsWith("iva_") && n > 100) throw new ExcepcionNegocio(400, "El IVA va de 0 a 100 %.");
            return valor;
        }
        if (anterior is "true" or "false")
            return valor is "true" or "false" ? valor : throw new ExcepcionNegocio(400, "Tiene que ser sí o no.");
        if (TimeOnly.TryParseExact(anterior, "HH:mm", out _))
            return TimeOnly.TryParseExact(valor, "HH:mm", out _) ? valor : throw new ExcepcionNegocio(400, "Escribe la hora como 08:00.");
        if (clave.StartsWith("departamento_") && !await bd.Departamento.AnyAsync(d => d.Nombre == valor, ct))
            throw new ExcepcionNegocio(400, "Escribe el nombre de un departamento que exista.");
        if (clave.StartsWith("email_") && !Validaciones.EsEmail(valor)) throw new ExcepcionNegocio(400, "El correo no es válido.");
        if (clave == "sepa_iban") return Iban.EsValido(valor) ? Iban.Limpio(valor)! : throw new ExcepcionNegocio(400, "Revisa el IBAN: alguna cifra no cuadra.");
        if (clave == "sepa_identificador")
            return ServicioRecibos.EsIdentificador(valor.ToUpperInvariant()) ? valor.ToUpperInvariant() : throw new ExcepcionNegocio(400, "Revisa el identificador de acreedor: empieza por ES y tiene 16 caracteres.");
        if (clave.StartsWith("telefono_")) return Validaciones.TelefonoLimpio(valor)!;
        return valor;
    }

    public async Task GuardarTarifaAsync(int id, PeticionTarifa p, CancellationToken ct = default)
    {
        var t = await bd.Tarifa.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "No existe esa tarifa.");
        if (p.Precio is { } precio)
        {
            if (precio < 0 || precio > 10000) throw new ExcepcionNegocio(400, "El precio no es válido.");
            t.Precio = Math.Round(precio, 2);
        }
        if (p.PesoMaxKg is { } peso)
        {
            if (peso <= 0 || peso > 1000) throw new ExcepcionNegocio(400, "El peso máximo no es válido.");
            t.PesoMaxKg = Math.Round(peso, 2);
        }
        if (p.Activa is { } activa) t.Activa = activa;
        await bd.SaveChangesAsync(ct);
    }
}
