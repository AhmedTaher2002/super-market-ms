using System.Security.Claims;
using Supermarket.Application.Abstractions;

namespace Supermarket.Api.Security;

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public int? UserId => int.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue("sub"), out var id) ? id : null;
    public string? Username => Principal?.FindFirstValue("name");
    public string? Role => Principal?.FindFirstValue("role");
    public IReadOnlyCollection<string> Permissions => Principal?.FindAll("perm").Select(c => c.Value).ToArray() ?? [];
    public bool IsSuperAdmin => Role == "SuperAdmin";
    public bool IsOwner => Role == "Owner";
}
