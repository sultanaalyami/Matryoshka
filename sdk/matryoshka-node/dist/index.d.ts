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
import { EncryptionType } from "./key-derivation.js";
export { EncryptionType } from "./key-derivation.js";
export { isEncryptedValue } from "./value-cryptor.js";
export declare class Matryoshka {
    private readonly masterKey;
    private readonly encType;
    private readonly pqcSharedSecret?;
    constructor(masterKey: string, options?: {
        encryptionType?: EncryptionType;
        pqcSharedSecret?: Buffer;
    });
    /** Randomized encryption (each call → different output). */
    encrypt(plainText: string): string;
    /** Deterministic encryption (same input → same output — for indexed fields). */
    encryptDeterministic(plainText: string): string;
    /** Decrypt a Matryoshka value (auto-detects encryption level). */
    decrypt(cipherText: string): string;
    /** Get the encrypted table name (deterministic). */
    encryptTableName(tableName: string): string;
    /** Get the encrypted column name (deterministic, scoped to table). */
    encryptColumnName(columnName: string, tableName: string): string;
    /** Check if a string is Matryoshka-encrypted. */
    isEncrypted(value: string): boolean;
    /**
     * Build a lookup map of encrypted → original column names for a table.
     * Useful for mapping raw DB results back to readable column names.
     */
    buildColumnMap(tableName: string, columnNames: string[]): Map<string, string>;
}
