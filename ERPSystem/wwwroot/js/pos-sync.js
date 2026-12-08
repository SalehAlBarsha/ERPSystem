// إدارة الاتصال بالشبكة والمزامنة التلقائية للفواتير
window.posSync = (function () {
    let _onlineHandler = null;
    let _offlineHandler = null;

    function cleanupConnectionChangeCallback() {
        if (_onlineHandler) {
            window.removeEventListener('online', _onlineHandler);
            _onlineHandler = null;
        }
        if (_offlineHandler) {
            window.removeEventListener('offline', _offlineHandler);
            _offlineHandler = null;
        }
    }

    return {
        // 1. التحقق من حالة الاتصال الحالية
        isOnline: function () {
            return navigator.onLine;
        },

        // 2. تسجيل مستمع لتغيرات حالة الاتصال وتنبيه Blazor دون تسريب مستمعات
        registerConnectionChangeCallback: function (dotNetHelper) {
            cleanupConnectionChangeCallback();

            _onlineHandler = function () {
                console.log("POS Network Status: Online");
                dotNetHelper.invokeMethodAsync('OnConnectionChanged', true).catch(function () { });
            };
            _offlineHandler = function () {
                console.log("POS Network Status: Offline");
                dotNetHelper.invokeMethodAsync('OnConnectionChanged', false).catch(function () { });
            };

            window.addEventListener('online', _onlineHandler);
            window.addEventListener('offline', _offlineHandler);
        },

        cleanupConnectionChangeCallback: cleanupConnectionChangeCallback
    };
})();
