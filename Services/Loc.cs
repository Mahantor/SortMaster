namespace FileOrganizerPro.Services;

/// <summary>EN / FA / AR UI strings, keyed exactly like the Python edition.</summary>
public static class Loc
{
    // order: en, fa, ar
    private static readonly Dictionary<string, string[]> Table = new()
    {
        // The product name is a proper noun, so it stays Latin in every locale.
        ["app_title"] = new[] { "Fluent Sort Master", "Fluent Sort Master", "Fluent Sort Master" },
        ["brand_title"] = new[] { "Fluent", "Fluent", "Fluent" },
        ["brand_sub"] = new[] { "Sort Master", "Sort Master", "Sort Master" },
        ["home"] = new[] { "Home", "خانه", "الرئيسية" },
        ["category"] = new[] { "Categories", "دسته‌بندی‌ها", "الفئات" },
        ["settings"] = new[] { "Settings", "تنظیمات", "الإعدادات" },
        ["appearance"] = new[] { "Appearance", "ظاهر", "المظهر" },
        ["about"] = new[] { "About", "درباره", "حول" },
        ["hero_title"] = new[] { "Intelligent File Management", "مدیریت هوشمند فایل", "إدارة الملفات الذكية" },
        ["hero_desc"] = new[]
        {
            "Automatically organize, categorize, and clean up your files with precision. Smart detection, duplicate removal, and intelligent archival in one powerful interface.",
            "فایل‌های خود را به‌صورت خودکار سازماندهی، دسته‌بندی و مرتب کنید. تشخیص هوشمند، حذف تکراری‌ها و بایگانی هوشمند در یک رابط قدرتمند.",
            "نظم ملفاتك تلقائياً مع التصنيف الدقيق والكشف عن التكرارات والأرشفة الذكية في واجهة قوية واحدة."
        },
        // One-line caption under the page title: hero_desc is a paragraph and truncates there.
        ["home_sub"] = new[]
        {
            "Organize a folder and everything inside it.",
            "یک پوشه و همه‌ی فایل‌های درون آن را دسته‌بندی کنید.",
            "نظّم مجلداً وكل ما بداخله."
        },
        ["start_btn"] = new[] { "Start Organization", "شروع سازماندهی", "بدء التنظيم" },
        ["view_config"] = new[] { "Configure Rules", "تنظیم قوانین", "تكوين القواعد" },
        ["target_dir"] = new[] { "Target Directory", "پوشه هدف", "المجلد الهدف" },
        ["browse"] = new[] { "Browse", "مرور", "تصفح" },
        ["recent"] = new[] { "Recent Locations", "مکان‌های اخیر", "المواقع الحديثة" },
        ["options"] = new[] { "Processing Options", "گزینه‌های پردازش", "خيارات المعالجة" },
        ["scan_scope"] = new[] { "Scan scope", "دامنه‌ی پیمایش", "نطاق الفحص" },
        ["scan_scope_value"] = new[] { "Folder + all subfolders", "پوشه + همه زیرپوشه‌ها", "المجلد وكل المجلدات الفرعية" },
        ["scope_note"] = new[]
        {
            "The target folder and every subfolder inside it are always included.",
            "پوشه‌ی هدف و تمام زیرپوشه‌های آن همیشه بررسی می‌شوند.",
            "المجلد الهدف وجميع المجلدات الفرعية داخله مشمولان دائماً.",
        },
        ["dry_run"] = new[] { "Preview Mode", "حالت پیش‌نمایش", "وضع المعاينة" },
        ["dry_run_desc"] = new[] { "Build the full plan without moving a single file", "کل نقشه را می‌سازد بدون آنکه فایلی جابه‌جا شود", "ينشئ الخطة الكاملة دون نقل أي ملف" },
        ["detect_duplicates"] = new[] { "Detect Duplicates", "شناسایی تکراری‌ها", "كشف المكررات" },
        ["detect_duplicates_desc"] = new[] { "SHA-256 checksum-based detection", "شناسایی با جمع‌اسها SHA-256", "كشف ببصمة SHA-256" },
        ["flatten_to_root"] = new[] { "Collect To Root", "جمع در ریشه", "التجميع في الجذر" },
        ["flatten_to_root_desc"] = new[]
        {
            "File everything under the target folder; emptied folders go to the Recycle Bin",
            "همه‌چیز زیر پوشه هدف دسته‌بندی شود؛ پوشه‌های خالی به سطل بازیافت",
            "تصنيف كل شيء تحت المجلد الهدف؛ والمجلدات الفارغة إلى سلة المحذوفات",
        },
        ["folders_recycled"] = new[]
        {
            "{count} empty folders sent to the Recycle Bin",
            "{count} پوشه‌ی خالی به سطل بازیافت رفت",
            "أُرسلت {count} مجلدات فارغة إلى سلة المحذوفات",
        },
        ["flatten_preview_note"] = new[]
        {
            "Preview only: folders these moves leave empty would go to the Recycle Bin",
            "فقط پیش‌نمایش: پوشه‌هایی که این جابه‌جایی‌ها خالی کنند به سطل بازیافت می‌روند",
            "معاينة فقط: المجلدات التي ستُترك فارغة ستُرسل إلى سلة المحذوفات",
        },
        ["recycle_bin"] = new[] { "Recycle Bin", "سطل بازیافت", "سلة المحذوفات" },
        ["recycle_unavailable"] = new[]
        {
            "No Recycle Bin on this drive — emptied folders were left in place",
            "این درایو سطل بازیافت ندارد — پوشه‌های خالی دست‌نخورده ماندند",
            "لا توجد سلة محذوفات على هذا القرص — تُركت المجلدات الفارغة كما هي",
        },
        ["task_progress"] = new[] { "Operation Progress", "پیشرفت عملیات", "تقدم العملية" },
        ["ready"] = new[] { "Ready", "آماده", "جاهز" },
        ["stop"] = new[] { "Stop", "توقف", "إيقاف" },
        ["undo"] = new[] { "Undo", "بازگشت", "تراجع" },
        ["add"] = new[] { "Add", "افزودن", "إضافة" },
        ["remove"] = new[] { "Remove", "حذف", "حذف" },
        ["ext_desc"] = new[] { "Enter extensions (one per line, without dot):", "پسوندها را وارد کنید (بدون نقطه، هر کدام در یک خط):", "امتدادات جديدة (بدون نقطة، واحد في كل سطر):" },
        ["categories_sub"] = new[] { "Group file types into your own folders and edit the rules.", "پسوندها را در دسته‌های دلخواه گروه‌بندی کنید و قوانین را ویرایش نمایید.", "اجمع الامتدادات في فئاتك الخاصة وحرر القواعد." },
        ["reset"] = new[] { "Reset Defaults", "بازنشانی پیش‌فرض", "إعادة التعيين" },
        ["save"] = new[] { "Save Configuration", "ذخیره تنظیمات", "حفظ الإعدادات" },
        ["new_category"] = new[] { "New Category", "دسته جدید", "فئة جديدة" },
        ["category_name"] = new[] { "Category name:", "نام دسته:", "اسم الفئة:" },
        ["error"] = new[] { "Error", "خطا", "خطأ" },
        ["category_exists"] = new[] { "Category already exists.", "این دسته قبلاً وجود دارد.", "الفئة موجودة بالفعل." },
        ["remove_category"] = new[] { "Remove Category", "حذف دسته", "إزالة الفئة" },
        ["delete_category"] = new[] { "Delete category '{cat}'?", "دسته '{cat}' حذف شود؟", "حذف الفئة '{cat}'؟" },
        ["reset_title"] = new[] { "Reset", "بازنشانی", "إعادة التعيين" },
        ["reset_confirm"] = new[] { "Reset all categories to defaults?", "همه دسته‌ها به حالت پیش‌فرض بازنشانی شوند؟", "إعادة تعيين جميع الفئات إلى الافتراضي؟" },
        ["success"] = new[] { "Success", "موفق", "نجاح" },
        ["reset_done"] = new[] { "Categories reset to defaults!", "دسته‌ها به حالت پیش‌فرض بازنشانی شدند!", "تم إعادة تعيين الفئات إلى الافتراضي!" },
        ["settings_saved"] = new[] { "Settings saved!", "تنظیمات ذخیره شد!", "تم حفظ الإعدادات!" },
        ["select_folder"] = new[] { "Select Folder", "انتخاب پوشه", "اختر مجلد" },
        ["path_error"] = new[] { "Please select a valid directory!", "لطفاً یک پوشه معتبر انتخاب کنید!", "الرجاء تحديد مسار صالح!" },
        ["stopping"] = new[] { "Stopping...", "در حال توقف...", "جاري الإيقاف..." },
        ["running"] = new[] { "Processing...", "در حال پردازش...", "جاري المعالجة..." },
        ["preview_start"] = new[] { "Preview Mode", "حالت پیش‌نمایش", "وضع المعاينة" },
        ["org_start"] = new[] { "Organizing files...", "در حال سازماندهی فایل‌ها...", "جاري تنظيم الملفات..." },
        ["undo_title"] = new[] { "Undo Operation", "بازگشت عملیات", "تراجع عن العملية" },
        ["undo_confirm"] = new[] { "Undo last operation? ({count} files will be restored)", "عملیات آخر بازگردد؟ ({count} فایل بازگردانده خواهند شد)", "التراجع عن العملية الأخيرة؟ ({count} ملفات سيتم إرجاعها)" },
        ["undo_complete"] = new[] { "Undo complete: {undone}/{total} files restored", "بازگشت کامل: {undone}/{total} فایل بازگردانده شد", "اكتمل التراجع: {undone}/{total} ملفات تم استعادتها" },
        ["done"] = new[] { "Complete", "تکمیل", "اكتمل" },
        ["completed"] = new[] { "Organization completed successfully!", "سازماندهی با موفقیت انجام شد!", "اكتمل التنظيم بنجاح!" },
        ["notification_title"] = new[] { "Fluent Sort Master", "سازمان‌دهنده فایل", "منظم الملفات" },
        ["notification_done"] = new[] { "Done! {count} files processed.", "انجام شد! {count} فایل پردازش شد.", "تم! تمت معالجة {count} ملفات." },
        ["version"] = new[] { "Version 11.0 · WinUI 3 Edition", "نسخه ۱۱.۰ · نسخه WinUI 3", "الإصدار 11.0 · إصدار WinUI 3" },
        ["app_version"] = new[] { "App Version", "نسخه برنامه", "إصدار التطبيق" },
        ["runtime"] = new[] { ".NET Runtime", "رانتایم دات‌نت", "وقت تشغيل .NET" },
        ["features_title"] = new[] { "Key Features", "ویژگی‌های کلیدی", "الميزات الرئيسية" },
        ["starting_preview"] = new[] { "Starting Preview...", "شروع پیش‌نمایش...", "بدء المعاينة..." },
        ["starting_org"] = new[] { "Starting Organization...", "شروع سازماندهی...", "بدء التنظيم..." },
        ["stopped"] = new[] { "Stopped!", "متوقف شد!", "تم الإيقاف!" },
        ["done_preview"] = new[] { "Preview complete! {count} files analyzed.", "پیش‌نمایش کامل! {count} فایل تحلیل شد.", "اكتملت المعاينة! تم تحليل {count} ملفات." },
        ["done_org"] = new[] { "Organization complete! {count} files moved.", "سازماندهی کامل! {count} فایل منتقل شد.", "اكتمل التنظيم! تم نقل {count} ملفات." },
        ["duplicate_found"] = new[] { "Duplicate detected: {name} → Duplicates", "تکراری شناسایی شد: {name} ← Duplicates", "مكرر مكتشف: {name} ← Duplicates" },
        ["platform_sort"] = new[] { "{name} → Programs/{platform}", "{name} ← Programs/{platform}", "{name} ← Programs/{platform}" },
        ["video_clip"] = new[] { "{name} → Videos/clip ({duration}s)", "{name} ← Videos/clip ({duration} ثانیه)", "{name} ← Videos/clip ({duration} ثانية)" },
        ["appearance_title"] = new[] { "Appearance Settings", "تنظیمات ظاهر", "إعدادات المظهر" },
        ["appearance_sub"] = new[] { "Theme, language and typography — applied instantly.", "تم، زبان و تایپوگرافی — بلافاصله اعمال می‌شود", "السمة واللغة والطباعة — تُطبَّق فورًا" },
        ["direction_hint"] = new[] { "Right-to-left languages mirror the whole interface.", "زبان‌های راست‌به‌چپ کل رابط را آینه می‌کنند", "اللغات من اليمين إلى اليسار تعكس الواجهة بالكامل" },
        ["theme_section"] = new[] { "Visual Theme", "تم بصری", "السمة البصرية" },
        ["dark_mode"] = new[] { "Dark Mode", "حالت تاریک", "الوضع الداكن" },
        ["dark_mode_desc"] = new[] { "Deep indigo night palette", "پالت شبِ ایندیگوی عمیق", "لوحة الليل النيلية العميقة" },
        ["light_mode"] = new[] { "Light Mode", "حالت روشن", "الوضع الفاتح" },
        ["light_mode_desc"] = new[] { "Clean and bright interface", "رابط تمیز و روشن", "واجهة نظيفة ومشرقة" },
        ["auto_mode"] = new[] { "Auto", "خودکار", "تلقائي" },
        ["auto_mode_desc"] = new[] { "Follow system preference", "پیروی از تنظیمات سیستم", "اتباع تفضيل النظام" },
        ["language_section"] = new[] { "Language", "زبان", "اللغة" },
        ["language"] = new[] { "Language", "زبان", "اللغة" },
        ["language_desc"] = new[] { "Select your preferred interface language", "زبان رابط کاربری را انتخاب کنید", "اختر لغة واجهة المستخدم" },
        ["font_section"] = new[] { "Typography", "تایپوگرافی", "الطباعة" },
        ["font"] = new[] { "Font Family", "فونت", "الخط" },
        ["font_desc"] = new[] { "Choose a font for the application", "فونت برنامه را انتخاب کنید", "اختر خطًا للتطبيق" },
        ["font_system"] = new[] { "System Default", "پیش‌فرض سیستم", "النظام الافتراضي" },
        ["font_custom"] = new[] { "Custom Font File", "فایل فونت سفارشی", "ملف خط مخصص" },
        ["select_font_file"] = new[] { "Select Font File", "انتخاب فایل فونت", "اختر ملف الخط" },
        ["font_applied"] = new[] { "Applied font: {font}", "فونت اعمال‌شده: {font}", "تم تطبيق الخط: {font}" },
        ["font_not_found"] = new[] { "Font file not found!", "فایل فونت یافت نشد!", "لم يتم العثور على ملف الخط!" },
        ["font_install_error"] = new[] { "Error loading font: {error}", "خطا در بارگذاری فونت: {error}", "خطأ في تحميل الخط: {error}" },
        ["custom_font_loaded"] = new[] { "Custom font loaded: {name}", "فونت سفارشی بارگذاری شد: {name}", "تم تحميل الخط المخصص: {name}" },
        ["restore"] = new[] { "Restore Window", "بازگردانی پنجره", "استعادة النافذة" },
        ["quit"] = new[] { "Quit", "خروج", "خروج" },
        ["no_dir_selected"] = new[] { "No Directory Selected", "هیچ پوشه‌ای انتخاب نشده", "لم يتم تحديد مجلد" },
        ["drag_drop"] = new[] { "Drag and drop a folder here", "پوشه را اینجا بکشید", "اسحب المجلد هنا" },
        ["optimal"] = new[] { "Optimal", "بهینه", "أمثل" },
        ["standby"] = new[] { "Standby", "آماده‌به‌کار", "جاهز" },
        ["active"] = new[] { "Active", "فعال", "نشط" },
        ["engine_active"] = new[] { "Engine Ready", "موتور آماده", "المحرك جاهز" },
        ["engine_section"] = new[] { "Engine", "موتور برنامه", "المحرك" },
        ["shortcuts_section"] = new[] { "Keyboard Shortcuts", "میان‌برهای صفحه‌کلید", "اختصارات لوحة المفاتيح" },
        ["target_directories"] = new[] { "Target Categories", "دسته‌های هدف", "الفئات المستهدفة" },
        ["append_signature"] = new[] { "Extensions", "پسوندها", "الامتدادات" },
        ["drop_zone_title"] = new[] { "Drop Folder Here", "پوشه را اینجا رها کنید", "أسقط المجلد هنا" },
        ["drop_zone_desc"] = new[] { "or click to browse", "یا برای مرور کلیک کنید", "أو انقر للتصفح" },
        ["files_found"] = new[] { "{count} files found", "{count} فایل یافت شد", "تم العثور على {count} ملفات" },
        ["stats_files"] = new[] { "Files", "فایل‌ها", "الملفات" },
        ["stats_categories"] = new[] { "Categories", "دسته‌ها", "الفئات" },
        ["stats_duplicates"] = new[] { "Duplicates", "تکراری‌ها", "المكررات" },
        ["stats_time"] = new[] { "Elapsed", "زمان", "الوقت" },
        ["category_details"] = new[] { "Category Details", "جزئیات دسته", "تفاصيل الفئة" },
        ["extensions_count"] = new[] { "{count} extensions", "{count} پسوند", "{count} امتدادات" },
        ["found"] = new[] { "found", "یافته", "موجود" },

        // WinUI-only additions
        ["nav_subtitle"] = new[] { "Fluent workspace", "محیط کاری Fluent", "مساحة عمل Fluent" },
        ["search_ph"] = new[] { "Search files, rules or logs…", "جستجوی فایل، قانون یا لاگ…", "بحث عن ملفات أو قواعد أو سجلات…" },
        ["log_empty"] = new[] { "Operation log appears here.", "لاگ عملیات اینجا نمایش داده می‌شود.", "يظهر سجل العملية هنا." },
        ["preview_badge"] = new[] { "Preview", "پیش‌نمایش", "معاينة" },
        ["undo_hint"] = new[] { "Undo restores the last run only.", "بازگشت فقط آخرین اجرا را برمی‌گرداند.", "التراجع يعيد آخر تشغيل فقط." },
        ["live_preview"] = new[] { "The quick brown fox jumps over the lazy dog", "سمندر قهوه‌ای سریع از روی سگ تنبل می‌پرد", "الثعلب البني السريع يقفز فوق الكلب الكسول" },
        ["section_preview"] = new[] { "Live preview", "پیش‌نمایش زنده", "معاينة حية" },
        ["font_search_ph"] = new[] { "Filter fonts…", "جستجوی فونت…", "تصفية الخطوط…" },
        ["cancel"] = new[] { "Cancel", "انصراف", "إلغاء" },
        ["ok"] = new[] { "OK", "تأیید", "حسنا" },
        ["yes"] = new[] { "Yes", "بله", "نعم" },
        ["no"] = new[] { "No", "خیر", "لا" },
        ["on"] = new[] { "On", "روشن", "مفعّل" },
        ["off"] = new[] { "Off", "خاموش", "متوقف" },
        ["no_categories"] = new[] { "No categories defined.", "هیچ دسته‌ای تعریف نشده است.", "لا توجد فئات." },
        ["rules_saved"] = new[] { "Rules applied instantly.", "قوانین بلافاصله اعمال شدند.", "تم تطبيق القواعد فوراً." },
        ["unsupported_drop"] = new[] { "Only folders can be dropped here.", "فقط پوشه را می‌توان اینجا رها کرد.", "يمكن إسقاط المجلدات هنا فقط." },
        ["engine_busy"] = new[] { "Engine is busy", "موتور مشغول است", "المحرك مشغول" },
        ["status_path"] = new[] { "Path missing", "مسیر وجود ندارد", "المسار مفقود" },
        ["minimize"] = new[] { "Minimize", "کوچک‌سازی", "تصغير" },
        ["maximize"] = new[] { "Maximize", "بزرگ‌نمایی", "تكبير" },
        ["close"] = new[] { "Close", "بستن", "إغلاق" },
        ["tray_hint"] = new[] { "Running in the system tray", "در نوار سیستم در حال اجراست", "يعمل في شريط النظام" },
        ["show_hide"] = new[] { "Show / Hide", "نمایش / پنهان‌سازی", "إظهار / إخفاء" },
        ["preview_title"] = new[] { "Organization Preview", "پیش‌نمایش سازماندهی", "معاينة التنظيم" },
        ["preview_sub"] = new[] { "Review the planned layout. Nothing is moved until you confirm.", "نمای برنامه‌ریزی‌شده را بررسی کنید. تا تأیید شما هیچ فایلی جابه‌جا نمی‌شود.", "راجع التخطيط المخطط له. لن تُنقل أي ملفات حتى تؤكد." },
        ["preview_apply"] = new[] { "Apply for Real", "اجرای قطعی", "تطبيق فعلي" },
        ["preview_back"] = new[] { "Cancel and Go Back", "انصراف و بازگشت", "إلغاء ورجوع" },
        ["preview_layout"] = new[] { "Planned folders", "پوشه‌های برنامه‌ریزی‌شده", "المجلدات المخططة" },
        ["preview_stats"] = new[] { "{files} · {folders}", "{files} · {folders}", "{files} · {folders}" },
        ["preview_col_name"] = new[] { "Name", "نام", "الاسم" },
        ["preview_col_size"] = new[] { "Size", "حجم", "الحجم" },
        ["preview_col_category"] = new[] { "Category", "دسته", "الفئة" },
        ["preview_col_to"] = new[] { "To", "به", "إلى" },
        ["preview_folder_type"] = new[] { "Folder", "پوشه", "مجلد" },
        ["preview_nothing"] = new[] { "Nothing to preview — no matching files were found.", "چیزی برای پیش‌نمایش نیست — فایلی مطابق قوانین پیدا نشد.", "لا شيء للمعاينة — لم تُوجد ملفات مطابقة." },
        ["preview_files_word"] = new[] { "files", "فایل", "ملفات" },
        ["preview_file_one"] = new[] { "file", "فایل", "ملف" },
        ["preview_folders_word"] = new[] { "folders", "پوشه", "مجلدات" },
        ["preview_folder_one"] = new[] { "folder", "پوشه", "مجلد" },
        ["preview_cancelled"] = new[] { "Preview discarded", "پیش‌نمایش لغو شد", "تم إلغاء المعاينة" },
        ["preview_nav_back"] = new[] { "Back", "عقب", "رجوع" },
        ["preview_nav_up"] = new[] { "Up", "بالا", "أعلى" },
        ["preview_view_icons"] = new[] { "Icons", "آیکون", "أيقونات" },
        ["preview_view_list"] = new[] { "List", "فهرست", "قائمة" },
        ["preview_view_details"] = new[] { "Details", "جزئیات", "تفاصيل" },
        ["features"] = new[]
        {
            "• Smart auto-categorization\n• Whole-tree processing: root and every subfolder\n• Flatten-to-root collection with Recycle Bin cleanup\n• Custom extension rules\n• Dark / Light / Auto themes\n• Preview mode (Dry Run)\n• Undo last operation\n• Real-time statistics\n• Recent folders history\n• Keyboard shortcuts (Ctrl+O, Ctrl+R)\n• SHA-256 duplicate detection\n• Platform-based program sorting\n• Video duration based sorting\n• Multi-language UI (EN / FA / AR)\n• System tray integration\n• Fluent animations",
            "• دسته‌بندی خودکار هوشمند\n• پردازش کامل درخت: ریشه و تمام زیرپوشه‌ها\n• جمع‌کردن در ریشه و ارسال پوشه‌های خالی به سطل بازیافت\n• قوانین سفارشی پسوند\n• تم تاریک / روشن / خودکار\n• حالت پیش‌نمایش\n• بازگشت عملیات آخر\n• آمار لحظه‌ای\n• تاریخچه پوشه‌های اخیر\n• میانبرهای صفحه‌کلید (Ctrl+O, Ctrl+R)\n• شناسایی تکراری با SHA-256\n• دسته‌بندی برنامه‌ها بر اساس پلتفرم\n• دسته‌بندی ویدیو بر اساس مدت زمان\n• رابط چندزبانه (EN/FA/AR)\n• یکپارچگی با System Tray\n• انیمیشن‌های روان Fluent",
            "• تصنيف تلقائي ذكي\n• معالجة الشجرة كاملة: الجذر وكل المجلدات الفرعية\n• التجميع في الجذر مع إرسال المجلدات الفارغة إلى سلة المحذوفات\n• قواعد امتداد مخصصة\n• سمة داكنة / فاتحة / تلقائية\n• وضع المعاينة\n• التراجع عن العملية الأخيرة\n• إحصائيات فورية\n• سجل المجلدات الحديثة\n• اختصارات لوحة المفاتيح (Ctrl+O, Ctrl+R)\n• كشف التكرارات SHA-256\n• فرز البرامج حسب النظام\n• فرز الفيديو حسب المدة\n• دعم متعدد اللغات (EN/FA/AR)\n• تكامل شريط المهام\n• حركات Fluent سلسة"
        },
    };

    public static string Get(string key, string language)
    {
        if (!Table.TryGetValue(key, out var row)) return key;
        var index = language switch
        {
            "fa" => 1,
            "ar" => 2,
            _ => 0,
        };
        return row[index];
    }

    public static string Format(string key, string language, params (string, object)[] args)
    {
        var text = Get(key, language);
        foreach (var (name, value) in args)
            text = text.Replace("{" + name + "}", value?.ToString() ?? "");
        return text;
    }
}
