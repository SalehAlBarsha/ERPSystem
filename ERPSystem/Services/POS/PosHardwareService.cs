using Microsoft.JSInterop;
using System.Threading.Tasks;

namespace ERPSystem.Services;

public class PosHardwareService
{
    private readonly IJSRuntime _js;
    public PosHardwareService(IJSRuntime js) => _js = js;

    public async Task PrintReceiptAsync(string htmlContent)
    {
        await _js.InvokeVoidAsync("posHardware.printReceipt", htmlContent);
    }

    public async Task OpenCashDrawerAsync()
    {
        await _js.InvokeVoidAsync("posHardware.openCashDrawer");
    }
}
