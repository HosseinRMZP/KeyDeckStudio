# KeyDeck Studio

Turn an ordinary Windows keyboard, numpad, or spare USB keyboard into a compact local automation deck.

[Download the latest Windows build](../../releases/latest) · [Persian README](README.fa.md) · [Commercial inquiries](COMMERCIAL.md) · [Report a bug](../../issues/new?template=bug_report.yml) · [Request a feature](../../issues/new?template=feature_request.yml)

> KeyDeck Studio is an offline-first Windows desktop application. The downloadable build does not require an online account, a cloud service, administrator privileges, or a keyboard Driver.

## What it does

KeyDeck Studio lets you select a physical keyboard, capture a key, describe a supported local action, review the result, and save the assignment. The background Agent listens for the selected device and runs the approved action.

Current highlights:

- device-aware key assignments through Windows Raw Input;
- a streamlined **Quick Setup** workflow;
- local automation profiles and layers;
- reviewed `HTTPS` website actions;
- controlled Notepad text actions;
- a local media library for user-supplied audio and video;
- local playlists and media-key assignment;
- an optional, session-only complete key override;
- an emergency toggle: `Ctrl+Alt+Shift+F12`;
- local persistence with no typed-text history;
- English and Persian interface resources.

## Quick start

1. Download `KeyDeckStudio-Phase1-x64.zip` from [Releases](../../releases/latest).
2. Extract the ZIP to a normal folder.
3. Install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) if Windows asks for it.
4. Run `KeyDeckStudio.App.exe`.
5. In **Quick Setup**, choose a keyboard, capture a key, choose or describe a supported action, review it, and save.

The App starts its matching per-user Agent automatically. No installer or system-wide service is used.

## Complete key override

By default, KeyDeck Studio identifies the originating keyboard but does not block the physical key from the foreground application. You can explicitly enable **complete key override** for the current Agent session when you want an assigned key to perform only its KeyDeck Studio action.

Important limitations:

- the override is global by scan code, not isolated to one physical keyboard;
- it automatically turns off after the Agent exits or restarts;
- it never requires or installs a kernel/HID filter Driver;
- if the Windows hook cannot operate, the system fails open and normal typing continues.

This behavior was manually verified on real hardware with a physical numpad: the assigned key opened Notepad once and did not type into the focused field.

## Local media

The Media Library works with files selected by the user. No copyrighted sample music, memes, videos, or third-party media are bundled. Imported paths and metadata are treated as untrusted input, and preview preparation remains inert until the user requests playback.

## Privacy and safety

KeyDeck Studio is not a keylogger. It processes the normalized key metadata needed for configured triggers and does not store raw typing history or typed text. Normal operation is per-user and unelevated.

The project deliberately keeps high-risk or unfinished capabilities unavailable:

- no kernel/HID Driver;
- no PowerShell or shell-command construction from user text;
- no public Community, account, or cloud runtime in this release;
- no claim of per-device exclusive suppression;
- no silent execution of imported packs or media.

Read the [security model](docs/SECURITY.md), [privacy notes](docs/PRIVACY.md), and [Phase 1 hardware test](docs/MANUAL_TEST_PHASE1.md) for details.

## Build from source

Requirements:

- Windows 11 x64;
- the .NET SDK version selected by `global.json`.

From PowerShell:

```powershell
dotnet --info
.\tools\scripts\Build.ps1
.\tools\scripts\Test.ps1
.\tools\scripts\Run-Phase1.ps1
```

Create the portable package with:

```powershell
.\tools\scripts\Publish-Phase1.ps1
```

Build, test, package, and runtime data remain under the ignored `.artifacts` directory.

## Project status

The accepted local/offline product scope is complete and packaged. Online Community, creator accounts, cloud sync, online AI, OBS integration, and per-device exclusive input are not included in the downloadable release. Some future-facing contracts and architecture documents exist in the repository, but those capabilities remain disabled or unregistered.

GitHub does not provide star ratings for applications. If KeyDeck Studio is useful to you, you can **star the repository**, open an Issue, or share a feature request.

## Documentation

- [Quick start in Persian](docs/QUICK_START_FA.md)
- [Product specification](docs/PRODUCT_SPEC.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Roadmap](docs/ROADMAP.md)
- [Testing](docs/TESTING.md)
- [Architecture decisions](docs/adr/README.md)

## Ownership and commercial inquiries

Copyright © 2026 HosseinRMZP. All rights reserved.

This repository is public for product visibility and evaluation, but it is **not open source**. No permission is granted to copy, modify, redistribute, sublicense, or sell the source code or compiled builds unless the owner provides a separate written license.

Separately licensed third-party components remain subject to their respective licenses and notices.

The owner is open to serious conversations about partnerships, investment, commercial licensing, project acquisition, or acquisition of relevant intellectual-property rights. See [Commercial inquiries](COMMERCIAL.md) for the safe contact process. This notice does not commit the owner to any transaction.

---

## فارسی

`KeyDeck Studio` یک برنامه‌ی آفلاین برای `Windows` است که کیبورد معمولی، نام‌پد یا کیبورد `USB` اضافه را به یک پنل فرمان محلی تبدیل می‌کند.

[دانلود آخرین نسخه](../../releases/latest) · [راهنمای کامل فارسی](README.fa.md) · [همکاری تجاری](COMMERCIAL.md#فارسی) · [گزارش ایراد](../../issues/new?template=bug_report.yml) · [پیشنهاد قابلیت](../../issues/new?template=feature_request.yml)

با بخش `Quick Setup` می‌توانی کیبورد و کلید موردنظر را انتخاب کنی، یک کار پشتیبانی‌شده را توضیح بدهی، نتیجه را بررسی و ذخیره کنی. برنامه می‌تواند کارهای محلی تأییدشده مثل بازکردن نشانی امن `HTTPS`، اجرای کار کنترل‌شده در `Notepad` و پخش فایل‌های صوتی یا تصویری خودت را به کلیدها متصل کند.

نسخه‌ی قابل‌دانلود به حساب آنلاین، سرویس ابری، دسترسی `Administrator` یا `Driver` نیاز ندارد. قابلیت بازنویسی کامل کلید اختیاری است، فقط تا پایان همان نشست فعال می‌ماند و کلید هم‌کد را روی همه‌ی کیبوردها متوقف می‌کند؛ بنابراین هنوز بازنویسی انحصاری برای یک دستگاه مشخص نیست.

برای شروع، فایل `KeyDeckStudio-Phase1-x64.zip` را از بخش [انتشارها](../../releases/latest) دانلود و استخراج کن، در صورت نیاز `.NET 10 Desktop Runtime x64` را نصب کن و سپس `KeyDeckStudio.App.exe` را اجرا کن.

جزئیات نصب و استفاده در [راهنمای کامل فارسی](README.fa.md) نوشته شده است.

حق مؤلف © ۲۰۲۶ متعلق به `HosseinRMZP` است و همه‌ی حقوق محفوظ‌اند. عمومی‌بودن این مخزن برای دیده‌شدن و ارزیابی محصول است و به معنی `open-source` بودن آن نیست. برای همکاری، سرمایه‌گذاری، مجوز تجاری یا مذاکره درباره‌ی خرید پروژه، بخش [همکاری تجاری](COMMERCIAL.md#فارسی) را ببین.

اجزای شخص ثالثی که مجوز جداگانه دارند همچنان تابع مجوزها و اعلامیه‌های خودشان هستند.
