using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.System.Settings.Commands;
using ERPSystem.Application.System.Settings.Queries;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SystemSettingsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IERPDbContext _context;
    private readonly IWebHostEnvironment _env;

    private const long MaxLogoBytes = 2 * 1024 * 1024; // 2 MB

    // Public settings safe to expose without authentication
    private static readonly HashSet<string> PublicSettingKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanyNameAr", "CompanyNameEn", "LogoUrl"
    };

    // Runtime operational/UI settings safe for any authenticated user
    private static readonly HashSet<string> RuntimeSettingKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanyNameAr", "CompanyNameEn", "LogoUrl", "TaxNumber", "CRNumber", "EnableTax",
        "DefaultCurrency", "CurrencyFractionDigits", "ReportHeader", "ReportFooter",
        "InventoryCostingMethod", "InventoryAutoPostJournal", "InventoryRequireCostCenter", "InventoryReconciliationScope",
        "HRAbsenceDeductionRate", "HRGracePeriodMinutes", "Dock_Apps_Order"
    };

    public SystemSettingsController(IMediator mediator, IERPDbContext context, IWebHostEnvironment env)
    {
        _mediator = mediator;
        _context = context;
        _env = env;
    }

    /// <summary>
    /// Get all system settings (requires Settings.View permission)
    /// </summary>
    [HttpGet]
    [Authorize(Policy = "Settings.View")]
    public async Task<ActionResult<List<SystemSetting>>> GetAll([FromQuery] string? group = null)
    {
        var settings = await _mediator.Send(new GetSystemSettingsQuery { Group = group });
        return Ok(settings);
    }

    /// <summary>
    /// Get non-sensitive operational & UI settings for any authenticated user (includes per-user dock override).
    /// </summary>
    [HttpGet("runtime")]
    [Authorize]
    public async Task<ActionResult<List<SystemSetting>>> GetRuntime(CancellationToken cancellationToken)
    {
        var settings = await _context.SystemSettings
            .AsNoTracking()
            .Where(s => RuntimeSettingKeys.Contains(s.Key))
            .ToListAsync(cancellationToken);

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (int.TryParse(userIdClaim, out int userId))
        {
            var userDockKey = $"Dock_Apps_Order_User_{userId}";
            var userDock = await _context.SystemSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Key == userDockKey, cancellationToken);

            if (userDock != null && !string.IsNullOrWhiteSpace(userDock.Value))
            {
                var existingDock = settings.FirstOrDefault(s => s.Key == "Dock_Apps_Order");
                if (existingDock != null)
                {
                    existingDock.Value = userDock.Value;
                }
                else
                {
                    settings.Add(new SystemSetting
                    {
                        Key = "Dock_Apps_Order",
                        Value = userDock.Value,
                        Group = "UI"
                    });
                }
            }
        }

        return Ok(settings);
    }

    /// <summary>
    /// Get only public settings (company name, logo) - accessible without authentication for login screen
    /// </summary>
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<ActionResult<List<SystemSetting>>> GetPublic()
    {
        var settings = await _mediator.Send(new GetSystemSettingsQuery { Group = "General" });
        var publicSettings = settings.Where(s => PublicSettingKeys.Contains(s.Key)).ToList();
        return Ok(publicSettings);
    }

    [HttpPut]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult> Update([FromBody] UpdateSystemSettingsCommand command)
    {
        try
        {
            await _mediator.Send(command);
            return NoContent();
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("logo")]
    [Authorize(Policy = "Settings.Edit")]
    [RequestSizeLimit(MaxLogoBytes)]
    public async Task<ActionResult> UploadLogo(IFormFile file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "يرجى اختيار ملف صورة صالح." });

        if (file.Length > MaxLogoBytes)
            return BadRequest(new { message = "حجم الشعار يجب ألا يتجاوز 2 ميجابايت." });

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".webp")
            return BadRequest(new { message = "صيغة الملف غير مدعومة. الصيغ المسموحة: PNG, JPG, JPEG, WEBP." });

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, cancellationToken);
        var bytes = ms.ToArray();

        if (!IsValidImageSignature(bytes, ext))
            return BadRequest(new { message = "محتوى الملف لا يطابق صيغة صورة صالحة." });

        var brandingDir = GetBrandingDirectory();
        Directory.CreateDirectory(brandingDir);

        var fileName = $"company-logo-{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(brandingDir, fileName);
        await System.IO.File.WriteAllBytesAsync(fullPath, bytes, cancellationToken);

        var logoUrl = $"api/SystemSettings/logo/{fileName}";
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "LogoUrl", cancellationToken);
        var previousUrl = setting?.Value;

        if (setting == null)
        {
            _context.SystemSettings.Add(new SystemSetting
            {
                Key = "LogoUrl",
                Value = logoUrl,
                Group = "General",
                Description = "شعار الشركة"
            });
        }
        else
        {
            setting.Value = logoUrl;
            setting.Group = "General";
        }

        await _context.SaveChangesAsync(cancellationToken);
        TryDeleteOldLocalLogo(brandingDir, previousUrl);

        return Ok(new { logoUrl });
    }

    [HttpDelete("logo")]
    [Authorize(Policy = "Settings.Edit")]
    public async Task<ActionResult> DeleteLogo(CancellationToken cancellationToken)
    {
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "LogoUrl", cancellationToken);
        if (setting != null)
        {
            var previousUrl = setting.Value;
            setting.Value = string.Empty;
            await _context.SaveChangesAsync(cancellationToken);
            TryDeleteOldLocalLogo(GetBrandingDirectory(), previousUrl);
        }

        return NoContent();
    }

    [HttpGet("logo/{fileName}")]
    [AllowAnonymous]
    public IActionResult GetLogo(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName || fileName.Contains(".."))
            return BadRequest();

        var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => null
        };

        if (contentType == null)
            return BadRequest();

        var fullPath = Path.Combine(GetBrandingDirectory(), fileName);
        if (!System.IO.File.Exists(fullPath))
            return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return PhysicalFile(fullPath, contentType);
    }

    private string GetBrandingDirectory() => Path.Combine(_env.ContentRootPath, "App_Data", "Branding");

    private static void TryDeleteOldLocalLogo(string brandingDir, string? previousUrl)
    {
        if (string.IsNullOrWhiteSpace(previousUrl)) return;
        const string prefix = "api/SystemSettings/logo/";
        if (!previousUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;

        var oldFileName = previousUrl.Substring(prefix.Length);
        if (Path.GetFileName(oldFileName) != oldFileName) return;

        var oldPath = Path.Combine(brandingDir, oldFileName);
        if (System.IO.File.Exists(oldPath))
        {
            try { System.IO.File.Delete(oldPath); } catch { }
        }
    }

    private static bool IsValidImageSignature(byte[] bytes, string ext)
    {
        if (bytes.Length < 12) return false;

        return ext switch
        {
            ".png" => bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            ".jpg" or ".jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".webp" => bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                       bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50,
            _ => false
        };
    }
}
