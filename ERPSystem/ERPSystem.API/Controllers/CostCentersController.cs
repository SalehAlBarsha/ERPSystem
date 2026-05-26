   using ERPSystem.Application.Accounting.CostCenters;
using MediatR;
using Microsoft.AspNetCore.Mvc;

using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Microsoft.AspNetCore.Authorization.Authorize]
public class CostCentersController : ControllerBase
{
    private readonly IMediator _mediator;
    public CostCentersController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var result = await _mediator.Send(new GetCostCentersQuery());
        return Ok(result);
    }

    [HttpPost]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "CostCenters.Create")]
    public async Task<IActionResult> Create([FromBody] CreateCostCenterCommand command)
    {
        try { return Ok(new { Id = await _mediator.Send(command) }); }
        catch (Exception ex) { return BadRequest(new { Error = ex.Message, Inner = ex.InnerException?.Message }); }
    }

    [HttpGet("setup")]
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = "Settings.Edit")]
    public async Task<IActionResult> SetupDatabase([FromServices] IERPDbContext context, [FromServices] ERPSystem.Infrastructure.Data.ERPDbContext dbContext, [FromServices] IWebHostEnvironment env)
    {
        if (!env.IsDevelopment())
        {
            return BadRequest(new { Error = "This endpoint is only available in Development environment." });
        }

        try
        {
            dbContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CostCenters')
                BEGIN
                    CREATE TABLE CostCenters (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Code NVARCHAR(MAX) NOT NULL,
                        NameAr NVARCHAR(MAX) NOT NULL,
                        NameEn NVARCHAR(MAX) NOT NULL DEFAULT '',
                        ParentId INT NULL,
                        IsActive BIT NOT NULL DEFAULT 1,
                        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
                        CreatedBy NVARCHAR(MAX) NULL,
                        UpdatedAt DATETIME2 NULL,
                        UpdatedBy NVARCHAR(MAX) NULL,
                        CONSTRAINT FK_CostCenters_Parent FOREIGN KEY (ParentId) REFERENCES CostCenters(Id)
                    )
                END
                ELSE
                BEGIN
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('CostCenters') AND name = 'CreatedBy')
                    BEGIN
                        ALTER TABLE CostCenters ADD CreatedBy NVARCHAR(MAX) NULL
                        ALTER TABLE CostCenters ADD UpdatedBy NVARCHAR(MAX) NULL
                    END
                END
            ");
            dbContext.Database.ExecuteSqlRaw(@"
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('JournalEntryLines') AND name = 'CostCenterId')
                BEGIN
                    ALTER TABLE JournalEntryLines ADD CostCenterId INT NULL
                END
            ");
            return Ok(new { Message = "Tables created successfully!" });
        }
        catch (Exception ex)
        {
            return Ok(new { Error = ex.Message, Inner = ex.InnerException?.Message });
        }
    }
}
