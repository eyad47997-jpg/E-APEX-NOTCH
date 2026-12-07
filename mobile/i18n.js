// The browser's language is the default; users can override it on this device.
const translations = new Map([
  ['غير متصل','Offline'],['متصل','Connected'],['إعادة الاتصال','Reconnecting'],
  ['ربط مؤقت برمز من 6 أرقام','Temporary pairing with a 6-digit code'],['اربط لوحة التحكم','Pair Control Center'],
  ['من الكمبيوتر، فعّل التحكم من الهاتف في Design Studio ثم اضغط «Pair browser» داخل الجزيرة. افتح العنوان المعروض من هاتفك على نفس الشبكة، واكتب الرمز خلال دقيقتين.','On your PC, enable phone control in Design Studio and select Pair browser. Open the shown address on your phone on the same network, then enter the code within two minutes.'],
  ['رمز من 6 أرقام','6-digit code'],['ربط','Pair'],
  ['الاتصال المحلي هنا عبر HTTP، لذلك استخدم شبكة Wi‑Fi تثق بها فقط. اقفل خيار التحكم من الهاتف بعد الانتهاء.','This local connection uses HTTP. Use only a Wi-Fi network you trust, and turn off phone control when you finish.'],
  ['التصميم','Design'],['الكمبيوتر','PC control'],['الرسائل','Messages'],['المساعد','Assistant'],['الجهاز','Device'],
  ['رسائل بين الهاتف واللابتوب','Messages between phone and PC'],['تظهر رسالة الهاتف أعلى الجزيرة مع علامة PHONE. الرسائل مؤقتة وتختفي عند إيقاف الربط.','Phone messages appear at the top of the island with a PHONE label. Messages are temporary and disappear when pairing ends.'],['اكتب رسالة للكمبيوتر','Type a message to the PC'],
  ['اختار تصميمك','Choose your design'],['اضغط على أي تصميم لتطبيقه فورًا على الجزيرة.','Select a design to apply it instantly.'],
  ['تصاميمي','My designs'],['الخلفيات','Backgrounds'],['تعديل مباشر','Live editor'],['الخلفية','Background'],['اللون الرئيسي','Accent color'],['العرض','Width'],['الشفافية','Opacity'],['طبّق التعديل','Apply changes'],['اسم التصميم الجديد','New design name'],['احفظ تصميمي','Save my design'],
  ['التحكم بالكمبيوتر','Control your PC'],['المعالج','CPU'],['الذاكرة','Memory'],['البطارية:','Battery:'],['الوسائط','Media'],['لا توجد أغنية نشطة','Nothing playing'],
  ['خفض الصوت −','Volume down −'],['رفع الصوت +','Volume up +'],['كتم الصوت','Mute'],['السابق','Previous'],['تشغيل / إيقاف','Play / pause'],['التالي','Next'],['الإعدادات','Settings'],['الملفات','Files'],['المفكرة','Notepad'],['الحاسبة','Calculator'],['تبديل الظهور الدائم','Toggle always visible'],['🎮 تبديل وضع اللعب','🎮 Toggle gaming mode'],['وضع اللعب مفعّل','Gaming Mode on'],['وضع اللعب متوقف','Gaming Mode off'],['🔒 قفل الشاشة','🔒 Lock screen'],
  ['المكالمة','Call'],['تطبيق المكالمة','Call app'],['تبديل الميكروفون','Toggle microphone'],['تبديل الكاميرا','Toggle camera'],
  ['مؤقت التركيز','Focus timer'],['5 دقائق','5 minutes'],['15 دقيقة','15 minutes'],['25 دقيقة','25 minutes'],['إيقاف / متابعة','Pause / resume'],['إعادة ضبط','Reset'],['وقتك بالدقائق (1–120)','Minutes (1–120)'],['ابدأ المؤقت','Start timer'],
  ['يدعم أوامر مصرية محددة للكمبيوتر والتصميم.','Supports specific Arabic and English PC and design commands.'],['اكتب طلبك هنا','Type your command here'],['إرسال','Send'],
  ['هذا الكمبيوتر','This PC'],['لوحة التحكم متصلة محليًا بالجزيرة.','Control Center is connected locally to the island.'],['فصل هذا المتصفح','Disconnect this browser'],
  ['لون سادة','Solid'],['ليل داكن','Midnight'],['مجرة','Galaxy'],['أورورا','Aurora'],['زجاج أزرق','Blue glass'],['غروب','Sunset'],['نيون','Neon'],['هالوين','Halloween'],['شتوي','Winter'],['زجاج سائل','Liquid glass'],
  ['لسه ما حفظتش تصاميم خاصة.','You have not saved a custom design yet.'],['حذف التصميم','Delete design'],['قفل شاشة الكمبيوتر الآن؟','Lock this PC now?'],['تبديل الكاميرا في تطبيق المكالمة الآن؟ تأكد من حالتها داخل التطبيق.','Toggle the camera in the call app now? Check its state in the app.'],
  ['لا توجد بطارية','No battery'],['تم تطبيق التعديل على الكمبيوتر','Changes applied on the PC'],['تم حفظ تصميمك','Design saved'],['اختار وقتًا من 1 إلى 120 دقيقة.','Choose a time from 1 to 120 minutes.'],
  ['محاولات كثيرة. حاول بعد دقيقة.','Too many attempts. Try again in a minute.'],['الرمز غير صحيح أو انتهت صلاحيته.','The code is incorrect or expired.'],['تم حذف التصميم','Design deleted']
]);
const reverse = new Map([...translations].map(([ar,en]) => [en,ar]));
const languageSelect = document.getElementById('language');
languageSelect.value = localStorage.getItem('apex_language') || 'en';
function activeLanguage() {
  return languageSelect.value === 'auto' ? (navigator.language.toLowerCase().startsWith('ar') ? 'ar' : 'en') : languageSelect.value;
}
function convert(value, language) {
  const trimmed = value.trim();
  const translated = (language === 'en' ? translations : reverse).get(trimmed);
  return translated ? value.replace(trimmed, translated) : value;
}
function localize(root = document.body) {
  const lang = activeLanguage();
  document.documentElement.lang = lang;
  document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    if (node.parentElement?.closest('script,style,#chat-messages,#device-messages')) continue;
    const result = convert(node.nodeValue, lang);
    if (node.nodeValue !== result) node.nodeValue = result;
  }
  for (const input of root.querySelectorAll?.('[placeholder],[title]') || []) {
    for (const attribute of ['placeholder','title']) {
      const value = input.getAttribute(attribute);
      if (value) input.setAttribute(attribute, convert(value, lang));
    }
  }
}
let translating = false;
new MutationObserver(() => {
  if (translating) return;
  translating = true;
  localize();
  translating = false;
}).observe(document.body, { childList:true, characterData:true, subtree:true });
languageSelect.addEventListener('change', () => {
  localStorage.setItem('apex_language', languageSelect.value);
  localize();
});
localize();
