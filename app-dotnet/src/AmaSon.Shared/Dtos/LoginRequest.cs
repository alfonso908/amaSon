namespace AmaSon.Shared.Dtos;

// Lo que la app ENVÍA a la API al pulsar "Entrar".
public class LoginRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}
