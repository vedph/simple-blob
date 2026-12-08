using Fusi.Api.Auth.Controllers;
using Fusi.Api.Auth.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace SimpleBlobApi.Controllers;

/// <summary>
/// Authentication and authorization. Tokens are issued according to the
/// <c>Jwt</c> configuration section (see <see cref="JwtOptions"/>).
/// </summary>
/// <param name="userManager">The user manager.</param>
/// <param name="roleManager">The role manager.</param>
/// <param name="signInManager">The sign in manager.</param>
/// <param name="configuration">The configuration.</param>
[ApiController]
public sealed class AuthController(UserManager<NamedUser> userManager,
    RoleManager<IdentityRole> roleManager,
    SignInManager<NamedUser> signInManager,
    IConfiguration configuration) :
    AuthControllerBase<NamedUser, IdentityRole>(
        userManager, roleManager, signInManager, configuration)
{
    /// <summary>
    /// Gets the user claims, adding first and last name claims.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <returns>Claims.</returns>
    protected override async Task<IList<Claim>> GetUserClaimsAsync(
        NamedUser user)
    {
        IList<Claim> claims = await base.GetUserClaimsAsync(user);

        if (!string.IsNullOrEmpty(user.FirstName))
            claims.Add(new Claim(ClaimTypes.GivenName, user.FirstName));
        if (!string.IsNullOrEmpty(user.LastName))
            claims.Add(new Claim(ClaimTypes.Surname, user.LastName));

        return claims;
    }
}
