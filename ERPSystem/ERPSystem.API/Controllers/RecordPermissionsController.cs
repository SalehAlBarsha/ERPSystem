using ERPSystem.Application.Identity.Users.Commands;
using ERPSystem.Application.Identity.Users.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "Settings.Users")]
public class RecordPermissionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public RecordPermissionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{recordType}/{recordId}")]
    public async Task<ActionResult<List<string>>> GetRecordUsers(string recordType, int recordId)
    {
        var result = await _mediator.Send(new GetRecordUsersQuery { RecordType = recordType, RecordId = recordId });
        return Ok(result);
    }

    [HttpPut("{recordType}/{recordId}")]
    public async Task<ActionResult> UpdateRecordUsers(string recordType, int recordId, [FromBody] List<string> userIds)
    {
        var success = await _mediator.Send(new UpdateRecordUsersCommand 
        { 
            RecordType = recordType, 
            RecordId = recordId, 
            UserIds = userIds 
        });

        if (!success)
            return BadRequest("Failed to update record permissions");

        return NoContent();
    }
}
