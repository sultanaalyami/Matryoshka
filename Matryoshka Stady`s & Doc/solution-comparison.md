```mermaid
graph TB
    subgraph "❌ الحلول التقليدية"
        T1["Trello / Asana<br/>☁️ سحابي فقط<br/>🔓 تشفير عادي<br/>💰 اشتراك شهري"]
        T2["Todoist / ClickUp<br/>📶 يحتاج إنترنت<br/>🔒 بياناتك عند الغير<br/>⚠️ خصوصية محدودة"]
        T3["Excel / Sheets<br/>📝 إدخال يدوي معقد<br/>🚫 بدون تشفير<br/>🔄 مزامنة يدوية"]
        T4["Notion / Jira<br/>💻 واجهة معقدة<br/>💸 غالي للفرق<br/>🌐 Online فقط"]
    end
    
    subgraph "✅ حلنا - Task Tree Management"
        O1["🔐 تشفير هرمي فريد<br/>كل طبقة مستقلة"]
        O2["💾 عمل محلي offline<br/>بياناتك عندك"]
        O3["⚡ واجهة بسيطة<br/>إدخال نصي سهل"]
        O4["🔄 مزامنة ذكية<br/>اختيارية وآمنة"]
        O5["🆓 مفتوح المصدر<br/>بدون اشتراكات"]
        O6["🎯 Aspire موحد<br/>تطوير واختبار سهل"]
    end
    
    T1 -.لا يوفر.-> O1
    T2 -.لا يوفر.-> O2
    T3 -.لا يوفر.-> O3
    T4 -.لا يوفر.-> O4
    T1 & T2 & T4 -.لا يوفر.-> O5
    T1 & T2 & T3 & T4 -.لا يوفر.-> O6
    
    classDef traditionalClass fill:#ef5350,stroke:#c62828,stroke-width:2px,color:#fff
    classDef ourClass fill:#66bb6a,stroke:#2e7d32,stroke-width:2px,color:#fff
    
    class T1,T2,T3,T4 traditionalClass
    class O1,O2,O3,O4,O5,O6 ourClass
