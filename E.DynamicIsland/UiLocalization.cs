using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace E.DynamicIsland;

internal static class UiLocalization
{
    public static bool IsArabic => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";
    private static readonly Dictionary<string, string> English = new()
    {
        ["لوحة التحكم · تصميم EYAD"] = "Control Center · by EYAD",
        ["الرئيسية"] = "Home", ["جزيرتك، على طريقتك"] = "Your island, your way",
        ["حرّك الماوس أعلى الشاشة، أو افتح الجزيرة من هنا مباشرة."] = "Move the pointer to the top of the screen, or open the island here.",
        ["إظهار الجزيرة الآن"] = "Show island now", ["خليها ظاهرة دائمًا"] = "Always show island",
        ["حالة الجهاز"] = "Device status", ["التصميم الحالي"] = "Current design",
        ["غيّر الشكل والألوان من تبويب التصميم."] = "Change the shape and colors in Design.",
        ["الحالة"] = "Status", ["التصميم"] = "Design", ["معاينة مباشرة"] = "Live preview",
        ["اختار الشكل اللي يعجبك"] = "Choose a look you like",
        ["18 شكل جاهز، ومعاهم الأشكال اللي تحفظها بنفسك."] = "18 presets plus your saved designs.",
        ["تطبيق التصميم"] = "Apply design", ["حذف تصميمي"] = "Delete my design",
        ["الخلفية والألوان"] = "Background and colors", ["لون الخلفية"] = "Background color",
        ["اللون الرئيسي"] = "Accent color", ["لون النص"] = "Text color", ["العرض"] = "Width",
        ["عرض الجزيرة وهي مغلقة"] = "Closed island width", ["الشفافية"] = "Opacity", ["حفظ التصميم"] = "Save design",
        ["الهاتف"] = "Phone", ["اربط هاتفك باللابتوب"] = "Pair your phone with this PC",
        ["الخطوات كلها هنا: نفس شبكة Wi-Fi، فعّل التحكم، ثم اضغط إنشاء رمز الربط."] = "Use the same Wi-Fi, enable phone control, then create a pairing code.",
        ["تفعيل التحكم من الهاتف على هذه الشبكة"] = "Enable phone control on this network",
        ["إنشاء عنوان ورمز الربط"] = "Create address and pairing code", ["عنوان الهاتف"] = "Phone address",
        ["فعّل التحكم واضغط إنشاء الرمز"] = "Enable control and create a code", ["نسخ العنوان"] = "Copy address",
        ["رمز الربط"] = "Pairing code", ["صالح لدقيقتين. لا تشاركه مع أحد."] = "Valid for two minutes. Do not share it.",
        ["امسح QR لفتح صفحة الهاتف"] = "Scan QR to open the phone page",
        ["بعد فتح الصفحة، أدخل رمز الـ6 أرقام الظاهر بالأعلى."] = "Then enter the six-digit code shown above.",
        ["على الموبايل"] = "On your phone",
        ["افتح العنوان الظاهر في Chrome أو Safari، ثم اكتب الرمز واضغط «ربط». اترك البرنامج مفتوحًا على اللابتوب."] = "Open the shown address in Chrome or Safari, enter the code and tap Pair. Keep the PC app running.",
        ["الاتصال محلي عبر HTTP. استخدم شبكة تثق بها، ولا تفتح المنفذ على الإنترنت."] = "This is a local HTTP connection. Use a trusted network and do not expose the port to the internet.",
        ["التحكم السريع"] = "Quick controls", ["الصوت والوسائط"] = "Audio and media",
        ["− خفض الصوت"] = "− Volume down", ["+ رفع الصوت"] = "+ Volume up", ["كتم"] = "Mute",
        ["السابق"] = "Previous", ["تشغيل / إيقاف"] = "Play / pause", ["التالي"] = "Next",
        ["أدوات سريعة"] = "Quick tools", ["لقطة شاشة"] = "Screenshot", ["تسجيل الشاشة"] = "Screen recording",
        ["الإعدادات"] = "Settings", ["الملفات"] = "Files", ["الحاسبة"] = "Calculator", ["قفل الشاشة"] = "Lock screen",
        ["🎮 تبديل وضع اللعب"] = "🎮 Toggle gaming mode", ["المكالمات"] = "Calls",
        ["الأزرار ترسل اختصارات إلى Teams أو Zoom. تأكد من الحالة داخل تطبيق المكالمة."] = "These buttons send shortcuts to Teams or Zoom. Check the state in the call app.",
        ["تبديل الميكروفون"] = "Toggle microphone", ["تبديل الكاميرا"] = "Toggle camera",
        ["الظهور والتشغيل"] = "Visibility and startup", ["شكل الجزيرة عند أعلى الشاشة"] = "Island shape at the top of the screen",
        ["حجم النوتش ومحتواه"] = "Notch size and content", ["اختر حجمًا جاهزًا، ثم حدد المعلومات الظاهرة في الشريط الصغير."] = "Choose a size, then pick what appears in the compact island.",
        ["صغير"] = "Small", ["متوسط"] = "Medium", ["كبير"] = "Large", ["الساعة"] = "Clock", ["البطارية"] = "Battery", ["الصلاة القادمة"] = "Next prayer", ["اسم الوسائط"] = "Media title", ["المعالج والذاكرة"] = "CPU and RAM",
        ["Notch · متصل بالحافة"] = "Notch · attached", ["Island · عائم"] = "Island · floating",
        ["تأخير الظهور عند رفع الماوس"] = "Hover reveal delay", ["تذكر آخر لوحة مفتوحة"] = "Remember last panel",
        ["إخفاء الجزيرة تمامًا عند إبعاد الماوس"] = "Hide island completely when the pointer leaves",
        ["عرض الساعة بنظام 12 ساعة"] = "Use 12-hour clock", ["تشغيل مع ويندوز"] = "Start with Windows",
        ["إظهار الجزيرة دائمًا"] = "Always show island", ["التشغيل في الخلفية مع أيقونة شريط النظام"] = "Run in background with a tray icon",
        ["Gaming Mode: تقليل تحديثات الخلفية وإخفاء معاينة الوسائط"] = "Gaming mode: reduce background updates and hide media preview",
        ["المساعد والشخصية"] = "Assistant and character", ["تفعيل الميكروفون ونداء HEY APEX"] = "Enable microphone and HEY APEX",
        ["انطق ردود المساعد"] = "Speak assistant responses", ["اختبر النطق"] = "Test voice",
        ["لغة المساعد والأوامر"] = "Assistant and command language", ["لغة الجزيرة"] = "Island language", ["اختار شكل الروبوت"] = "Choose robot style",
        ["تطبيق المكالمات"] = "Call app", ["اختصارات لوحة المفاتيح"] = "Keyboard shortcuts",
        ["تفعيل الاختصارات"] = "Enable shortcuts", ["اضغط Ctrl+Alt مع المفتاح الذي تختاره لكل أمر."] = "Press Ctrl+Alt with your chosen key for each command.",
        ["إظهار الجزيرة"] = "Show island", ["لقطة الشاشة"] = "Screenshot", ["التسجيل"] = "Recording",
        ["الإعدادات تُحفظ تلقائيًا."] = "Settings are saved automatically.",
        ["الجزيرة ظاهرة أعلى الشاشة."] = "The island is visible at the top of the screen.",
        ["تم إنشاء رمز ربط جديد."] = "A new pairing code was created.",
        ["تم نسخ عنوان الهاتف."] = "Phone address copied."
    };

    public static string Translate(string value) => IsArabic ? value : English.GetValueOrDefault(value, value);
    public static void Apply(Window window)
    {
        if (IsArabic) return;
        window.FlowDirection = System.Windows.FlowDirection.LeftToRight;
        Walk(window);
    }
    private static void Walk(DependencyObject root)
    {
        if (root is TextBlock text && !BindingOperations.IsDataBound(text, TextBlock.TextProperty)) text.Text = Translate(text.Text);
        if (root is ContentControl content && content.Content is string label) content.Content = Translate(label);
        if (root is HeaderedContentControl header && header.Header is string title) header.Header = Translate(title);
        foreach (var child in LogicalTreeHelper.GetChildren(root))
            if (child is DependencyObject node) Walk(node);
    }
}
