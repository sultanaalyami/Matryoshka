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
import {
  encrypt,
  encryptDeterministic,
  decrypt,
  isEncryptedValue,
} from "./value-cryptor.js";
import {
  encryptTableName,
  encryptColumnName,
} from "./schema-encryptor.js";

export { EncryptionType } from "./key-derivation.js";
export { isEncryptedValue } from "./value-cryptor.js";

export class Matryoshka {
  private readonly masterKey: string;
  private readonly encType: EncryptionType;
  private readonly pqcSharedSecret?: Buffer;

  constructor(
    masterKey: string,
    options?: {
      encryptionType?: EncryptionType;
      pqcSharedSecret?: Buffer;
    }
  ) {
    if (!masterKey) throw new Error("Master key is required.");
    this.masterKey = masterKey;
    this.encType = options?.encryptionType ?? EncryptionType.AES256;
    this.pqcSharedSecret = options?.pqcSharedSecret;
  }

  // ── Value encryption ─────────────────────────────

  /** Randomized encryption (each call → different output). */
  encrypt(plainText: string): string {
    return encrypt(plainText, this.masterKey, this.encType, this.pqcSharedSecret);
  }

  /** Deterministic encryption (same input → same output — for indexed fields). */
  encryptDeterministic(plainText: string): string {
    return encryptDeterministic(
      plainText, this.masterKey, this.encType, this.pqcSharedSecret
    );
  }

  /** Decrypt a Matryoshka value (auto-detects encryption level). */
  decrypt(cipherText: string): string {
    return decrypt(cipherText, this.masterKey, this.pqcSharedSecret);
  }

  // ── Schema encryption ────────────────────────────

  /** Get the encrypted table name (deterministic). */
  encryptTableName(tableName: string): string {
    return encryptTableName(tableName, this.masterKey);
  }

  /** Get the encrypted column name (deterministic, scoped to table). */
  encryptColumnName(columnName: string, tableName: string): string {
    return encryptColumnName(columnName, tableName, this.masterKey);
  }

  // ── Utilities ────────────────────────────────────

  /** Check if a string is Matryoshka-encrypted. */
  isEncrypted(value: string): boolean {
    return isEncryptedValue(value);
  }

  /**
   * Build a lookup map of encrypted → original column names for a table.
   * Useful for mapping raw DB results back to readable column names.
   */
  buildColumnMap(
    tableName: string,
    columnNames: string[]
  ): Map<string, string> {
    const map = new Map<string, string>();
    for (const col of columnNames) {
      map.set(this.encryptColumnName(col, tableName), col);
    }
    return map;
  }
}
