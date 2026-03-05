```mermaid
sequenceDiagram
    participant U as 👤 المستخدم
    participant UI as 🖥️ واجهة React
    participant EM as 🔐 Encryption Manager
    participant KG as 🔑 Key Generator
    participant L1 as 📊 Layer 1 Creator
    participant L2 as 📊 Layer 2 Creator
    participant L3 as 📊 Layer 3 Creator
    participant FE as 🔒 Field Encryptor
    participant DB as 💾 SQLite Database
    participant DM as 🔓 Decryption Manager
    participant VL as ✅ Validator
    
    Note over U,VL: المرحلة 1: التهيئة والإعداد
    U->>UI: تشغيل التطبيق
    UI->>EM: تهيئة نظام التشفير
    EM->>KG: طلب InstanceKey
    KG-->>EM: InstanceKey (32 hex chars)
    EM->>KG: طلب BaseTimestamp
    KG-->>EM: Timestamp (YYYYMMDDHHmmss)
    
    Note over U,VL: المرحلة 2: إنشاء الطبقة الأولى
    EM->>L1: إنشاء طبقة MainTasks
    Note right of L1: Seed = InstanceKey + Timestamp
    L1->>L1: SHA256(Seed) → TableHash
    L1->>L1: TableName = tbl_[InstanceKey[0:8]]_[Timestamp]
    L1->>L1: FieldKey = SHA256(TableHash + "_fields")
    L1-->>EM: Layer1 {tableName, tableHash, fieldKey}
    EM->>EM: حفظ في encryptionChain
    
    Note over U,VL: المرحلة 3: إنشاء الطبقة الثانية
    EM->>L2: إنشاء طبقة ParentTasks
    Note right of L2: Seed = Layer1.TableHash + NewTimestamp
    L2->>L2: SHA256(Seed) → TableHash
    L2->>L2: TableName = tbl_[TableHash[0:16]]
    L2->>L2: FieldKey = SHA256(TableHash + "_fields")
    L2-->>EM: Layer2 {tableName, tableHash, fieldKey}
    EM->>EM: حفظ في encryptionChain
    
    Note over U,VL: المرحلة 4: إنشاء الطبقة الثالثة
    EM->>L3: إنشاء طبقة SubTasks
    Note right of L3: Seed = Layer2.TableHash + NewTimestamp
    L3->>L3: SHA256(Seed) → TableHash
    L3->>L3: TableName = tbl_[TableHash[0:16]]
    L3->>L3: FieldKey = SHA256(TableHash + "_fields")
    L3-->>EM: Layer3 {tableName, tableHash, fieldKey}
    EM->>EM: حفظ في encryptionChain
    
    Note over U,VL: المرحلة 5: تشفير البيانات
    U->>UI: إدخال بيانات المهمة
    UI->>EM: encryptRow(taskData, Layer1)
    
    loop لكل حقل في البيانات
        EM->>FE: encryptFieldName(fieldName, Layer1.tableHash)
        FE->>FE: SHA256(tableHash + fieldName)
        FE-->>EM: encryptedFieldName = fld_[hash[0:12]]
        
        EM->>FE: encryptFieldValue(value, Layer1.fieldKey)
        FE->>FE: AES.encrypt(value, fieldKey)
        FE-->>EM: encryptedValue (base64)
    end
    
    EM-->>UI: encryptedRow {fld_xxx: "encrypted...", ...}
    
    Note over U,VL: المرحلة 6: حفظ في قاعدة البيانات
    UI->>DB: CREATE TABLE Layer1.tableName (...)
    UI->>DB: INSERT INTO Layer1.tableName VALUES (...)
    DB-->>UI: تم الحفظ بنجاح
    
    Note over U,VL: المرحلة 7: قراءة وفك التشفير
    U->>UI: طلب عرض البيانات
    UI->>DB: SELECT * FROM Layer1.tableName
    DB-->>UI: encryptedRows []
    
    UI->>DM: decryptRow(encryptedRow, Layer1, fieldMapping)
    
    loop لكل حقل مشفر
        DM->>DM: البحث عن الاسم الأصلي في fieldMapping
        DM->>FE: decryptFieldValue(encryptedValue, Layer1.fieldKey)
        FE->>FE: AES.decrypt(encryptedValue, fieldKey)
        FE-->>DM: originalValue
    end
    
    DM-->>UI: decryptedRow {MainTaskID: "123", Name: "مهمة", ...}
    
    Note over U,VL: المرحلة 8: التحقق من الصحة
    UI->>VL: validate(originalData, decryptedData)
    VL->>VL: JSON.stringify(original) === JSON.stringify(decrypted)
    VL-->>UI: isValid: true ✅
    UI-->>U: عرض النتيجة النهائية
