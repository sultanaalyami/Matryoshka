/**
 * Key derivation — mirrors MatryoshkaValueCryptor.DeriveClassicalKey (.NET)
 *
 * Wire-format contract (MUST match .NET exactly):
 *   HKDF-SHA256(
 *     ikm  = UTF-8(masterKey),
 *     salt = UTF-8("Matryoshka.AES256.v1"),
 *     info = UTF-8("matryoshka-value-encryption"),
 *     len  = 32 bytes
 *   )
 */
/** Derive a 256-bit AES key from a master key (classical / AES256 mode). */
export declare function deriveClassicalKey(masterKey: string): Buffer;
/** Derive a hybrid key: classical + PQC shared secret. */
export declare function deriveHybridKey(masterKey: string, pqcSharedSecret: Buffer): Buffer;
/** Derive a post-quantum-only key from ML-KEM shared secret. */
export declare function derivePqcOnlyKey(pqcSharedSecret: Buffer): Buffer;
export declare const enum EncryptionType {
    AES256 = 0,
    Hybrid = 1,
    PostQuantum = 2
}
/** Derive the right key based on encryption type. */
export declare function deriveKeyByType(masterKey: string, encType: EncryptionType, pqcSharedSecret?: Buffer): Buffer;
