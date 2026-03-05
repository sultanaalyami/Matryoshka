# 🔐 EntityCrypt - دليل تشفير Schema الكامل

## 📚 جدول المحتويات

1. [نظرة عامة](#نظرة-عامة)
2. [مستويات التشفير](#مستويات-التشفير)
3. [تشفير أسماء الجداول](#تشفير-أسماء-الجداول)
4. [تشفير أسماء الأعمدة](#تشفير-أسماء-الأعمدة)
5. [تشفير البيانات](#تشفير-البيانات)
6. [التكامل مع WasmMvcRuntime.Data](#التكامل-مع-wasmmvcruntimedata)
7. [الـ Manifest](#الـ-manifest)

---

## نظرة عامة

EntityCrypt يوفر 3 طبقات من التشفير:

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                           طبقات التشفير                                     │
├─────────────────────────────────────────────────────────────────────────────┤
│                                                                             │
│  الطبقة 1: تشفير أسماء الجداول                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  MainTasks      →  tbl_8f3d2a1b9c4e                                 │   │
│  │  ParentTasks    →  tbl_7d0d72f2b6af                                 │   │
│  │  SubTasks       →  tbl_d1f07e6b3e2f                                 │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                             │
│  الطبقة 2: تشفير أسماء الأعمدة                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Name           →  fld_20ea873e39eb                                 │   │
│  │  InstanceKey    →  fld_7457aff5aa48                                 │   │
│  │  CreatedAt      →  fld_9176b13bd130                                 │   │
│  │  Status         →  fld_46b3d34e4d21                                 │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                             │
│  الطبقة 3: تشفير قيم البيانات                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  "أحمد"         →  "1:ABC...:3Kf8Lm2P..."                          │   │
│  │  "2025-01-01"   →  "1:DEF...:7Hj9Kl4M..."                          │   │
│  │  "active"       →  "1:GHI...:9Xy0Zw1V..."                          │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                             │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## مستويات التشفير

### الجدول الأصلي (بدون تشفير)

```sql
CREATE TABLE MainTasks (
    MainTaskID INTEGER PRIMARY KEY,
    InstanceKey TEXT,
    Name TEXT,
    CreatedAt TEXT,
    LastModifiedAt TEXT
);

INSERT INTO MainTasks VALUES (1, 'abc-123', 'مهمة سرية', '2025-01-01', '2025-01-01');
```

### مع تشفير البيانات فقط

```sql
CREATE TABLE MainTasks (
    MainTaskID INTEGER PRIMARY KEY,
    InstanceKey TEXT,      -- "1:ABC...:3Kf8Lm2P..." (مشفر)
    Name TEXT,             -- "1:DEF...:7Hj9Kl4M..." (مشفر)
    CreatedAt TEXT,        -- "1:GHI...:9Xy0Zw1V..." (مشفر)
    LastModifiedAt TEXT    -- "1:JKL...:2Bn4Dp6F..." (مشفر)
);
```

### مع تشفير Schema + البيانات (الكامل)

```sql
CREATE TABLE tbl_8f3d2a1b9c4e (
    MainTaskID INTEGER PRIMARY KEY,  -- PK لا يُشفر
    fld_7457aff5aa48 TEXT,           -- "1:ABC...:3Kf8Lm2P..."
    fld_20ea873e39eb TEXT,           -- "1:DEF...:7Hj9Kl4M..."
    fld_9176b13bd130 TEXT,           -- "1:GHI...:9Xy0Zw1V..."
    fld_34ad59856d5a TEXT            -- "1:JKL...:2Bn4Dp6F..."
);
```

---

## تشفير أسماء الجداول

### الكود

```csharp
[EncryptedTable(EncryptTableName = true)]
public class MainTask
{
    // ...
}
```

### النتيجة

| الاسم الأصلي | الاسم المشفر |
|-------------|-------------|
| `MainTask` | `tbl_8f3d2a1b9c4e7890` |
| `ParentTask` | `tbl_7d0d72f2b6afd4eb` |
| `SubTask` | `tbl_d1f07e6b3e2f62c8` |

### الخوارزمية

```csharp
public string EncryptTableName(string originalName)
{
    // SHA256("table:MainTask:master-key")
    var hash = SHA256.HashData($"table:{originalName}:{_masterKey}");
    return $"tbl_{hash[..16]}";
}
```

---

## تشفير أسماء الأعمدة

### الكود

```csharp
[EncryptedTable(EncryptFieldNames = true)]
public class MainTask
{
    [Encrypted]
    public string Name { get; set; }
    
    public DateTime CreatedAt { get; set; }
}
```

### النتيجة

| الاسم الأصلي | الاسم المشفر |
|-------------|-------------|
| `Name` | `fld_20ea873e39eb` |
| `InstanceKey` | `fld_7457aff5aa48` |
| `CreatedAt` | `fld_9176b13bd130` |
| `Status` | `fld_46b3d34e4d21` |

### ملاحظة: الحقول المستثناة

```
❌ المفاتيح الأساسية (PK):     MainTaskID, ParentTaskID, SubTaskID
❌ المفاتيح الخارجية (FK):     MainTaskID (في ParentTask), ParentTaskID (في SubTask)
❌ Navigation Properties:       MainTask, ParentTasks, SubTasks
```

---

## تشفير البيانات

### التنسيق

```
LEVEL:INTEGRITY_HASH:CIPHERTEXT
  │         │            │
  │         │            └── البيانات المشفرة (Base64)
  │         └── SHA256 hash للتحقق من السلامة (Base64)
  └── مستوى التشفير (0=None, 1=Classical, 2=Hybrid, 3=PostQuantum)
```

### مثال

```
قيمة أصلية:  "مهمة سرية"
قيمة مشفرة:  "1:dGVzdEhhc2g=:M0tmOExtMlBxOVJ0NVZ3N1h5MFo="
              │       │                    │
              │       │                    └── "3Kf8Lm2Pq9Rt5Vw7Xy0Z..." (AES-256)
              │       └── "testHash" (SHA256 truncated)
              └── Level 1 = Classical
```

---

## التكامل مع WasmMvcRuntime.Data

### الخطوة 1: إضافة المرجع

```xml
<!-- WasmMvcRuntime.Data.csproj -->
<ItemGroup>
  <ProjectReference Include="..\..\EntityCrypt\src\EntityCrypt.EFCore\EntityCrypt.EFCore.csproj" />
</ItemGroup>
```

### الخطوة 2: تعريف الكيانات

```csharp
using EntityCrypt.EFCore.Attributes;

[EncryptedTable(
    DefaultLevel = EncryptionLevel.Classical,
    EncryptTableName = true,
    EncryptFieldNames = true)]
public class MainTask
{
    public int MainTaskID { get; set; }  // PK - لا يُشفر
    
    [Encrypted]
    public string Name { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; }
    
    // التواريخ تُشفر بذكاء (Classical للأداء)
    public DateTime CreatedAt { get; set; }
    
    // Navigation - FK لا يُشفر
    public ICollection<ParentTask> ParentTasks { get; set; }
}
```

### الخطوة 3: تسجيل الخدمات

```csharp
// Program.cs
services.AddFullyEncryptedDatabase(new FullEncryptionConfig
{
    DatabasePath = "app.db",
    MasterKey = Environment.GetEnvironmentVariable("ENCRYPTION_KEY"),
    DefaultLevel = EncryptionLevel.Classical,
    EncryptTableNames = true,
    EncryptColumnNames = true,
    EncryptDataValues = true
});
```

### الخطوة 4: الاستخدام (شفاف!)

```csharp
// الكود يبقى كما هو - بدون أي تغيير!
var task = new MainTask
{
    Name = "مهمة سرية",
    InstanceKey = Guid.NewGuid().ToString(),
    CreatedAt = DateTime.UtcNow
};

db.MainTasks.Add(task);
await db.SaveChangesAsync();

// القراءة
var loaded = await db.MainTasks.FindAsync(1);
Console.WriteLine(loaded.Name);  // "مهمة سرية" - مفكوك تلقائياً!
```

---

## الـ Manifest

### الغرض

الـ Manifest يوثق جميع التشفيرات للرجوع إليها لاحقاً.

### المحتوى

```json
{
  "manifestId": "7704d1c4-121f-40ef-a2cc-e113cb3517c5",
  "createdAt": "2025-01-01T00:00:00Z",
  "version": "2.0.0",
  "tables": [
    {
      "originalTableName": "MainTask",
      "encryptedTableName": "tbl_8f3d2a1b9c4e7890",
      "tableHash": "69ba2e0b2eb185f5...",
      "layerIndex": 1,
      "level": "Classical",
      "fieldMapping": {
        "Name": "fld_20ea873e39eb",
        "InstanceKey": "fld_7457aff5aa48",
        "CreatedAt": "fld_9176b13bd130"
      }
    },
    {
      "originalTableName": "ParentTask",
      "encryptedTableName": "tbl_7d0d72f2b6afd4eb",
      "previousLayerHash": "69ba2e0b2eb185f5...",
      "layerIndex": 2,
      "fieldMapping": {
        "Name": "fld_ded27e92e01f",
        "Status": "fld_46b3d34e4d21"
      }
    }
  ],
  "tableMapping": {
    "MainTask": "tbl_8f3d2a1b9c4e7890",
    "ParentTask": "tbl_7d0d72f2b6afd4eb",
    "SubTask": "tbl_d1f07e6b3e2f62c8"
  },
  "ownerIdentifier": "WasmMvcRuntime Demo",
  "signature": "45S0p94mTkjHGv1JEupVVUyqkD7w5CmFCd2qM1mQc1Y="
}
```

---

## 📊 المقارنة البصرية

```
┌─────────────────────────────────────────────────────────────────────────────────┐
│                              قاعدة البيانات العادية                             │
├─────────────────────────────────────────────────────────────────────────────────┤
│                                                                                 │
│  MainTasks                                                                      │
│  ┌───────────────┬─────────────────┬─────────────────┬──────────────────────┐  │
│  │ MainTaskID    │ Name            │ InstanceKey     │ CreatedAt            │  │
│  ├───────────────┼─────────────────┼─────────────────┼──────────────────────┤  │
│  │ 1             │ مهمة سرية       │ abc-123-def     │ 2025-01-01T10:30:00Z │  │
│  │ 2             │ مهمة عادية      │ ghi-456-jkl     │ 2025-01-02T14:00:00Z │  │
│  └───────────────┴─────────────────┴─────────────────┴──────────────────────┘  │
│                                                                                 │
│  ⚠️ كل شيء مقروء! اسم الجدول، الأعمدة، البيانات                               │
│                                                                                 │
└─────────────────────────────────────────────────────────────────────────────────┘

                                      ↓
                              EntityCrypt يطبق
                                      ↓

┌─────────────────────────────────────────────────────────────────────────────────┐
│                              قاعدة البيانات المشفرة                             │
├─────────────────────────────────────────────────────────────────────────────────┤
│                                                                                 │
│  tbl_8f3d2a1b9c4e7890                                                          │
│  ┌───────────────┬─────────────────────────┬─────────────────────────┬────────┐│
│  │ MainTaskID    │ fld_20ea873e39eb        │ fld_7457aff5aa48        │ fld_...││
│  ├───────────────┼─────────────────────────┼─────────────────────────┼────────┤│
│  │ 1             │ 1:ABC:3Kf8Lm2Pq9Rt...   │ 1:DEF:7Hj9Kl4Mn6Op...   │ 1:G... ││
│  │ 2             │ 1:GHI:5Xy0Zw1Vb3Nc...   │ 1:JKL:2Bn4Dp6Fr8Hs...   │ 1:M... ││
│  └───────────────┴─────────────────────────┴─────────────────────────┴────────┘│
│                                                                                 │
│  ✅ لا يمكن معرفة:                                                             │
│     - اسم الجدول الأصلي                                                        │
│     - أسماء الأعمدة الأصلية                                                    │
│     - قيم البيانات الأصلية                                                     │
│                                                                                 │
│  ✅ فقط PK/FK مقروءة (للحفاظ على العلاقات)                                     │
│                                                                                 │
└─────────────────────────────────────────────────────────────────────────────────┘
```

---

## ✅ الخلاصة

| الميزة | الحالة | الوصف |
|--------|--------|-------|
| تشفير أسماء الجداول | ✅ | `MainTasks` → `tbl_8f3d2a1b9c4e` |
| تشفير أسماء الأعمدة | ✅ | `Name` → `fld_20ea873e39eb` |
| تشفير البيانات | ✅ | `"أحمد"` → `"1:ABC:3Kf8..."` |
| الحفاظ على PK/FK | ✅ | للحفاظ على العلاقات |
| التكيف الذكي | ✅ | رفع المستوى عند التلاعب |
| Manifest | ✅ | توثيق جميع التشفيرات |

---

<div align="center">

**🔐 EntityCrypt - Full Schema Encryption**

Tables • Columns • Data • Relationships

</div>
