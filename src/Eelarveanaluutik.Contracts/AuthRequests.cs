using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class RegisterRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string DisplayName { get; set; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(128)]
    public string Password { get; set; } = string.Empty;
}

public class CreateAccountRequest : RegisterRequest
{
    [Required, RegularExpression("^(Admin|Service)$")]
    public string Role { get; set; } = string.Empty;
}
