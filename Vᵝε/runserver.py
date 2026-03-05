"""
ملف تشغيل التطبيق في Visual Studio 2026
"""

import sys
import os

# إضافة المسار الحالي
sys.path.insert(0, os.path.dirname(__file__))

if __name__ == "__main__":
    print("🚀 تشغيل Kyber Post-Quantum Cryptography Demo\n")
    
    # تشغيل العرض التوضيحي
    import kyber_implementation
    kyber_implementation.demonstrate_kyber()
    
    input("\n\nاضغط Enter للخروج...")