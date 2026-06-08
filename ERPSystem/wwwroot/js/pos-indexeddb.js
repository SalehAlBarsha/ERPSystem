// إدارة قاعدة البيانات المحلية IndexedDB لنقاط البيع (POS)
const DB_NAME = 'ERPSystemPOS';
const DB_VERSION = 2;

window.posIndexedDB = {
    db: null,

    // 1. تهيئة قاعدة البيانات وإنشاء الجداول
    initDb: function () {
        return new Promise((resolve, reject) => {
            const request = indexedDB.open(DB_NAME, DB_VERSION);

            request.onerror = (event) => {
                console.error("IndexedDB error:", event.target.error);
                reject("فشل فتح قاعدة البيانات المحلية.");
            };

            request.onsuccess = (event) => {
                this.db = event.target.result;
                console.log("IndexedDB initialized successfully.");
                resolve(true);
            };

            request.onupgradeneeded = (event) => {
                const db = event.target.result;

                // جدول المنتجات
                if (!db.objectStoreNames.contains('products')) {
                    db.createObjectStore('products', { keyPath: 'id' });
                }

                // جدول العملاء
                if (!db.objectStoreNames.contains('customers')) {
                    db.createObjectStore('customers', { keyPath: 'id' });
                }

                // جدول الفواتير المعلقة (غير المزامنة)
                if (!db.objectStoreNames.contains('orders')) {
                    db.createObjectStore('orders', { keyPath: 'localId' });
                }

                // جدول حالة الجلسة / الوردية
                if (!db.objectStoreNames.contains('session')) {
                    db.createObjectStore('session', { keyPath: 'key' });
                }

                // جدول العملاء الجدد المضافين أوفلاين
                if (!db.objectStoreNames.contains('offline_customers')) {
                    db.createObjectStore('offline_customers', { keyPath: 'localId' });
                }

                // جدول السلال المعلقة
                if (!db.objectStoreNames.contains('suspended_carts')) {
                    db.createObjectStore('suspended_carts', { keyPath: 'localId' });
                }
            };
        });
    },

    // 2. إدارة المنتجات (Products)
    saveProducts: function (products) {
        return this.clearStore('products').then(() => {
            return this.bulkInsert('products', products);
        });
    },

    getProducts: function () {
        return this.getAll('products');
    },

    // 3. إدارة العملاء (Customers)
    saveCustomers: function (customers) {
        return this.clearStore('customers').then(() => {
            return this.bulkInsert('customers', customers);
        });
    },

    getCustomers: function () {
        return this.getAll('customers');
    },

    // 4. إدارة الفواتير المعلقة (Orders)
    saveOfflineOrder: function (order) {
        return this.put('orders', order);
    },

    getOfflineOrders: function () {
        return this.getAll('orders');
    },

    deleteOfflineOrder: function (localId) {
        return this.delete('orders', localId);
    },

    // 4.5. إدارة العملاء أوفلاين المعلقين (Offline Customers)
    saveOfflineCustomer: function (customer) {
        return this.put('offline_customers', customer);
    },

    getOfflineCustomers: function () {
        return this.getAll('offline_customers');
    },

    deleteOfflineCustomer: function (localId) {
        return this.delete('offline_customers', localId);
    },

    // 4.6. إدارة السلال المعلقة (Suspended Carts)
    saveSuspendedCart: function (cart) {
        return this.put('suspended_carts', cart);
    },

    getSuspendedCarts: function () {
        return this.getAll('suspended_carts');
    },

    deleteSuspendedCart: function (localId) {
        return this.delete('suspended_carts', localId);
    },

    // 5. إدارة حالة الجلسة (Session)
    saveSessionState: function (sessionData) {
        return this.put('session', { key: 'active_session', data: sessionData });
    },

    getSessionState: function () {
        return this.get('session', 'active_session').then(res => res ? res.data : null);
    },

    clearSessionState: function () {
        return this.delete('session', 'active_session');
    },

    // 6. تفريغ قاعدة البيانات بالكامل (عند تسجيل الخروج أو المزامنة الكاملة)
    clearAllData: function () {
        return Promise.all([
            this.clearStore('products'),
            this.clearStore('customers'),
            this.clearStore('orders'),
            this.clearStore('session'),
            this.clearStore('offline_customers'),
            this.clearStore('suspended_carts')
        ]);
    },

    // --- دوال مساعدة داخلية (Helpers) ---
    clearStore: function (storeName) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            const transaction = this.db.transaction([storeName], 'readwrite');
            const store = transaction.objectStore(storeName);
            const request = store.clear();
            request.onsuccess = () => resolve(true);
            request.onerror = () => reject(request.error);
        });
    },

    bulkInsert: function (storeName, items) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            if (!items || items.length === 0) return resolve(true);

            const transaction = this.db.transaction([storeName], 'readwrite');
            const store = transaction.objectStore(storeName);

            items.forEach(item => {
                store.put(item);
            });

            transaction.oncomplete = () => resolve(true);
            transaction.onerror = () => reject(transaction.error);
        });
    },

    getAll: function (storeName) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            const transaction = this.db.transaction([storeName], 'readonly');
            const store = transaction.objectStore(storeName);
            const request = store.getAll();
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    },

    get: function (storeName, key) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            const transaction = this.db.transaction([storeName], 'readonly');
            const store = transaction.objectStore(storeName);
            const request = store.get(key);
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
        });
    },

    put: function (storeName, item) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            const transaction = this.db.transaction([storeName], 'readwrite');
            const store = transaction.objectStore(storeName);
            const request = store.put(item);
            request.onsuccess = () => resolve(true);
            request.onerror = () => reject(request.error);
        });
    },

    delete: function (storeName, key) {
        return new Promise((resolve, reject) => {
            if (!this.db) return reject("Database not initialized");
            const transaction = this.db.transaction([storeName], 'readwrite');
            const store = transaction.objectStore(storeName);
            const request = store.delete(key);
            request.onsuccess = () => resolve(true);
            request.onerror = () => reject(request.error);
        });
    }
};
