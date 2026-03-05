"use strict";
/**
 * @matryoshka/node — Cross-platform database encryption SDK
 *
 * Wire-compatible with .NET EntityCrypt.EFCore Matryoshka library.
 * Data encrypted by .NET can be decrypted by Node.js and vice versa.
 *
 * @example
 * ```ts
 * import { Matryoshka } from "@matryoshka/node";
 *
 * const m = new Matryoshka("my-secret-key");
 *
 * // Encrypt/decrypt values
 * const encrypted = m.encrypt("sensitive data");
 * const plain = m.decrypt(encrypted);
 *
 * // Deterministic encryption (for indexed/searchable fields)
 * const indexed = m.encryptDeterministic("searchable");
 *
 * // Resolve encrypted table/column names
 * const table = m.encryptTableName("Users");
 * const column = m.encryptColumnName("Email", "Users");
 *
 * // Direct database query with encrypted schema
 * const sql = `SELECT ${column} FROM ${table} WHERE ...`;
 * ```
 */
Object.defineProperty(exports, "__esModule", { value: true });
exports.Matryoshka = exports.isEncryptedValue = void 0;
const value_cryptor_js_1 = require("./value-cryptor.js");
const schema_encryptor_js_1 = require("./schema-encryptor.js");
var value_cryptor_js_2 = require("./value-cryptor.js");
Object.defineProperty(exports, "isEncryptedValue", { enumerable: true, get: function () { return value_cryptor_js_2.isEncryptedValue; } });
class Matryoshka {
    masterKey;
    encType;
    pqcSharedSecret;
    constructor(masterKey, options) {
        if (!masterKey)
            throw new Error("Master key is required.");
        this.masterKey = masterKey;
        this.encType = options?.encryptionType ?? 0 /* EncryptionType.AES256 */;
        this.pqcSharedSecret = options?.pqcSharedSecret;
    }
    // ── Value encryption ─────────────────────────────
    /** Randomized encryption (each call → different output). */
    encrypt(plainText) {
        return (0, value_cryptor_js_1.encrypt)(plainText, this.masterKey, this.encType, this.pqcSharedSecret);
    }
    /** Deterministic encryption (same input → same output — for indexed fields). */
    encryptDeterministic(plainText) {
        return (0, value_cryptor_js_1.encryptDeterministic)(plainText, this.masterKey, this.encType, this.pqcSharedSecret);
    }
    /** Decrypt a Matryoshka value (auto-detects encryption level). */
    decrypt(cipherText) {
        return (0, value_cryptor_js_1.decrypt)(cipherText, this.masterKey, this.pqcSharedSecret);
    }
    // ── Schema encryption ────────────────────────────
    /** Get the encrypted table name (deterministic). */
    encryptTableName(tableName) {
        return (0, schema_encryptor_js_1.encryptTableName)(tableName, this.masterKey);
    }
    /** Get the encrypted column name (deterministic, scoped to table). */
    encryptColumnName(columnName, tableName) {
        return (0, schema_encryptor_js_1.encryptColumnName)(columnName, tableName, this.masterKey);
    }
    // ── Utilities ────────────────────────────────────
    /** Check if a string is Matryoshka-encrypted. */
    isEncrypted(value) {
        return (0, value_cryptor_js_1.isEncryptedValue)(value);
    }
    /**
     * Build a lookup map of encrypted → original column names for a table.
     * Useful for mapping raw DB results back to readable column names.
     */
    buildColumnMap(tableName, columnNames) {
        const map = new Map();
        for (const col of columnNames) {
            map.set(this.encryptColumnName(col, tableName), col);
        }
        return map;
    }
}
exports.Matryoshka = Matryoshka;
