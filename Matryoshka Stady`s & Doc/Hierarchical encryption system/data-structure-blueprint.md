```mermaid
erDiagram
    INSTANCE_KEY ||--o{ ENCRYPTION_LAYER : generates
    ENCRYPTION_LAYER ||--o{ ENCRYPTED_TABLE : creates
    ENCRYPTED_TABLE ||--o{ ENCRYPTED_FIELD : contains
    ENCRYPTED_FIELD ||--o{ ENCRYPTED_VALUE : stores
    ENCRYPTION_LAYER ||--|| FIELD_MAPPING : maintains
    ENCRYPTED_TABLE ||--o{ DECRYPTED_ROW : produces
    
    INSTANCE_KEY {
        string instanceKey PK "32 hex characters"
        string baseTimestamp "YYYYMMDDHHmmss"
        datetime createdAt "ISO 8601"
    }
    
    ENCRYPTION_LAYER {
        int layerNumber PK "1, 2, 3, ..."
        string tableName UK "tbl_xxxxx"
        string tableBaseName "MainTasks, ParentTasks, ..."
        string tableHash "64 hex chars - SHA256"
        string previousHash "64 hex chars or NULL"
        string fieldEncryptionKey "64 hex chars - SHA256"
        string timestamp "Unix timestamp"
        string seed "InstanceKey or PreviousHash + Timestamp"
    }
    
    ENCRYPTED_TABLE {
        string tableName PK "tbl_xxxxx_timestamp"
        int layerNumber FK "Reference to ENCRYPTION_LAYER"
        string createSQL "CREATE TABLE statement"
        datetime createdAt "ISO 8601"
    }
    
    ENCRYPTED_FIELD {
        string encryptedFieldName PK "fld_aaaaaaaaaaaa"
        string tableName FK "Reference to ENCRYPTED_TABLE"
        string originalFieldName "MainTaskID, Name, ..."
        string fieldHash "64 hex chars"
        string hashInput "tableHash + originalFieldName"
    }
    
    ENCRYPTED_VALUE {
        int rowId PK "Auto increment"
        string encryptedFieldName FK "Reference to ENCRYPTED_FIELD"
        string encryptedValue "AES encrypted + Base64"
        string originalValue "Before encryption"
        string encryptionAlgorithm "AES-256-CBC"
        string fieldEncryptionKey "64 hex chars"
    }
    
    FIELD_MAPPING {
        string encryptedFieldName PK "fld_aaaaaaaaaaaa"
        string originalFieldName "MainTaskID, Name, ..."
        string tableName FK "Reference to ENCRYPTED_TABLE"
    }
    
    DECRYPTED_ROW {
        int rowId PK "Auto increment"
        string tableName FK "Reference to ENCRYPTED_TABLE"
        json originalData "Decrypted JSON object"
        json encryptedData "Encrypted JSON object"
        boolean isValid "Validation status"
        datetime decryptedAt "ISO 8601"
    }
    
    MAIN_TASKS {
        string fld_abc123 PK "Encrypted MainTaskID"
        string fld_def456 "Encrypted InstanceKey"
        string fld_ghi789 "Encrypted Name"
        string fld_jkl012 "Encrypted CreatedAt"
        string fld_mno345 "Encrypted LastModifiedAt"
    }
    
    PARENT_TASKS {
        string fld_pqr678 PK "Encrypted ParentTaskID"
        string fld_stu901 FK "Encrypted MainTaskID"
        string fld_vwx234 "Encrypted InstanceKey"
        string fld_yza567 "Encrypted ParentTaskLevel"
        string fld_bcd890 "Encrypted ParentTaskParentID"
        string fld_efg123 "Encrypted Name"
        string fld_hij456 "Encrypted Status"
        string fld_klm789 "Encrypted CreatedAt"
        string fld_nop012 "Encrypted LastModifiedAt"
    }
    
    SUB_TASKS {
        string fld_qrs345 PK "Encrypted SubTaskID"
        string fld_tuv678 FK "Encrypted ParentTaskID"
        string fld_wxy901 "Encrypted InstanceKey"
        string fld_zab234 "Encrypted SubTaskLevel"
        string fld_cde567 "Encrypted Name"
        string fld_fgh890 "Encrypted Status"
        string fld_ijk123 "Encrypted CreatedAt"
        string fld_lmn456 "Encrypted LastModifiedAt"
    }
    
    TASK_VIEW_META {
        string fld_opq789 PK "Encrypted TaskID"
        string fld_rst012 "Encrypted TaskType"
        string fld_uvw345 "Encrypted InstanceKey"
        string fld_xyz678 "Encrypted XPosition"
        string fld_abc901 "Encrypted YPosition"
        string fld_def234 "Encrypted Width"
        string fld_ghi567 "Encrypted Height"
        string fld_jkl890 "Encrypted Color"
        string fld_mno123 "Encrypted IconRef"
    }
    
    SYNC_INFO {
        string fld_pqr456 PK "Encrypted ID"
        string fld_stu789 "Encrypted LastSync"
        string fld_vwx012 "Encrypted SyncStatus"
    }
    
    ENCRYPTED_TABLE ||--|| MAIN_TASKS : "is"
    ENCRYPTED_TABLE ||--|| PARENT_TASKS : "is"
    ENCRYPTED_TABLE ||--|| SUB_TASKS : "is"
    ENCRYPTED_TABLE ||--|| TASK_VIEW_META : "is"
    ENCRYPTED_TABLE ||--|| SYNC_INFO : "is"
