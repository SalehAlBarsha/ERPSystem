// التحكم بالأجهزة والطباعة (طابعات الإيصالات 58/80 ملم، WebSerial/WebUSB ESC/POS، فتح درج النقدية)
window.posHardware = {
    serialPort: null,
    usbDevice: null,

    isWebSerialSupported: function () {
        return 'serial' in navigator;
    },

    isWebUsbSupported: function () {
        return 'usb' in navigator;
    },

    connectSerialPrinter: async function (baudRate = 9600) {
        if (!('serial' in navigator)) {
            throw new Error("المتصفح لا يدعم WebSerial. استخدم Chrome أو Edge عبر HTTPS.");
        }
        const port = await navigator.serial.requestPort();
        await port.open({ baudRate: baudRate || 9600 });
        this.serialPort = port;
        return true;
    },

    disconnectSerialPrinter: async function () {
        if (this.serialPort) {
            try { await this.serialPort.close(); } catch (e) { }
            this.serialPort = null;
        }
        return true;
    },

    connectUsbPrinter: async function () {
        if (!('usb' in navigator)) {
            throw new Error("المتصفح لا يدعم WebUSB. استخدم Chrome أو Edge عبر HTTPS.");
        }
        const device = await navigator.usb.requestDevice({ filters: [] });
        await device.open();
        if (device.configuration === null) {
            await device.selectConfiguration(1);
        }
        const iface = device.configuration.interfaces[0];
        await device.claimInterface(iface.interfaceNumber);
        this.usbDevice = device;
        return true;
    },

    sendRawEscPos: async function (bytesArray) {
        const data = new Uint8Array(bytesArray);
        if (this.serialPort && this.serialPort.writable) {
            const writer = this.serialPort.writable.getWriter();
            try {
                await writer.write(data);
                return true;
            } finally {
                writer.releaseLock();
            }
        }
        if (this.usbDevice && this.usbDevice.opened) {
            const iface = this.usbDevice.configuration.interfaces[0];
            const outEndpoint = iface.alternate.endpoints.find(e => e.direction === 'out');
            if (outEndpoint) {
                await this.usbDevice.transferOut(outEndpoint.endpointNumber, data);
                return true;
            }
        }
        return false;
    },

    // 1. طباعة الإيصال باستخدام إطار مخفي (Silent Print) مع دعم عرض الورق الفعلي 58/80 ملم
    printReceipt: function (htmlContent, widthMm = 80) {
        const paperWidth = (widthMm && widthMm > 0) ? widthMm : 80;
        return new Promise((resolve) => {
            let iframe = document.getElementById('pos-print-iframe');
            if (!iframe) {
                iframe = document.createElement('iframe');
                iframe.id = 'pos-print-iframe';
                iframe.style.position = 'absolute';
                iframe.style.width = '0px';
                iframe.style.height = '0px';
                iframe.style.border = 'none';
                iframe.style.left = '-9999px';
                document.body.appendChild(iframe);
            }

            const doc = iframe.contentDocument || iframe.contentWindow.document;
            doc.open();
            doc.write(`
                <!DOCTYPE html>
                <html lang="ar" dir="rtl">
                <head>
                    <meta charset="UTF-8">
                    <title>إيصال نقاط البيع</title>
                    <style>
                        @import url('https://fonts.googleapis.com/css2?family=Cairo:wght@400;700&display=swap');
                        * {
                            box-sizing: border-box;
                        }
                        body {
                            margin: 0 auto;
                            padding: 6px;
                            font-family: 'Cairo', sans-serif;
                            font-size: ${paperWidth <= 58 ? '10px' : '12px'};
                            line-height: 1.4;
                            color: #000;
                            width: ${paperWidth}mm;
                            max-width: ${paperWidth}mm;
                            direction: rtl;
                        }
                        .d-flex { display: flex; }
                        .justify-space-between { justify-content: space-between; }
                        .text-center { text-align: center; }
                        .text-left { text-align: left; }
                        .text-right { text-align: right; }
                        .bold { font-weight: bold; }
                        .divider {
                            border-top: 1px dashed #000;
                            margin: 6px 0;
                        }
                        table {
                            width: 100%;
                            border-collapse: collapse;
                            margin: 5px 0;
                        }
                        th, td {
                            padding: 3px 0;
                            font-size: ${paperWidth <= 58 ? '10px' : '11px'};
                        }
                        th {
                            border-bottom: 1px dashed #000;
                        }
                        .header-title {
                            font-size: ${paperWidth <= 58 ? '13px' : '16px'};
                            font-weight: bold;
                            margin-bottom: 4px;
                        }
                        @media print {
                            body {
                                padding: 2mm;
                                margin: 0;
                                width: ${paperWidth}mm;
                            }
                            @page {
                                size: ${paperWidth}mm auto;
                                margin: 0;
                            }
                        }
                    </style>
                </head>
                <body>
                    ${htmlContent}
                    <script>
                        window.onload = function() {
                            window.focus();
                            window.print();
                        };
                    </script>
                </body>
                </html>
            `);
            doc.close();

            setTimeout(() => {
                resolve(true);
            }, 900);
        });
    },

    // طباعة ESC/POS مباشرة عبر WebSerial/WebUSB إن كانت الطابعة متصلة، وإلا طباعة HTML بالمتصفح
    printEscPosOrHtml: async function (plainTextLines, htmlFallback, widthMm = 80) {
        if ((this.serialPort && this.serialPort.writable) || (this.usbDevice && this.usbDevice.opened)) {
            try {
                const encoder = new TextEncoder();
                const bytes = [];
                // ESC @ (Initialize printer)
                bytes.push(0x1B, 0x40);
                for (const line of plainTextLines) {
                    const encoded = encoder.encode((line || '') + '\n');
                    for (const b of encoded) bytes.push(b);
                }
                // Feed & Partial Cut: ESC d 3, GS V 66 0
                bytes.push(0x1B, 0x64, 0x03, 0x1D, 0x56, 0x42, 0x00);
                const sent = await this.sendRawEscPos(bytes);
                if (sent) return true;
            } catch (err) {
                console.warn("ESC/POS raw print failed, falling back to browser print:", err);
            }
        }
        return await this.printReceipt(htmlFallback, widthMm);
    },

    // 2. أمر فتح درج النقدية (Cash Drawer Kick)
    openCashDrawer: async function () {
        const drawerKickBytes = [27, 112, 48, 25, 250];
        try {
            const sentRaw = await this.sendRawEscPos(drawerKickBytes);
            if (sentRaw) return true;
        } catch (err) {
            console.warn("Raw drawer kick failed:", err);
        }

        console.log("Cash drawer trigger command fallback (ESC p 0 25 250).");
        const drawerKickCodes = String.fromCharCode(27, 112, 48, 25, 250);
        let drawerFrame = document.getElementById('pos-drawer-iframe');
        if (!drawerFrame) {
            drawerFrame = document.createElement('iframe');
            drawerFrame.id = 'pos-drawer-iframe';
            drawerFrame.style.display = 'none';
            document.body.appendChild(drawerFrame);
        }

        const doc = drawerFrame.contentDocument || drawerFrame.contentWindow.document;
        doc.open();
        doc.write(`<html><body><pre>${drawerKickCodes}</pre></body></html>`);
        doc.close();
        return true;
    }
};
