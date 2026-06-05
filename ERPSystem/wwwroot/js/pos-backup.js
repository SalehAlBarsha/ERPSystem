// إدارة عمليات التصدير والاستيراد الاحتياطي للفواتير كـ JSON في حالات الطوارئ
window.posBackup = {
    // 1. تصدير البيانات كملف JSON وتحميله في المتصفح
    exportToJsonFile: function (jsonData, filename) {
        try {
            const blob = new Blob([jsonData], { type: 'application/json;charset=utf-8;' });
            const url = URL.createObjectURL(blob);
            
            const link = document.createElement("a");
            link.href = url;
            link.setAttribute("download", filename || `pos_backup_${new Date().toISOString().slice(0,10)}.json`);
            
            document.body.appendChild(link);
            link.click();
            document.body.removeChild(link);
            URL.revokeObjectURL(url);
            return true;
        } catch (ex) {
            console.error("Backup export error:", ex);
            return false;
        }
    },

    // 2. استيراد ملف JSON احتياطي وقراءة محتوياته وتمريرها لـ Blazor
    importFromJsonFile: function (dotNetHelper) {
        try {
            const fileInput = document.createElement('input');
            fileInput.type = 'file';
            fileInput.accept = '.json';
            
            fileInput.onchange = function (event) {
                const file = event.target.files[0];
                if (!file) return;
                
                const reader = new FileReader();
                reader.onload = function (e) {
                    const contents = e.target.result;
                    // استدعاء ميثود Blazor لمعالجة البيانات المستوردة
                    dotNetHelper.invokeMethodAsync('OnBackupImported', contents);
                };
                reader.readAsText(file, 'UTF-8');
            };
            
            fileInput.click();
            return true;
        } catch (ex) {
            console.error("Backup import error:", ex);
            return false;
        }
    }
};
