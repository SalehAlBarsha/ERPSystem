using ERPSystem.Application.Identity.Auth.Commands;
using ERPSystem.Application.Identity.Auth.DTOs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("AuthPolicy")]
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
        try
        {
            command.IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            var response = await _mediator.Send(command);
            if (response == null)
                return Unauthorized("اسم المستخدم أو كلمة المرور غير صحيحة");

            // Write Refresh Token to secure HttpOnly Cookie
            if (!string.IsNullOrEmpty(response.RefreshToken))
            {
                var cookieOptions = new Microsoft.AspNetCore.Http.CookieOptions
                {
                    HttpOnly = true,
                    Secure = true, // Force secure in production
                    SameSite = Microsoft.AspNetCore.Http.SameSiteMode.None, // Allow cross-site in dev if needed, or Strict
                    Expires = DateTime.UtcNow.AddDays(7)
                };
                Response.Cookies.Append("refreshToken", response.RefreshToken, cookieOptions);
                response.RefreshToken = null; // Hide from client payload
            }

            return Ok(response);
        }
        catch (global::System.Exception ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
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
    [AllowAnonymous] // Allow expired JWT to access refresh endpoint
    public async Task<ActionResult<LoginResponseDto>> RefreshToken()
    {
        if (!Request.Cookies.TryGetValue("refreshToken", out var refreshToken) || string.IsNullOrEmpty(refreshToken))
            return Unauthorized("لا يوجد رمز تجديد صالح");

        var command = new RefreshTokenCommand 
        { 
            Token = refreshToken,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? ""
        };
        
        var response = await _mediator.Send(command);

        if (response == null)
            return Unauthorized("رمز التجديد غير صالح أو منتهي الصلاحية");

        // Write the rotated Refresh Token to Cookie
        if (!string.IsNullOrEmpty(response.RefreshToken))
        {
            var cookieOptions = new Microsoft.AspNetCore.Http.CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = Microsoft.AspNetCore.Http.SameSiteMode.None,
                Expires = DateTime.UtcNow.AddDays(7)
            };
            Response.Cookies.Append("refreshToken", response.RefreshToken, cookieOptions);
            response.RefreshToken = null; // Hide from client payload
        }

        return Ok(response);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<ActionResult> Logout()
    {
        if (Request.Cookies.TryGetValue("refreshToken", out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
        {
            var command = new RevokeTokenCommand { Token = refreshToken };
            await _mediator.Send(command);
        }

        Response.Cookies.Delete("refreshToken", new Microsoft.AspNetCore.Http.CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = Microsoft.AspNetCore.Http.SameSiteMode.None
        });

        return Ok("تم تسجيل الخروج بنجاح");
    }
}
