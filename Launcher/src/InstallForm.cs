// "INSTALL" window of the launcher: adds the WAD files of a game that was built without them.
// Files are copied into %LOCALAPPDATA%\DOOMProjectBrutality\installed\ (kept when a newer exe
// re-unpacks the game folder). Saves live in saves\<game id> and are never touched here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

class InstallForm : Form
{
    readonly GameInfo game;
    readonly List<string> wads;                       // relative paths (iwads\x.wad, wads\y.wad)
    readonly Dictionary<string, string> chosen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly ListView list;
    readonly Button scanBtn, fileBtn, installBtn, cancelBtn;
    readonly Label info;
    readonly ProgressBar bar;
    bool busy;

    public InstallForm(GameInfo g)
    {
        game = g;
        wads = g.Wads;

        Text = "Install " + g.Title;
        Font = new Font("Segoe UI", 9.75f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(24, 20, 20);
        ForeColor = Color.FromArgb(225, 220, 215);
        ClientSize = new Size(760, 420);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var head = new Label
        {
            Text = g.Caption + " needs the WAD files below. Pick the folder where you keep your WADs (or each file), then Install.\n" +
                   "Installing only adds files for this game; saves and settings of the other games are not changed.",
            Location = new Point(14, 12), Size = new Size(732, 48),
        };
        list = new ListView
        {
            View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Location = new Point(14, 66), Size = new Size(732, 230),
            BackColor = Color.FromArgb(12, 10, 10), ForeColor = ForeColor, MultiSelect = false,
        };
        list.Columns.Add("File", 160);
        list.Columns.Add("Status", 568);
        list.DoubleClick += delegate { ChooseFile(); };

        info = new Label { Location = new Point(14, 304), Size = new Size(732, 40), ForeColor = Color.FromArgb(170, 160, 155) };
        bar = new ProgressBar { Location = new Point(14, 346), Size = new Size(732, 16), Visible = false };

        scanBtn = MakeButton("Choose WAD folder...", 14, 120 + 60);
        fileBtn = MakeButton("Choose file...", 210, 130);
        installBtn = MakeButton("Install", 520, 110);
        cancelBtn = MakeButton("Cancel", 636, 110);
        scanBtn.Click += delegate { ChooseFolder(); };
        fileBtn.Click += delegate { ChooseFile(); };
        installBtn.Click += delegate { Install(); };
        cancelBtn.Click += delegate { if (!busy) Close(); };
        AcceptButton = installBtn;
        CancelButton = cancelBtn;

        Controls.AddRange(new Control[] { head, list, info, bar, scanBtn, fileBtn, installBtn, cancelBtn });

        // Look next to the exe first (the folder Builder.exe was run from usually has a WADs folder).
        string exeDir = Application.StartupPath;
        Scan(exeDir, 3);
        Refill();
    }

    Button MakeButton(string text, int x, int w)
    {
        var b = new Button
        {
            Text = text, Location = new Point(x, 374), Size = new Size(w, 32),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(60, 18, 14), ForeColor = ForeColor,
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(220, 30, 20);
        return b;
    }

    static string WadName(string rel) { return Path.GetFileName(rel); }
    bool IsOptional(string rel) { return game.Optional.Contains(rel); }

    bool Accept(string rel, string path)
    {
        return WadTools.Iwads.Contains(WadName(rel)) ? WadTools.IsIwad(path) : WadTools.IsWad(path);
    }

    // Find the needed WADs by file name under dir, a few folders deep.
    int Scan(string dir, int depth)
    {
        int found = 0;
        var need = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in wads) if (GameInfo.Resolve(rel) == null && !chosen.ContainsKey(rel)) need[WadName(rel)] = rel;
        if (need.Count == 0) return 0;
        var queue = new Queue<KeyValuePair<string, int>>();
        queue.Enqueue(new KeyValuePair<string, int>(dir, 0));
        int visited = 0;
        while (queue.Count > 0 && visited < 3000 && need.Count > 0)
        {
            var cur = queue.Dequeue();
            visited++;
            try
            {
                foreach (var f in Directory.GetFiles(cur.Key, "*.wad"))
                {
                    string rel;
                    if (!need.TryGetValue(Path.GetFileName(f), out rel)) continue;
                    if (!Accept(rel, f)) continue;
                    chosen[rel] = f;
                    need.Remove(Path.GetFileName(f));
                    found++;
                }
                if (cur.Value < depth)
                    foreach (var d in Directory.GetDirectories(cur.Key))
                        if (!Path.GetFileName(d).StartsWith(".")) queue.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
            }
            catch { }
        }
        return found;
    }

    void Refill()
    {
        list.BeginUpdate();
        list.Items.Clear();
        int missing = 0;
        foreach (var rel in wads)
        {
            string status; Color c;
            string have = GameInfo.Resolve(rel), p;
            if (have != null) { status = "Installed"; c = Color.FromArgb(120, 200, 120); }
            else if (chosen.TryGetValue(rel, out p)) { status = "Will copy from " + p; c = Color.FromArgb(225, 220, 215); }
            else if (IsOptional(rel)) { status = "Not found (optional, the game runs without it)"; c = Color.Gray; }
            else { status = "Not found"; c = Color.FromArgb(240, 80, 60); missing++; }
            var it = new ListViewItem(new[] { WadName(rel), status }) { ForeColor = c, Tag = rel };
            list.Items.Add(it);
        }
        list.EndUpdate();
        installBtn.Enabled = missing == 0 && !busy;
        info.Text = missing == 0
            ? "Ready. Press Install to copy the files."
            : missing + " required file(s) still missing. Choose the folder that holds them, or select a row and choose the file.";
    }

    void ChooseFolder()
    {
        if (busy) return;
        using (var dlg = new FolderBrowserDialog { Description = "Folder that contains your WAD files (subfolders are searched too)", ShowNewFolderButton = false })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            Cursor = Cursors.WaitCursor;
            int n = Scan(dlg.SelectedPath, 4);
            Cursor = Cursors.Default;
            Refill();
            if (n == 0) info.Text = "No matching WAD files found there. " + info.Text;
        }
    }

