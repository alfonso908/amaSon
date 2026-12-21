namespace AmaSon.Dominio.Entidades;

/// <summary>Lo que ofrece un punto. El código se numera aparte en cada punto: la clave es (IdPunto, Codigo).</summary>
public partial class Servicio
{
    public int IdPunto { get; set; }

    public int Codigo { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public virtual PuntoColaborador IdPuntoNavigation { get; set; } = null!;
}
