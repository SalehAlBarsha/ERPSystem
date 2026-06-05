// إدارة الاتصال بالشبكة والمزامنة التلقائية للفواتير
window.posSync = {
    // 1. التحقق من حالة الاتصال الحالية
    isOnline: function () {
        return navigator.onLine;
    },

    // 2. تسجيل مستمع لتغيرات حالة الاتصال وتنبيه Blazor
    registerConnectionChangeCallback: function (dotNetHelper) {
        // تنبيه عند العودة أونلاين
        window.addEventListener('online', () => {
            console.log("POS Network Status: Online");
            dotNetHelper.invokeMethodAsync('OnConnectionChanged', true);
        });

        // تنبيه عند الانقطاع أوفلاين
        window.addEventListener('offline', () => {
            console.log("POS Network Status: Offline");
            dotNetHelper.invokeMethodAsync('OnConnectionChanged', false);
        });
    }
};
