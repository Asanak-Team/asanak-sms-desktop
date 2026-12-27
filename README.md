<div align="right" dir="rtl">

# پنل دسکتاپ پیامک آسانک (Asanak SMS Panel)

یک کلاینت دسکتاپ مدرن، سبک و مستقل (بدون وابستگی خارجی / Zero-Dependency) برای ارسال و مدیریت پیامک از طریق **وب‌سرویس REST نسخه ۲ آسانک**، ساخته‌شده با **C# / WPF (.NET Framework 4.6.2)** و فونت **Vazirmatn**.

</div>

<p align="center">
  <img alt="Platform" src="https://img.shields.io/badge/Platform-Windows-0078D6?style=flat-square&logo=windows" />
  <img alt="Framework" src="https://img.shields.io/badge/.NET%20Framework-4.6.2-512BD4?style=flat-square&logo=dotnet" />
  <img alt="UI" src="https://img.shields.io/badge/UI-WPF%20RTL-2B579A?style=flat-square" />
  <img alt="License" src="https://img.shields.io/badge/License-MIT-green?style=flat-square" />
</p>

<div align="right" dir="rtl">

---

## ویژگی‌ها

- **ارسال پیامک تکی (`sendsms`)** — همراه با محاسبه هوشمند تعداد کاراکتر و پارت پیامک (یونیکد / لاتین) و مدیریت بلک‌لیست.
- **ارسال پیامک گروهی** — پشتیبانی از ورود چندشماره با جداکننده‌های مختلف، حذف تکراری‌ها و ایمپورت از فایل اکسل/CSV با پنجره انتخاب ستون.
- **ارسال پیامک نظیربه‌نظیر (`p2psendsms`)** — ارسال پیام‌های اختصاصی به ازای هر مخاطب با پشتیبانی کامل از ایمپورت/اکسپورت اکسل و نمایش شناسه و نتیجه هر ردیف.
- **ارسال زماندار (Scheduler)** — زمان‌بندی ارسال پیامک تکی و گروهی با **تقویم شمسی** و اجرای خودکار توسط تایمر داخلی برنامه.
- **ارسال پیامک قالبی / پترن (`template` و `templatelist`)** — دریافت لیست قالب‌های فعال، استخراج خودکار پارامترهای `{{...}}` و امکان ارسال دسته‌ای با فایل اکسل.
- **استعلام وضعیت پیامک (`msgstatus`)** — بررسی گروهی وضعیت تحویل پیامک‌ها با ترجمه فارسی کدهای وضعیت.
- **استعلام اعتبار (`getcredit` و `getrialcredit`)** — نمایش اعتبار عددی پیامک و اعتبار ریالی حساب.
- **لاگ کامل عملیات** — ثبت تاریخچه درخواست‌ها، وضعیت موفقیت/خطا و پاسخ خام JSON (تا ۲۵۰ رکورد آخر).
- **امنیت رمز عبور** — ذخیره‌سازی تنظیمات در `%AppData%\AsanakSmsPanel\state.json` با رمزنگاری **Windows DPAPI** (در سطح کاربر فعلی سیستم‌عامل) و نوشتن اتمی فایل برای جلوگیری از خرابی داده‌ها.
- **رابط کاربری فارسی و مدرن** — طراحی کاملاً RTL با فونت **Vazirmatn** تعبیه‌شده در داخل فایل اجرایی.

---

## وب‌سرویس‌های پشتیبانی‌شده

| عملیات | مسیر API |
|---|---|
| ارسال پیامک تکی / گروهی | `POST /v2rest/sendsms` |
| ارسال نظیربه‌نظیر (P2P) | `POST /v2rest/p2psendsms` |
| ارسال قالبی (Template) | `POST /v2rest/template` |
| دریافت لیست قالب‌ها | `POST /v2rest/templatelist` |
| استعلام وضعیت پیامک | `POST /v2rest/msgstatus` |
| استعلام اعتبار پیامک | `POST /v2rest/getcredit` |
| استعلام اعتبار ریالی | `POST /v2rest/getrialcredit` |

