// Builder.exe: pick the Doom WAD files and the Project Brutality pk3 and produce a single
// DOOMProjectBrutality.exe that shows a game selection screen and boots straight into
// the chosen game. The launcher stub, the GZDoom engine and the in-game menu pk3 are
// embedded in this exe as resources.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("DOOM: Project Brutality Builder")]
[assembly: AssemblyProduct("DOOM: Project Brutality Builder")]

class Game
{
    public string Id, Title, Year, Iwad;
    public string[] Pwads;
    public Game(string id, string title, string year, string iwad, params string[] pwads)
    { Id = id; Title = title; Year = year; Iwad = iwad; Pwads = pwads; }
    public IEnumerable<string> AllFiles { get { yield return Iwad; foreach (var p in Pwads) yield return p; } }
}

class BuilderForm : Form
{
    // Display order on the launcher. Pwads are loaded in the order listed.
    static readonly Game[] Games =
    {
        new Game("doom", "DOOM", "1993", "doom.wad"),
        new Game("doom2", "DOOM II", "1994", "doom2.wad", "nerve.wad"),
        new Game("masterlevels", "Master Levels for DOOM II", "1995", "doom2.wad", "masterlevels.wad"),
        new Game("plutonia", "Final DOOM: The Plutonia Experiment", "1996", "plutonia.wad"),
        new Game("tnt", "Final DOOM: TNT: Evilution", "1996", "tnt.wad"),
        new Game("sigil", "Sigil", "2019", "doom.wad", "sigil.wad"),
        // iddm1 (deathmatch maps) goes before id1 so the campaign maps win where map names overlap.
        new Game("legacyofrust", "DOOM II: Legacy of Rust", "2024", "doom2.wad",
                 "id24res.wad", "extras.wad", "iddm1.wad", "id1-mus.wad", "id1-tex.wad", "id1-res.wad", "id1-weap.wad", "id1.wad"),
        new Game("sigil2", "Sigil II", "2025", "doom.wad", "sigil2.wad"),
    };
    static readonly HashSet<string> Optional = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "nerve.wad" };
    static HashSet<string> Iwads { get { return WadTools.Iwads; } }

    readonly List<string> fileNames = new List<string>();
    readonly Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    ListView list;
    TextBox pk3Box, outBox;
    Label summary, status;
    Button buildBtn;
    ProgressBar bar;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new BuilderForm());
    }

    BuilderForm()
    {
        Text = "DOOM: Project Brutality Builder";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 640);
        Font = new Font("Segoe UI", 9f);

        foreach (var g in Games)
            foreach (var f in g.AllFiles)
                if (!fileNames.Contains(f, StringComparer.OrdinalIgnoreCase)) fileNames.Add(f);

        Controls.Add(new Label { Text = "WAD files (double-click a row to choose a file, or scan a folder to find them all):", Left = 12, Top = 12, Width = 736 });
        list = new ListView { Left = 12, Top = 34, Width = 736, Height = 318, View = View.Details, FullRowSelect = true, GridLines = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, MultiSelect = false };
        list.Columns.Add("File", 120);
        list.Columns.Add("Used by", 250);
        list.Columns.Add("Location", 344);
        list.DoubleClick += delegate { ChooseSelected(); };
        Controls.Add(list);

        var scanBtn = new Button { Text = "Scan folder...", Left = 12, Top = 358, Width = 120, Height = 28 };
        scanBtn.Click += delegate { ScanDialog(); };
        var chooseBtn = new Button { Text = "Choose file...", Left = 140, Top = 358, Width = 120, Height = 28 };
        chooseBtn.Click += delegate { ChooseSelected(); };
        var clearBtn = new Button { Text = "Clear", Left = 268, Top = 358, Width = 80, Height = 28 };
        clearBtn.Click += delegate
        {
            if (list.SelectedItems.Count == 0) return;
            paths.Remove((string)list.SelectedItems[0].Tag);
            RefreshList();
        };
        Controls.Add(scanBtn); Controls.Add(chooseBtn); Controls.Add(clearBtn);

        int y = 396;
        pk3Box = AddRow("Project Brutality .pk3:", ref y, "PK3 files|*.pk3|All files|*.*", false);
        outBox = AddRow("Save DOOMProjectBrutality.exe to (default: this folder; Browse to put it anywhere):", ref y, "Executable|*.exe", true);
        outBox.Text = Path.Combine(Application.StartupPath, "DOOMProjectBrutality.exe");

        summary = new Label { Left = 12, Top = y, Width = 736, Height = 54 };
        Controls.Add(summary);
        y += 58;

        buildBtn = new Button { Text = "Build DOOMProjectBrutality.exe", Left = 12, Top = y, Width = 230, Height = 30 };
        buildBtn.Click += delegate { StartBuild(); };
        Controls.Add(buildBtn);
        bar = new ProgressBar { Left = 252, Top = y + 4, Width = 496, Height = 22, Maximum = 1000 };
        Controls.Add(bar);
        status = new Label { Left = 12, Top = y + 38, Width = 736, Height = 36, Text = "Choose your files, then click Build." };
        Controls.Add(status);

        // Pre-fill from the folder Builder.exe lives in (and a WADs subfolder, if any).
        Scan(Application.StartupPath, false);
        if (pk3Box.Text.Length == 0) FindPk3(Application.StartupPath);
        RefreshList();
    }

    TextBox AddRow(string caption, ref int y, string filter, bool save)
    {
        Controls.Add(new Label { Text = caption, Left = 12, Top = y, Width = 736 });
        var tb = new TextBox { Left = 12, Top = y + 20, Width = 646 };
        var btn = new Button { Text = "Browse...", Left = 666, Top = y + 19, Width = 82, Height = 25 };
        btn.Click += delegate
        {
            FileDialog dlg = save ? (FileDialog)new SaveFileDialog { FileName = "DOOMProjectBrutality.exe" } : new OpenFileDialog();
            dlg.Filter = filter;
            if (tb.Text.Length > 0)
            {
                try { dlg.InitialDirectory = Path.GetDirectoryName(tb.Text); } catch { }
            }
            if (dlg.ShowDialog(this) == DialogResult.OK) tb.Text = dlg.FileName;
        };
        Controls.Add(tb);
        Controls.Add(btn);
        y += 54;
        return tb;
    }

    // ------------------------------------------------------------- file list

    void RefreshList()
    {
        int sel = list.SelectedIndices.Count > 0 ? list.SelectedIndices[0] : -1;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var f in fileNames)
        {
            var users = Games.Where(g => g.AllFiles.Contains(f, StringComparer.OrdinalIgnoreCase)).Select(g => g.Title);
            string p;
            string loc = paths.TryGetValue(f, out p) ? p : (Optional.Contains(f) ? "(optional) not found" : "not found");
            var it = new ListViewItem(new[] { f, string.Join(", ", users), loc }) { Tag = f };
            if (!paths.ContainsKey(f)) it.ForeColor = Optional.Contains(f) ? Color.DimGray : Color.DarkRed;
            list.Items.Add(it);
        }
        list.EndUpdate();
        if (sel >= 0 && sel < list.Items.Count) list.Items[sel].Selected = true;

        var ok = IncludedGames();
        var missing = Games.Where(g => !ok.Contains(g)).Select(g => g.Title).ToList();
        summary.ForeColor = ok.Count == 0 ? Color.DarkRed : SystemColors.ControlText;
        summary.Text = "Games included (" + ok.Count + " of " + Games.Length + "): " + (ok.Count == 0 ? "none" : string.Join(", ", ok.Select(g => g.Title)))
                       + (missing.Count > 0 ? "\nNot complete yet (shown as INSTALL in the launcher; add their WADs there later): " + string.Join(", ", missing) : "");
    }

    List<Game> IncludedGames()
    {
        return Games.Where(g => g.AllFiles.All(f => paths.ContainsKey(f) || Optional.Contains(f))).ToList();
    }

    void ChooseSelected()
    {
        if (list.SelectedItems.Count == 0) { status.Text = "Select a file in the list first."; return; }
        string name = (string)list.SelectedItems[0].Tag;
        var dlg = new OpenFileDialog { Filter = name + "|" + name + "|WAD files|*.wad|All files|*.*", Title = "Choose " + name };
        string cur;
        if (paths.TryGetValue(name, out cur)) { try { dlg.InitialDirectory = Path.GetDirectoryName(cur); } catch { } }
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (Iwads.Contains(name) && !WadTools.IsIwad(dlg.FileName))
        {
            MessageBox.Show(this, Path.GetFileName(dlg.FileName) + " is not an IWAD. Choose the original " + name + ".", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        paths[name] = dlg.FileName;
        // Fill the rest from the same folder tree.
        Scan(Path.GetDirectoryName(dlg.FileName), false);
        RefreshList();
    }

    void ScanDialog()
    {
        var dlg = new FolderBrowserDialog { Description = "Choose the folder that holds your WAD files (subfolders are searched too).", ShowNewFolderButton = false };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int before = paths.Count;
        Scan(dlg.SelectedPath, true);
        if (pk3Box.Text.Length == 0) FindPk3(dlg.SelectedPath);
        RefreshList();
        status.ForeColor = SystemColors.ControlText;
        status.Text = "Found " + (paths.Count - before) + " new file(s) in " + dlg.SelectedPath;
    }

    // Look for every known WAD by name under dir (a few levels deep).
    void Scan(string dir, bool overwrite)
    {
        var wanted = new HashSet<string>(fileNames, StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<KeyValuePair<string, int>>();
        queue.Enqueue(new KeyValuePair<string, int>(dir, 0));
        int visited = 0;
        while (queue.Count > 0 && visited < 2000)
        {
            var cur = queue.Dequeue();
            visited++;
            try
            {
                foreach (var f in Directory.GetFiles(cur.Key, "*.wad"))
                {
                    string n = Path.GetFileName(f);
                    if (!wanted.Contains(n)) continue;
                    if (!overwrite && paths.ContainsKey(n)) continue;
                    if (Iwads.Contains(n) && !WadTools.IsIwad(f)) continue;
                    paths[n] = f;
                }
                if (cur.Value < 4)
                    foreach (var d in Directory.GetDirectories(cur.Key))
                    {
                        string dn = Path.GetFileName(d);
                        if (dn.StartsWith(".") || dn.Equals("gzdoom-master", StringComparison.OrdinalIgnoreCase)) continue;
                        queue.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                    }
            }
            catch { }
        }
    }

    void FindPk3(string dir)
    {
        try
        {
            var pk3s = Directory.GetFiles(dir, "PB*.pk3");
            if (pk3s.Length == 0) pk3s = Directory.GetFiles(dir, "*.pk3");
            if (pk3s.Length == 0)
            {
                var parent = Directory.GetParent(dir);
                if (parent != null) pk3s = Directory.GetFiles(parent.FullName, "PB*.pk3");
            }
            if (pk3s.Length > 0) pk3Box.Text = pk3s[0];
        }
        catch { }
    }

    // ------------------------------------------------------------- building

    void StartBuild()
    {
        string pk3 = pk3Box.Text.Trim(), outPath = outBox.Text.Trim();
        var games = IncludedGames();
        if (games.Count == 0) { Fail("At least one game needs its WAD files. Scan a folder or choose the WAD files."); return; }
        foreach (var g in games)
            foreach (var f in g.AllFiles)
            {
                string p;
                if (paths.TryGetValue(f, out p) && !File.Exists(p)) { Fail(f + " was not found at " + p); return; }
            }
        if (!File.Exists(pk3)) { Fail("Choose the Project Brutality .pk3 file."); return; }
        if (outPath.Length == 0) { Fail("Choose where to save the exe."); return; }
        if (!outPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) outPath += ".exe";
        var filePaths = new Dictionary<string, string>(paths, StringComparer.OrdinalIgnoreCase);
        buildBtn.Enabled = false;
        status.ForeColor = SystemColors.ControlText;
        var worker = new BackgroundWorker { WorkerReportsProgress = true };
        worker.DoWork += (s, e) => Build(games, filePaths, pk3, outPath, worker);
        worker.ProgressChanged += (s, e) => { bar.Value = e.ProgressPercentage; status.Text = (string)e.UserState; };
        worker.RunWorkerCompleted += (s, e) =>
        {
            buildBtn.Enabled = true;
            if (e.Error != null) { bar.Value = 0; Fail("Build failed: " + e.Error.Message); return; }
            bar.Value = 1000;
            status.ForeColor = SystemColors.ControlText;
            status.Text = "Done: " + outPath;
            MessageBox.Show(this, "Created " + outPath + "\n\nDouble-click it to play.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        worker.RunWorkerAsync();
    }

    void Fail(string msg) { status.ForeColor = Color.DarkRed; status.Text = msg; }

    class Entry { public string Name; public long Size; public Func<Stream> Open; }

    static void Build(List<Game> games, Dictionary<string, string> filePaths, string pk3, string outPath, BackgroundWorker worker)
    {
        var asm = Assembly.GetExecutingAssembly();
        var entries = new List<Entry>();

        using (var engineStream = asm.GetManifestResourceStream("engine.zip"))
        using (var zip = new ZipArchive(engineStream, ZipArchiveMode.Read))
        using (var stub = asm.GetManifestResourceStream("stub.exe"))
        {
            foreach (var ze in zip.Entries)
            {
                if (ze.FullName.EndsWith("/")) continue;
                var z = ze;
                entries.Add(new Entry { Name = z.FullName.Replace('/', '\\'), Size = z.Length, Open = () => z.Open() });
            }

            // IWADs live alone in iwads\ so GZDoom does not auto-load anything next to them;
            // pwads go to wads\ and are passed explicitly per game.
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Func<string, string> rel = f => (Iwads.Contains(f) ? "iwads\\" : "wads\\") + f.ToLowerInvariant();
            // Every WAD that was found is packed, even one whose game is still incomplete (e.g.
            // sigil.wad without doom.wad), so installing the missing file later completes it.
            foreach (var g in Games)
                foreach (var f in g.AllFiles)
                {
                    if (!filePaths.ContainsKey(f) || !added.Add(f)) continue;
                    if (f.Equals("nerve.wad", StringComparison.OrdinalIgnoreCase))
                    {
                        byte[] nerve = WadTools.ConvertNerve(filePaths[f]);
                        entries.Add(new Entry { Name = rel(f), Size = nerve.Length, Open = () => new MemoryStream(nerve) });
                    }
                    else AddFile(entries, filePaths[f], rel(f));
                }

            string pk3Name = "mods\\" + Path.GetFileName(pk3);
            AddFile(entries, pk3, pk3Name);
            byte[] menuPk3;
            using (var ms = new MemoryStream())
            {
                using (var r = asm.GetManifestResourceStream("pbmenu.pk3")) r.CopyTo(ms);
                menuPk3 = ms.ToArray();
            }
            entries.Add(new Entry { Name = "mods\\pbmenu.pk3", Size = menuPk3.Length, Open = () => new MemoryStream(menuPk3) });

            // Per-game main menu logo (logo_<id>.pk3), loaded after pbmenu.pk3 for that game only.
            // All games get theirs, so a game installed later from the launcher has it too.
            var logoPk3 = new Dictionary<string, string>();
            foreach (var g in Games)
            {
                byte[] data;
                using (var r = asm.GetManifestResourceStream("logo_" + g.Id + ".pk3"))
                {
                    if (r == null) continue;
                    using (var ms = new MemoryStream()) { r.CopyTo(ms); data = ms.ToArray(); }
                }
                string name = "mods\\logo_" + g.Id + ".pk3";
                entries.Add(new Entry { Name = name, Size = data.Length, Open = () => new MemoryStream(data) });
                logoPk3[g.Id] = name;
            }

            // games.txt lists every game, installed or not: the launcher shows missing ones as
            // INSTALL and resolves each file in the game folder or in its installed\ folder.
            // Optional files end with '?'.
            var sb = new StringBuilder();
            foreach (var g in Games)
            {
                var files = g.Pwads.Select(f => rel(f) + (Optional.Contains(f) ? "?" : "")).ToList();
                files.Add(pk3Name);
                files.Add("mods\\pbmenu.pk3");
                if (logoPk3.ContainsKey(g.Id)) files.Add(logoPk3[g.Id]);
                sb.Append(g.Id).Append('\t').Append(g.Title).Append('\t').Append(g.Year).Append('\t')
                  .Append(rel(g.Iwad)).Append('\t').Append(string.Join(";", files)).Append("\r\n");
            }
            byte[] gamesTxt = Encoding.UTF8.GetBytes(sb.ToString());
            entries.Add(new Entry { Name = "games.txt", Size = gamesTxt.Length, Open = () => new MemoryStream(gamesTxt) });

            long total = 0;
            foreach (var en in entries) total += en.Size;

            string tmp = outPath + ".tmp";
            using (var outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                stub.CopyTo(outFs);
                long payloadOffset = outFs.Position;
                var bw = new BinaryWriter(outFs);
                bw.Write(Encoding.ASCII.GetBytes("PBPAK001"));
                bw.Write(Guid.NewGuid().ToString("N"));
                bw.Write(entries.Count);
                long done = 0;
                int lastPm = -1;
                var buf = new byte[1 << 20];
                foreach (var en in entries)
                {
                    bw.Write(en.Name);
                    bw.Write(en.Size);
                    bw.Flush();
                    using (var src = en.Open())
                    {
                        long left = en.Size;
                        while (left > 0)
                        {
                            int n = src.Read(buf, 0, (int)Math.Min(buf.Length, left));
                            if (n <= 0) throw new EndOfStreamException("Unexpected end of " + en.Name);
                            outFs.Write(buf, 0, n);
                            left -= n;
                            done += n;
                            int pm = (int)(done * 1000 / Math.Max(1, total));
                            if (pm != lastPm) { lastPm = pm; worker.ReportProgress(pm, "Packing " + en.Name); }
                        }
                    }
                }
                bw.Write(payloadOffset);
                bw.Write(Encoding.ASCII.GetBytes("PBPAYLD1"));
                bw.Flush();
            }
            if (File.Exists(outPath)) File.Delete(outPath);
            File.Move(tmp, outPath);
        }
    }

    static void AddFile(List<Entry> entries, string path, string name)
    {
        string p = path;
        entries.Add(new Entry { Name = name, Size = new FileInfo(p).Length, Open = () => File.OpenRead(p) });
    }
}
