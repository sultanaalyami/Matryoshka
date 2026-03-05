import numpy as np
import matplotlib.pyplot as plt
from matplotlib.colors import LinearSegmentedColormap

def beta_equation(x, y):
    """
    معادلة رمز بيتا الفخم
    """
    # الجذع الرئيسي
    stem = np.abs(x - 2) - 0.3
    
    # الانحناء العلوي (أصغر)
    upper_curve = np.maximum(
        2 - x,
        np.sqrt((x - 4.2)**2 + (y - 6.5)**2) - 1.8
    )
    
    # الانحناء السفلي (أكبر)
    lower_curve = np.maximum(
        2 - x,
        np.sqrt((x - 4.5)**2 + (y - 3)**2) - 2.3
    )
    
    # الانحناء الداخلي العلوي
    inner_upper = -np.sqrt((x - 3.8)**2 + (y - 6.5)**2) + 1.0
    
    # الانحناء الداخلي السفلي
    inner_lower = -np.sqrt((x - 4.0)**2 + (y - 3)**2) + 1.3
    
    # دمج جميع المكونات
    result = np.minimum.reduce([
        stem,
        upper_curve,
        lower_curve,
        inner_upper,
        inner_lower
    ])
    
    return result

def create_beta_visualization(resolution=500):
    """
    إنشاء تصور فخم لرمز بيتا
    """
    # إنشاء الشبكة
    x = np.linspace(0, 8, resolution)
    y = np.linspace(0, 10, resolution)
    X, Y = np.meshgrid(x, y)
    
    # حساب المعادلة
    Z = beta_equation(X, Y)
    
    # إنشاء خريطة ألوان مخصصة فخمة
    colors = ['#FF6B35', '#F7931E', '#FDC830', '#4ECDC4', '#1A535C']
    n_bins = 100
    cmap = LinearSegmentedColormap.from_list('beta_gradient', colors, N=n_bins)
    
    # إنشاء الرسم
    plt.figure(figsize=(10, 12), facecolor='#0A0E27')
    ax = plt.gca()
    ax.set_facecolor('#0A0E27')
    
    # رسم الكونتور المملوء
    contour = plt.contourf(X, Y, Z, levels=50, cmap=cmap, alpha=0.9)
    
    # رسم الحدود
    plt.contour(X, Y, Z, levels=[0], colors='white', linewidths=3)
    
    # تحسين المظهر
    plt.title('β - Beta Symbol', fontsize=32, color='white', 
              fontweight='bold', pad=20)
    plt.axis('equal')
    plt.xlim(0, 8)
    plt.ylim(0, 10)
    
    # إخفاء المحاور للحصول على مظهر أنظف
    plt.axis('off')
    
    # إضافة شريط الألوان
    cbar = plt.colorbar(contour, fraction=0.046, pad=0.04)
    cbar.ax.tick_params(colors='white', labelsize=10)
    cbar.set_label('Distance Field', color='white', fontsize=12)
    
    plt.tight_layout()
    return plt.gcf()

def create_emoji_grid(resolution=20):
    """
    إنشاء شبكة الإيموجي للرمز
    """
    x = np.linspace(0, 8, resolution)
    y = np.linspace(10, 0, resolution)  # عكس Y للعرض الصحيح
    X, Y = np.meshgrid(x, y)
    
    Z = beta_equation(X, Y)
    
    # تحديد الألوان بناءً على القيم
    emojis = []
    for row in Z:
        emoji_row = ""
        for val in row:
            if val <= -0.5:
                emoji_row += "⬛"
            elif val <= 0:
                emoji_row += "🟦"
            elif val <= 0.5:
                emoji_row += "🟩"
            elif val <= 1:
                emoji_row += "🟨"
            else:
                emoji_row += "🟧"
        emojis.append(emoji_row)
    
    return "\n".join(emojis)

if __name__ == "__main__":
    print("=" * 50)
    print("رمز بيتا الفخم - Beta Symbol")
    print("=" * 50)
    
    # إنشاء التصور الرسومي
    print("\n🎨 جاري إنشاء التصور الرسومي...")
    fig = create_beta_visualization()
    plt.savefig('beta_symbol.png', dpi=300, facecolor='#0A0E27', 
                bbox_inches='tight')
    print("✅ تم حفظ الصورة: beta_symbol.png")
    
    # عرض شبكة الإيموجي
    print("\n📊 شبكة الإيموجي:")
    print(create_emoji_grid())
    
    # عرض الرسم
    plt.show()
    
    print("\n✨ تم الانتهاء بنجاح!")