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

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult> ChangePassword([FromBody] ChangePasswordCommand command)
    {
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (userIdClaim == null)
            return Unauthorized();

        command.UserId = int.Parse(userIdClaim.Value);
        var success = await _mediator.Send(command);

        if (!success)
            return BadRequest("كلمة المرور الحالية غير صحيحة");

        return Ok("تم تغيير كلمة المرور بنجاح");
    }

    [HttpPost("refresh-token")]
    [Authorize]
    public async Task<ActionResult<LoginResponseDto>> RefreshToken()
    {
        var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out int userId))
            return Unauthorized();

        var command = new RefreshTokenCommand { UserId = userId };
        var response = await _mediator.Send(command);

        if (response == null)
            return Unauthorized();

        return Ok(response);
    }
}
