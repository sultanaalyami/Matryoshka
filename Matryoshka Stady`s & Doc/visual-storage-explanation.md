```mermaid
graph TB
    subgraph "📊 البيانات الأساسية - Core Data"
        CD1["المهمة نفسها<br/>Name, Status, Dates..."]
        CD2["العلاقات الهرمية<br/>Parent-Child Relations"]
    end
    
    subgraph "🎨 البيانات المرئية - Visual Data"
        VD1["الموضع على الشاشة<br/>X, Y Position"]
        VD2["الحجم<br/>Width, Height"]
        VD3["الألوان<br/>Background, Border, Text"]
        VD4["الأيقونات<br/>Icon Reference"]
        VD5["الخطوط<br/>Font, Size, Style"]
        VD6["الحركات<br/>Animations, Transitions"]
        VD7["الاتصالات<br/>Lines, Arrows"]
    end
    
    subgraph "💾 التخزين في قاعدة البيانات"
        DB1[("جدول MainTasks<br/>البيانات الأساسية")]
        DB2[("جدول TaskViewMeta<br/>معلومات العرض المرئي")]
        DB3[("جدول DomLayoutInstructions<br/>تعليمات DOM")]
    end
    
    CD1 --> DB1
    CD2 --> DB1
    
    VD1 --> DB2
    VD2 --> DB2
    VD3 --> DB2
    VD4 --> DB2
    VD5 --> DB2
    VD6 --> DB3
    VD7 --> DB3
    
    DB1 -.FK TaskID.-> DB2
    DB1 -.FK TaskID.-> DB3
    
    classDef coreClass fill:#64B5F6,stroke:#1976D2,stroke-width:2px,color:#fff
    classDef visualClass fill:#81C784,stroke:#388E3C,stroke-width:2px,color:#fff
    classDef dbClass fill:#FFB74D,stroke:#F57C00,stroke-width:2px,color:#fff
    
    class CD1,CD2 coreClass
    class VD1,VD2,VD3,VD4,VD5,VD6,VD7 visualClass
    class DB1,DB2,DB3 dbClass
