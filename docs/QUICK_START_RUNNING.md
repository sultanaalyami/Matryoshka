# ⚡ Quick Start - تشغيل سريع (5 دقائق)

## 🎯 الهدف

تشغيل نظام **Merkle Tree + Adaptive Encryption** في أسرع وقت ممكن.

---

## 📋 المتطلبات

```
✅ .NET 10 SDK
```

**تحقق:**
```bash
dotnet --version
# Output: 10.0.x ✅
```

---

## 🚀 3 خطوات فقط!

### 1️⃣ نسخ المشروع (إذا لم يكن لديك)

```bash
cd X:\source\repos
git clone <repository-url> Matryoshka
cd Matryoshka
```

### 2️⃣ بناء المشروع

```bash
dotnet build
```

**Output:**
```
Build succeeded. ✅
```

### 3️⃣ تشغيل مثال

```bash
dotnet run --project Matryoshka.csproj -- complete
```

**Output:**
```
╔══════════════════════════════════════════════════════════════╗
║  Merkle Tree + Adaptive Encryption - مثال عملي             ║
╚══════════════════════════════════════════════════════════════╝

1️⃣ إعداد خدمة التشفير...
   ✅ تم الإعداد بنجاح

2️⃣ تسجيل قاعدة البيانات في Merkle Tree...
   ✅ Database Key: YjNhMmQx...
   ✅ Root Hash: ZjdlOGQ5...
   ✅ Security Level: 192-bit

3️⃣ تشفير بيانات المستخدم...
   ✅ تم تشفير 4 حقل بنجاح

4️⃣ فك تشفير البيانات...
   ✅ تم فك تشفير 4 حقل بنجاح

5️⃣ التحقق من سلامة البيانات...
   ✅ جميع البيانات سليمة ومتطابقة

╔══════════════════════════════════════════════════════════════╗
║  ✅ اكتمل المثال بنجاح!                                     ║
╚══════════════════════════════════════════════════════════════╝
```

---

## 🎉 تم بنجاح!

الآن جرب الأمثلة الأخرى:

```bash
# كشف التلاعب
dotnet run --project Matryoshka.csproj -- tamper

# قياس الأداء
dotnet run --project Matryoshka.csproj -- perf

# جميع الأمثلة
dotnet run --project Matryoshka.csproj -- all
```

---

## 🌐 تشغيل Blazor WASM

```bash
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

**افتح:** `https://localhost:7158`

---

## 📚 المزيد من التفاصيل

- [دليل التشغيل الشامل](./RUNNING_GUIDE.md)
- [دليل المستخدم](./MERKLE_COMPLETE_GUIDE.md)
- [الأمثلة العملية](../samples/MerkleEncryptionExamples.cs)

---

**⚡ من الصفر إلى التشفير في 5 دقائق!**
