/**
 * ERP Print Helper
 * Opens a new window with clean HTML for printing - completely isolated from Blazor/MudBlazor.
 */
window.erpPrint = {
    /**
     * Opens a print window with the provided HTML content.
     * @param {string} htmlContent - Full HTML body content to print.
     * @param {string} title - Document title.
     */
    openPrintWindow: function (htmlContent, title) {
        var printWindow = window.open('', '_blank', 'width=800,height=900');
        if (!printWindow) {
            alert('يرجى السماح بالنوافذ المنبثقة لتتمكن من الطباعة');
            return;
        }

        var fullHtml = '<!DOCTYPE html>' +
            '<html lang="ar" dir="rtl">' +
            '<head>' +
            '<meta charset="utf-8"/>' +
            '<title>' + title + '</title>' +
            '<style>' +
            '*, *::before, *::after { box-sizing: border-box; margin: 0; padding: 0; }' +
            '@page { size: A4 portrait; margin: 15mm; }' +
            'html, body {' +
            '  width: 210mm;' +
            '  font-family: "Segoe UI", Tahoma, Geneva, Verdana, sans-serif;' +
            '  font-size: 13px;' +
            '  color: #1a1a1a;' +
            '  direction: rtl;' +
            '  background: #fff;' +
            '  -webkit-print-color-adjust: exact;' +
            '  print-color-adjust: exact;' +
            '}' +
            '.page {' +
            '  width: 100%;' +
            '  max-width: 180mm;' +
            '  margin: 0 auto;' +
            '  padding: 10mm 0;' +
            '}' +
            '.doc-header {' +
            '  text-align: center;' +
            '  border-bottom: 3px double #222;' +
            '  padding-bottom: 12px;' +
            '  margin-bottom: 18px;' +
            '}' +
            '.doc-header h1 {' +
            '  font-size: 22px;' +
            '  font-weight: 800;' +
            '  margin: 0;' +
            '  letter-spacing: 1px;' +
            '}' +
            '.doc-header .subtitle {' +
            '  font-size: 13px;' +
            '  color: #666;' +
            '  margin-top: 2px;' +
            '}' +
            '.info-grid {' +
            '  display: table;' +
            '  width: 100%;' +
            '  border-collapse: collapse;' +
            '  margin-bottom: 12px;' +
            '}' +
            '.info-row {' +
            '  display: table-row;' +
            '}' +
            '.info-cell {' +
            '  display: table-cell;' +
            '  padding: 6px 10px;' +
            '  border: 1px solid #ddd;' +
            '  font-size: 12px;' +
            '  vertical-align: middle;' +
            '}' +
            '.info-cell strong {' +
            '  color: #333;' +
            '}' +
            '.desc-box {' +
            '  padding: 8px 10px;' +
            '  border: 1px solid #ddd;' +
            '  margin-bottom: 14px;' +
            '  font-size: 12px;' +
            '}' +
            'table.data-table {' +
            '  width: 100%;' +
            '  border-collapse: collapse;' +
            '  margin-bottom: 20px;' +
            '  table-layout: fixed;' +
            '}' +
            'table.data-table th,' +
            'table.data-table td {' +
            '  border: 1px solid #999;' +
            '  padding: 6px 8px;' +
            '  text-align: right;' +
            '  font-size: 11px;' +
            '  word-wrap: break-word;' +
            '  overflow-wrap: break-word;' +
            '}' +
            'table.data-table th {' +
            '  background: #f0f0f0;' +
            '  font-weight: 700;' +
            '  font-size: 11px;' +
            '}' +
            'table.data-table .num-col {' +
            '  text-align: left;' +
            '  font-family: "Consolas", "Courier New", monospace;' +
            '}' +
            '.total-row td {' +
            '  font-weight: 800;' +
            '  border-top: 2px solid #333;' +
            '  background: #f7f7f7;' +
            '}' +
            '.signatures {' +
            '  display: table;' +
            '  width: 100%;' +
            '  margin-top: 50px;' +
            '}' +
            '.signatures .sig-cell {' +
            '  display: table-cell;' +
            '  text-align: center;' +
            '  width: 33.33%;' +
            '  padding: 0 10px;' +
            '}' +
            '.sig-line {' +
            '  border-top: 1.5px solid #333;' +
            '  padding-top: 6px;' +
            '  font-weight: 600;' +
            '  font-size: 12px;' +
            '}' +
            '.no-print-area { margin: 10px; padding: 10px; }' +
            '@media print {' +
            '  .no-print-area { display: none !important; }' +
            '  html, body { width: 100%; }' +
            '  .page { max-width: 100%; padding: 0; }' +
            '}' +
            '</style>' +
            '</head>' +
            '<body>' +
            '<div class="no-print-area">' +
            '<button onclick="window.print()" style="padding:8px 24px;font-size:14px;cursor:pointer;background:#4361ee;color:#fff;border:none;border-radius:6px;margin-left:8px;">طباعة</button>' +
            '<button onclick="window.close()" style="padding:8px 24px;font-size:14px;cursor:pointer;background:#eee;color:#333;border:1px solid #ccc;border-radius:6px;">إغلاق</button>' +
            '</div>' +
            '<div class="page">' +
            htmlContent +
            '</div>' +
            '</body>' +
            '</html>';

        printWindow.document.open();
        printWindow.document.write(fullHtml);
        printWindow.document.close();
    }
};
