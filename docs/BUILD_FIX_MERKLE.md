# ⚠️ إصلاح أخطاء البناء - Merkle Tree Integration

## 🔍 المشكلة

الأخطاء الحالية:
```
CS0103: The name 'VbeParameters' does not exist in the current context
CS0103: The name 'EncryptionLevel' does not exist in the current context
CS0234: The type or namespace name 'EFCore' does not exist in the namespace 'EntityCrypt'
```

## 🎯 السبب الجذري

`Matryoshka.csproj` يستبعد `src\EntityCrypt.EFCore\**` من البناء:

```xml
<Compile Remove="src\EntityCrypt.EFCore\**" />
```

هذا يعني:
- ✅ الملفات موجودة: `VbeParameters.cs`, `MerkleKeyTree.cs`
- ❌ لكنها **غير مُضمنة** في Build
- ❌ `samples/MerkleEncryptionExamples.cs` لا يمكنه رؤيتها

---

## 🛠️ الحلول الممكنة

### الحل 1: إضافة Project Reference (موصى به)

**الخطوات:**
1. تأكد من وجود `EntityCrypt.EFCore.csproj` في `src\EntityCrypt.EFCore\`
2. أضف reference في `Matryoshka.csproj`:

```xml
<ItemGroup>
  <ProjectReference Include="src\EntityCrypt.EFCore\EntityCrypt.EFCore.csproj" />
</ItemGroup>
```

3. أعد البناء

**المزايا:**
- ✅ تنظيم أفضل
- ✅ الملفات مُدارة بشكل منفصل
- ✅ يمكن إعادة استخدام `EntityCrypt.EFCore` في مشاريع أخرى

---

### الحل 2: إزالة الاستبعاد (أسرع)

**الخطوات:**
1. افتح `Matryoshka.csproj`
2. احذف هذا السطر:

```xml
<!-- DELETE THIS LINE -->
<Compile Remove="src\EntityCrypt.EFCore\**" />
```

3. أعد البناء

**المزايا:**
- ✅ حل فوري
- ✅ لا يتطلب إعادة هيكلة

**العيوب:**
- ⚠️ كل الملفات في مشروع واحد كبير

---

### الحل 3: نقل الملفات (لا يُنصح به)

**الخطوات:**
1. انقل الملفات من `src\EntityCrypt.EFCore\` إلى `samples\`
2. أعد البناء

**العيوب:**
- ❌ فوضى في التنظيم
- ❌ صعوبة الصيانة

---

## 🎯 التوصية

**استخدم الحل 1 (Project Reference):**

```xml
<!-- في Matryoshka.csproj، أضف: -->
<ItemGroup>
  <ProjectReference Include="src\EntityCrypt.EFCore\EntityCrypt.EFCore.csproj" />
</ItemGroup>
```

**ثم في `samples/MerkleEncryptionExamples.cs`:**

```csharp
using EntityCrypt.EFCore.Context;
using EntityCrypt.EFCore.Security;
using EntityCrypt.EFCore.Attributes; // ✅ سيعمل الآن
```

---

## 📝 ملاحظة

إذا لم يكن `EntityCrypt.EFCore.csproj` موجوداً، سأحتاج إلى إنشائه أولاً.

**هل تريد:**
1. إنشاء `EntityCrypt.EFCore.csproj`؟
2. استخدام الحل 2 (إزالة الاستبعاد)؟
3. شيء آخر؟
