namespace Eelarveanaluutik.Api.Security;

public class JwtOptions
{
    public string Issuer { get; set; } = "Eelarveanaluutik.Api";
    public string Audience { get; set; } = "Eelarveanaluutik.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int LifetimeMinutes { get; set; } = 60;
}
