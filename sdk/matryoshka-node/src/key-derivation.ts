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

import { hkdfSync } from "node:crypto";

/** Derive a 256-bit AES key from a master key (classical / AES256 mode). */
export function deriveClassicalKey(masterKey: string): Buffer {
  return Buffer.from(
    hkdfSync(
      "sha256",
      Buffer.from(masterKey, "utf8"),            // ikm
      Buffer.from("Matryoshka.AES256.v1", "utf8"), // salt
      Buffer.from("matryoshka-value-encryption", "utf8"), // info
      32                                           // key length
    )
  );
}

/** Derive a hybrid key: classical + PQC shared secret. */
export function deriveHybridKey(
  masterKey: string,
  pqcSharedSecret: Buffer
): Buffer {
  const classicalBytes = Buffer.from(masterKey, "utf8");
  const combined = Buffer.concat([classicalBytes, pqcSharedSecret]);

  return Buffer.from(
    hkdfSync(
      "sha256",
      combined,
      Buffer.from("Matryoshka.Hybrid.v1", "utf8"),
      Buffer.from("hybrid-value-encryption", "utf8"),
      32
    )
  );
}

/** Derive a post-quantum-only key from ML-KEM shared secret. */
export function derivePqcOnlyKey(pqcSharedSecret: Buffer): Buffer {
  return Buffer.from(
    hkdfSync(
      "sha256",
      pqcSharedSecret,
      Buffer.from("Matryoshka.PostQuantum.v1", "utf8"),
      Buffer.from("pqc-value-encryption", "utf8"),
      32
    )
  );
}

export const enum EncryptionType {
  AES256 = 0,
  Hybrid = 1,
  PostQuantum = 2,
}

/** Derive the right key based on encryption type. */
export function deriveKeyByType(
  masterKey: string,
  encType: EncryptionType,
  pqcSharedSecret?: Buffer
): Buffer {
  switch (encType) {
    case EncryptionType.AES256:
      return deriveClassicalKey(masterKey);
    case EncryptionType.Hybrid:
      return pqcSharedSecret
        ? deriveHybridKey(masterKey, pqcSharedSecret)
        : deriveClassicalKey(masterKey); // fallback
    case EncryptionType.PostQuantum:
      if (!pqcSharedSecret)
        throw new Error(
          "PostQuantum encryption requires pqcSharedSecret."
        );
      return derivePqcOnlyKey(pqcSharedSecret);
    default:
      return deriveClassicalKey(masterKey);
  }
}
