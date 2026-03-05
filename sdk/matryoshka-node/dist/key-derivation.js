"use strict";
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
Object.defineProperty(exports, "__esModule", { value: true });
exports.deriveClassicalKey = deriveClassicalKey;
exports.deriveHybridKey = deriveHybridKey;
exports.derivePqcOnlyKey = derivePqcOnlyKey;
exports.deriveKeyByType = deriveKeyByType;
const node_crypto_1 = require("node:crypto");
/** Derive a 256-bit AES key from a master key (classical / AES256 mode). */
function deriveClassicalKey(masterKey) {
    return Buffer.from((0, node_crypto_1.hkdfSync)("sha256", Buffer.from(masterKey, "utf8"), // ikm
    Buffer.from("Matryoshka.AES256.v1", "utf8"), // salt
    Buffer.from("matryoshka-value-encryption", "utf8"), // info
    32 // key length
    ));
}
/** Derive a hybrid key: classical + PQC shared secret. */
function deriveHybridKey(masterKey, pqcSharedSecret) {
    const classicalBytes = Buffer.from(masterKey, "utf8");
    const combined = Buffer.concat([classicalBytes, pqcSharedSecret]);
    return Buffer.from((0, node_crypto_1.hkdfSync)("sha256", combined, Buffer.from("Matryoshka.Hybrid.v1", "utf8"), Buffer.from("hybrid-value-encryption", "utf8"), 32));
}
/** Derive a post-quantum-only key from ML-KEM shared secret. */
function derivePqcOnlyKey(pqcSharedSecret) {
    return Buffer.from((0, node_crypto_1.hkdfSync)("sha256", pqcSharedSecret, Buffer.from("Matryoshka.PostQuantum.v1", "utf8"), Buffer.from("pqc-value-encryption", "utf8"), 32));
}
/** Derive the right key based on encryption type. */
function deriveKeyByType(masterKey, encType, pqcSharedSecret) {
    switch (encType) {
        case 0 /* EncryptionType.AES256 */:
            return deriveClassicalKey(masterKey);
        case 1 /* EncryptionType.Hybrid */:
            return pqcSharedSecret
                ? deriveHybridKey(masterKey, pqcSharedSecret)
                : deriveClassicalKey(masterKey); // fallback
        case 2 /* EncryptionType.PostQuantum */:
            if (!pqcSharedSecret)
                throw new Error("PostQuantum encryption requires pqcSharedSecret.");
            return derivePqcOnlyKey(pqcSharedSecret);
        default:
            return deriveClassicalKey(masterKey);
    }
}