آدرس پایه پیش‌فرض: `https://sms.asanak.ir/webservice`

---

## پیش‌نیازها

- سیستم‌عامل **Windows** (ویندوز ۷ SP1 به بالا؛ ویندوز ۱۰/۱۱ پیشنهادی)
- **.NET Framework 4.6.2** یا بالاتر (به‌صورت پیش‌فرض در ویندوز ۱۰/۱۱ نصب است)

---

## نحوه اجرا و ساخت (Build)

### استفاده از نسخه آماده (Release)
فایل `AsanakSmsPanel.exe` را از بخش [Releases](../../releases) دانلود و اجرا کنید. هیچ نصبی نیاز نیست.

### ساخت از روی سورس‌کد
کافی است فایل `Build.bat` را اجرا کنید یا از دستور زیر استفاده نمایید:

</div>

```bat
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" AsanakSmsPanel.sln /p:Configuration=Release /m
```

<div align="right" dir="rtl">

فایل اجرایی نهایی در مسیر زیر ساخته می‌شود:

</div>

```text
AsanakSmsPanel\bin\Release\AsanakSmsPanel.exe
```

<div align="right" dir="rtl">

---

## ساختار پروژه

</div>

```text
├── AsanakSmsPanel.sln
├── Build.bat
└── AsanakSmsPanel/
    ├── App.xaml / App.xaml.cs              # نقطه ورود برنامه، TLS 1.2 و مدیریت خطا
    ├── MainWindow.xaml / MainWindow.xaml.cs# رابط کاربری اصلی و منطق تب‌ها
    ├── ColumnPickerWindow.xaml(.cs)        # پنجره انتخاب ستون هنگام ایمپورت اکسل
    ├── Fonts/                              # فونت‌های تعبیه‌شده Vazirmatn (لایسنس OFL)
    ├── Models/
    │   ├── ApiModels.cs                    # مدل‌های پاسخ و خطاهای وب‌سرویس آسانک
    │   └── AppStateModels.cs               # مدل وضعیت ذخیره‌شده و تسک‌های زماندار
    ├── Services/
    │   ├── AsanakApiClient.cs              # کلاینت HTTP برای وب‌سرویس v2rest آسانک
    │   ├── ExcelImportExportService.cs     # ایمپورت و اکسپورت بدون وابستگی اکسل/CSV
    │   ├── PersianUtils.cs                 # تقویم شمسی، نرمال‌سازی ارقام و محاسبه پارت پیامک
    │   ├── SmsSchedulerService.cs          # سرویس زمان‌بندی ارسال پیامک
    │   └── StorageService.cs               # ذخیره‌سازی اتمی state.json و رمزنگاری DPAPI
    └── Themes/
        └── ModernTheme.xaml                # استایل و تم مدرن RTL
```

<div align="right" dir="rtl">

---

## امنیت

- هیچ نام کاربری، رمز عبور یا توکن API در سورس‌کد قرار ندارد.
- رمز عبور وب‌سرویس شما روی سیستم خودتان و با استفاده از **Windows Data Protection API (DPAPI)** در `%AppData%\AsanakSmsPanel\state.json` ذخیره می‌شود.
- برای گزارش آسیب‌پذیری‌های امنیتی به [SECURITY.md](SECURITY.md) مراجعه کنید.

---

## مشارکت

مشارکت شما باعث خوشحالی است! لطفاً پیش از ارسال Pull Request، فایل [CONTRIBUTING.md](CONTRIBUTING.md) را مطالعه کنید.

---

## لایسنس

این پروژه تحت لایسنس **MIT** منتشر شده است. برای جزئیات بیشتر فایل [LICENSE](LICENSE) را ببینید.

فونت **Vazirmatn** تحت لایسنس **SIL Open Font License 1.1** (`AsanakSmsPanel/Fonts/OFL.txt`) استفاده شده است.

</div>
