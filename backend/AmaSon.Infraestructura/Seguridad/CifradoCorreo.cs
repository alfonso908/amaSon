using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace AmaSon.Infraestructura.Seguridad;

/// <summary>Cifra la contraseña de aplicación de Gmail de cada cuenta (cuenta_correo.password_app_cifrada).</summary>
public sealed class CifradoCorreo(IDataProtectionProvider proveedor)
{
    private readonly IDataProtector _protector = proveedor.CreateProtector("cuenta_correo.password_app");

    public byte[] Cifrar(string password) => _protector.Protect(Encoding.UTF8.GetBytes(password));

    public string Descifrar(byte[] cifrada) => Encoding.UTF8.GetString(_protector.Unprotect(cifrada));
}
