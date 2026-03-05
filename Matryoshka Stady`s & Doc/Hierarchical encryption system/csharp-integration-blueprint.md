```mermaid
graph TB
    subgraph "React/TypeScript Frontend"
        FE1[React Components]
        FE2[TypeScript Encryption Manager]
        FE3[Web Worker - Heavy Crypto]
    end
    
    subgraph "C# WebAssembly Layer"
        WASM1[Blazor WebAssembly App]
        WASM2[HierarchicalEncryptionManager.cs]
        WASM3[EncryptedDatabaseManager.cs]
        WASM4[SqliteManager.cs]
    end
    
    subgraph "SafeSecretsVault Integration"
        SSV1[SafeSecretsVault.Core]
        SSV2[VaultConfiguration]
        SSV3[SecretStorage]
        SSV4[EncryptionProvider]
    end
    
    subgraph "Shared Encryption Logic"
        SE1[IEncryptionService Interface]
        SE2[IKeyManagement Interface]
        SE3[ILayerCreation Interface]
    end
    
    subgraph "SQLite Management"
        SQL1[Microsoft.Data.Sqlite]
        SQL2[SQLitePCLRaw.bundle_e_sqlite3]
        SQL3[Table Schema Manager]
        SQL4[Query Builder]
    end
    
    subgraph "Data Serialization"
        DS1[System.Text.Json]
        DS2[Newtonsoft.Json - Legacy]
        DS3[MessagePack - Binary]
    end
    
    subgraph "Security Layer"
        SEC1[System.Security.Cryptography]
        SEC2[SHA256 Implementation]
        SEC3[AES Implementation]
        SEC4[Random Number Generator]
    end
    
    subgraph "Storage Providers"
        SP1[IndexedDB via JS Interop]
        SP2[File System Access API]
        SP3[Blazor LocalStorage]
    end
    
    subgraph "Node.js Backend - Optional"
        NODE1[Express.js Server]
        NODE2[SQLite3 Native]
        NODE3[REST API Endpoints]
        NODE4[WebSocket for Sync]
    end
    
    %% Frontend to WebAssembly
    FE1 -->|JS Interop| WASM1
    FE2 -.Port Logic.-> WASM2
    FE3 -->|Offload Heavy Work| WASM1
    
    %% WebAssembly Internal
    WASM1 --> WASM2
    WASM2 --> WASM3
    WASM3 --> WASM4
    
    %% SafeSecretsVault Integration
    WASM2 --> SSV1
    SSV1 --> SSV2
    SSV2 --> SSV3
    SSV3 --> SSV4
    SSV4 --> SEC1
    
    %% Shared Interfaces
    WASM2 -.Implements.-> SE1
    WASM2 -.Implements.-> SE2
    WASM2 -.Implements.-> SE3
    
    %% SQLite Management
    WASM4 --> SQL1
    SQL1 --> SQL2
    WASM3 --> SQL3
    WASM3 --> SQL4
    
    %% Data Serialization
    WASM3 --> DS1
    WASM3 --> DS2
    WASM3 --> DS3
    
    %% Security Implementation
    SEC1 --> SEC2
    SEC1 --> SEC3
    SEC1 --> SEC4
    WASM2 --> SEC1
    
    %% Storage Providers
    WASM4 --> SP1
    WASM4 --> SP2
    WASM4 --> SP3
    
    %% Node.js Backend Connection
    WASM1 -->|HTTP/HTTPS| NODE1
    NODE1 --> NODE2
    NODE1 --> NODE3
    NODE1 --> NODE4
    
    %% Configuration Flow
    SSV2 -.Configures.-> WASM2
    SSV2 -.Provides Keys.-> SEC1
    
    %% Data Flow
    SP1 -->|Binary Data| SQL2
    SQL2 -->|Encrypted Tables| SSV3
    
    subgraph "Configuration Example"
        CFG["appsettings.json:<br/>{<br/>  'SafeSecretsVault': {<br/>    'VaultPath': '/vault',<br/>    'EncryptionMethod': 'AES256',<br/>    'HashAlgorithm': 'SHA256'<br/>  },<br/>  'Database': {<br/>    'Provider': 'SQLite',<br/>    'EncryptionEnabled': true<br/>  }<br/>}"]
    end
    
    SSV2 --> CFG
    
    %% Styling
    classDef frontendClass fill:#61dafb,stroke:#20232a,stroke-width:2px
    classDef wasmClass fill:#512da8,stroke:#311b92,stroke-width:2px,color:#fff
    classDef ssvClass fill:#d32f2f,stroke:#b71c1c,stroke-width:2px,color:#fff
    classDef sharedClass fill:#ff9800,stroke:#e65100,stroke-width:2px,color:#fff
    classDef sqlClass fill:#00bcd4,stroke:#006064,stroke-width:2px,color:#fff
    classDef dataClass fill:#4caf50,stroke:#1b5e20,stroke-width:2px,color:#fff
    classDef secClass fill:#9c27b0,stroke:#4a148c,stroke-width:2px,color:#fff
    classDef storageClass fill:#8bc34a,stroke:#33691e,stroke-width:2px,color:#fff
    classDef nodeClass fill:#689f38,stroke:#33691e,stroke-width:2px,color:#fff
    classDef configClass fill:#ffc107,stroke:#f57c00,stroke-width:2px
    
    class FE1,FE2,FE3 frontendClass
    class WASM1,WASM2,WASM3,WASM4 wasmClass
    class SSV1,SSV2,SSV3,SSV4 ssvClass
    class SE1,SE2,SE3 sharedClass
    class SQL1,SQL2,SQL3,SQL4 sqlClass
    class DS1,DS2,DS3 dataClass
    class SEC1,SEC2,SEC3,SEC4 secClass
    class SP1,SP2,SP3 storageClass
    class NODE1,NODE2,NODE3,NODE4 nodeClass
    class CFG configClass
