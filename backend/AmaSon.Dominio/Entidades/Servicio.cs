using System.ComponentModel.DataAnnotations.Schema;
namespace AmaSon.Dominio.Entidades;

[Table("servicio")]
public class Servicio
{
    [Column("id_punto")] public int IdPunto { get; set; }
    [Column("codigo")] public int Codigo { get; set; }
    [Column("nombre")] public string Nombre { get; set; } = "";
}
