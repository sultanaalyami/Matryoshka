```mermaid
graph TB
    subgraph "Frontend Architecture"
        subgraph "React Components"
            RC1[TaskInputArea<br/>📝 إدخال المهام النصية]
            RC2[TaskTreeTextView<br/>📄 عرض نصي للشجرة]
            RC3[TaskTreeVisualizer<br/>🎨 عرض مرئي تفاعلي]
            RC4[TaskSyncManager<br/>🔄 إدارة التزامن]
            RC5[EncryptionSimulationDemo<br/>🧪 محاكاة التشفير]
        end
        
        subgraph "State Management"
            SM1[useState - React Hooks]
            SM2[useEffect - Side Effects]
            SM3[Context API - Global State]
        end
        
        subgraph "Encryption Layer"
            EL1[HierarchicalEncryptionManager<br/>🔐 مدير التشفير الرئيسي]
            EL2[EncryptedDatabaseManager<br/>💾 مدير قاعدة البيانات]
            EL3[Logger System<br/>📋 نظام السجلات]
        end
    end
    
    subgraph "Encryption Core"
        subgraph "Key Management"
            KM1[InstanceKey<br/>UUID Generator]
            KM2[Timestamp<br/>ISO 8601]
            KM3[Layer Seeds<br/>Hash Chains]
        end
        
        subgraph "Hash Functions"
            HF1[SHA256<br/>Table Hashing]
            HF2[SHA256<br/>Field Name Hashing]
            HF3[SHA256<br/>Key Derivation]
        end
        
        subgraph "Encryption Algorithms"
            EA1[AES-256<br/>Field Value Encryption]
            EA2[Base64<br/>Encoding/Decoding]
        end
    end
    
    subgraph "Data Layer"
        subgraph "SQLite Structure"
            SQL1[(MainTasks Table<br/>tbl_xxxxx_timestamp)]
            SQL2[(ParentTasks Table<br/>tbl_yyyyyyyyyyyyyyyy)]
            SQL3[(SubTasks Table<br/>tbl_zzzzzzzzzzzzzzzz)]
            SQL4[(TaskViewMeta Table<br/>tbl_wwwwwwwwwwwwwwww)]
            SQL5[(SyncInfo Table<br/>tbl_vvvvvvvvvvvvvvvv)]
        end
        
        subgraph "Field Structure"
            FS1[fld_aaaaaaaaaaaa → Encrypted Value]
            FS2[fld_bbbbbbbbbbbb → Encrypted Value]
            FS3[fld_cccccccccccc → Encrypted Value]
        end
    end
    
    subgraph "Storage Backend"
        subgraph "Browser Storage"
            BS1[IndexedDB<br/>Binary SQLite Data]
            BS2[LocalStorage<br/>InstanceKey + Metadata]
        end
        
        subgraph "File System"
            FS[Export/Import<br/>.sqlite files]
        end
    end
    
    subgraph "Server Layer"
        subgraph "REST API"
            API1[POST /api/tasks/sync<br/>مزامنة البيانات]
            API2[GET /api/tasks/export<br/>تصدير قاعدة البيانات]
            API3[POST /api/tasks/import<br/>استيراد قاعدة البيانات]
        end
        
        subgraph "Server Database"
            SDB[(Server SQLite<br/>Central Storage)]
        end
    end
    
    subgraph "C# WebAssembly Port"
        CSHARP1[HierarchicalEncryptionManager.cs]
        CSHARP2[EncryptedDatabaseManager.cs]
        CSHARP3[SqliteManager.cs]
        CSHARP4[SafeSecretsVault Integration]
    end
    
    %% React Components Connections
    RC1 --> SM1
    RC2 --> SM1
    RC3 --> SM1
    RC4 --> SM2
    RC5 --> SM2
    
    SM1 --> EL1
    SM2 --> EL2
    SM3 --> EL3
    
    %% Encryption Layer Connections
    EL1 --> KM1
    EL1 --> KM2
    EL1 --> KM3
    
    KM3 --> HF1
    EL1 --> HF2
    EL1 --> HF3
    
    HF3 --> EA1
    EA1 --> EA2
    
    %% Data Layer Connections
    EL2 --> SQL1
    SQL1 -.Layer 1 Hash.-> SQL2
    SQL2 -.Layer 2 Hash.-> SQL3
    SQL3 -.Layer 3 Hash.-> SQL4
    SQL4 -.Layer 4 Hash.-> SQL5
    
    SQL1 --> FS1
    SQL2 --> FS2
    SQL3 --> FS3
    
    %% Storage Connections
    SQL1 --> BS1
    SQL2 --> BS1
    SQL3 --> BS1
    EL1 --> BS2
    
    BS1 --> FS
    
    %% Server Connections
    RC4 --> API1
    API1 --> SDB
    FS --> API2
    FS --> API3
    
    %% C# Port Connections
    EL1 -.Port to.-> CSHARP1
    EL2 -.Port to.-> CSHARP2
    SQL1 -.Port to.-> CSHARP3
    CSHARP3 --> CSHARP4
    
    %% Styling
    classDef reactClass fill:#61dafb,stroke:#20232a,stroke-width:2px,color:#20232a
    classDef encryptClass fill:#9c27b0,stroke:#4a148c,stroke-width:2px,color:#fff
    classDef keyClass fill:#ff9800,stroke:#e65100,stroke-width:2px,color:#fff
    classDef hashClass fill:#4caf50,stroke:#1b5e20,stroke-width:2px,color:#fff
    classDef aesClass fill:#f44336,stroke:#b71c1c,stroke-width:2px,color:#fff
    classDef sqlClass fill:#00bcd4,stroke:#006064,stroke-width:2px,color:#fff
    classDef storageClass fill:#8bc34a,stroke:#33691e,stroke-width:2px,color:#fff
    classDef apiClass fill:#673ab7,stroke:#311b92,stroke-width:2px,color:#fff
    classDef csharpClass fill:#512da8,stroke:#311b92,stroke-width:2px,color:#fff
    
    class RC1,RC2,RC3,RC4,RC5 reactClass
    class EL1,EL2,EL3 encryptClass
    class KM1,KM2,KM3 keyClass
    class HF1,HF2,HF3 hashClass
    class EA1,EA2 aesClass
    class SQL1,SQL2,SQL3,SQL4,SQL5,FS1,FS2,FS3 sqlClass
    class BS1,BS2,FS storageClass
    class API1,API2,API3,SDB apiClass
    class CSHARP1,CSHARP2,CSHARP3,CSHARP4 csharpClass
