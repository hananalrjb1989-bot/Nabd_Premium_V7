# نبض — نسخة تطوير أولية
المتطلبات: .NET SDK 8، Node.js 22، npm. فك الضغط ثم شغل START.bat أو افتح نافذتي terminal:
- `dotnet run --project Backend/Nabd.API --urls http://localhost:5080`
- داخل Frontend: `npm install` ثم `npm start`
- افتح http://localhost:4200 في نافذتين (الثانية خاصة Incognito). الحسابات test1 إلى test5، كلمة المرور Nabd123!
- اختبر إرسال رسالة في القاعة العامة، واستطلاعاً وتصويتاً، ثم اكتب «أقترح الأحد» و«الأحد مناسب» من حسابين واضغط تحويل المقترحات إلى استطلاع.
- عنوان الخادم في Frontend/src/main.ts (BASE). البيانات محفوظة في ملف JSON داخل مجلد تشغيل API.
## حدود النسخة
لم يتم بناء أو تشغيل المشروع هنا: .NET SDK غير متاح. هذه نسخة أولية وليست تسليماً مطابقاً لكل المتطلبات. التخزين JSON بدلاً من SQLite، والتوافق يعتمد على كلمات مفتاحية وتشابه Jaccard لا TF-IDF. لا يوجد اختبار حمل أو اختبارات وحدة وتكامل، ولا تجميع أصوات نصف ثانية، ولا resolver أو مدقق اسم غرفة غير متزامن أو تخزين مؤقت لقائمة الغرف، ولا سجل قرارات مستقل. دعم PWA أولي يحتاج اختبار تثبيت وقطع الشبكة. لا تستخدم حسابات التجربة أو مفتاح JWT الافتراضي في الإنتاج. لا توجد قياسات أداء مثبتة. التقرير يؤجل إلى ما بعد التشغيل.

## النسخة المعاد تصميمها
واجهة محادثة بثلاثة أعمدة وفق نمط تطبيقات الدردشة، مع دخول تجريبي سريع للحسابين. الجلسة محفوظة في sessionStorage لكل تبويب أثناء إعادة تحميله. افتح نافذة خفية للحساب الثاني أو سجّل الخروج منه وحده. لا تستخدم حسابات التجربة في نشر عام. افتح Backend/Nabd.API/Nabd.API.csproj في Visual Studio أو شغّل START.bat. عنوان الخادم 5080 والواجهة 4200. لا تشغل النسختين معاً على المنافذ نفسها. لم يتم اختبار البناء في بيئة الإنشاء؛ لا يزال التخزين JSON والميزات والاختبارات المذكورة أعلاه بحاجة للاستكمال.

## إصلاح التحديث اللحظي
تم تحويل الرسائل والاستطلاعات والتوافق إلى Angular Signals وربط أحداث الرسائل والتصويت بـ NgZone وmarkForCheck. تم تحديث نسخة Service Worker. لم يتم اختبار التشغيل فعلياً. أوقف النسخة القديمة وافتح الجديدة، ثم اختبر حسابين دون تحديث الصفحة. إذا ظهرت نسخة قديمة امسح بيانات الموقع localhost:4200.

## V4 Premium
Visual redesign of V3: responsive layout, new login hero, message bubbles, status indicator, feature cards. Backend unchanged. Runtime verification still required; previous limitations remain. On narrow screens open the features using the features button.

## V5
Fixes: reactive directory and live updates, continuous reconnect, room rejoin, Arabic errors, conservative day-aware proposal grouping, NABD INSIGHT / NABD POLL. SQLite stores a serialized state snapshot (not normalized tables). New database starts empty apart from demo rooms. Run START.bat or use Visual Studio terminal and npm start separately. Runtime tests and load benchmarks remain pending; poll batch persistence and full PWA/RxJS requirements are not certified.


## V6 — Message status
Own confirmed messages show one check after the server returns or broadcasts the saved message. Pending messages show a clock; unconfirmed sends show a retry button. Retry reuses clientId. No delivery/read receipt is claimed. Pending drafts are in memory only.
