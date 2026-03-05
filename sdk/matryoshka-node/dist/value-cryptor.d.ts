/**
 * Value encryption/decryption — mirrors MatryoshkaValueCryptor (.NET)
 *
 * Wire format:  MK1:{level}:{base64(nonce‖tag‖ciphertext)}
 *   nonce  = 12 bytes
 *   tag    = 16 bytes (AES-GCM auth tag)
 *   cipher = variable length
 *
 * Randomized: nonce = crypto.randomBytes(12)
 * Deterministic: nonce = HMAC-SHA256(key, plaintext)[0..12]
 */
import { EncryptionType } from "./key-derivation.js";
/** Randomized encryption (safest — each call produces different output). */
export declare function encrypt(plainText: string, masterKey: string, encType?: EncryptionType, pqcSharedSecret?: Buffer): string;
/** Deterministic encryption (same input + key = same output — for indexed fields). */
export declare function encryptDeterministic(plainText: string, masterKey: string, encType?: EncryptionType, pqcSharedSecret?: Buffer): string;
/** Decrypt a Matryoshka-encrypted value (auto-detects encryption level from prefix). */
export declare function decrypt(cipherText: string, masterKey: string, pqcSharedSecret?: Buffer): string;
/** Check if a value is Matryoshka-encrypted. */
export declare function isEncryptedValue(value: string): boolean;
