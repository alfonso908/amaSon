using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ContenidoHistorial
{
    public long IdContenidoHistorial { get; set; }

    public int? IdTexto { get; set; }

    public int? IdImagen { get; set; }

    public int? IdIdioma { get; set; }

    public string Campo { get; set; } = null!;

    public string? ValorAnterior { get; set; }

    public string? ValorNuevo { get; set; }

    public int? IdUsuario { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Idioma? IdIdiomaNavigation { get; set; }

    public virtual Imagen? IdImagenNavigation { get; set; }

    public virtual Texto? IdTextoNavigation { get; set; }

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
