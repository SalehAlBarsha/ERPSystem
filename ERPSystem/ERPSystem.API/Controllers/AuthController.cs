using ERPSystem.Application.Identity.Auth.Commands;
using ERPSystem.Application.Identity.Auth.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginCommand command)
    {
        var response = await _mediator.Send(command);
        if (response == null)
            return Unauthorized("اسم المستخدم أو كلمة المرور غير صحيحة");

        return Ok(response);
    }
}
