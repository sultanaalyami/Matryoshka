```mermaid
graph TB
    subgraph "❓ المشكلة الأصلية"
        P1["المستخدم يريد إدارة مهام معقدة<br/>بشكل هرمي (شجرة مهام)"]
        P2["البيانات يجب أن تكون آمنة<br/>ومشفرة"]
        P3["يريد العمل محلياً (offline)<br/>مع إمكانية المزامنة"]
        P4["يحتاج واجهة سهلة<br/>لإدخال وعرض المهام"]
    end
    
    subgraph "💡 الحل المقترح"
        S1["نظام تشفير هرمي فريد<br/>كل طبقة تعتمد على السابقة"]
        S2["قاعدة بيانات SQLite محلية<br/>كل شيء مشفر"]
        S3["واجهات متعددة<br/>(React + Blazor)"]
        S4["API للمزامنة<br/>عند توفر الإنترنت"]
        S5["Aspire لتوحيد<br/>كل المكونات"]
    end
    
    subgraph "🎯 النتيجة النهائية"
        R1["المستخدم يدخل المهام نصياً<br/>بصيغة بسيطة"]
        R2["النظام يحولها لشجرة<br/>ويعرضها مرئياً"]
        R3["يحفظها مشفرة محلياً<br/>بدون إنترنت"]
        R4["يمكن المزامنة<br/>عبر الأجهزة"]
        R5["كل شيء يعمل من<br/>مكان واحد (Aspire)"]
    end
    
    P1 --> S1
    P2 --> S2
    P3 --> S3
    P4 --> S4
    P1 & P2 & P3 & P4 --> S5
    
    S1 --> R1
    S2 --> R2
    S3 --> R3
    S4 --> R4
    S5 --> R5
    
    classDef problemClass fill:#ef5350,stroke:#c62828,stroke-width:2px,color:#fff
    classDef solutionClass fill:#66bb6a,stroke:#2e7d32,stroke-width:2px,color:#fff
    classDef resultClass fill:#42a5f5,stroke:#1565c0,stroke-width:2px,color:#fff
    
    class P1,P2,P3,P4 problemClass
    class S1,S2,S3,S4,S5 solutionClass
    class R1,R2,R3,R4,R5 resultClass
