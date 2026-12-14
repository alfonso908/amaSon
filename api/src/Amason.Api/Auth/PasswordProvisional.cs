namespace Amason.Api.Auth;

// Marca los endpoints que se pueden usar mientras la contraseña sea la provisional
// que puso el admin (yo, logout y cambiar-password). Todos los demás devuelven 403.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class PermitirConPasswordProvisionalAttribute : Attribute;

// Se comprueba en un middleware y no con una política de [Authorize] porque
// [Authorize(Roles = "...")] no aplica la política por defecto: así ningún endpoint se escapa.
public class MiddlewarePasswordProvisional(RequestDelegate siguiente)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        if (ClaimsUsuario.TienePasswordProvisional(contexto.User) &&
            contexto.GetEndpoint()?.Metadata.GetMetadata<PermitirConPasswordProvisionalAttribute>() is null)
        {
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
            await contexto.Response.WriteAsJsonAsync(new
            {
                error = "debe_cambiar_password",
                mensaje = "Tienes que cambiar la contraseña provisional antes de continuar."
            });
            return;
        }

        await siguiente(contexto);
    }
}
