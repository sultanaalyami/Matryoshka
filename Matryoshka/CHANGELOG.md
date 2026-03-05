# Changelog

All notable changes to the **Matryoshka** monorepo are documented in this file.

Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [v2.0.0] — 2025-06-05

### 🔐 EntityCrypt.EFCore `2.0.0`

#### Added — Matryoshka Key Vault & Database Derivation
- **Key-Derived Database Naming** — database name is deterministically derived from the master key via `HMAC-SHA256`. Different key = different database = zero risk of cross-key data corruption.
- **`__MatryoshkaKeyProof` Cryptographic Stamp** — each database stores a key fingerprint (HMAC-SHA256 with a separate context). Provides provable ownership: wrong key → instant rejection, not silent corruption.
- **`VerifyKeyProofAsync`** — constant-time comparison (`CryptographicOperations.FixedTimeEquals`) prevents timing attacks on key validation.
- **Provider-Agnostic Proof Stamping** — `StampKeyProofAsync` supports SQL Server (`MERGE`), PostgreSQL (`ON CONFLICT`), and SQLite (`ON CONFLICT`).

#### Added — Enterprise Migration Wizard (Developer Page)
- **Full Page Replacement** — the EF Core migration error page is completely replaced with a 5-step enterprise wizard when a Matryoshka database mismatch is detected.
- **Step 1 — Detect**: auto-scans the server for existing `matryoshka_*` databases, determines scenario (`first_setup` / `key_rotation` / `pending_migrations`). First-time setup **never** asks for an old key.
- **Step 2 — Review**: displays proof status badge (✅ Verified / ⚠️ Legacy / ❌ Mismatch), source data preview with table/row/column counts, and a "Stamp Proof on Legacy DB" button.
- **Step 3 — Backup**: shows provider-specific backup commands (SQL Server `BACKUP DATABASE`, `sqlcmd`). One-click automated backup via API.
- **Step 4 — Execute**: requires typing `CONFIRM` before proceeding. Shows real-time execution log with timestamps.
- **Step 5 — Verify**: confirms success, shows rollback instructions, old database is **never deleted**.

#### Added — Migration API (`/__matryoshka/api/*`)
| Endpoint | Purpose |
|---|---|
| `POST /scan` | Discover existing Matryoshka databases on server |
| `POST /validate-key` | 3-level cryptographic key verification |
| `POST /backup` | Automated database backup (SQL Server) |
| `POST /apply-migrations` | Apply EF Core migrations + stamp key proof |
| `POST /rotate-data` | Copy data between databases with re-verification guard |
| `POST /stamp-legacy` | Stamp proof on pre-v2 databases |

#### Added — Safety Guards
- **`HandleRotateData` re-verification** — key proof is checked again immediately before any data copy. Mismatch → `SAFETY BLOCK`, 0 rows transferred.
- **Legacy DB detection** — databases without `__MatryoshkaKeyProof` are flagged with `no_proof_table` warning rather than silently accepted.
- **Schema validation** — `stamp-legacy` verifies `mt_*` tables exist before stamping, preventing proof on non-Matryoshka databases.

#### Added — Encryption Engine
- **AES-256-CBC** transparent column encryption via EF Core `ValueConverter`.
- **ML-KEM-768** post-quantum key encapsulation (FIPS 203) for hybrid encryption.
- **Schema Encryption** — table names (`mt_*`) and column names are HMAC-derived, preventing metadata leakage.
- **Relationship Preservation** — PK/FK columns remain unencrypted to maintain referential integrity.
- **`[MatryoshkaEncryption]` / `[MatryoshkaExclude]`** attributes for per-property control.
- **Auto-detect provider** — column type resolution adapts to SqlServer / SQLite / PostgreSQL.

#### Added — Matryoshka Key Rotation Service
- **`MatryoshkaKeyRotation`** — full key rotation support: decrypt with old key, re-encrypt with new key, table-by-table with progress tracking.

### 🆔 Cepha.IdentityServer `1.0.0`

#### Added
- Portable centralized identity server with EF Core stores.
- Certificate Authority with self-signed cert generation.
- Signing key provider for JWT token signing.
- Configurable via `IdentityServerOptions`.

### 🧪 EntityCrypt.Core `2.0.0`

#### Added
- Core encryption primitives (AES-256, ML-KEM-768).
- Key derivation and HMAC utilities.
- Benchmark suite via BenchmarkDotNet.

---

## [v0.0.1] — 2025-03-01

### Added
- Initial project scaffolding with Individual Identity.
- Basic .gitignore, .gitattributes, LICENSE, README.

