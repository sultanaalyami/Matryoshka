/**
 * VBackend Encryption API - JavaScript Wrapper
 * يوفر واجهة JavaScript للوصول إلى خدمة التشفير في V8
 */

// استيراد VBackend WASM Module
import { dotnet } from './_framework/dotnet.js';

// تهيئة VBackend
const { getAssemblyExports, getConfig } = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

const config = getConfig();
const exports = await getAssemblyExports(config.mainAssemblyName);

console.log('🔐 VBackend Encryption API initialized');

/**
 * تشفير قيمة نصية
 * @param {string} value - القيمة المراد تشفيرها
 * @param {string} layerName - اسم الطبقة
 * @returns {Promise<{success: boolean, value?: string, error?: string}>}
 */
export async function encrypt(value, layerName = 'default') {
    try {
        const resultJson = exports.EncryptionAPI.Encrypt(value, layerName);
        return JSON.parse(resultJson);
    } catch (error) {
        return {
            success: false,
            error: error.message
        };
    }
}

/**
 * فك تشفير قيمة
 * @param {string} encryptedValue - القيمة المشفرة
 * @param {string} layerName - اسم الطبقة
 * @returns {Promise<{success: boolean, value?: string, error?: string}>}
 */
export async function decrypt(encryptedValue, layerName = 'default') {
    try {
        const resultJson = exports.EncryptionAPI.Decrypt(encryptedValue, layerName);
        return JSON.parse(resultJson);
    } catch (error) {
        return {
            success: false,
            error: error.message
        };
    }
}

/**
 * تشفير كائن JSON
 * @param {object} obj - الكائن المراد تشفيره
 * @param {string} layerName - اسم الطبقة
 * @returns {Promise<{success: boolean, value?: string, error?: string}>}
 */
export async function encryptObject(obj, layerName = 'default') {
    try {
        const json = JSON.stringify(obj);
        const resultJson = exports.EncryptionAPI.EncryptJson(json, layerName);
        return JSON.parse(resultJson);
    } catch (error) {
        return {
            success: false,
            error: error.message
        };
    }
}

/**
 * فك تشفير كائن JSON
 * @param {string} encryptedJson - JSON المشفر
 * @param {string} layerName - اسم الطبقة
 * @returns {Promise<{success: boolean, value?: object, error?: string}>}
 */
export async function decryptObject(encryptedJson, layerName = 'default') {
    try {
        const resultJson = exports.EncryptionAPI.DecryptJson(encryptedJson, layerName);
        const result = JSON.parse(resultJson);
        
        if (result.success && result.value) {
            result.value = JSON.parse(result.value);
        }
        
        return result;
    } catch (error) {
        return {
            success: false,
            error: error.message
        };
    }
}

/**
 * الحصول على إحصائيات الأداء
 * @returns {Promise<object>}
 */
export async function getStats() {
    try {
        const statsJson = exports.EncryptionAPI.GetStats();
        return JSON.parse(statsJson);
    } catch (error) {
        return {
            success: false,
            error: error.message
        };
    }
}

/**
 * رسالة ترحيب للاختبار
 * @returns {string}
 */
export function greeting() {
    return exports.EncryptionAPI.Greeting();
}

// تصدير API كاملة
export const VBackendEncryption = {
    encrypt,
    decrypt,
    encryptObject,
    decryptObject,
    getStats,
    greeting
};

// جعل API متاحة عالمياً
if (typeof window !== 'undefined') {
    window.VBackendEncryption = VBackendEncryption;
    console.log('✅ VBackendEncryption available globally');
}
