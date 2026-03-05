/**
 * Schema name encryption — mirrors MatryoshkaSchemaEncryptor (.NET)
 *
 * Uses HMAC-SHA256 to produce deterministic, short identifiers.
 * Table:  mt_{HMAC-SHA256(key, "matryoshka:table:{name}")[0..6].hex}
 * Column: mc_{HMAC-SHA256(key, "matryoshka:column:{table}.{col}")[0..6].hex}
 */

import { createHmac } from "node:crypto";

/** Encrypt a table name deterministically (same name + key = same result). */
export function encryptTableName(tableName: string, masterKey: string): string {
  const hash = computeDeterministicHash(tableName, masterKey, "table");
  return `mt_${hash}`;
}

/** Encrypt a column name deterministically, scoped to its table. */
export function encryptColumnName(
  columnName: string,
  tableName: string,
  masterKey: string
): string {
  const hash = computeDeterministicHash(
    `${tableName}.${columnName}`,
    masterKey,
    "column"
  );
  return `mc_${hash}`;
}

/**
 * Compute a deterministic 12-char hex hash.
 * HMAC-SHA256(key, "matryoshka:{context}:{input}") → first 6 bytes → lowercase hex
 */
function computeDeterministicHash(
  input: string,
  key: string,
  context: string
): string {
  const hmac = createHmac("sha256", Buffer.from(key, "utf8"))
    .update(Buffer.from(`matryoshka:${context}:${input}`, "utf8"))
    .digest();
  // 6 bytes = 12 hex chars — matches .NET: Convert.ToHexString(hmac, 0, 6).ToLowerInvariant()
  return hmac.subarray(0, 6).toString("hex").toLowerCase();
}
