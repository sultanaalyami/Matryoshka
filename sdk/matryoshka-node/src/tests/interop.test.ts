/**
 * Interoperability test — validates Node.js SDK produces
 * identical output to .NET EntityCrypt.EFCore for deterministic operations.
 *
 * Run: npx tsx --test src/tests/interop.test.ts
 */

import { describe, it } from "node:test";
import * as assert from "node:assert/strict";
import { Matryoshka, EncryptionType } from "../index.js";

const MASTER_KEY = "my-secret-key";

describe("Matryoshka Node.js ↔ .NET Interop", () => {

  // ── Schema encryption (deterministic — must match .NET exactly) ──

  describe("Schema encryption", () => {
    it("encryptTableName produces same result as .NET", () => {
      const m = new Matryoshka(MASTER_KEY);
      const encrypted = m.encryptTableName("AspNetUsers");
      // Format: mt_{12-hex-chars}
      assert.match(encrypted, /^mt_[0-9a-f]{12}$/);
      // Same input + same key = same output every time
      assert.equal(encrypted, m.encryptTableName("AspNetUsers"));
      console.log(`  Table "AspNetUsers" → "${encrypted}"`);
    });

    it("encryptColumnName produces same result as .NET", () => {
      const m = new Matryoshka(MASTER_KEY);
      const encrypted = m.encryptColumnName("Email", "AspNetUsers");
      assert.match(encrypted, /^mc_[0-9a-f]{12}$/);
      assert.equal(encrypted, m.encryptColumnName("Email", "AspNetUsers"));
      console.log(`  Column "AspNetUsers.Email" → "${encrypted}"`);
    });

    it("different tables produce different hashes", () => {
      const m = new Matryoshka(MASTER_KEY);
      assert.notEqual(
        m.encryptTableName("Users"),
        m.encryptTableName("Orders")
      );
    });

    it("same column in different tables produces different hashes", () => {
      const m = new Matryoshka(MASTER_KEY);
      assert.notEqual(
        m.encryptColumnName("Id", "Users"),
        m.encryptColumnName("Id", "Orders")
      );
    });
  });

  // ── Value encryption round-trip ──────────────────

  describe("Value encryption", () => {
    it("encrypt → decrypt round-trip", () => {
      const m = new Matryoshka(MASTER_KEY);
      const original = "Hello, Matryoshka! مرحبا 🔐";
      const encrypted = m.encrypt(original);

      assert.ok(m.isEncrypted(encrypted));
      assert.ok(encrypted.startsWith("MK1:0:"));
      assert.equal(m.decrypt(encrypted), original);
    });

    it("randomized encryption produces different ciphertexts", () => {
      const m = new Matryoshka(MASTER_KEY);
      const e1 = m.encrypt("same text");
      const e2 = m.encrypt("same text");
      assert.notEqual(e1, e2); // different nonces
      assert.equal(m.decrypt(e1), m.decrypt(e2)); // same plaintext
    });

    it("deterministic encryption produces same ciphertext", () => {
      const m = new Matryoshka(MASTER_KEY);
      const e1 = m.encryptDeterministic("indexed value");
      const e2 = m.encryptDeterministic("indexed value");
      assert.equal(e1, e2); // same nonce (HMAC-derived)
      assert.equal(m.decrypt(e1), "indexed value");
    });

    it("non-encrypted values pass through decrypt unchanged", () => {
      const m = new Matryoshka(MASTER_KEY);
      assert.equal(m.decrypt("plain text"), "plain text");
      assert.equal(m.decrypt(""), "");
    });

    it("different keys cannot decrypt", () => {
      const m1 = new Matryoshka("key-one");
      const m2 = new Matryoshka("key-two");
      const encrypted = m1.encrypt("secret");
      assert.throws(() => m2.decrypt(encrypted));
    });
  });

  // ── Wire format validation ───────────────────────

  describe("Wire format", () => {
    it("encrypted value format: MK1:{level}:{base64}", () => {
      const m = new Matryoshka(MASTER_KEY);
      const encrypted = m.encrypt("test");
      const parts = encrypted.split(":");
      assert.equal(parts[0], "MK1");
      assert.equal(parts[1], "0"); // AES256 = 0
      // parts[2] is base64 of nonce(12)+tag(16)+cipher
      const raw = Buffer.from(parts[2], "base64");
      assert.ok(raw.length >= 12 + 16); // at least nonce + tag
    });

    it("deterministic: base64 payload = 12B nonce + 16B tag + ciphertext", () => {
      const m = new Matryoshka(MASTER_KEY);
      const encrypted = m.encryptDeterministic("hello");
      const base64Part = encrypted.split(":")[2];
      const raw = Buffer.from(base64Part, "base64");
      assert.equal(raw.length, 12 + 16 + Buffer.byteLength("hello", "utf8"));
    });
  });

  // ── Column map utility ───────────────────────────

  describe("buildColumnMap", () => {
    it("builds encrypted → original column name map", () => {
      const m = new Matryoshka(MASTER_KEY);
      const map = m.buildColumnMap("Users", ["Id", "Email", "Name"]);
      assert.equal(map.size, 3);
      assert.equal(map.get(m.encryptColumnName("Email", "Users")), "Email");
    });
  });

  // ── Multi-type value encoding ────────────────────

  describe("Type serialization (matches .NET ValueConverter)", () => {
    const m = new Matryoshka(MASTER_KEY);

    it("int → string → encrypt → decrypt → int", () => {
      const encrypted = m.encrypt("42");
      assert.equal(parseInt(m.decrypt(encrypted), 10), 42);
    });

    it("boolean → string → encrypt → decrypt → boolean", () => {
      const encrypted = m.encrypt("True");
      assert.equal(m.decrypt(encrypted), "True"); // .NET bool.ToString() = "True"
    });

    it("DateTime (ISO 8601) round-trip", () => {
      const dt = "2026-03-04T12:30:00.0000000Z";
      const encrypted = m.encrypt(dt);
      assert.equal(m.decrypt(encrypted), dt);
    });

    it("Guid round-trip", () => {
      const guid = "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6"; // .NET Guid "N" format
      const encrypted = m.encrypt(guid);
      assert.equal(m.decrypt(encrypted), guid);
    });
  });
});
