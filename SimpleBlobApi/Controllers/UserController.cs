using Fusi.Api.Auth.Controllers;
using Fusi.Api.Auth.Models;
using Fusi.Api.Auth.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace SimpleBlobApi.Controllers;

/// <summary>
/// Users browsing and updates. User data are returned as
/// <see cref="NamedUserView"/> objects, which do not expose sensitive data.
/// </summary>
/// <param name="repository">The repository.</param>
/// <param name="logger">The logger.</param>
[ApiController]
public sealed class UserController(IUserRepository<NamedUser> repository,
    ILogger<UserController> logger) :
    UserControllerBase<NamedUser, NamedUserBindingModel>(repository, logger)
{
}
