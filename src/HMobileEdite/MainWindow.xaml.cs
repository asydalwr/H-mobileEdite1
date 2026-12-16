using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using HMobileEdite.Core;
using System.Diagnostics;
using System.IO.Compression;

namespace HMobileEdite;
public record Row(string Name, string State = "", string Detail = "", string Source = "", int Band = -1);
public class MainViewModel
{
    public ObservableCollection<Row> Rows { get; } = [];
    public void Show(IEnumerable<Row> results)
    {
        Rows.Clear(); foreach (var r in results) Rows.Add(r);
    }
}
public partial class MainWindow : Window
{
    readonly MainViewModel vm = new();
    readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "H-mobileEdite");
    string Local(string name) => Path.Combine(root, name);
    bool ar = true, busy;
    int tab;
    string adb = "", folder = "/sdcard";
    CancellationTokenSource cancel = new();
    CancellationToken Token => cancel.Token;
    string L(string a, string e) => ar ? a : e;
    string Serial => Phones.SelectedItem as string ?? throw new InvalidOperationException(L("اختر جهازاً مصرحاً", "Select an authorized device"));
    Task<string> Run(params string[] args) => new Adb(adb, Serial).Run(Token, args);
    Task<string> Shell(string command) => Run("shell", command);
    Ledger Ledger => new(Local("freeze-ledger.json"));
    string[] Selected => Table.SelectedItems.Cast<Row>().Select(r => r.Name).ToArray();
    string[] Need() => Selected.Length > 0 ? Selected : throw new InvalidOperationException(L("حدّد صفاً أولاً", "Select a row first"));
    bool Confirm(string text) => MessageBox.Show(text, Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    public MainWindow()
    {
        InitializeComponent(); Directory.CreateDirectory(root); DataContext = vm;
        ar = !File.Exists(Local("english"));
        adb = new[] { Local("adb.txt") }.Where(File.Exists).Select(File.ReadAllText)
            .Concat(new[] { Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe"), Local(@"platform-tools\adb.exe") })
            .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(Path.IsPathFullyQualified).Select(p => Path.Combine(p, "adb.exe"))).FirstOrDefault(File.Exists) ?? "";
        Phones.SelectionChanged += (_, _) => { ClearShot(); vm.Rows.Clear(); Info.Text = ""; folder = "/sdcard"; if (tab == 2) Render(); if (!busy && Phones.SelectedItem != null) _ = Execute("USB", Details); };
        Search.TextChanged += (_, _) => Filter();
        Bands.SelectionChanged += (_, _) => Filter();
        Table.SelectionChanged += (_, _) =>
        {
            if (Table.Columns[0].Header is CheckBox all)
                all.IsChecked = Table.SelectedItems.Count == 0 ? false : Table.SelectedItems.Count == Table.Items.Count ? true : null;
        };
        Table.SelectionChanged += (_, _) => { if (!busy) Status.Text = L("المحدد ", "Selected ") + Selected.Length; };
        Render(); Loaded += async (_, _) => await Execute("ADB", Connect);
        Closing += (_, _) => cancel.Cancel();
    }
    async Task Execute(string name, Func<Task> task)
    {
        if (busy) return;
        busy = true; Phones.IsEnabled = Tabs.IsEnabled = Tools.IsEnabled = Table.IsEnabled = false;
        cancel.Dispose(); cancel = new(); Status.Text = name + " …";
        try { Log(name); await task(); Status.Text = "✓ " + name + "   " + vm.Rows.Count; Log("✓ " + name); }
        catch (Exception ex) { Status.Text = ex is OperationCanceledException ? L("توقف", "Stopped") : ex.Message; Log("! " + Status.Text); }
        finally { busy = false; Phones.IsEnabled = Tabs.IsEnabled = Tools.IsEnabled = Table.IsEnabled = true; }
    }
    void Button(Panel parent, string label, Action click, bool active = false)
    {
        var b = new Button { Content = label }; if (active) { b.Background = new SolidColorBrush(Color.FromRgb(101, 65, 181)); b.Foreground = Brushes.White; }
        b.Click += (_, _) => click(); parent.Children.Add(b);
    }
    void Tool(string a, string e, Func<Task> action) => Button(Tools, L(a, e), () => _ = Execute(L(a, e), action));
    void Render()
    {
        FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Header.Children.Clear(); Tabs.Children.Clear(); Tools.Children.Clear(); Search.Clear(); vm.Rows.Clear();
        Search.ToolTip = L("بحث في النتائج", "Search results");
        Button(Header, L("اتصال", "Connect"), () => _ = Execute("ADB", Connect));
        Button(Header, L("الشاشة", "Screen"), () => _ = Execute("PNG", Preview));
        Button(Header, L("إيقاف", "Cancel"), () => cancel.Cancel());
        Button(Header, L("English", "العربية"), () => { if (busy) return; ar = !ar; if (ar) File.Delete(Local("english")); else File.WriteAllText(Local("english"), "en"); Render(); });
        Button(Header, L("حول", "About"), () => MessageBox.Show("H-mobileEdite 1.1.0 • MIT\n© Eng. Hayder Fuad\n+967776797221\nasydalwr@gmail.com\nhttps://github.com/asydalwr"));
        string[] labels = ar ? ["التطبيقات وAPK", "فحص الإعلانات", "نقل الملفات", "ملفات الهاتف", "الصيانة", "الإعدادات والسجل"] : ["Apps & APK", "Ad scan", "Transfer", "Phone files", "Maintenance", "Settings & log"];
        foreach (var i in Enumerable.Range(0, 6)) Button(Tabs, labels[i], () => { tab = i; Render(); }, tab == i);
        ActionTitle.Text = labels[tab];
        ActivityTitle.Text = L("سجل العمليات", "Activity");
        SearchTitle.Text = L("بحث", "Search");
        ClearShot();
        Bands.Visibility = tab == 1 ? Visibility.Visible : Visibility.Collapsed;
        Bands.ItemsSource = ar ? new[] { "كل النتائج", "أقل من 20", "منخفض", "متوسط", "مرتفع" } : new[] { "All results", "Below 20", "Low", "Medium", "High" };
        Bands.SelectedIndex = 0;
        foreach (var c in Table.Columns.Skip(1)) c.Header = Column(c.SortMemberPath);
        Status.Text = L("حدّد التطبيقات بمربعات الاختيار. مرّر المؤشر لعرض التفاصيل.", "Select rows using checkboxes. Hover for details.");
        if (tab == 0)
        {
            Tool("تحديد الكل", "Select all", () => { Table.SelectAll(); return Task.CompletedTask; }); Tool("تجميد القائمة", "Freeze blocklist", () => Change("disable-user", Block()));
            Tool("تحديث", "Refresh", Inventory); Tool("تثبيت", "Install", Install); Tool("نسخ APK", "Backup APK", Backup);
            Tool("إيقاف إجباري", "Force stop", () => Change("stop"));
            Tool("عرض قائمة الحظر", "Blocklist", () => { vm.Show(Block().Select(p => new Row(p))); return Task.CompletedTask; });
            Tool("استعادة المجمد", "Restore ledger", async () => await Change("enable", Ledger.Frozen(Serial, await User())));
            Tool("حجب الإنترنت", "Block network", Gate);
        }
        if (tab == 1)
        {
            Tool("فحص ١٠ ثوان", "Scan 10s", () => Scan(10)); Tool("التقاط الآن", "Capture now", () => Scan(0)); Tool("فحص ذكي ٦٠ ثانية", "Smart scan 60s", () => Scan(60));
            Tool("تجمّد الشاشة", "Freeze events", () => Events(false)); Tool("مراقبة", "Monitor", () => Events(true));
            Tool("مراجعة المشغّل", "Review launchers", Launchers);
            Tool("إعدادات الشاشة الرئيسية", "Home settings", async () => await Shell("am start -a android.settings.HOME_SETTINGS"));
            Tool("تحديث لقطة الشاشة", "Refresh screenshot", Preview);
            Tool("إخفاء اللقطة", "Hide screenshot", () => { ClearShot(); return Task.CompletedTask; });
            Tool("إيقاف إجباري", "Force stop", () => Change("stop"));
            Tool("استعادة المجمد", "Restore frozen", async () => await Change("enable", Ledger.Frozen(Serial, await User())));
            Tool("إعدادات التطبيق", "App info", async () => await Shell("am start -a android.settings.APPLICATION_DETAILS_SETTINGS -d package:" + Rules.Package(Need().Single())));
        }
        if (tab <= 1)
        {
            Tool("إزالة من القائمة", "Remove from list", () => { var items = Need(); if (Confirm(string.Join("\n", items))) File.WriteAllLines(Local("blocklist.txt"), Block().Except(items).ToArray()); return Task.CompletedTask; });
            foreach (var (a, e, op) in new[] { ("تجميد", "Freeze", "disable-user"), ("تفعيل", "Enable", "enable"), ("إلغاء التثبيت", "Uninstall", "uninstall") }) Tool(a, e, () => Change(op));
            Tool("إضافة للحظر", "Add to blocklist", () => { File.WriteAllLines(Local("blocklist.txt"), Block().Union(Need().Select(Rules.Package)).ToArray()); return Task.CompletedTask; });
        }
        if (tab is 2 or 3)
        {
            Tool("تصفح", "Browse", List); Tool("فتح", "Open", async () => { folder = Rules.Remote(Need().Single()); await List(); });
            Tool("أعلى", "Up", async () => { if (folder != "/sdcard") folder = folder[..folder.LastIndexOf('/')]; await List(); });
            Tool("نسخ للحاسوب", "Copy to PC", Pull); Tool("رفع للهاتف", "Upload", Push);
            if (tab == 3)
            {
                Tool("مجلد جديد", "New folder", () => EditPath(true)); Tool("إعادة تسمية", "Rename", () => EditPath(false));
                Tool("المحذوفات", "Trash", async () => vm.Show((await Shell("find /sdcard/ -maxdepth 8 -type f -iname '.trashed-*'")).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(p => new Row(p))));
                Tool("حذف ملف", "Delete file", async () => { var paths = Need().Select(Rules.Remote).ToArray(); if (Confirm(L("حذف نهائي؟", "Delete permanently?") + "\n" + string.Join("\n", paths))) { foreach (var p in paths) await Shell($"rm -- '{p}'"); await List(); } });
            }
            else
            {
                Tool("أرشيف الرسائل والمكالمات", "History archive", Archive);
                var destination = new ComboBox { Margin = new Thickness(4), Padding = new Thickness(5),
                    FlowDirection = FlowDirection.LeftToRight };
                void RefreshTargets()
                {
                    destination.ItemsSource = Phones.Items.Cast<string>().Where(item => item != (Phones.SelectedItem as string)).ToArray();
                    if (destination.Items.Count == 1) destination.SelectedIndex = 0;
                }
                RefreshTargets();
                destination.DropDownOpened += (_, _) => { if (destination.SelectedItem == null) RefreshTargets(); };
                Tools.Children.Add(new TextBlock { Text = L("الهاتف المستلم عبر USB", "USB destination"), Margin = new Thickness(6) });
                Tools.Children.Add(destination);
                Tool("نسخ الملفات المحددة بالكابل", "Copy selected files via USB", async () =>
                {
                    var selection = Need().Select(Rules.Remote).ToArray();
                    if (destination.SelectedItem is not string target || target == Serial || !Phones.Items.Contains(target))
                        throw new InvalidOperationException(L("اختر هاتفاً آخر متصلاً", "Choose another connected phone"));
                    if (!Confirm(L("نسخ عبر الحاسوب إلى مجلد جديد في التنزيلات؟", "Copy via this PC to a new Downloads folder?") +
                        "\n" + Serial + " → " + target + "\n" + string.Join("\n", selection))) throw new OperationCanceledException();
                    string folderName = await CableTransfer.Copy(new Adb(adb,Serial), new Adb(adb,target),
                        selection, text => Status.Text = text, Token);
                    Log("✓ " + folderName);
                    MessageBox.Show(folderName);
                });
                Tool("استيراد iPhone", "iPhone import", Apple);
            }
        }
        if (tab == 4)
        {
            Tool("إيقاف التحديث التلقائي", "Pause automatic OTA", () => Ota(false));
            Tool("استعادة التحديث", "Restore OTA", () => Ota(true));
            Tool("ضبط المصنع", "Factory reset settings", async () => { if (Confirm(L("المتابعة في إعدادات الهاتف قد تمسح كل البيانات. فتح الإعدادات؟", "Continuing on the phone can erase all data. Open settings?"))) await Shell("am start -a android.settings.PRIVACY_SETTINGS"); });
            Tool("اللغة", "Language", async () => await Shell("am start -a android.settings.LOCALE_SETTINGS"));
            Tool("التخزين", "Storage", async () => await Shell("am start -a android.settings.INTERNAL_STORAGE_SETTINGS"));
            Tool("إعادة التشغيل", "Reboot", async () => { if (Confirm(L("إعادة تشغيل الجهاز؟", "Reboot device?"))) await Run("reboot"); });
        }
        if (tab == 5)
        {
            Tool("تنزيل من Google", "Download from Google", Download);
            Tool("اختيار ADB", "Choose ADB", async () => { var d = new OpenFileDialog { Filter = "ADB|adb.exe" }; if (d.ShowDialog() == true && Confirm(d.FileName)) { adb = d.FileName; File.WriteAllText(Local("adb.txt"), adb); await Connect(); } });
            Tool("السجل", "Log", () => { vm.Show(File.ReadLines(Local("operations.jsonl")).Reverse().Select(x => new Row(x))); return Task.CompletedTask; });
            Tool("مسح السجل", "Clear log", () => { if (Confirm(L("مسح السجل؟", "Clear log?"))) { File.Delete(Local("operations.jsonl")); ActivityFeed.Children.Clear(); vm.Rows.Clear(); } return Task.CompletedTask; });
            Tool("المرافق", "Companion", Gate);
            Tool("فحص التحديث", "Check release", CheckUpdate);
        }
        Tool("تصدير", "Export", () => { var d = new SaveFileDialog { Filter = "JSON|*.json" }; if (d.ShowDialog() == true) File.WriteAllText(d.FileName, System.Text.Json.JsonSerializer.Serialize(vm.Rows)); return Task.CompletedTask; });
    }
    string Column(string key) => key switch { "Name" => L("الاسم أو المسار", "Name or path"), "State" => L("الحالة", "State"), "Detail" => L("التفاصيل", "Details"), _ => L("المصدر", "Source") };

    Task Gate() { MessageBox.Show(L("يتطلب إصداراً متوافقاً من المرافق وموافقة الهاتف. النقل عبر الحاسوب متاح.", "Requires compatible companion and phone consent. PC transfer is available.")); throw new OperationCanceledException(); }
    string[] Block() => File.Exists(Local("blocklist.txt")) ? File.ReadAllLines(Local("blocklist.txt")).Select(Rules.Package).Distinct().ToArray() : [];
    async Task Connect()
    {
        if (!File.Exists(adb)) { tab = 5; Render(); throw new FileNotFoundException(L("اختر adb.exe من الإعدادات بعد تنزيل أدوات Google الرسمية", "Select adb.exe in Settings after installing official platform-tools")); }
        var all = Parse.Devices(await new Adb(adb).Run(Token, "devices", "-l"));
        Phones.ItemsSource = all.Where(d => d.State == "device").Select(d => d.Serial).ToArray();
        if (tab == 2) Render();
        if (Phones.Items.Count == 0) { Info.Text = L("وصّل الهاتف ووافق على تصحيح USB", "Connect phone and authorize USB debugging") + " " + string.Join(", ", all.Select(d => d.State)); return; }
        if (Phones.Items.Count == 1) { Phones.SelectedIndex = 0; await Details(); } else Info.Text = L("اختر جهازاً", "Choose device");
    }
    async Task Details()
    {
        var props = await Shell("getprop ro.product.brand; getprop ro.product.model; getprop ro.build.version.release");
        var level = Regex.Match(await Shell("dumpsys battery"), @"level: (\d+)").Groups[1].Value;
        Info.Text = props.ReplaceLineEndings("   ") + $"   •   {level}%   •   {Parse.Free(await Shell("df -k /data")) / 1073741824d:F1} GiB " + L("متاح", "free");
    }
    async Task Preview()
    {
        string remote = "/sdcard/hm" + Guid.NewGuid().ToString("N") + ".png", file = Local("preview.png");
        try { await Shell("screencap -p " + remote); await Run("pull", remote, file); }
        finally { await new Adb(adb, Serial).Run(CancellationToken.None, "shell", "rm " + remote); }
        var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bitmap.UriSource = new Uri(file); bitmap.EndInit();
        if (tab == 1)
        {
            Shot.Source = bitmap;
            PreviewTime.Text = L("لقطة ", "Snapshot ") + DateTime.Now.ToString("HH:mm:ss");
            PreviewBox.Visibility = Visibility.Visible;
            File.Delete(file);
            return;
        }
        var w = new Window { Owner = this, Height = 650, Width = 360, Title = Title };
        var panel = new DockPanel(); var b = new Button { Content = L("حفظ", "Save") }; DockPanel.SetDock(b, Dock.Bottom); panel.Children.Add(b);
        b.Click += (_, _) => { var d = new SaveFileDialog { Filter = "PNG|*.png" }; if (d.ShowDialog() == true) File.Copy(file, d.FileName, true); };
        panel.Children.Add(new Image { Source = bitmap }); w.Content = panel; w.ShowDialog(); File.Delete(file);
    }
    async Task<int> User() => int.Parse(Rules.Check(await Shell("am get-current-user"), "[0-9]+"));
    async Task<HashSet<string>> Pkgs(int u, string option = "") => Parse.Packages(await Shell($"pm list packages {option} --user {u}"));
    async Task Inventory()
    {
        int u = await User(); var disabled = await Pkgs(u, "-d"); var system = await Pkgs(u, "-s");
        vm.Show((await Shell($"pm list packages -i --user {u}")).Split('\n').Where(x => x.StartsWith("package:", StringComparison.Ordinal)).Order().Select(line =>
        {
            var p = Rules.Package(line.Split(' ')[0][8..]); return new Row(p, disabled.Contains(p) ? L("مجمد", "Frozen") : L("مفعّل", "Enabled"), system.Contains(p) ? L("نظام", "System") : L("مستخدم", "User"), line.Split('=').Last());
        }).ToArray());
    }
    async Task Change(string op, string[]? packages = null)
    {
        var targets = (packages ?? Need()).Select(Rules.Package).Distinct().ToArray(); if (targets.Length == 0) return;
        var u = await User(); var before = await Pkgs(u, "-d"); var system = await Pkgs(u, "-s");
        var home = Regex.Match(await Shell($"cmd package resolve-activity --brief --user {u} -a android.intent.action.MAIN -c android.intent.category.HOME"), @"([\w.]+)/").Groups[1].Value;
        foreach (var p in targets) if (op != "enable") Rules.Protect(p, home == "android" ? "" : home);
        string warning = op == "uninstall" ? L("قد تفقد بيانات التطبيق نهائياً", "App data may be permanently lost") : L("قد تتوقف وظائف النظام", "System features may stop working");
        if (!Confirm(L("أؤكد ملكيتي للجهاز", "I own this device") + " " + Serial + "\n" + op + " • " + warning + "\n" + string.Join("\n", targets.Select(p => p + (system.Contains(p) ? " [system]" : ""))))) throw new OperationCanceledException();
        foreach (var p in targets)
        {
            Token.ThrowIfCancellationRequested(); Log($"{op} {p} {u}");
            if (op == "stop") { await Shell($"am force-stop --user {u} {p}"); continue; }
            if (op == "uninstall")
            {
                await Shell($"pm uninstall --user {u} {p}");
                if ((await Pkgs(u)).Contains(p)) throw new IOException(p);
                Ledger.Record(Serial, u, p, false);
            }
            else
            {
                bool freeze = op == "disable-user";
                if (before.Contains(p) == freeze) continue;
                if (!(await Pkgs(u)).Contains(p)) throw new InvalidDataException(p);
                await Shell($"pm {op} --user {u} {p}");
                if ((await Pkgs(u, "-d")).Contains(p) != freeze) throw new IOException(p);
                Ledger.Record(Serial, u, p, freeze);
            }
            Log("✓ " + p);
        }
        if (tab == 0) await Inventory(); else vm.Rows.Clear();
    }
    async Task Install()
    {
        var d = new OpenFileDialog { Multiselect = true, Filter = "Android|*.apk;*.xapk;*.apks" }; if (d.ShowDialog() != true) return;
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var files = d.FileNames.SelectMany(f => f.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) ? new[] { f } : Protocol.Extract(f, temp.FullName)).ToArray();
            if (Confirm(L("تثبيت أو استبدال؟", "Install or replace?") + "\n" + string.Join("\n", files))) await Run([files.Length > 1 ? "install-multiple" : "install", "-r", .. files]);
        }
        finally { temp.Delete(true); }
    }
    async Task Backup()
    {
        var paths = Need().Select(Rules.Package).ToArray(); var d = new OpenFolderDialog(); if (d.ShowDialog() != true) return;
        foreach (var p in paths)
        {
            var dest = Directory.CreateDirectory(Path.Combine(d.FolderName, p + "-" + Guid.NewGuid().ToString("N")));
            foreach (var line in (await Shell("pm path " + p)).Split('\n').Where(l => l.StartsWith("package:/", StringComparison.Ordinal)))
            {
                var path = line[8..].Trim(); await Run("pull", path, Path.Combine(dest.FullName, Rules.Relative(Path.GetFileName(path))));
            }
        }
    }
    async Task Events(bool live)
    {
        Bands.SelectedIndex = 0;
        do { vm.Show(Parse.Events(await Run("logcat", "-d", "-t", "500")).Select(e => new Row(e))); if (live) await Task.Delay(2000, Token); } while (live);
    }
    async Task Scan(int duration)
    {
        if (!Confirm(L("نسجّل أسماء التطبيقات الظاهرة محلياً فقط. النتيجة مؤشر وليست دليلاً. اترك الهاتف دون لمس للفحص القصير.", "Foreground names stay local. Scores are indicators only. Leave phone untouched for the short scan."))) return;
        var samples = new List<string>(); var ads = new HashSet<string>(); var clock = Stopwatch.StartNew();
        do
        {
            var dump = await Shell("dumpsys activity activities"); var p = Parse.Foreground(dump);
            if (p == "") p = Parse.Foreground(await Shell("dumpsys window windows"));
            samples.Add(p);
            if (p != "" && Regex.IsMatch(dump, Regex.Escape(p) + @"/[\w.$]*(AdActivity|Interstitial)", RegexOptions.IgnoreCase)) ads.Add(p);
            Status.Text = $"{clock.Elapsed.TotalSeconds:F0}/{duration} s • {p}";
            if (duration > 0) await Task.Delay(duration == 60 ? 1000 : 500, Token);
        } while (clock.Elapsed.TotalSeconds < duration);
        var access = await Shell("settings get secure enabled_accessibility_services");
        var admin = await Shell("dumpsys device_policy");
        var icons = await Shell("cmd package query-activities --brief -a android.intent.action.MAIN -c android.intent.category.LAUNCHER");
        var home = await Shell("cmd package resolve-activity --brief -a android.intent.action.MAIN -c android.intent.category.HOME");
        var accessible = Parse.Components(access);
        var admins = Parse.Components(admin);
        var visible = Parse.Components(icons);
        var launchers = Parse.Components(home);
        Bands.SelectedIndex = 0;
        var results = new List<(string, Finding)>();
        var overlays = await Shell("cmd appops query-op SYSTEM_ALERT_WINDOW allow");
        var allowed = overlays.Split('\n').Select(x => x.Trim()).ToHashSet();
        var installs = await Shell("dumpsys package packages");
        var dates = new Dictionary<string, DateTime>(); string current = "";
        foreach (string row in installs.Split('\n'))
        {
            var id = Regex.Match(row, @"Package \[([\w.]+)\]");
            if (id.Success) current = id.Groups[1].Value;
            if (row.Contains("firstInstallTime=") && DateTime.TryParse(row.Split('=').Last(), out var date)) dates[current] = date;
        }
        foreach (var line in (await Shell("pm list packages -i")).Split('\n').Where(x => x.StartsWith("package:", StringComparison.Ordinal)))
        {
            var p = Rules.Package(line.Split(' ')[0][8..]); if (duration == 0 && !samples.Contains(p)) continue;
            var installer = line.Split('=').Last().Trim();
            int visits = samples.Where((x, i) => x == p && (i == 0 || samples[i - 1] != p)).Count();
            var f = Finding.Evaluate(ar, samples.Contains(p), accessible.Contains(p), admins.Contains(p), overlays.Contains("Error") ? null : allowed.Contains(p), visible.Count > 0 ? !visible.Contains(p) : null, installer == "null" ? null : installer, dates.TryGetValue(p, out var dt) ? dt >= DateTime.Now.AddDays(-7) : null, duration == 60 && !launchers.Contains(p) ? visits : 0, duration == 60 ? samples.Count(x => x == p) : 0, duration == 60 && ads.Contains(p));
            results.Add((p, f));
        }
        vm.Show(results.OrderByDescending(x => x.Item2.Score).Select(x => new Row(x.Item1, x.Item2.Score + "/100", x.Item2.Reasons, "", x.Item2.Band)));
    }
    async Task List()
    {
        var result = await Shell($"ls -1Ap '{Rules.Remote(folder)}'");
        vm.Show(result.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => new Row(folder + "/" + x.TrimEnd('/'), x.EndsWith('/') ? L("مجلد", "Folder") : Path.GetExtension(x))));
    }
    async Task Pull()
    {
        var paths = Need().Select(Rules.Remote).ToArray(); var d = new OpenFolderDialog(); if (d.ShowDialog() != true) return;
        var dest = Directory.CreateDirectory(Path.Combine(d.FolderName, "HM-" + Guid.NewGuid().ToString("N")));
        foreach (var p in paths) { Status.Text = p; await Run("pull", p, dest.FullName); Log("✓ " + p); }
    }
    async Task Push()
    {
        var d = new OpenFileDialog { Multiselect = true }; if (d.ShowDialog() != true) return;
        if (!Confirm(L("قد تُستبدل الملفات الموجودة", "Existing files may be replaced") + "\n" + folder + "\n" + string.Join("\n", d.FileNames))) return;
        foreach (var p in d.FileNames) await Run("push", p, Rules.Remote(folder + "/" + Path.GetFileName(p)));
        await List();
    }
    Task Archive()
    {
        var d = new OpenFileDialog { Filter = "History|*.hmhistory" }; if (d.ShowDialog() == true)
        {
            var h = History.Load(d.FileName);
            Row Summary(string label, HistoryEntry[] entries) => new(label, entries.Length.ToString(), entries.Length == 0 ? "" : $"{entries.Min(e => e.At):d} – {entries.Max(e => e.At):d}");
            vm.Show([Summary("SMS", h.Messages), Summary(L("المكالمات", "Calls"), h.Calls)]);
        }
        return Task.CompletedTask;
    }
    Task Apple()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        dynamic? source = shell.BrowseForFolder(0, L("افتح مجلد صور iPhone", "Select iPhone media folder"), 0, 17);
        var dest = new OpenFolderDialog();
        if (source != null && dest.ShowDialog() == true && Confirm(L("نسخ إلى ", "Copy to ") + dest.FolderName))
            shell.NameSpace(dest.FolderName).CopyHere(source!.Items(), 0);
        return Task.CompletedTask;
    }
    async Task CheckUpdate()
    {
        if (!Confirm(L("الاتصال بـ GitHub؟", "Contact GitHub?"))) return;
        using var client = new System.Net.Http.HttpClient(); client.DefaultRequestHeaders.UserAgent.ParseAdd("H-mobileEdite/1.1.0");
        using var response = await client.GetAsync("https://api.github.com/repos/asydalwr/H-mobileEdite1/releases?per_page=1", Token);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            MessageBox.Show(L("المستودع خاص أو غير متاح. افتح صفحة الإصدارات بحساب GitHub المخوّل.", "Repository private or unavailable. Open Releases with an authorized GitHub account."));
            return;
        }
        response.EnsureSuccessStatusCode();
        using var releases = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        if (releases.RootElement.GetArrayLength() == 0)
        {
            MessageBox.Show(L("لا توجد إصدارات منشورة.", "No releases published."));
            return;
        }
        var latest = releases.RootElement[0];
        var label = latest.GetProperty("prerelease").GetBoolean() ? L("نسخة تجريبية", "Pre-release") : L("إصدار", "Release");
        MessageBox.Show(label + " " + latest.GetProperty("tag_name").GetString());
    }
    async Task Download()
    {
        const string url = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";
        if (!Confirm(L("تنزيل أدوات Android الرسمية من Google؟", "Download official Android tools from Google?") + "\n" + url)) throw new OperationCanceledException();
        using var http = new System.Net.Http.HttpClient();
        using var zip = new ZipArchive(new MemoryStream(await http.GetByteArrayAsync(url, Token)));
        string dest = Directory.CreateDirectory(Local("platform-tools-" + Guid.NewGuid().ToString("N"))).FullName;
        foreach (string f in new[] { "adb.exe", "AdbWinApi.dll", "AdbWinUsbApi.dll" })
        {
            var entry = zip.GetEntry("platform-tools/" + f) ?? throw new InvalidDataException(f);
            entry.ExtractToFile(Path.Combine(dest, f));
        }
        var exe = Path.Combine(dest, "adb.exe");
        if (!await Task.Run(() => Trust.Verify(exe))) throw new InvalidDataException(L("تعذر التحقق من توقيع ADB. لم يتم تشغيله.", "ADB signature verification failed. Execution blocked."));
        var version = await new Adb(exe).Run(Token, "version");
        if (!version.Contains("Android Debug Bridge")) throw new InvalidDataException(version);
        adb = exe; File.WriteAllText(Local("adb.txt"), adb); await Connect();
    }
    async Task EditPath(bool create)
    {
        string old = create ? "" : Rules.Remote(Need().Single());
        string name = Microsoft.VisualBasic.Interaction.InputBox(L("الاسم الجديد", "New name"), Title);
        if (name.Length == 0 || name.Contains('/')) throw new OperationCanceledException();
        string path = Rules.Remote(folder + "/" + name);
        if (!Confirm(old + " → " + path)) throw new OperationCanceledException();
        await Shell(create ? $"mkdir '{path}'" : $"test ! -e '{path}' && mv -n '{old}' '{path}'");
        await List();
    }
    void Log(string text)
    {
        var file = Local("operations.jsonl");
        if (Phones.SelectedItem is string activeSerial) text = text.Replace(activeSerial, "***");
        var card = new TextBlock { Text = DateTime.Now.ToString("HH:mm:ss") + "\n" + text,
            Padding = new Thickness(9), Margin = new Thickness(0,0,0,6), TextWrapping = TextWrapping.Wrap,
            Background = new SolidColorBrush(text.StartsWith('!') ? Color.FromRgb(255,235,237) :
                text.StartsWith('✓') ? Color.FromRgb(226,246,240) : Color.FromRgb(244,242,250)) };
        ActivityFeed.Children.Insert(0, card);
        if (ActivityFeed.Children.Count > 80) ActivityFeed.Children.RemoveAt(80);
        if (File.Exists(file) && new FileInfo(file).Length >= 5242880)
        {
            for (int i = 2; i > 0; i--) if (File.Exists(file + "." + i)) File.Move(file + "." + i, file + "." + (i + 1), true);
            File.Move(file, file + ".1", true);
        }
        File.AppendAllText(file, System.Text.Json.JsonSerializer.Serialize(new { at = DateTimeOffset.UtcNow, text }) + "\n");
    }
    async Task Ota(bool restore)
    {
        const string key = "ota_disable_automatic_update";
        const string package = "com.wssyncmldm";
        int u = await User();
        string file = Local($"ota-{Rules.Hash(Serial)}-{u}.txt");
        string current = Rules.Check(await Shell("settings get global " + key), "null|0|1");
        bool samsung = string.Equals(await Shell("getprop ro.product.brand"), "samsung", StringComparison.OrdinalIgnoreCase);
        bool available = samsung && (await Pkgs(u)).Contains(package);
        bool disabled = available && (await Pkgs(u,"-d")).Contains(package);
        if (restore != File.Exists(file))
            throw new InvalidOperationException(L("لا يوجد تغيير مطلوب. استعد الإعداد المحفوظ قبل إجراء تغيير جديد.", "No applicable change. Restore any saved state first."));
        string[] previous = restore ? File.ReadAllLines(file) : [current, (available && !disabled).ToString()];
        string target = restore ? Rules.Check(previous[0], "null|0|1") : "1";
        bool manage = bool.Parse(previous[1]);
        if (manage && !available) throw new InvalidOperationException(package);
        if (!Confirm(Serial + "\n" + key + ": " + current + " → " + target + "\n" +
            (available ? package + (disabled ? " [off]" : " [on]") : L("يعتمد دعم هذا الإعداد على الجهاز", "Support depends on device firmware"))))
            throw new OperationCanceledException();
        if (!restore) File.WriteAllLines(file, previous);
        if (manage && disabled == restore) await Change(restore ? "enable" : "disable-user", [package]);
        if (current != target)
            await Shell(target == "null" ? "settings delete global " + key : $"settings put global {key} {target}");
        if (await Shell("settings get global " + key) != target) throw new IOException(key);
        if (restore) File.Delete(file);
        vm.Show([new Row(key,target)]);
        if (!samsung) await Shell("am start -a android.settings.SYSTEM_UPDATE_SETTINGS");
    }
    void ClearShot()
    {
        Shot.Source = null;
        PreviewBox.Visibility = Visibility.Collapsed;
    }

    void Filter()
    {
        Table.Items.Filter = value => value is Row row &&
            (Bands.SelectedIndex <= 0 || row.Band == Bands.SelectedIndex - 1) &&
            string.Join(" ", row.Name, row.State, row.Detail, row.Source).Contains(Search.Text.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    void ToggleAll(object sender, RoutedEventArgs e)
    {
        if (((CheckBox)sender).IsChecked == true) Table.SelectAll();
        else Table.UnselectAll();
    }

    void ToggleRow(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (((CheckBox)sender).DataContext is not Row row) return;
        e.Handled = true;
        if (Table.SelectedItems.Contains(row)) Table.SelectedItems.Remove(row);
        else Table.SelectedItems.Add(row);
    }

    async Task Launchers()
    {
        int user = await User();
        string intent = $"--brief --user {user} -a android.intent.action.MAIN -c android.intent.category.HOME";
        string active = await Shell("cmd package resolve-activity " + intent);
        string candidates = await Shell("cmd package query-activities " + intent);
        var system = await Pkgs(user, "-s");
        Bands.SelectedIndex = 0;
        vm.Show(Parse.Components(candidates).Select(p => new Row(p,
            Parse.Components(active).Contains(p) ? L("الحالي", "Current") : "",
            system.Contains(p) ? L("مشغّل نظام", "System launcher") : L("مشغّل مستخدم", "User launcher"))));
    }
}
