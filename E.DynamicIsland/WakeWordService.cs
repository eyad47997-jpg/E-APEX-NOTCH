using System.Globalization;
using System.Speech.Recognition;
using System.Speech.Synthesis;

namespace E.DynamicIsland;

public sealed class WakeWordService : IDisposable
{
    private SpeechRecognitionEngine? _engine;
    private SpeechSynthesizer? _speaker;
    private DateTime _commandUntil;
    private bool _arabicRecognition;
    private string? _arabicVoiceName;
    private string? _englishVoiceName;
    public event Action? WakeDetected;
    public event Action<string>? CommandDetected;
    public bool Enabled => _engine is not null;
    public string Language { get; private set; } = "";

    public void Enable(string language = "English")
    {
        if (Enabled) return;
        var recognizers = SpeechRecognitionEngine.InstalledRecognizers();
        var requested = language == "Arabic" ? "ar" : "en";
        var selected = recognizers.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == requested)
            ?? throw new InvalidOperationException(language + " speech recognition is not installed in Windows.");
        var arabicRecognition = selected.Culture.TwoLetterISOLanguageName == "ar";
        var phrases = arabicRecognition
            ? new[] { "هاي أبيكس", "يا أبيكس", "افتح الإعدادات", "ارفع الصوت", "وطي الصوت", "لقطة شاشة", "ابدأ تسجيل الشاشة", "أوقف تسجيل الشاشة", "اقفل الشاشة", "الساعة كام" }
            : new[] { "hey apex", "hay apex", "open settings", "open explorer", "volume up", "volume down", "mute", "play music", "take screenshot", "start recording", "stop recording", "lock screen", "what is the time" };
        var engine = new SpeechRecognitionEngine(selected);
        try
        {
            var builder = new GrammarBuilder { Culture = selected.Culture };
            builder.Append(new Choices(phrases));
            engine.LoadGrammar(new Grammar(builder));
            engine.SpeechRecognized += OnSpeechRecognized;
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeAsync(RecognizeMode.Multiple);
            var speaker = new SpeechSynthesizer();
            speaker.SetOutputToDefaultAudioDevice();
            _arabicVoiceName = speaker.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.Name.Equals("ar-EG", StringComparison.OrdinalIgnoreCase))?.VoiceInfo.Name
                ?? speaker.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "ar")?.VoiceInfo.Name;
            _englishVoiceName = speaker.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "en")?.VoiceInfo.Name;
            _arabicRecognition = arabicRecognition;
            _speaker = speaker; _engine = engine; Language = selected.Culture.Name;
        }
        catch
        {
            engine.SpeechRecognized -= OnSpeechRecognized;
            try { engine.RecognizeAsyncCancel(); } catch { }
            engine.Dispose();
            throw;
        }
    }

    private void OnSpeechRecognized(object? sender, SpeechRecognizedEventArgs e)
    {
        var text = e.Result.Text.Trim().ToLowerInvariant();
        if (text is "hey apex" or "hay apex" or "هاي أبيكس" or "يا أبيكس")
        {
            if (e.Result.Confidence < 0.60) return;
            _commandUntil = DateTime.UtcNow.AddSeconds(8);
            WakeDetected?.Invoke();
            return;
        }
        if (e.Result.Confidence < 0.55 || DateTime.UtcNow > _commandUntil) return;
        _commandUntil = DateTime.MinValue;
        CommandDetected?.Invoke(text);
    }

    public bool CanSpeakSelectedLanguage => _arabicRecognition ? _arabicVoiceName is not null : _englishVoiceName is not null;
    public void SpeakAcknowledgement() => SpeakText(_arabicRecognition ? "أنا معاك، قول لي عايز إيه." : "I'm listening.", _arabicRecognition ? "Arabic" : "English");
    public void SpeakResult(string arabic, string english = "Done") => Speak(_arabicRecognition ? arabic : english);
    public bool SpeakText(string text, string language)
    {
        try
        {
            _speaker ??= new SpeechSynthesizer();
            _speaker.SetOutputToDefaultAudioDevice();
            var culture = language == "Arabic" ? "ar" : "en";
            var voice = _speaker.GetInstalledVoices().FirstOrDefault(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == culture)?.VoiceInfo.Name;
            if (voice is null) return false;
            _speaker.SpeakAsyncCancelAll();
            _speaker.SelectVoice(voice);
            _speaker.SpeakAsync(text[..Math.Min(text.Length, 900)]);
            return true;
        }
        catch { return false; }
    }
    private void Speak(string phrase)
    {
        if (_speaker is null) return;
        var voice = _arabicRecognition ? _arabicVoiceName : _englishVoiceName;
        if (voice is null) return;
        try { _speaker.SpeakAsyncCancelAll(); _speaker.SelectVoice(voice); _speaker.SpeakAsync(phrase); }
        catch { /* Text remains visible when a speech output device is unavailable. */ }
    }
    public void Disable()
    {
        var engine = _engine; _engine = null;
        if (engine is not null)
        {
            engine.SpeechRecognized -= OnSpeechRecognized;
            try { engine.RecognizeAsyncCancel(); } catch { }
            engine.Dispose();
        }
        _speaker?.SpeakAsyncCancelAll(); _speaker?.Dispose(); _speaker = null;
        _arabicVoiceName = null; _englishVoiceName = null;
        _commandUntil = DateTime.MinValue;
    }
    public void Dispose() => Disable();
}
