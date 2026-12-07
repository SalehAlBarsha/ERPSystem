using Microsoft.JSInterop;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ERPSystem.Services;

public class PosHardwareService
{
    private readonly IJSRuntime _js;
    public PosHardwareService(IJSRuntime js) => _js = js;

    public async Task<bool> IsWebSerialSupportedAsync() =>
        await _js.InvokeAsync<bool>("posHardware.isWebSerialSupported");

    public async Task<bool> IsWebUsbSupportedAsync() =>
        await _js.InvokeAsync<bool>("posHardware.isWebUsbSupported");

    public async Task<bool> ConnectSerialPrinterAsync(int baudRate = 9600) =>
        await _js.InvokeAsync<bool>("posHardware.connectSerialPrinter", baudRate);

    public async Task<bool> ConnectUsbPrinterAsync() =>
        await _js.InvokeAsync<bool>("posHardware.connectUsbPrinter");

    public async Task PrintReceiptAsync(string htmlContent, int widthMm = 80)
    {
        await _js.InvokeVoidAsync("posHardware.printReceipt", htmlContent, widthMm);
    }

    public async Task PrintEscPosOrHtmlAsync(IEnumerable<string> plainTextLines, string htmlFallback, int widthMm = 80)
    {
        await _js.InvokeVoidAsync("posHardware.printEscPosOrHtml", plainTextLines, htmlFallback, widthMm);
    }

    public async Task OpenCashDrawerAsync()
    {
        await _js.InvokeVoidAsync("posHardware.openCashDrawer");
    }
}
