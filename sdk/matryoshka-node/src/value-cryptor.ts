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

import {
  createCipheriv,
  createDecipheriv,
  createHmac,
  randomBytes,
} from "node:crypto";
import { deriveKeyByType, EncryptionType } from "./key-derivation.js";

const PREFIX = "MK1:";
const NONCE_SIZE = 12;
const TAG_SIZE = 16;
const ALGORITHM = "aes-256-gcm";

// ── Encrypt ──────────────────────────────────────────────

/** Randomized encryption (safest — each call produces different output). */
export function encrypt(
  plainText: string,
  masterKey: string,
  encType: EncryptionType = EncryptionType.AES256,
  pqcSharedSecret?: Buffer
): string {
  const level = encType as number;
  const key = deriveKeyByType(masterKey, encType, pqcSharedSecret);
  const encrypted = encryptAes256(plainText, key);
  return `${PREFIX}${level}:${encrypted}`;
}

/** Deterministic encryption (same input + key = same output — for indexed fields). */
export function encryptDeterministic(
  plainText: string,
  masterKey: string,
  encType: EncryptionType = EncryptionType.AES256,
  pqcSharedSecret?: Buffer
): string {
  const level = encType as number;
  const key = deriveKeyByType(masterKey, encType, pqcSharedSecret);
  const encrypted = encryptAes256Deterministic(plainText, key);
  return `${PREFIX}${level}:${encrypted}`;
}

// ── Decrypt ──────────────────────────────────────────────

/** Decrypt a Matryoshka-encrypted value (auto-detects encryption level from prefix). */
export function decrypt(
  cipherText: string,
  masterKey: string,
  pqcSharedSecret?: Buffer
): string {
  if (!isEncryptedValue(cipherText)) return cipherText;

  const withoutPrefix = cipherText.slice(PREFIX.length);
  const colonIndex = withoutPrefix.indexOf(":");
  if (colonIndex < 0) throw new Error("Invalid Matryoshka encrypted format.");

  const encType = parseInt(withoutPrefix.slice(0, colonIndex), 10) as EncryptionType;
  const data = withoutPrefix.slice(colonIndex + 1);
  const key = deriveKeyByType(masterKey, encType, pqcSharedSecret);
  return decryptAes256(data, key);
}

/** Check if a value is Matryoshka-encrypted. */
export function isEncryptedValue(value: string): boolean {
  return !!value && value.startsWith(PREFIX);
}

// ── AES-256-GCM internals ────────────────────────────────

function encryptAes256(plainText: string, key: Buffer): string {
  const nonce = randomBytes(NONCE_SIZE);
  const plainBytes = Buffer.from(plainText, "utf8");

  const cipher = createCipheriv(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
  const cipherBytes = Buffer.concat([cipher.update(plainBytes), cipher.final()]);
  const tag = cipher.getAuthTag();

  // nonce(12) + tag(16) + ciphertext → base64  (same layout as .NET)
  const combined = Buffer.concat([nonce, tag, cipherBytes]);
  return combined.toString("base64");
}

function encryptAes256Deterministic(plainText: string, key: Buffer): string {
  const plainBytes = Buffer.from(plainText, "utf8");

  // Deterministic nonce: HMAC-SHA256(key, plaintext)[0..12]
  const hmac = createHmac("sha256", key).update(plainBytes).digest();
  const nonce = hmac.subarray(0, NONCE_SIZE);

  const cipher = createCipheriv(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
  const cipherBytes = Buffer.concat([cipher.update(plainBytes), cipher.final()]);
  const tag = cipher.getAuthTag();

  const combined = Buffer.concat([nonce, tag, cipherBytes]);
  return combined.toString("base64");
}

function decryptAes256(base64CipherText: string, key: Buffer): string {
  const combined = Buffer.from(base64CipherText, "base64");

  if (combined.length < NONCE_SIZE + TAG_SIZE)
    throw new Error("Invalid encrypted data length.");

  const nonce = combined.subarray(0, NONCE_SIZE);
  const tag = combined.subarray(NONCE_SIZE, NONCE_SIZE + TAG_SIZE);
  const cipherBytes = combined.subarray(NONCE_SIZE + TAG_SIZE);

  const decipher = createDecipheriv(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
  decipher.setAuthTag(tag);
  const plainBytes = Buffer.concat([decipher.update(cipherBytes), decipher.final()]);

  return plainBytes.toString("utf8");
}
