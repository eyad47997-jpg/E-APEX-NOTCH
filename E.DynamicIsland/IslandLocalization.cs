using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace E.DynamicIsland;

internal static class IslandLocalization
{
    private static readonly Dictionary<string, string> Arabic = new()
    {
        ["Tap to open"] = "اضغط للفتح", ["Your space, one touch away"] = "كل أدواتك بلمسة واحدة",
        ["Everything ready when you need it"] = "جاهزة وقت ما تحتاجها",
        ["HOME"] = "الرئيسية", ["MEDIA"] = "الوسائط", ["PRAYER"] = "الصلاة", ["CHAT"] = "الرسائل", ["AI"] = "المساعد",
        ["⚙  Studio"] = "⚙  التصميم", ["−  Volume"] = "−  صوت", ["+  Volume"] = "+  صوت",
        ["🎙 Toggle call mic"] = "🎙 تبديل الميكروفون", ["▣ Toggle camera"] = "▣ تبديل الكاميرا",
        ["Shot"] = "لقطة", ["Lock"] = "قفل", ["CPU USAGE"] = "المعالج", ["MEMORY"] = "الذاكرة",
        ["QUICK ACCESS"] = "وصول سريع", ["📁 Files"] = "📁 الملفات", ["⚙ Settings"] = "⚙ الإعدادات",
        ["✎ Notes"] = "✎ ملاحظات", ["▦ Calc"] = "▦ الحاسبة", ["◷ Calendar & timer"] = "◷ التقويم والمؤقت",
        ["Prayer times"] = "مواقيت الصلاة", ["For your chosen city"] = "حسب مدينتك", ["NEXT PRAYER"] = "الصلاة القادمة",
        ["Set your city"] = "حدد مدينتك", ["Choose a city in Apex Hub"] = "اختر مدينتك من Apex Hub",
        ["Fajr"] = "الفجر", ["Sunrise"] = "الشروق", ["Dhuhr"] = "الظهر", ["Asr"] = "العصر", ["Maghrib"] = "المغرب", ["Isha"] = "العشاء",
        ["City & calculation method"] = "المدينة وطريقة الحساب", ["Refresh prayer times"] = "تحديث المواقيت",
        ["NOW PLAYING"] = "المشغّل الآن", ["No active media"] = "لا توجد وسائط نشطة", ["Controls stay available. Your player must support Windows media commands."] = "التحكم متاح دائمًا إذا كان المشغّل يدعم أوامر وسائط ويندوز.",
        ["PHONE ↔ PC"] = "الهاتف ↔ الكمبيوتر", ["Pair your phone, then send a message. Incoming phone messages appear above the island."] = "اربط هاتفك وأرسل رسالة؛ رسائل الهاتف تظهر أعلى الجزيرة.",
        ["Send to phone ↗"] = "إرسال للهاتف ↗", ["E APEX ASSISTANT"] = "مساعدك الذكي", ["What can I help with?"] = "أساعدك بإيه؟", ["Send  ↗"] = "إرسال ↗",
        ["CALENDAR & TIMER"] = "التقويم والمؤقت", ["Reset"] = "إعادة ضبط", ["DESIGN STUDIO"] = "استوديو التصميم",
        ["Make it yours"] = "خليها شبهك", ["Preset"] = "التصميم", ["Width"] = "العرض", ["Closed width"] = "العرض عند الإغلاق",
        ["Opacity"] = "الشفافية", ["Background"] = "الخلفية", ["Island language"] = "لغة الجزيرة",
        ["Start when I sign in to Windows"] = "التشغيل مع ويندوز", ["Always show island"] = "إظهار الجزيرة دائمًا",
        ["Enable HEY APEX microphone"] = "تفعيل ميكروفون HEY APEX", ["Run in background with tray icon"] = "التشغيل في الخلفية",
        ["Phone control on this Wi-Fi (optional)"] = "التحكم من الهاتف على هذه الشبكة",
        ["Enable keyboard shortcuts"] = "تفعيل الاختصارات", ["Full Studio"] = "لوحة التحكم", ["Pair browser"] = "ربط الهاتف",
        ["Save theme"] = "حفظ التصميم", ["Exit app"] = "خروج"
    };
    private static readonly Dictionary<string, string> English = Arabic.GroupBy(x => x.Value).ToDictionary(x => x.Key, x => x.First().Key);

    public static void Apply(Window window, string language) => Walk(window, language == "Arabic" ? Arabic : English);

    private static void Walk(DependencyObject root, Dictionary<string, string> map)
    {
        if (root is TextBlock text && !BindingOperations.IsDataBound(text, TextBlock.TextProperty))
            text.Text = map.GetValueOrDefault(text.Text, text.Text);
        if (root is ContentControl content && content.Content is string label)
            content.Content = map.GetValueOrDefault(label, label);
        if (root is HeaderedContentControl header && header.Header is string title)
            header.Header = map.GetValueOrDefault(title, title);
        foreach (var child in LogicalTreeHelper.GetChildren(root))
            if (child is DependencyObject node) Walk(node, map);
    }
}
