# Matryoshka Interoperability Specification v1

> Wire-format contract between .NET (EntityCrypt.EFCore) and any other runtime (Node.js, Python, Go, …)

## 1. Value Encryption Format

```
MK1:{level}:{base64(nonce ‖ tag ‖ ciphertext)}
```

| Field | Size | Description |
|-------|------|-------------|
| `MK1` | 3 chars | Protocol version prefix |
| `level` | 1 char | `0`=AES256, `1`=Hybrid, `2`=PostQuantum |
| `nonce` | 12 bytes | AES-GCM nonce / IV |
| `tag` | 16 bytes | AES-GCM authentication tag |
| `ciphertext` | variable | AES-256-GCM encrypted UTF-8 bytes |

### 1.1 Randomized Encryption
- `nonce` = 12 cryptographically random bytes
- Each encryption of the same value produces different output

### 1.2 Deterministic Encryption
- `nonce` = `HMAC-SHA256(key, UTF-8(plaintext))[0..12]`
- Same input + same key = same output (required for database indexes)

## 2. Key Derivation

### 2.1 Classical (AES256, level=0)
```
key = HKDF-SHA256(
  ikm  = UTF-8(masterKey),
  salt = UTF-8("Matryoshka.AES256.v1"),
  info = UTF-8("matryoshka-value-encryption"),
  len  = 32
)
```

### 2.2 Hybrid (level=1)
```
combined = UTF-8(masterKey) ‖ pqcSharedSecret
key = HKDF-SHA256(
  ikm  = combined,
  salt = UTF-8("Matryoshka.Hybrid.v1"),
  info = UTF-8("hybrid-value-encryption"),
  len  = 32
)
```

### 2.3 PostQuantum (level=2)
```
key = HKDF-SHA256(
  ikm  = pqcSharedSecret,
  salt = UTF-8("Matryoshka.PostQuantum.v1"),
  info = UTF-8("pqc-value-encryption"),
  len  = 32
)
```

## 3. Schema Name Encryption

### 3.1 Table Names
```
"mt_" + HMAC-SHA256(
  key  = UTF-8(masterKey),
  data = UTF-8("matryoshka:table:{originalTableName}")
)[0..6].toLowerHex()
```
Result: `mt_` + 12 lowercase hex chars (e.g., `mt_2d2030b854fb`)

### 3.2 Column Names
```
"mc_" + HMAC-SHA256(
  key  = UTF-8(masterKey),
  data = UTF-8("matryoshka:column:{tableName}.{columnName}")
)[0..6].toLowerHex()
```
Result: `mc_` + 12 lowercase hex chars (e.g., `mc_7f4a3a1ce0cd`)

## 4. Type Serialization

All values are converted to strings before encryption (matching .NET `ValueConverter`):

| CLR Type | Serialization | Example |
|----------|--------------|---------|
| `string` | as-is | `"hello"` |
| `int` | `ToString()` | `"42"` |
| `long` | `ToString()` | `"9999999999"` |
| `bool` | `ToString()` | `"True"` / `"False"` |
| `decimal` | `ToString("G")` | `"123.456"` |
| `double` | `ToString("R")` | `"3.141592653589793"` |
| `DateTime` | `ToString("O")` | `"2026-03-04T12:30:00.0000000Z"` |
| `DateTimeOffset` | `ToString("O")` | `"2026-03-04T12:30:00.0000000+03:00"` |
| `DateOnly` | `ToString("O")` | `"2026-03-04"` |
| `TimeOnly` | `ToString("O")` | `"12:30:00.0000000"` |
| `Guid` | `ToString("N")` | `"a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6"` |

## 5. SDK Implementations

| Runtime | Package | Status |
|---------|---------|--------|
| .NET | `EntityCrypt.EFCore` | ✅ Production |
| Node.js | `@matryoshka/node` | ✅ Production |
| Python | `matryoshka-python` | 📋 Planned |
| Go | `matryoshka-go` | 📋 Planned |

## 6. Compatibility Rules

1. **Key identity**: Same `masterKey` string must produce identical keys across all SDKs
2. **Deterministic outputs**: `encryptDeterministic`, `encryptTableName`, `encryptColumnName` must produce **byte-identical** output across SDKs
3. **Randomized decrypt**: Any SDK must decrypt values encrypted by any other SDK
4. **Encoding**: All string operations use UTF-8
5. **Base64**: Standard Base64 (RFC 4648), not URL-safe variant
