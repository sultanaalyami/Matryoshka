// IndexedDB Module for Offline Queue
// Path: wwwroot/js/indexed-db.js

let db = null;

/**
 * تهيئة IndexedDB
 * @param {string} dbName - اسم قاعدة البيانات
 * @param {string} storeName - اسم Object Store
 */
export function initializeDb(dbName, storeName) {
    return new Promise((resolve, reject) => {
        const request = indexedDB.open(dbName, 1);

        request.onerror = () => {
            console.error('❌ IndexedDB error:', request.error);
            reject(request.error);
        };

        request.onsuccess = () => {
            db = request.result;
            console.log('✅ IndexedDB initialized:', dbName);
            resolve();
        };

        request.onupgradeneeded = (event) => {
            const database = event.target.result;
            
            if (!database.objectStoreNames.contains(storeName)) {
                database.createObjectStore(storeName, { keyPath: 'id' });
                console.log('📦 Object store created:', storeName);
            }
        };
    });
}

/**
 * إضافة عملية إلى Queue
 * @param {string} dbName
 * @param {string} storeName
 * @param {string} id
 * @param {string} operationJson
 */
export function addOperation(dbName, storeName, id, operationJson) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readwrite');
        const store = transaction.objectStore(storeName);
        
        const operation = JSON.parse(operationJson);
        operation.id = id;
        
        const request = store.add(operation);

        request.onsuccess = () => {
            console.log('➕ Operation added:', id);
            resolve();
        };

        request.onerror = () => {
            console.error('❌ Error adding operation:', request.error);
            reject(request.error);
        };
    });
}

/**
 * الحصول على جميع العمليات
 * @param {string} dbName
 * @param {string} storeName
 * @returns {Promise<string>} - JSON array of operations
 */
export function getAllOperations(dbName, storeName) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readonly');
        const store = transaction.objectStore(storeName);
        const request = store.getAll();

        request.onsuccess = () => {
            const operations = request.result;
            console.log('📋 Retrieved operations:', operations.length);
            resolve(JSON.stringify(operations));
        };

        request.onerror = () => {
            console.error('❌ Error getting operations:', request.error);
            reject(request.error);
        };
    });
}

/**
 * تحديث عملية
 * @param {string} dbName
 * @param {string} storeName
 * @param {string} id
 * @param {string} operationJson
 */
export function updateOperation(dbName, storeName, id, operationJson) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readwrite');
        const store = transaction.objectStore(storeName);
        
        const operation = JSON.parse(operationJson);
        operation.id = id;
        
        const request = store.put(operation);

        request.onsuccess = () => {
            console.log('🔄 Operation updated:', id);
            resolve();
        };

        request.onerror = () => {
            console.error('❌ Error updating operation:', request.error);
            reject(request.error);
        };
    });
}

/**
 * حذف عملية
 * @param {string} dbName
 * @param {string} storeName
 * @param {string} id
 */
export function deleteOperation(dbName, storeName, id) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readwrite');
        const store = transaction.objectStore(storeName);
        const request = store.delete(id);

        request.onsuccess = () => {
            console.log('🗑️ Operation deleted:', id);
            resolve();
        };

        request.onerror = () => {
            console.error('❌ Error deleting operation:', request.error);
            reject(request.error);
        };
    });
}

/**
 * مسح جميع العمليات
 * @param {string} dbName
 * @param {string} storeName
 */
export function clearOperations(dbName, storeName) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readwrite');
        const store = transaction.objectStore(storeName);
        const request = store.clear();

        request.onsuccess = () => {
            console.log('🧹 All operations cleared');
            resolve();
        };

        request.onerror = () => {
            console.error('❌ Error clearing operations:', request.error);
            reject(request.error);
        };
    });
}

/**
 * عدد العمليات
 * @param {string} dbName
 * @param {string} storeName
 * @returns {Promise<number>}
 */
export function getOperationsCount(dbName, storeName) {
    return new Promise((resolve, reject) => {
        const transaction = db.transaction([storeName], 'readonly');
        const store = transaction.objectStore(storeName);
        const request = store.count();

        request.onsuccess = () => {
            console.log('🔢 Operations count:', request.result);
            resolve(request.result);
        };

        request.onerror = () => {
            console.error('❌ Error counting operations:', request.error);
            reject(request.error);
        };
    });
}
