"use strict";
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
Object.defineProperty(exports, "__esModule", { value: true });
exports.encrypt = encrypt;
exports.encryptDeterministic = encryptDeterministic;
exports.decrypt = decrypt;
exports.isEncryptedValue = isEncryptedValue;
const node_crypto_1 = require("node:crypto");
const key_derivation_js_1 = require("./key-derivation.js");
const PREFIX = "MK1:";
const NONCE_SIZE = 12;
const TAG_SIZE = 16;
const ALGORITHM = "aes-256-gcm";
// ── Encrypt ──────────────────────────────────────────────
/** Randomized encryption (safest — each call produces different output). */
function encrypt(plainText, masterKey, encType = 0 /* EncryptionType.AES256 */, pqcSharedSecret) {
    const level = encType;
    const key = (0, key_derivation_js_1.deriveKeyByType)(masterKey, encType, pqcSharedSecret);
    const encrypted = encryptAes256(plainText, key);
    return `${PREFIX}${level}:${encrypted}`;
}
/** Deterministic encryption (same input + key = same output — for indexed fields). */
function encryptDeterministic(plainText, masterKey, encType = 0 /* EncryptionType.AES256 */, pqcSharedSecret) {
    const level = encType;
    const key = (0, key_derivation_js_1.deriveKeyByType)(masterKey, encType, pqcSharedSecret);
    const encrypted = encryptAes256Deterministic(plainText, key);
    return `${PREFIX}${level}:${encrypted}`;
}
// ── Decrypt ──────────────────────────────────────────────
/** Decrypt a Matryoshka-encrypted value (auto-detects encryption level from prefix). */
function decrypt(cipherText, masterKey, pqcSharedSecret) {
    if (!isEncryptedValue(cipherText))
        return cipherText;
    const withoutPrefix = cipherText.slice(PREFIX.length);
    const colonIndex = withoutPrefix.indexOf(":");
    if (colonIndex < 0)
        throw new Error("Invalid Matryoshka encrypted format.");
    const encType = parseInt(withoutPrefix.slice(0, colonIndex), 10);
    const data = withoutPrefix.slice(colonIndex + 1);
    const key = (0, key_derivation_js_1.deriveKeyByType)(masterKey, encType, pqcSharedSecret);
    return decryptAes256(data, key);
}
/** Check if a value is Matryoshka-encrypted. */
function isEncryptedValue(value) {
    return !!value && value.startsWith(PREFIX);
}
// ── AES-256-GCM internals ────────────────────────────────
function encryptAes256(plainText, key) {
    const nonce = (0, node_crypto_1.randomBytes)(NONCE_SIZE);
    const plainBytes = Buffer.from(plainText, "utf8");
    const cipher = (0, node_crypto_1.createCipheriv)(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
    const cipherBytes = Buffer.concat([cipher.update(plainBytes), cipher.final()]);
    const tag = cipher.getAuthTag();
    // nonce(12) + tag(16) + ciphertext → base64  (same layout as .NET)
    const combined = Buffer.concat([nonce, tag, cipherBytes]);
    return combined.toString("base64");
}
function encryptAes256Deterministic(plainText, key) {
    const plainBytes = Buffer.from(plainText, "utf8");
    // Deterministic nonce: HMAC-SHA256(key, plaintext)[0..12]
    const hmac = (0, node_crypto_1.createHmac)("sha256", key).update(plainBytes).digest();
    const nonce = hmac.subarray(0, NONCE_SIZE);
    const cipher = (0, node_crypto_1.createCipheriv)(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
    const cipherBytes = Buffer.concat([cipher.update(plainBytes), cipher.final()]);
    const tag = cipher.getAuthTag();
    const combined = Buffer.concat([nonce, tag, cipherBytes]);
    return combined.toString("base64");
}
function decryptAes256(base64CipherText, key) {
    const combined = Buffer.from(base64CipherText, "base64");
    if (combined.length < NONCE_SIZE + TAG_SIZE)
        throw new Error("Invalid encrypted data length.");
    const nonce = combined.subarray(0, NONCE_SIZE);
    const tag = combined.subarray(NONCE_SIZE, NONCE_SIZE + TAG_SIZE);
    const cipherBytes = combined.subarray(NONCE_SIZE + TAG_SIZE);
    const decipher = (0, node_crypto_1.createDecipheriv)(ALGORITHM, key, nonce, { authTagLength: TAG_SIZE });
    decipher.setAuthTag(tag);
    const plainBytes = Buffer.concat([decipher.update(cipherBytes), decipher.final()]);
    return plainBytes.toString("utf8");
}
