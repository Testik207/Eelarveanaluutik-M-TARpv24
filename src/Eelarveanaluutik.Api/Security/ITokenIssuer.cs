using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Security;

public interface ITokenIssuer
{
    AuthResponse Create(AppUser user);
}
