using ERPSystem.Application.HR.AttendancePolicies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers.HR;

[Route("api/[controller]")]
[ApiController]
[Authorize(Policy = "Attendance.View")]
public class AttendancePolicyController : ControllerBase
{
    private readonly IMediator _mediator;

    public AttendancePolicyController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _mediator.Send(new GetAttendancePoliciesQuery());
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = "Attendance.Edit")]
    public async Task<IActionResult> Create(CreateAttendancePolicyCommand command)
    {
        var id = await _mediator.Send(command);
        return Ok(new { Id = id });
    }
}