    void ChooseFile()
    {
        if (busy) return;
        string rel = null;
        if (list.SelectedItems.Count > 0) rel = (string)list.SelectedItems[0].Tag;
        else foreach (var r in wads) if (GameInfo.Resolve(r) == null && !chosen.ContainsKey(r)) { rel = r; break; }
        if (rel == null) return;
        using (var dlg = new OpenFileDialog { Title = "Locate " + WadName(rel), Filter = WadName(rel) + "|" + WadName(rel) + "|WAD files (*.wad)|*.wad|All files|*.*" })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (!Accept(rel, dlg.FileName))
            {
                MessageBox.Show(this, Path.GetFileName(dlg.FileName) + " is not a valid " + (WadTools.Iwads.Contains(WadName(rel)) ? "IWAD" : "WAD") + " file.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            chosen[rel] = dlg.FileName;
            Refill();
        }
    }

    void Install()
    {
        if (busy) return;
        var jobs = new List<KeyValuePair<string, string>>();
        foreach (var rel in wads)
        {
            string src;
            if (GameInfo.Resolve(rel) == null && chosen.TryGetValue(rel, out src)) jobs.Add(new KeyValuePair<string, string>(rel, src));
        }
        if (jobs.Count == 0) { DialogResult = DialogResult.OK; Close(); return; }

        busy = true;
        installBtn.Enabled = scanBtn.Enabled = fileBtn.Enabled = cancelBtn.Enabled = false;
        bar.Visible = true; bar.Minimum = 0; bar.Maximum = 1000; bar.Value = 0;
        long total = 0;
        foreach (var j in jobs) try { total += new FileInfo(j.Value).Length; } catch { }

        var t = new Thread(() =>
        {
            string error = null;
            long done = 0;
            try
            {
                foreach (var j in jobs)
                {
                    string dest = Path.Combine(Stub.InstallDir, j.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    string tmp = dest + ".part";
                    BeginInvoke((Action)(() => info.Text = "Copying " + WadName(j.Key) + "..."));
                    if (WadName(j.Key).Equals("nerve.wad", StringComparison.OrdinalIgnoreCase))
                    {
                        File.WriteAllBytes(tmp, WadTools.ConvertNerve(j.Value));
                        done += new FileInfo(j.Value).Length;
                    }
                    else
                    {
                        using (var src = new FileStream(j.Value, FileMode.Open, FileAccess.Read, FileShare.Read))
                        using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                        {
                            var buf = new byte[1 << 20];
                            int n;
                            while ((n = src.Read(buf, 0, buf.Length)) > 0)
                            {
                                dst.Write(buf, 0, n);
                                done += n;
                                int v = total > 0 ? (int)(done * 1000 / total) : 0;
                                BeginInvoke((Action)(() => bar.Value = Math.Min(1000, v)));
                            }
                        }
                    }
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(tmp, dest);
                }
            }
            catch (Exception ex) { error = ex.Message; }
            BeginInvoke((Action)(() =>
            {
                busy = false;
                bar.Visible = false;
                scanBtn.Enabled = fileBtn.Enabled = cancelBtn.Enabled = true;
                if (error != null)
                {
                    Refill();
                    MessageBox.Show(this, "Install failed:\n\n" + error, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Sfx.Choose();
                DialogResult = DialogResult.OK;
                Close();
            }));
        });
        t.IsBackground = true;
        t.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (busy) e.Cancel = true;
        base.OnFormClosing(e);
    }
}
