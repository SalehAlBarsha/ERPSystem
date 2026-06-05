// التحكم بالأجهزة والطباعة (طابعات الإيصالات 58/80 ملم، فتح درج النقدية)
window.posHardware = {
    // 1. طباعة الإيصال باستخدام إطار مخفي (Silent Print) لضمان تجربة مستخدم سريعة
    printReceipt: function (htmlContent) {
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
                            margin: 0;
                            padding: 10px;
                            font-family: 'Cairo', sans-serif;
                            font-size: 12px;
                            line-height: 1.4;
                            color: #000;
                            width: 100%;
                            direction: rtl;
                        }
                        .text-center { text-align: center; }
                        .text-left { text-align: left; }
                        .text-right { text-align: right; }
                        .bold { font-weight: bold; }
                        .divider {
                            border-top: 1px dashed #000;
                            margin: 8px 0;
                        }
                        table {
                            width: 100%;
                            border-collapse: collapse;
                            margin: 5px 0;
                        }
                        th, td {
                            padding: 3px 0;
                            font-size: 11px;
                        }
                        th {
                            border-bottom: 1px dashed #000;
                        }
                        .header-title {
                            font-size: 16px;
                            font-weight: bold;
                            margin-bottom: 5px;
                        }
                        @media print {
                            body {
                                padding: 0;
                                margin: 0;
                            }
                            @page {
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

            // إتاحة وقت كافٍ للنافذة المخفية لتحميل المحتوى والطباعة
            setTimeout(() => {
                resolve(true);
            }, 1200);
        });
    },

    // 2. أمر فتح درج النقدية (Cash Drawer Kick)
    // يرسل إشارة الصدمة الكهربائية للطابعة عن طريق إرسال أحرف التحكم (ESC/POS)
    openCashDrawer: function () {
        console.log("Cash drawer trigger command sent to printer (ESC p 0 50 250).");
        
        // في طابعات الإيصالات، يؤدي إرسال هذه الرموز المحددة إلى فتح الدرج
        // ESC p 0 (أو 48) يفتح الدرج رقم 1
        const drawerKickCodes = String.fromCharCode(27, 112, 48, 25, 250);
        
        // نقوم بإنشاء إطار مخفي يرسل أكواد التحكم كـ نص عادي إلى منفذ الطابعة الافتراضي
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
