using System.Globalization;
using System.Text.RegularExpressions;

namespace E.DynamicIsland;

public sealed class Assistant(IslandState state)
{
    public string Handle(string text)
    {
        var answer = TryHandle(text);
        if (answer is not null) return answer;
        return state.VoiceLanguage == "Arabic"
            ? "أقدر أساعدك في الوقت وحالة الجهاز والتصاميم والصوت وبعض أوامر الكمبيوتر."
            : "I can help with time, device status, designs, audio and some PC commands.";
    }
    public string? TryHandle(string text)
    {
        var t = text.Trim().ToLowerInvariant();
        string Say(string ar, string en) => state.VoiceLanguage == "Arabic" ? ar : en;
        bool Has(params string[] words) => words.Any(t.Contains);
        if (t.Length == 0) return Say("اكتب سؤالك أو طلبك.", "Type a question or command.");
        var math = Regex.Match(t, @"^(-?\d+(?:[.,]\d+)?)\s*([+\-*/×÷])\s*(-?\d+(?:[.,]\d+)?)\??$");
        if (math.Success && double.TryParse(math.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture, out var a) &&
            double.TryParse(math.Groups[3].Value.Replace(',', '.'), CultureInfo.InvariantCulture, out var b))
        {
            var answer = math.Groups[2].Value switch { "+" => a + b, "-" => a - b, "*" or "×" => a * b, "/" or "÷" when b != 0 => a / b, _ => double.NaN };
            return double.IsNaN(answer) ? Say("ما ينفعش نقسم على صفر.", "Division by zero is undefined.") : answer.ToString("0.####", CultureInfo.InvariantCulture);
        }
        if (Has("أهلا", "اهلا", "هاي", "hello", "hi apex")) return Say("أهلاً! اسألني أو اطلب مني أتحكم في الجزيرة.", "Hi! Ask me a question or tell me what to do with the island.");
        if (Has("مين المطور", "من المطور", "who made", "developer")) return Say("مطور البرنامج EYAD.", "The app was developed by EYAD.");
        if (Has("الذكاء الاصطناعي", "what is ai")) return Say("الذكاء الاصطناعي برامج تتعلم أنماطًا من البيانات لتساعد في فهم الكلام والصور وحل المشكلات.", "AI is software that learns patterns from data to help understand language and images and solve problems.");
        if (Has("يعني ايه الجزيرة", "what is dynamic island")) return Say("الجزيرة شريط صغير أعلى الشاشة يعرض معلومات وأزرار سريعة، ويتوسع لما تضغط عليه.", "The island is a compact status panel at the top of the screen that expands when clicked.");
        if (Has("اربط التليفون", "اوصل التليفون", "connect phone", "pair phone")) return Say("فعّل التحكم من الهاتف في Design Studio، واضغط Pair browser، واكتب الرمز على هاتفك في نفس شبكة الواي فاي.", "Enable phone control in Design Studio, tap Pair browser, then enter the code on a phone on the same Wi-Fi.");
        if (Has("التصاميم", "تغيير الشكل", "change design", "themes")) return Say("اختار تصميمًا من Design Studio أو احفظ تصميمك الخاص.", "Choose a preset in Design Studio or save your own design.");
        if (Has("الساعة", "الوقت", "what time", "time is it")) return Say("الساعة دلوقتي " + state.Clock + ".", "The time is " + state.Clock + ".");
        if (Has("التاريخ", "date today", "today's date")) return Say("النهارده " + DateTime.Now.ToString("d", new CultureInfo("ar-EG")) + ".", "Today is " + DateTime.Now.ToString("D", CultureInfo.CurrentCulture) + ".");
        if (Has("رام", "memory", "ram")) return Say($"استهلاك الرام {state.Ram:F0}٪.", $"Memory usage is {state.Ram:F0}%.");
        if (Has("cpu", "معالج", "processor")) return Say($"استهلاك المعالج {state.Cpu:F0}٪.", $"CPU usage is {state.Cpu:F0}%.");
        if (Has("هالوين", "halloween")) { state.ApplyPreset("Halloween Night"); return Say("فعّلت تصميم هالوين.", "Halloween Night is on."); }
        if (Has("شتوي", "winter frost")) { state.ApplyPreset("Winter Frost"); return Say("فعّلت التصميم الشتوي.", "Winter Frost is on."); }
        if (Has("بنفسج", "purple")) { state.ApplyPreset("Purple Galaxy"); return Say("فعّلت التصميم البنفسجي.", "Purple Galaxy is on."); }
        if (Has("وطي", "قلل الصوت", "volume down")) { WindowsControl.VolumeDown(); return Say("قللت الصوت خطوة.", "Volume down one step."); }
        if (Has("علي الصوت", "زوّد الصوت", "volume up")) { WindowsControl.VolumeUp(); return Say("عليت الصوت خطوة.", "Volume up one step."); }
        if (Has("اكتم", "mute")) { WindowsControl.Mute(); return Say("بدلت حالة كتم الصوت.", "Toggled mute."); }
        if (Has("شغّل الأغاني", "شغل الأغاني", "pause", "play music")) { WindowsControl.MediaPlayPause(); return Say("بعت أمر التشغيل أو الإيقاف.", "Sent play or pause."); }
        if (Has("افتح", "open "))
            foreach (var (word, app) in new[] { ("إعدادات", "settings"), ("settings", "settings"), ("مفكرة", "notepad"), ("notepad", "notepad"), ("حاسبة", "calculator"), ("calculator", "calculator"), ("الملفات", "explorer"), ("explorer", "explorer") })
                if (t.Contains(word))
                {
                    var result = WindowsControl.Open(app);
                    return result.StartsWith("Opened", StringComparison.Ordinal)
                        ? Say("فتحت التطبيق.", "I opened the app.")
                        : Say("ما قدرتش أفتح التطبيق.", "I couldn't open the app.");
                }
        return null;
    }
}
