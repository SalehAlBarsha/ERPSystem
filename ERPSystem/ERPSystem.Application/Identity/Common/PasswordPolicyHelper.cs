using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Identity.Common;

public static class PasswordPolicyHelper
{
    public static async Task ValidatePasswordAsync(IERPDbContext context, string? password, CancellationToken cancellationToken)
    {
        var setting = await context.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "RequirePasswordComplexity", cancellationToken);
        bool requireComplexity = setting?.Value == "true";

        if (requireComplexity)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                throw new Exception("يجب أن تكون كلمة المرور مكونة من 8 خانات على الأقل.");

            bool hasUpper = password.Any(char.IsUpper);
            bool hasLower = password.Any(char.IsLower);
            bool hasDigit = password.Any(char.IsDigit);
            bool hasSpecial = password.Any(c => !char.IsLetterOrDigit(c));

            if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
                throw new Exception("يجب أن تحتوي كلمة المرور على حرف كبير، حرف صغير، رقم، ورمز خاص واحد على الأقل.");
        }
        else
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
                throw new Exception("يجب أن تكون كلمة المرور مكونة من 6 خانات على الأقل.");
        }
    }
}
