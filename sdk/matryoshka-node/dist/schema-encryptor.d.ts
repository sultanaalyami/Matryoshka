/**
 * Schema name encryption — mirrors MatryoshkaSchemaEncryptor (.NET)
 *
 * Uses HMAC-SHA256 to produce deterministic, short identifiers.
 * Table:  mt_{HMAC-SHA256(key, "matryoshka:table:{name}")[0..6].hex}
 * Column: mc_{HMAC-SHA256(key, "matryoshka:column:{table}.{col}")[0..6].hex}
 */
/** Encrypt a table name deterministically (same name + key = same result). */
export declare function encryptTableName(tableName: string, masterKey: string): string;
/** Encrypt a column name deterministically, scoped to its table. */
export declare function encryptColumnName(columnName: string, tableName: string, masterKey: string): string;
