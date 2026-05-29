using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace ERPSystem.Services;

public static class HttpExtensions
{
    public static async Task<string> GetErrorMessageAsync(this HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return string.Empty;

        string errorMsg = "حدث خطأ غير معروف";
        try
        {
            var err = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
            if (err != null)
            {
                if (err.TryGetValue("Error", out var errVal)) return errVal?.ToString() ?? errorMsg;
                if (err.TryGetValue("error", out var errVal2)) return errVal2?.ToString() ?? errorMsg;
                if (err.TryGetValue("detail", out var detailVal)) return detailVal?.ToString() ?? errorMsg;
                if (err.TryGetValue("title", out var titleVal)) return titleVal?.ToString() ?? errorMsg;
            }
        }
        catch
        {
            try
            {
                var stringErr = await response.Content.ReadAsStringAsync();
                if (!string.IsNullOrEmpty(stringErr))
                    return stringErr;
            }
            catch
            {
                // Ignore and return default
            }
        }

        return errorMsg;
    }
}
